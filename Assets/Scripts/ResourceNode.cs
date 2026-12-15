using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class ResourceNode : MonoBehaviour, IDamageable
{
    public enum NodeType { Tree, Rock, Barrel }

    [Header("Type Settings")]
    public NodeType nodeType = NodeType.Tree;
    public float minHealth = 50f;
    public float maxHealth = 200f;

    [Header("Drops")]
    public GameObject dropPrefab;
    public int minDrops = 2;
    public int maxDrops = 5;

    // ==== SIZE IS THE PRICE AND THE PRIZE ====
    //
    // The generator already scatters these at wildly different scales — trees
    // between 0.7x and 1.45x, rocks between 0.5x and 1.3x — and until now every
    // one of them had the same health and dropped the same amount. A boulder and
    // a pebble took the same number of swings and paid the same, which teaches
    // the player that size is decoration and there is nothing to choose between
    // two nodes. It also makes the small ones strictly a waste of time, because
    // the swings cost the same and the reward is identical.
    //
    // Reading the scale the generator ALREADY applied costs nothing and turns
    // every node into a small decision: the pebble is three seconds for one
    // stone, the boulder is fifteen for three. Nothing has to be authored — the
    // variety is already out there in the world.
    [Header("Size scaling")]
    [Tooltip("Let the node's real size decide health and yield. The generator varies these hugely already; this is what makes that variation mean something.")]
    public bool scaleWithSize = true;
    [Tooltip("Metres tall at or below which this counts as the smallest node — minimum health, one drop. Zero picks a sensible default for the node type.")]
    public float smallHeight = 0f;
    [Tooltip("Metres tall at or above which this counts as the largest. Zero picks a sensible default for the node type.")]
    public float largeHeight = 0f;
    [Tooltip("Fewest units a node can ever give, however small. One, because a node that pays nothing is a node the player learns to walk past.")]
    public int minDropsAtSmallest = 1;
    [Tooltip("Most a single node can give at full size.")]
    public int maxDropsAtLargest = 3;
    [Tooltip("Health of the smallest node as a fraction of its rolled health. Only used when health is NOT being measured in swings — see healthInSwings.")]
    [Range(0.1f, 1f)] public float smallHealthFraction = 0.35f;

    // ==== HEALTH MEASURED IN SWINGS, NOT IN POINTS ====
    //
    // A tree used to roll 50-200 health against a player who starts on 25
    // damage per hit and ends the campaign on several times that. The same tree
    // is therefore eight swings in the first region and one swing later — and no
    // fixed number can fix that, because the thing that changes is the player.
    //
    // What the design actually wants is a FEELING: a sapling is a couple of
    // chops, an old tree is a real commitment, and neither ever collapses from a
    // single tap or drags past the point of being a chore. That is a statement
    // about swings, so swings are what gets authored here and the health is
    // derived from whatever the player currently hits for.
    [Header("Effort")]
    [Tooltip("Derive health from the player's current damage so a node always takes the same NUMBER of hits, however strong the player has become. Off = the old raw min/max health roll.")]
    public bool healthInSwings = true;
    [Tooltip("Swings to fell the smallest node of this kind. Two, never one: a resource that pops on contact reads as scenery being deleted rather than gathered.")]
    [Range(1, 10)] public int swingsAtSmallest = 2;
    [Tooltip("Swings to fell the largest. Five is about where chopping stops being a decision and starts being a wait.")]
    [Range(1, 12)] public int swingsAtLargest = 5;

    // 0 for the smallest node of its kind, 1 for the largest.
    //
    // Measured in METRES off the renderer bounds, not from localScale. The
    // generator multiplies each prefab's AUTHORED scale by a random factor, and
    // those authored scales are not 1 — a rock prefab modelled at 3x with a 0.5x
    // roll ends up at 1.5, which localScale would call "large" while the thing
    // on screen is small. What matters is how big it looks, and that is the only
    // number the player can see.
    private float _sizeFactor = -1f;
    private Vector3 _lastHitDirection = Vector3.zero;

    private float SizeFactor01
    {
        get
        {
            if (_sizeFactor >= 0f) return _sizeFactor;

            float height = 1f;
            var rends = GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                height = b.size.y;
            }

            float small = smallHeight, large = largeHeight;
            if (small <= 0f || large <= small)
            {
                // Defaults per kind, because a "big rock" and a "big tree" are
                // nowhere near the same number of metres.
                switch (nodeType)
                {
                    case NodeType.Tree: small = 3.5f; large = 9f; break;
                    case NodeType.Rock: small = 0.8f; large = 2.6f; break;
                    default:            small = 0.6f; large = 1.8f; break;
                }
            }

            _sizeFactor = Mathf.Clamp01(Mathf.InverseLerp(small, large, height));
            return _sizeFactor;
        }
    }

    [Header("Timber")]
    [Tooltip("A falling tree crushes whatever is underneath it. It topples away from the last blow, so the player chooses the direction by choosing where to stand.")]
    public bool crushesEnemies = true;
    [Tooltip("Damage at full size, scaled down for smaller trees. High on purpose — being under a falling tree should not be survivable for ORDINARY enemies, or the moment is not worth setting up. Elites and bosses are capped separately below.")]
    public float crushBaseDamage = 140f;
    [Tooltip("Most of an elite's maximum health a single tree may take. Enough to matter, nowhere near enough to replace the fight.")]
    [Range(0.02f, 0.6f)] public float crushEliteHealthCap = 0.18f;
    [Tooltip("Most of a boss's maximum health a single tree may take. Deliberately small: a boss fight that ends because a tree fell on it is a boss fight nobody remembers.")]
    [Range(0f, 0.2f)] public float crushBossHealthCap = 0.06f;
    [Tooltip("Stagger a boss instead of hurting it much. The tree still lands on it and the boss still reels — it just does not decide the fight.")]
    public bool crushStaggersBosses = true;
    [Tooltip("How wide the trunk's kill zone is. A little generous, because being clipped by a tree and shrugging it off looks worse than being caught by one that missed slightly.")]
    public float crushRadius = 1.4f;

    [Header("Effects")]
    public ParticleSystem hitEffect;
    public GameObject stumpPrefab;

    private float currentHealth;
    private float actualMaxHealth;
    private bool _healthResolved;
    private Vector3 originalScale;
    private bool isDead = false;

    // Tracked handle for the last hit-SFX instance so we can manually stop
    // it before the FMOD event's tail finishes — otherwise the rustle
    // outlived the bush that made it and stacked over the next chop.
    private int hitSfxHandle = -1;
    // Timer that fades the hit-SFX out shortly after the last hit. Restarted
    // on every TakeDamage; if it completes we know the player stopped hitting.
    private Coroutine autoStopSfxRoutine;

    private IEnumerator AutoStopHitSfxRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (hitSfxHandle != -1 && AudioManager.Instance != null)
        {
            AudioManager.Instance.StopLoopingSFX(hitSfxHandle, 0.35f);
            hitSfxHandle = -1;
        }
        autoStopSfxRoutine = null;
    }

    private void Start()
    {
        originalScale = transform.localScale;

        actualMaxHealth = RollHealth();
        currentHealth = actualMaxHealth;
        AddSolidBody();
    }

    // ==== A ROCK IS SOMETHING YOU WALK AROUND ====
    //
    // Rocks and large barrels sit on the Damageable layer (9) so grenades and
    // aim assist find them. The player's controller ignores that layer — it is
    // the enemies' layer, and the player must not snag on a crowd — and the
    // enemies' obstacle probe skips it for the same reason. So the one layer
    // that makes a rock hittable also made it something everybody walked
    // straight through.
    //
    // A copy of the node's solid colliders on the Default layer, as a child,
    // gives the rock a body without taking it off layer 9. Felling the node
    // switches off every collider under it, this one included.
    private void AddSolidBody()
    {
        const int DamageableLayer = 9;
        if (gameObject.layer != DamageableLayer) return;
        if (transform.Find("SolidBody") != null) return;

        var solid = new GameObject("SolidBody");
        solid.layer = 0;
        solid.transform.SetParent(transform, false);
        bool any = false;
        foreach (var c in GetComponents<Collider>())
        {
            if (c == null || c.isTrigger || !c.enabled) continue;
            switch (c)
            {
                case MeshCollider mc when mc.sharedMesh != null:
                    var m = solid.AddComponent<MeshCollider>(); m.sharedMesh = mc.sharedMesh; m.convex = mc.convex; any = true; break;
                case BoxCollider bc:
                    var b = solid.AddComponent<BoxCollider>(); b.center = bc.center; b.size = bc.size; any = true; break;
                case CapsuleCollider cc:
                    var k = solid.AddComponent<CapsuleCollider>(); k.center = cc.center; k.radius = cc.radius; k.height = cc.height; k.direction = cc.direction; any = true; break;
                case SphereCollider sc:
                    var s = solid.AddComponent<SphereCollider>(); s.center = sc.center; s.radius = sc.radius; any = true; break;
            }
        }
        if (!any) { Destroy(solid); return; }

        // The distance culler collected this node's colliders when it was
        // enabled, before the body existed. Without telling it, a rock culled
        // in the distance would keep its body — an invisible wall in an empty
        // field, the bug the culler's collider toggle was written to end.
        var opt = GetComponent<OptimizedObject>();
        if (opt != null)
        {
            opt.colliders = GetComponentsInChildren<Collider>(true);
            if (opt.disableCollidersWhenHidden && !opt.isCurrentlyVisible)
                foreach (var c in solid.GetComponents<Collider>()) c.enabled = false;
        }
    }

    private float RollHealth()
    {
        if (healthInSwings)
        {
            int swings = swingsAtSmallest;
            if (scaleWithSize)
                swings = Mathf.RoundToInt(Mathf.Lerp(swingsAtSmallest, swingsAtLargest, SizeFactor01));
            swings = Mathf.Max(1, swings);

            float perSwing = PlayerSwingDamage();
            if (perSwing > 0.01f)
            {
                // A hair under the whole number, so the last swing always
                // finishes it. Landing exactly on the total means a rounding
                // error or a damage modifier can leave a tree standing on a
                // sliver of health and cost an extra chop — which is precisely
                // the "one more than it should be" feeling this is removing.
                return perSwing * (swings - 0.05f);
            }
            // No player to measure against (spawned during generation, or a
            // node being chopped by something else): fall through to the roll.
        }

        float rolled = Random.Range(minHealth, maxHealth);
        if (scaleWithSize) rolled = Mathf.Max(1f, rolled * Mathf.Lerp(smallHealthFraction, 1f, SizeFactor01));
        return rolled;
    }

    // What one ordinary chop takes off, WITHOUT the crit roll.
    //
    // Crits are a bonus on top; folding the average crit in here would mean a
    // player who crits sizes the tree up for themselves and gains nothing.
    private static float PlayerSwingDamage()
    {
        var p = PlayerController.LocalInstance;
        if (p == null) return 0f;
        return Mathf.Max(0f, p.meleeDamage * p.globalDamageMultiplier);
    }

    // How much this node gives up. Size decides the band; the roll inside it
    // keeps two identical-looking boulders from being interchangeable.
    private int RollDropCount()
    {
        if (!scaleWithSize) return Random.Range(minDrops, maxDrops + 1);

        int ceiling = Mathf.Max(minDropsAtSmallest,
                                Mathf.RoundToInt(Mathf.Lerp(minDropsAtSmallest, maxDropsAtLargest, SizeFactor01)));
        // A small node can still roll its single unit; a large one rolls
        // somewhere between one below its ceiling and the ceiling itself, so
        // the biggest rocks are reliably worth the swings without being fixed.
        int floor = Mathf.Max(minDropsAtSmallest, ceiling - 1);
        return Random.Range(floor, ceiling + 1);
    }

    private void OnDestroy()
    {
        // Belt & braces — if the node is destroyed by an external system
        // (pool return, scene unload) mid-hit, don't leak the FMOD instance.
        if (hitSfxHandle != -1 && AudioManager.Instance != null)
        {
            AudioManager.Instance.StopLoopingSFX(hitSfxHandle, 0f);
            hitSfxHandle = -1;
        }
    }

    public void TakeDamage(DamageInfo info)
    {
        if (isDead) return;

        // ==== SIZED ON FIRST CONTACT, NOT AT SPAWN ====
        //
        // Nodes are created during world generation, which finishes before the
        // player's weapon bonus and forge upgrades are applied — so measuring
        // against their damage in Start() reads a number the player no longer
        // has, and the whole point of counting in swings is lost. The first blow
        // is the earliest moment the answer is correct, and it is also the only
        // moment it is needed.
        if (!_healthResolved)
        {
            _healthResolved = true;
            float sized = RollHealth();
            if (sized > 0.01f) { actualMaxHealth = sized; currentHealth = sized; }
        }

        currentHealth -= info.Amount;

        // Which way the blow came from, so the trunk topples AWAY from whoever
        // is swinging. A tree that falls in a random direction is scenery
        // collapsing; a tree that falls away from you is a tree you AIMED, and
        // the whole appeal of felling one onto a crowd is that you chose the
        // side to stand on.
        Vector3 push = info.PushDirection; push.y = 0f;
        if (push.sqrMagnitude > 0.001f) _lastHitDirection = push.normalized;

        // Fire the impact SFX at the exact moment damage lands. The old
        // code fired it back in PlayerController.ExecuteAttack, which is
        // driven by an animation event whose placement varies per swing
        // clip — some clips triggered it late (thud after the visible
        // contact), some very early (thud on mouse-down instead of on
        // impact). Playing here couples the sound to the actual
        // physics moment the axe connects with the resource.
        if (AudioManager.Instance != null)
        {
            string clip = nodeType == NodeType.Rock
                ? AudioID.Player_HitResource_Stone
                : AudioID.Player_HitResource_Wood;

            // Tracked 3D instance: kill any previous hit-sfx from THIS node
            // before starting the new one so successive chops don't stack a
            // long-tailed rustle on top of itself. Handle is stopped again
            // in DeathRoutine so the sound cannot outlive the bush.
            if (hitSfxHandle != -1)
                AudioManager.Instance.StopLoopingSFX(hitSfxHandle, 0.05f);
            hitSfxHandle = AudioManager.Instance.PlayLoopingSFX3D(clip, transform.position);
        }

        if (hitEffect != null)
        {
            if (!hitEffect.gameObject.activeSelf) hitEffect.gameObject.SetActive(true);
            hitEffect.Play();
        }

        StopAllCoroutines();

        // Restart auto-fade timer AFTER StopAllCoroutines so it doesn't
        // get killed by its own siblings. If the player stops attacking,
        // this fades the hit loop out ~0.4 s later instead of leaving the
        // FMOD instance ringing until the node dies.
        autoStopSfxRoutine = StartCoroutine(AutoStopHitSfxRoutine(0.4f));

        if (currentHealth <= 0)
        {
            isDead = true;
            StartCoroutine(DeathRoutine());
        }
        else
        {
            if (nodeType == NodeType.Rock)
            {
                float healthPercent = currentHealth / actualMaxHealth;
                Vector3 targetScale = originalScale * Mathf.Max(0.4f, healthPercent);
                StartCoroutine(SquishRoutine(targetScale));
            }
            else
            {
                StartCoroutine(WobbleRoutine());
            }
        }
    }

    private IEnumerator SquishRoutine(Vector3 targetScale)
    {
        float t = 0;
        Vector3 squishScale = new Vector3(targetScale.x * 1.1f, targetScale.y * 0.9f, targetScale.z * 1.1f);
        while (t < 1) { t += Time.deltaTime * 15f; transform.localScale = Vector3.Lerp(transform.localScale, squishScale, t); yield return null; }
        t = 0;
        while (t < 1) { t += Time.deltaTime * 10f; transform.localScale = Vector3.Lerp(squishScale, targetScale, t); yield return null; }
        transform.localScale = targetScale;
    }

    private IEnumerator WobbleRoutine()
    {
        float t = 0;
        Vector3 squishScale = new Vector3(originalScale.x * 1.1f, originalScale.y * 0.9f, originalScale.z * 1.1f);
        while (t < 1) { t += Time.deltaTime * 15f; transform.localScale = Vector3.Lerp(originalScale, squishScale, t); yield return null; }
        t = 0;
        while (t < 1) { t += Time.deltaTime * 10f; transform.localScale = Vector3.Lerp(squishScale, originalScale, t); yield return null; }
        transform.localScale = originalScale;
    }

    // Length of the trunk, so the sweep covers the whole thing rather than a
    // guessed distance. Falls back to something sensible for a node with no
    // renderers rather than sweeping zero metres and crushing nothing.
    private float TrunkLength()
    {
        var rends = GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) return 6f;
        Bounds b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
        return Mathf.Max(2f, b.size.y);
    }

    private static readonly Collider[] s_crushBuffer = new Collider[32];

    // Damages anything under the trunk RIGHT NOW, once each.
    //
    // Swept every frame of the fall rather than tested once at the end, because
    // the interesting case is an enemy walking through the arc mid-topple — and
    // a single check at the end would miss anything that was hit on the way
    // down and has since been knocked clear.
    private void SweepCrush(Vector3 pivot, float length, float damage, HashSet<EnemyAI> already, bool finalHit = false)
    {
        // The trunk runs from the pivot along the tree's own up axis, which the
        // rotation is currently sweeping toward the ground.
        Vector3 tip = pivot + transform.up * length;
        float radius = crushRadius * (finalHit ? 1.5f : 1f);

        int n = Physics.OverlapCapsuleNonAlloc(pivot + Vector3.up * 0.3f, tip, radius,
                                               // Enemy layer only. Unmasked this swept the terrain and
                                               // every tree, rock and bush along the trunk's whole length,
                                               // every frame of the topple, and then discarded all of them
                                               // on a GetComponentInParent check — and in dense woods it
                                               // could fill the 32-slot buffer with scenery and miss the
                                               // enemies the tree was actually falling on.
                                               s_crushBuffer, 1 << 9, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            if (s_crushBuffer[i] == null) continue;
            var foe = s_crushBuffer[i].GetComponentInParent<EnemyAI>();
            if (foe == null || foe.IsDead || already.Contains(foe)) continue;
            already.Add(foe);

            // ==== A TREE DOES NOT DECIDE A BOSS FIGHT ====
            //
            // Flat damage is right for trash: a falling oak should simply end
            // them, and it is the reason setting one up is worth doing. It is
            // badly wrong for anything the player is supposed to actually fight.
            // A boss that dies because the player found a convenient tree is a
            // boss nobody remembers beating, and an elite deleted the same way
            // stops being an elite.
            //
            // So the ceiling is a FRACTION OF THEIR OWN MAXIMUM HEALTH rather
            // than a flat number. That keeps the physics honest — the tree lands
            // on them, they reel, it hurts — while leaving the fight where it
            // belongs. It also scales itself: a tougher boss added later is
            // automatically no more vulnerable to this than the current ones.
            float dealt = damage;
            float stun = 2f;
            float knock = 16f;

            if (foe.isBoss)
            {
                dealt = Mathf.Min(dealt, foe.maxHealth * crushBossHealthCap);
                // Reeling, not launched. A boss knocked across the arena reads
                // as a physics accident rather than as a hit.
                knock = crushStaggersBosses ? 3f : 0f;
                stun = crushStaggersBosses ? 1.2f : 0f;
            }
            else if (foe.isElite)
            {
                dealt = Mathf.Min(dealt, foe.maxHealth * crushEliteHealthCap);
                knock = 8f;
                stun = 1.4f;
            }

            if (dealt <= 0.01f) continue;

            Vector3 push = (foe.transform.position - pivot); push.y = 0f;
            if (push.sqrMagnitude < 0.001f) push = transform.up;

            foe.TakeDamage(new DamageInfo
            {
                Amount = dealt,
                IsCritical = true,
                PushDirection = push.normalized,
                KnockbackForce = knock,
                StunDuration = stun,
                HitPoint = foe.transform.position,
            });
        }
    }

    private IEnumerator DeathRoutine()
    {
        // Kill the last hit rustle with a short fade so it doesn't sing
        // out over the destroyed bush / falling tree.
        if (hitSfxHandle != -1 && AudioManager.Instance != null)
        {
            AudioManager.Instance.StopLoopingSFX(hitSfxHandle, 0.25f);
            hitSfxHandle = -1;
        }

        // ==== THE COUNT ON THE GROUND IS WHAT THE PLAYER RECEIVES ====
        //
        // This spawned RollDropCount() copies of the pickup prefab and left each
        // one carrying its authored amount — and Log_Pickup and Stone_Pickup are
        // both authored at TWO. So "one to three by size" quietly paid out two
        // to six, and every tree in the world doubled the wood economy the
        // moment size scaling was switched on. That is the "дуже багато
        // древесини" report, and it was mine.
        //
        // The roll is a number of RESOURCE UNITS, so each pickup now carries
        // exactly one of them. The player can count the logs on the ground and
        // know what they are about to get, which is also how a drop should read.
        int dropCount = RollDropCount();
        for (int i = 0; i < dropCount; i++)
        {
            if (dropPrefab == null) continue;
            var drop = Instantiate(dropPrefab, transform.position + Vector3.up * 1.5f, Quaternion.identity);
            var payload = drop.GetComponent<ResourceDrop>();
            if (payload != null) payload.amount = 1;
        }

        if (nodeType == NodeType.Tree)
        {
            // Timber! Play the tree-fall crack/crash as the trunk starts to topple.
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX3D(AudioID.Env_TreeFall, transform.position);

            Vector3 pivotPoint = transform.position;
            Collider[] cols = GetComponentsInChildren<Collider>();

            // ��������� �������� ����� (�����) ��� �� ���������
            if (cols.Length > 0 && cols[0] != null) pivotPoint.y = cols[0].bounds.min.y;

            // ==========================================
            // Բ�� 2: ������ �������� �� ��������� ������, ��� ���� �� ���������� ������
            // ==========================================
            foreach (Collider c in cols)
            {
                if (c != null) c.enabled = false;
            }

            // ���в����� ��������� ����ֲ� ������ �� ���� �� ���� �����
            Quaternion initialRotation = transform.rotation;

            // ==== TIMBER ====
            //
            // The trunk used to rotate around its own local right axis, which is
            // whatever yaw the generator happened to roll — so a felled tree fell
            // in a random direction and meant nothing. It falls away from the
            // last blow now, which turns chopping into aiming: stand on the far
            // side of a crowd, swing, and drop several tonnes of oak on them.
            //
            // That is the entire idea. Everything below is in service of making
            // the moment land — the sweep that actually crushes, the weight of
            // the impact, and damage that scales with how big the tree was,
            // because a sapling flattening a warband would be a joke.
            Vector3 fallDir = _lastHitDirection.sqrMagnitude > 0.001f ? _lastHitDirection : transform.forward;
            fallDir.y = 0f;
            if (fallDir.sqrMagnitude < 0.001f) fallDir = Vector3.forward;
            fallDir.Normalize();
            Vector3 fallAxis = Vector3.Cross(Vector3.up, fallDir);   // topples along fallDir

            float trunkLength = TrunkLength();
            float crushDamage = crushBaseDamage * Mathf.Lerp(0.45f, 1f, SizeFactor01);
            var crushed = new HashSet<EnemyAI>();

            float fallDuration = 0.7f;   // natural topple — 0.32 whipped over far too fast
            float fallSpeed = 90f / fallDuration;
            float t = 0;

            while (t < fallDuration)
            {
                t += Time.deltaTime;
                transform.RotateAround(pivotPoint, fallAxis, fallSpeed * Time.deltaTime);
                if (crushesEnemies) SweepCrush(pivotPoint, trunkLength, crushDamage, crushed);
                yield return null;
            }

            if (crushesEnemies)
            {
                // The landing itself. A last, wider sweep so anything the swinging
                // trunk clipped past still gets flattened by the crown coming
                // down, and a thump the player can feel.
                SweepCrush(pivotPoint, trunkLength, crushDamage, crushed, finalHit: true);
                // The crown coming down. This borrowed the stone-break sound
                // because nothing better existed; it has its own event now and
                // falls back to that same stone break until it is authored.
                if (AudioManager.Instance != null)
                    AudioManager.Instance.PlaySFX3D(AudioID.Env_TreeCrush, pivotPoint + fallDir * trunkLength * 0.6f);
                // A directional thump along the way the trunk went, so the
                // weight of it registers in the hands as well as the eyes.
                if (crushed.Count > 0)
                    CameraShakeUtil.TryDirectionalShake(fallDir, 0.5f, 0.35f, 0.4f);
            }

            if (hitEffect != null)
            {
                if (!hitEffect.gameObject.activeSelf) hitEffect.gameObject.SetActive(true);
                hitEffect.Play();
            }

            // ����������Ӫ�� ��������� ����ֲ� ��� ������
            if (stumpPrefab != null) Instantiate(stumpPrefab, pivotPoint, initialRotation);

            yield return new WaitForSeconds(0.5f);
            Destroy(gameObject);
        }
        else
        {
            // Rock/ore shatters — play the stone-break crumble.
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX3D(AudioID.Env_StoneBreak, transform.position);

            if (hitEffect != null)
            {
                if (!hitEffect.gameObject.activeSelf) hitEffect.gameObject.SetActive(true);
                hitEffect.Play();
            }

            // Hide every renderer AND every collider in the hierarchy —
            // compound rocks/nodes use child colliders that used to keep
            // ghosting invisible walls when only the root got disabled.
            foreach (var r in GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;

            yield return new WaitForSeconds(1.5f);
            Destroy(gameObject);
        }
    }
}