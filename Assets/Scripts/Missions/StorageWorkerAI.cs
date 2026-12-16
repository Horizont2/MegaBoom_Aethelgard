using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// The camp's porter: walks to a building that has produced something, picks it
// up, carries it to the storage vault, and does it again.
//
// ==== WHY THIS IS A REWRITE AND NOT ANOTHER FIX ====
//
// The version before this one was four hundred and fifty lines, and most of
// them were repairs layered on repairs: a guard against a rival AI component, a
// warp for spawning off the navmesh, a second warp in case the first missed, a
// re-pick because the wander target landed inside the stopping distance, a
// fallback to transform.position on every leg. Each was a real fix for a real
// report. Together they made a machine where nothing said what it was doing, so
// the next failure looked exactly like the last three and got another patch.
//
// What was actually wrong, in the end, was not in the code at all. TWO building
// prefabs carried isStorageVault - the vault, and the Scout's Lodge, which had
// been duplicated from it and never renamed. So "find the one building with the
// flag" returned whichever FindObjectsByType happened to list first: sometimes
// the vault, sometimes a hut on the other side of camp. Non-deterministic, and
// therefore unfixable by staring at the AI.
//
// ==== WHAT THIS ONE DOES DIFFERENTLY ====
//
// One state variable, one loop, and a line in the log at every transition. When
// it stops working the log says which state it stopped in and why, which is the
// thing none of the previous versions could tell anyone.
//
// Nothing silently succeeds. Every leg checks that its destination exists, is
// reachable, and is somewhere OTHER than where the worker already stands -
// because the old bug where he "worked" without moving was a SetDestination to
// his own feet followed by an arrival check that passed instantly.
//
// Every wait has a timeout. A building that cannot be pathed to costs one leg
// and a log line, not the rest of the session.
[RequireComponent(typeof(NavMeshAgent))]
public class StorageWorkerAI : MonoBehaviour
{
    [Header("Wiring")]
    public NavMeshAgent agent;
    public Animator anim;
    [Tooltip("Shown while carrying, hidden otherwise. Optional.")]
    public GameObject carryVisual;
    [Tooltip("Where to drop off. Left empty, the building flagged Is Storage Vault is used.")]
    public Transform storageDropPoint;

    [Header("Night")]
    [Tooltip("At deep night he stops hauling and walks here. Empty = works through the night.")]
    public Transform nightGatherPoint;
    public string sittingAnimBool = "IsSitting";
    public float sittingArriveRadius = 1.6f;

    [Header("Timing")]
    [Tooltip("Seconds spent loading at a building.")]
    public float pickupSeconds = 1.4f;
    [Tooltip("Seconds spent unloading at the vault.")]
    public float depositSeconds = 1.2f;
    [Tooltip("How long to wait when nothing has produced anything yet.")]
    public float idlePollSeconds = 3f;
    [Tooltip("Give up on a leg after this long and try something else. A leg that cannot finish must not stop the shift.")]
    public float walkTimeout = 45f;

    [Header("Animation")]
    public string pickupTrigger = "Pickup";

    private enum State { Starting, Idle, ToSource, Loading, ToVault, Unloading, Resting }

    private State state = State.Starting;
    private CampBuilding vault;
    private Transform dropPoint;
    private int carrying;
    private ResourceType carryingType;

    // Walk's answer. A coroutine cannot return one and `yield return` is a
    // statement, not an expression, so the result comes back through here.
    private bool arrivedOk;

    // ===================== life =====================

    private void Start()
    {
        if (agent == null) agent = GetComponent<NavMeshAgent>();
        if (anim == null) anim = GetComponentInChildren<Animator>();
        Carry(false);

        // A stray CampWorkerAI on his model (there is one in CampScene) switches
        // itself off in its own Awake. Removing it from here was too late: its
        // Start could already have parked the model under the map.

        if (anim != null)
        {
            anim.applyRootMotion = false;          // or he skates
            anim.SetBoolSafe("IsGrounded", true);
        }

        StartCoroutine(Shift());
    }

    private void Update()
    {
        NPCGait.Sync(agent, anim, agent != null ? agent.speed : NPCGait.DEFAULT_SPEED);
        // ==== HE SAT DOWN AT WORK ====
        //
        // ShouldSit with no night point answers "deep night and standing
        // still" — which is also true of a porter loading a crate at midnight,
        // or idling between loads in the middle of the camp. Without a night
        // point he never goes to rest at all (the shift works through the
        // night), so he sat on the bare ground wherever he paused. He sits only
        // when resting at the place he was sent to rest.
        if (anim != null && !string.IsNullOrEmpty(sittingAnimBool))
            anim.SetBoolSafe(sittingAnimBool, state == State.Resting
                                              && NPCGait.ShouldSit(agent, sittingArriveRadius, nightGatherPoint));
    }

    // Never fight the agent for the transform - that was the "turns on the spot
    // instead of walking" bug.
    private void LateUpdate() => NPCGait.GroundSnap(transform, agent);

    // ===================== the shift =====================

    private IEnumerator Shift()
    {
        yield return StartCoroutine(PlaceOnNavMesh());

        if (!ResolveVault())
        {
            Enter(State.Idle);
            Debug.LogError("[Storage] Nowhere to deliver to: no building has Is Storage Vault ticked and no " +
                           "Storage Drop Point is assigned. The worker will stand still until one of those exists.");
            yield break;
        }

        while (true)
        {
            if (IsNight() && nightGatherPoint != null)
            {
                Enter(State.Resting);
                yield return Walk(nightGatherPoint.position, "the night point");
                while (IsNight()) yield return new WaitForSeconds(1f);
                continue;
            }

            CampBuilding source = PickSource();
            if (source == null)
            {
                if (state != State.Idle) Enter(State.Idle);
                // ==== BETWEEN LOADS HE WALKS HIS ROUND ====
                //
                // Buildings produce once a minute, so after a delivery there
                // is usually nothing to fetch for a while — and he used to
                // spend that time frozen on the spot where the last load
                // ended, which reads exactly as "the porter is broken". He
                // walks to one of the buildings he serves and waits there
                // instead, so he is already on his way when it produces.
                CampBuilding stop = PickRoundStop();
                if (stop != null)
                {
                    yield return Walk(Doorstep(stop), stop.buildingName + " (on his round)", quiet: true,
                                      acceptShortBy: DoorstepSlack);
                    if (arrivedOk) yield return TurnTo(stop.transform.position);
                    else SkipForAWhile(stop);
                }
                yield return new WaitForSeconds(idlePollSeconds);
                continue;
            }

            // ---- out ----
            Enter(State.ToSource);
            yield return Walk(Doorstep(source), source.buildingName, acceptShortBy: DoorstepSlack);
            if (!arrivedOk)
            {
                // Walk logs its own reason. Nothing is being carried, so back to
                // looking - one unreachable building must not end the shift.
                // It used to be picked again on the very next frame (it is still
                // the nearest one with a pile), which is a warning per frame and
                // every other building starved. Leave it alone for a while.
                SkipForAWhile(source);
                yield return new WaitForSeconds(idlePollSeconds);
                continue;
            }

            // ---- load ----
            Enter(State.Loading);
            yield return TurnTo(source.transform.position);
            if (anim != null && !string.IsNullOrEmpty(pickupTrigger)) anim.SetTriggerSafe(pickupTrigger);
            yield return new WaitForSeconds(pickupSeconds);

            carryingType = source.productionType;
            carrying = source.CollectResourcesByStorageNPC();
            if (carrying <= 0)
            {
                // Somebody else took it, or it was collected by hand while he
                // walked. Not an error, and not worth a trip to the vault.
                Log($"arrived at {source.buildingName} to find it already emptied");
                continue;
            }
            Carry(true);
            Log($"picked up {carrying} from {source.buildingName}");

            // ---- back ----
            //
            // ==== HE MUST NOT BANK FROM WHEREVER HE HAPPENS TO BE ====
            //
            // The outbound leg checks arrivedOk and gives up on a building it
            // cannot reach. This one did not. So a failed walk to the vault -
            // no path, off the navmesh, or a forty-five second timeout - fell
            // straight through to Deliver, and the load went into the stash
            // from wherever he was standing. That is the worker who carries
            // resources without walking anywhere.
            //
            // He keeps the load and keeps trying instead. A vault he genuinely
            // cannot reach now shows up as a porter standing in the camp
            // holding a crate, which is a thing somebody can see and fix,
            // rather than as an economy that works with nobody moving.
            Enter(State.ToVault);
            int vaultTries = 0;
            while (true)
            {
                yield return Walk(dropPoint.position, "the vault", acceptShortBy: DoorstepSlack);
                if (arrivedOk) break;

                vaultTries++;
                if (vaultTries == 1)
                {
                    Debug.LogError($"[Storage] '{name}' is carrying {carrying} and cannot reach the vault. " +
                                   "Walk logged the reason above. He will keep trying and will not deliver " +
                                   "until he gets there.", this);
                }
                yield return new WaitForSeconds(idlePollSeconds);
            }

            // ---- unload ----
            Enter(State.Unloading);
            yield return TurnTo(dropPoint.position);
            if (anim != null && !string.IsNullOrEmpty(pickupTrigger)) anim.SetTriggerSafe(pickupTrigger);
            yield return new WaitForSeconds(depositSeconds);

            Deliver();
        }
    }

    // ===================== the legs =====================

    // Walks to a point and leaves the answer in arrivedOk. acceptShortBy > 0
    // lets a path that stops short of the point count, as long as it ends that
    // close to it (see Doorstep).
    private IEnumerator Walk(Vector3 target, string what, bool quiet = false, float acceptShortBy = 0f)
    {
        arrivedOk = false;

        if (agent == null || !agent.isOnNavMesh)
        {
            yield return StartCoroutine(PlaceOnNavMesh());
            if (agent == null || !agent.isOnNavMesh) { Stuck($"cannot walk to {what}: he is not on the navmesh"); yield break; }
        }

        if (!NavMesh.SamplePosition(target, out NavMeshHit onMesh, 6f, agent.areaMask))
        {
            if (!quiet) Stuck($"cannot walk to {what}: there is no navmesh within six metres of it");
            yield break;
        }

        // Asked before committing, so an unreachable building costs one frame
        // rather than the whole timeout.
        var path = new NavMeshPath();
        bool usable = agent.CalculatePath(onMesh.position, path) && path.corners.Length > 0;
        Vector3 end = usable ? path.corners[path.corners.Length - 1] : onMesh.position;
        if (usable && path.status != NavMeshPathStatus.PathComplete)
        {
            // Partial: the point is on navmesh he cannot get to. Close enough
            // to the end of what he CAN walk still counts when the caller says so.
            Vector3 gap = end - onMesh.position; gap.y = 0f;
            usable = path.status == NavMeshPathStatus.PathPartial && acceptShortBy > 0f
                     && gap.sqrMagnitude <= acceptShortBy * acceptShortBy;
        }
        if (!usable)
        {
            if (!quiet) Stuck($"cannot walk to {what}: no complete path leads there");
            yield break;
        }

        // ==== A DESTINATION UNDER HIS OWN FEET IS NOT A JOURNEY ====
        //
        // Every leg of the old version fell back to transform.position when its
        // target was missing. SetDestination to where you already stand makes
        // the arrival test pass on the first frame, so the animation played, the
        // loop went round, and the worker "worked" without ever moving.
        if ((end - transform.position).sqrMagnitude < 0.75f * 0.75f)
        {
            if (!quiet) Log($"already standing at {what}");
            arrivedOk = true; yield break;
        }

        agent.isStopped = false;
        agent.SetPath(path);

        // A flat forty-five seconds was shorter than some legs in the camp once
        // turns slow him down; the budget grows with the path, never below it.
        float length = 0f;
        for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
        float budget = Mathf.Max(walkTimeout, 2f * length / Mathf.Max(0.5f, agent.speed) + 5f);

        float spent = 0f;
        while (spent < budget)
        {
            // One frame first, so the check reads this path and not the last one.
            yield return null;
            spent += Time.deltaTime;
            if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.15f) break;
        }

        arrivedOk = spent < budget;
        if (!arrivedOk && !quiet) Stuck($"gave up walking to {what} after {budget:0}s");

        agent.isStopped = true;
    }

    private void Deliver()
    {
        // ==== WHAT HE CARRIED IS WHAT ARRIVES ====
        //
        // Everything used to land in the stash as wood, because that is the
        // first argument. A hunter's cabin produces food and a quarry stone;
        // hauling either one and banking timber is a quiet economy bug that
        // nobody would trace back to the porter.
        if (carrying > 0 && ResourceManager.Instance != null)
        {
            switch (carryingType)
            {
                case ResourceType.Stone: ResourceManager.Instance.AddStashResources(0, carrying, 0); break;
                case ResourceType.Food:  ResourceManager.Instance.AddStashResources(0, 0, carrying); break;
                default:                 ResourceManager.Instance.AddStashResources(carrying, 0, 0); break;
            }
        }

        Log($"delivered {carrying} {carryingType} to the vault");
        carrying = 0;
        Carry(false);
    }

    // ===================== what to haul, and where =====================

    // Only a building that has actually produced something, and never the vault
    // itself. The old filter was "everything that is not the vault", which with
    // two buildings claiming the flag meant he could be sent to collect from the
    // place he was supposed to deliver to.
    private CampBuilding PickSource()
    {
        CampBuilding best = null;
        float bestScore = float.MaxValue;
        Vector3 here = transform.position;

        foreach (var b in FindObjectsByType<CampBuilding>(FindObjectsSortMode.None))
        {
            if (b == null || b == vault) continue;
            if (b.isStorageVault) continue;
            if (!b.producesResource) continue;
            if (b.pendingResourcesCount <= 0) continue;
            if (Skipped(b)) continue;

            // Nearest first, but a big pile is worth a few extra steps.
            float score = Vector3.Distance(here, b.transform.position) - b.pendingResourcesCount * 0.5f;
            if (score < bestScore) { bestScore = score; best = b; }
        }
        return best;
    }

    // ==== HE WAS SENT INSIDE THE BUILDINGS ====
    //
    // Every leg to a building aimed at its transform, which is the prefab's
    // pivot, in the middle of the hut. The camp navmesh is baked from the
    // building meshes, so each hut's floor is its own little patch of navmesh,
    // walled off from the camp. SamplePosition found that floor (it is the
    // nearest navmesh to the pivot), the path to it came back partial, and Walk
    // refused the leg - for the lumberyard, the hunter's cabin and every stop
    // on his round. He never set off for anything except the vault, whose drop
    // point is a marker outside it.
    //
    // The buildings have that marker too: pickupPoint, placed at the door, and
    // wired in CampScene for both of them (the lumberjack drops logs and the
    // hunter returns to the same spot). That is where the pile is collected.
    // A building without one is reached at the edge of the ground nearest its
    // middle, which is what DoorstepSlack lets Walk accept.
    private const float DoorstepSlack = 6f;

    private static Vector3 Doorstep(CampBuilding b)
    {
        return b.pickupPoint != null ? b.pickupPoint.position : b.transform.position;
    }

    // A building he could not reach is left alone for a while instead of being
    // picked again on the next frame.
    private readonly Dictionary<CampBuilding, float> skipUntil = new Dictionary<CampBuilding, float>();
    private const float SkipSeconds = 30f;

    private void SkipForAWhile(CampBuilding b)
    {
        if (b != null) skipUntil[b] = Time.time + SkipSeconds;
    }

    private bool Skipped(CampBuilding b)
    {
        return skipUntil.TryGetValue(b, out float until) && Time.time < until;
    }

    private bool ResolveVault()
    {
        var flagged = new List<CampBuilding>();
        foreach (var b in FindObjectsByType<CampBuilding>(FindObjectsSortMode.None))
            if (b != null && b.isStorageVault) flagged.Add(b);

        if (flagged.Count > 1)
        {
            // This is the bug that hid behind every other one. Named loudly so
            // it can never be invisible again.
            var names = new List<string>();
            foreach (var b in flagged) names.Add($"{b.buildingName} ({b.buildingID})");
            Debug.LogError("[Storage] " + flagged.Count + " buildings have Is Storage Vault ticked: " +
                           string.Join(", ", names) + ". Only one may. Until that is fixed the worker will haul " +
                           "to whichever one happens to be nearest, which is not necessarily the right one.");
        }

        if (flagged.Count > 0)
        {
            vault = flagged[0];
            float best = Vector3.Distance(transform.position, vault.transform.position);
            for (int i = 1; i < flagged.Count; i++)
            {
                float d = Vector3.Distance(transform.position, flagged[i].transform.position);
                if (d < best) { best = d; vault = flagged[i]; }
            }
        }

        // The explicit drop point wins when it is set: it is a marker somebody
        // placed at the door, while the building's own transform is its pivot,
        // which on a large prefab can be inside a wall.
        dropPoint = storageDropPoint != null ? storageDropPoint
                  : (vault != null ? (vault.pickupPoint != null ? vault.pickupPoint : vault.transform) : null);

        if (dropPoint != null)
            Log($"delivering to {(storageDropPoint != null ? "the assigned drop point" : vault.buildingName)}");

        return dropPoint != null;
    }

    // ===================== plumbing =====================

    private IEnumerator PlaceOnNavMesh()
    {
        yield return new WaitForSeconds(0.25f);
        if (agent == null) yield break;

        agent.updatePosition = true;
        NPCGait.Configure(agent, stoppingDistance: 0.6f);
        // Eased walking, arcing turns, and the model kept on the real ground —
        // the navmesh can sit under a sloped terrain, which is the porter
        // sinking into it. NPCMotion owns the rotation from here.
        NPCMotion.Attach(agent);

        // The nearest point ON the mesh, not the exact spawn. Spawned a hair off
        // it - on a foundation, on a slope - isOnNavMesh stays false and every
        // branch below is gated on it, which is a worker who stands still
        // forever with nothing in the log.
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 12f, agent.areaMask))
            agent.Warp(hit.position);
        else
            Debug.LogWarning($"[Storage] '{name}' spawned more than twelve metres from any navmesh of its agent " +
                             "type. Move him onto the camp's walkable ground.");
    }

    // The camp has no DayNightCycle (its sky is SmartSeasonManager's), so
    // reading one directly meant "never night" here, whatever the sky showed.
    // CampSchedule is the clock the hunter and the lumberjack already keep.
    private bool IsNight() => CampSchedule.IsDeepNight();

    // Turns to face something over a fraction of a second instead of snapping
    // to it in one frame.
    private IEnumerator TurnTo(Vector3 target)
    {
        Vector3 flat = target - transform.position; flat.y = 0f;
        if (flat.sqrMagnitude < 0.01f) yield break;
        Quaternion want = Quaternion.LookRotation(flat.normalized, Vector3.up);
        float t = 0f;
        while (t < 0.6f && Quaternion.Angle(transform.rotation, want) > 2f)
        {
            t += Time.deltaTime;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 300f * Time.deltaTime);
            yield return null;
        }
    }

    // Somewhere worth standing between loads: a working building other than
    // the one he is already at, picked at random so the round varies. Only one
    // that produces at its current level - the Scout's Lodge is built and
    // flagged as a producer but makes nothing, so it is not on his round.
    private CampBuilding PickRoundStop()
    {
        var options = new List<CampBuilding>();
        foreach (var b in FindObjectsByType<CampBuilding>(FindObjectsSortMode.None))
        {
            if (b == null || b == vault || b.isStorageVault || !b.producesResource) continue;
            if (b.currentLevel <= 0 || b.levels == null || b.currentLevel > b.levels.Length) continue;
            if (b.levels[b.currentLevel - 1].productionValue <= 0) continue;
            if (Skipped(b)) continue;
            Vector3 d = Doorstep(b) - transform.position; d.y = 0f;
            if (d.sqrMagnitude < 4f * 4f) continue;
            options.Add(b);
        }
        return options.Count > 0 ? options[Random.Range(0, options.Count)] : null;
    }

    private void Carry(bool on)
    {
        if (carryVisual != null) carryVisual.SetActive(on);
    }

    private void Enter(State next)
    {
        if (state == next) return;
        state = next;
        Log($"-> {next}");
    }

    // One channel, one prefix. When he stops, the last line says where.
    private void Log(string what)
    {
        GameLog.Info($"[Storage] {what}");
    }

    // ==== A LEG THAT CANNOT BE WALKED IS NOT ROUTINE ====
    //
    // These reasons used to go out through Log, which is Debug.Log and which is
    // one line among hundreds. "The porter never moves" is a bug somebody will
    // spend an evening on, and the answer was already being printed where
    // nobody would ever pick it out. A warning is yellow, it carries the object
    // so clicking it selects him in the hierarchy, and it cannot be missed.
    private void Stuck(string what)
    {
        Debug.LogWarning($"[Storage] {what}", this);
    }
}
