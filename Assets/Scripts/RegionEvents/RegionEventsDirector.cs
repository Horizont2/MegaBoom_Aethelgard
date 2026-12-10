using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Decides which region events a region gets and builds them once the world is
// generated: a wandering merchant beside a road, an abandoned scout camp with a
// treasure map, and — each night — perhaps a hunting pack.
//
// Rolled per region, so no two regions feel the same: one has a merchant and a
// map, the next has neither and a hunt on its first night. Installs itself in
// GameScene; the art and odds live in Resources/RegionEventSet.
public class RegionEventsDirector : MonoBehaviour
{
    public static RegionEventsDirector Instance { get; private set; }

    // One cache waiting to be dug up at a time — a second map would only send
    // the player back and forth.
    public bool TreasureActive { get; set; }

    private RegionEventSet _set;
    private readonly List<Vector3> _taken = new List<Vector3>();
    private DayNightCycle _clock;
    private bool _wasNight, _ready;
    private float _huntAt = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Hook()
    {
        SceneManager.sceneLoaded += (s, _) => Install(s.name);
        Install(SceneManager.GetActiveScene().name);
    }

    private static void Install(string scene)
    {
        if (scene != "GameScene") return;
        if (FindFirstObjectByType<RegionEventsDirector>() != null) return;
        new GameObject("[RegionEvents]").AddComponent<RegionEventsDirector>();
    }

    private void Awake()
    {
        Instance = this;
        _set = RegionEventSet.Load();
        if (_set == null) Debug.LogWarning("[RegionEvents] Resources/RegionEventSet is missing — no merchant, map or night hunt in this region.");
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private IEnumerator Start()
    {
        if (_set == null) yield break;
        // The generator clears its "done" flag in its own Start; wait a frame so
        // a flag left over from the previous region is not mistaken for this one.
        yield return null;
        while (!WorldGenerator.IsGenerationDone) yield return null;
        yield return new WaitForSeconds(1f);   // locations snap to the ground first

        var pc = RegionEventSites.Player;
        Vector3 start = pc != null ? pc.transform.position : Vector3.zero;
        _taken.Add(start);

        if (Random.value < _set.merchantChance) TrySpawnMerchant(start);
        if (Random.value < _set.scoutCampChance) TrySpawnScoutCamp(start);
        if (Random.value < _set.woundedScoutChance) TrySpawnWoundedScout(start);
        if (Random.value < _set.brokenWagonChance) TrySpawnWreck(start);
        SpawnRoadEndFinds(start);

        _clock = FindFirstObjectByType<DayNightCycle>();
        _wasNight = NightHunt.IsNight(_clock);
        // A region that opens at night gets its chance too, after a breather.
        if (_wasNight && Random.value < _set.nightHuntChance) _huntAt = Time.time + Random.Range(25f, 45f);
        _ready = true;
    }

    // ---- night hunt ----

    private void Update()
    {
        if (!_ready || _set == null) return;
        if (_clock == null) { _clock = FindFirstObjectByType<DayNightCycle>(); if (_clock == null) return; }

        bool night = NightHunt.IsNight(_clock);
        if (night && !_wasNight && Random.value < _set.nightHuntChance)
            _huntAt = Time.time + Random.Range(10f, 35f);
        if (!night) _huntAt = -1f;
        _wasNight = night;

        if (_huntAt < 0f || Time.time < _huntAt) return;
        // Not on top of something else: a totem fight, a conversation, a
        // night that is nearly over.
        // Nor on the region-conquered sequence, or while a letter is open.
        bool busy = RegionTotem.AnyCaptureFightRunning || DialogueChoices.IsOpen || NightHunt.Running
                    || RegionManager.CinematicActive || RegionVictoryScreen.IsShowing || LoreReader.IsOpen
                    || (_clock.timeOfDay > 3.5f && _clock.timeOfDay < 5f);
        var pc = RegionEventSites.Player;
        if (pc == null || pc.IsDead || busy) { _huntAt = Time.time + 8f; return; }

        _huntAt = -1f;
        NightHunt.Begin(_set, pc);
    }

    // ---- wandering merchant ----

    private void TrySpawnMerchant(Vector3 start)
    {
        if (_set.merchantPrefab == null) return;
        if (!RegionEventSites.FindRoadside(start, 70f, 260f, _taken, 60f, out Vector3 site, out _, out Vector3 roadPoint))
        {
            GameLog.Info("[RegionEvents] No roadside spot for the merchant in this region.");
            return;
        }
        site = RegionEventSites.Level(site, 3.5f, 2f);   // 5.5 m in all, short of the road edge at 6.5 m

        var root = new GameObject("Wandering Merchant").transform;
        root.position = site;
        Vector3 toRoad = roadPoint - site; toRoad.y = 0f;
        root.rotation = toRoad.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toRoad.normalized) : Quaternion.identity;

        RegionEventSites.Place(_set.wagonPrefab, root, new Vector3(0f, 0f, -3.4f), 90f);
        RegionEventSites.Place(_set.cratePrefab, root, new Vector3(-1.7f, 0f, -0.4f), 12f);
        RegionEventSites.Place(_set.cratePrefab, root, new Vector3(1.9f, 0f, -1.0f), -25f);
        RegionEventSites.Place(_set.barrelPrefab, root, new Vector3(2.4f, 0f, 0.6f), 0f);
        RegionEventSites.Place(_set.stoolPrefab, root, new Vector3(0.9f, 0f, -0.9f), 35f);
        RegionEventSites.Place(_set.bannerPrefab, root, new Vector3(-3.0f, 0f, -1.8f), 20f);
        RegionEventSites.Place(_set.signPrefab, root, new Vector3(3.2f, 0f, 3.2f), 200f);
        var lantern = RegionEventSites.Place(_set.lanternPrefab, root, new Vector3(-1.1f, 0f, 0.9f), 0f);
        AddLanternLight(lantern, _set.lanternFlamePrefab);
        var npc = RegionEventSites.Place(_set.merchantPrefab, root, new Vector3(0f, 0f, 0.8f), 0f,
                                         _set.merchantScale > 0.1f ? _set.merchantScale : 1f);
        if (npc == null) { Destroy(root.gameObject); return; }
        // The model ships with root motion on and no collider: he would drift
        // off his spot on the idle loop, and the player would walk through him.
        var anim = npc.GetComponentInChildren<Animator>();
        if (anim != null) anim.applyRootMotion = false;
        if (npc.GetComponentInChildren<Collider>() == null)
        {
            var cap = npc.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.9f, 0f);
            cap.height = 1.8f;
            cap.radius = 0.35f;
        }

        var marker = root.gameObject.AddComponent<MapEventMarker>();
        marker.kind = MapEventIcons.Kind.Merchant;
        root.gameObject.AddComponent<WanderingMerchant>().Init(npc.transform);
        _taken.Add(site);
        GameLog.Info($"[RegionEvents] Merchant camped at {site}.");
    }

    // A warm light in the merchant's lantern, so the camp is found at night by
    // its glow before anything on the map says it is there.
    //
    // The lantern is 0.52 m tall and the top 0.12 m of it is the carrying
    // ring. The light sat at 0.45 m, inside the ring, so the handle blazed
    // and the glass stayed dark. Both the light and a small flame now sit in
    // the middle of the glass.
    private const float LanternGlassHeight = 0.19f;

    private static void AddLanternLight(GameObject lantern, GameObject flamePrefab)
    {
        if (lantern == null) return;
        if (flamePrefab != null)
        {
            var flame = Instantiate(flamePrefab, lantern.transform, false);
            flame.name = "Flame";
            flame.transform.localPosition = new Vector3(0f, LanternGlassHeight - 0.04f, 0f);
            flame.transform.localRotation = Quaternion.identity;
            flame.transform.localScale = Vector3.one * 0.35f;
        }
        var go = new GameObject("Glow");
        go.transform.SetParent(lantern.transform, false);
        go.transform.localPosition = new Vector3(0f, LanternGlassHeight, 0f);
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.72f, 0.4f);
        l.range = 9f;
        l.intensity = 2.2f;
        l.shadows = LightShadows.None;
    }

    // ---- treasure map ----

    private void TrySpawnScoutCamp(Vector3 start)
    {
        if (!RegionEventSites.FindSiteNear(start, 80f, 300f, _taken, 60f, 3f, 2.5f, out Vector3 site))
        {
            GameLog.Info("[RegionEvents] No spot for the scout camp in this region.");
            return;
        }
        var root = new GameObject("Abandoned Scout Camp").transform;
        root.position = site;
        root.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        // Set down by their own meshes and along the slope, so on a hillside
        // the bedroll lies on the grass instead of hanging off the downhill side.
        RegionEventSites.PlaceSettled(_set.campfirePrefab, root, Vector3.zero, 0f, 1f, 0.02f, followSlope: true);
        RegionEventSites.PlaceSettled(_set.bedrollPrefab, root, new Vector3(-1.8f, 0f, 0.6f), 70f, 1f, 0.01f, followSlope: true);
        RegionEventSites.PlaceSettled(_set.backpackPrefab, root, new Vector3(1.4f, 0f, 1.1f), -30f, 1f, 0.02f, followSlope: true);
        RegionEventSites.PlaceSettled(_set.lanternPrefab, root, new Vector3(1.6f, 0f, -0.8f), 0f, 1f, 0.02f, followSlope: true);
        // The scout who never came back — the reliquaries' remains, if the set has any.
        // His last letter, beside the pack.
        LoreFinds.Lay(_set.letterPrefab, root, new Vector3(1.0f, 0f, 1.75f), "LETTER_KICKER_SCOUT_CAMP");

        root.gameObject.AddComponent<ScoutCamp>();
        _taken.Add(site);
        GameLog.Info($"[RegionEvents] Scout camp at {site}.");
    }

    // ---- on the road ----

    private void TrySpawnWoundedScout(Vector3 start)
    {
        if (_set.scoutPrefab == null) return;
        if (!RegionEventSites.FindRoadside(start, 50f, 280f, _taken, 55f, out Vector3 site, out _, out Vector3 roadPoint,
                                           offset: 5.5f, clearRadius: 2.2f, maxSpread: 0.7f))
            return;
        var root = new GameObject("Wounded Scout").transform;
        root.position = site;
        Vector3 toRoad = roadPoint - site; toRoad.y = 0f;
        root.rotation = toRoad.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toRoad.normalized) : Quaternion.identity;
        if (RoadsideScenes.Scout(root, _set) == null) { Destroy(root.gameObject); return; }
        _taken.Add(site);
        GameLog.Info($"[RegionEvents] Wounded scout by the road at {site}.");
    }

    private void TrySpawnWreck(Vector3 start)
    {
        if (_set.brokenCartPrefab == null) return;
        if (!RegionEventSites.FindRoadside(start, 60f, 300f, _taken, 60f, out Vector3 site, out Vector3 roadDir, out Vector3 roadPoint,
                                           offset: 4.4f, clearRadius: 3.2f, maxSpread: 1.1f))
            return;
        var root = new GameObject("Wrecked Cart").transform;
        root.position = site;
        // Along the road, the way it was travelling when the wheel went, and
        // turned so its right hand is the ditch: the load spills off the road.
        Vector3 away = site - roadPoint; away.y = 0f;
        Vector3 fwd = Vector3.Dot(Vector3.Cross(Vector3.up, roadDir), away) >= 0f ? roadDir : -roadDir;
        root.rotation = Quaternion.LookRotation(fwd);
        RoadsideScenes.Wagon(root, _set);
        _taken.Add(site);
        GameLog.Info($"[RegionEvents] Wrecked cart at {site}.");
    }

    // ---- where the roads give out ----

    private void SpawnRoadEndFinds(Vector3 start)
    {
        var gen = RegionEventSites.Generator;
        if (gen == null || _set.maxDeadEndFinds <= 0) return;

        // Every kind once before any repeats, in a different order each region.
        var kinds = new List<RoadsideFind.Kind>
            { RoadsideFind.Kind.Traveller, RoadsideFind.Kind.Prospector, RoadsideFind.Kind.Hunter, RoadsideFind.Kind.Shrine };
        for (int i = kinds.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (kinds[i], kinds[j]) = (kinds[j], kinds[i]); }

        int made = 0;
        var ends = new List<Vector3>(gen.DeadEnds ?? new List<Vector3>());
        for (int i = ends.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (ends[i], ends[j]) = (ends[j], ends[i]); }

        foreach (var end in ends)
        {
            if (made >= _set.maxDeadEndFinds) break;
            if (Random.value > _set.deadEndFindChance) continue;
            if ((end - start).sqrMagnitude < 40f * 40f) continue;
            // Beside where the road stops, not on it: the tip itself often has
            // an altar or a cage on it already.
            if (!RegionEventSites.FindSiteNear(end, 9f, 16f, _taken, 35f, 3f, 0.9f, out Vector3 site, 30)) continue;
            BuildFind(kinds[made % kinds.Count], site, end);
            made++;
        }

        // A region whose roads all lead somewhere still gets one, a little way
        // off a road — the track to it long since grown over.
        if (made == 0 && Random.value < _set.deadEndFindChance
            && RegionEventSites.FindRoadside(start, 70f, 300f, _taken, 60f, out Vector3 off, out _, out Vector3 roadPoint,
                                             offset: 16f, clearRadius: 3f, maxSpread: 0.9f))
            BuildFind(kinds[0], off, roadPoint);
    }

    private void BuildFind(RoadsideFind.Kind kind, Vector3 site, Vector3 lookAt)
    {
        var root = new GameObject("Roadside " + kind).transform;
        root.position = site;
        Vector3 face = lookAt - site; face.y = 0f;
        root.rotation = face.sqrMagnitude > 0.01f
            ? Quaternion.LookRotation(face.normalized) * Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f)
            : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        switch (kind)
        {
            case RoadsideFind.Kind.Traveller:  RoadsideScenes.Traveller(root, _set); break;
            case RoadsideFind.Kind.Prospector: RoadsideScenes.Prospector(root, _set); break;
            case RoadsideFind.Kind.Hunter:     RoadsideScenes.Hunter(root, _set); break;
            case RoadsideFind.Kind.Shrine:     RoadsideScenes.Shrine(root, _set); break;
        }
        _taken.Add(site);
        GameLog.Info($"[RegionEvents] {kind} at the end of a road, {site}.");
    }

    // Reads the map: puts a buried cache somewhere off from `origin` and marks it
    // on the minimap with the buried-chest icon. Returns false if the region has
    // nowhere to put it (the caller refunds whatever was paid).
    public bool RevealTreasureNear(Vector3 origin)
    {
        if (_set == null || TreasureActive) return false;
        if (!RegionEventSites.FindSiteNear(origin, 110f, 240f, _taken, 50f, 2.5f, 2.5f, out Vector3 site))
        {
            if (!RegionEventSites.FindSiteNear(origin, 60f, 320f, _taken, 30f, 2f, 4f, out site, 160)) return false;
        }

        var root = new GameObject("Buried Cache").transform;
        root.position = site;
        root.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        RegionEventSites.Place(_set.digMarkerPrefab, root, new Vector3(0.9f, 0f, 0.6f), Random.Range(-20f, 20f));

        var marker = root.gameObject.AddComponent<MapEventMarker>();
        marker.kind = MapEventIcons.Kind.ChestBarrow;
        marker.revealRadiusOverride = 100000f;   // the map has already shown where it is
        marker.hideWhenDone = true;
        root.gameObject.AddComponent<TreasureDigSite>().Init(_set, marker);

        TreasureActive = true;
        _taken.Add(site);
        RewardReveal.Show(TreasureDigSite.BarrowIcon(), LocalizationManager.Tr("MAP_FOUND_TITLE"),
                          LocalizationManager.Tr("MAP_FOUND_SUB"), new Color(0.92f, 0.8f, 0.34f));
        if (TutorialHints.Instance != null)
            TutorialHints.Instance.ShowIfNew("REGION_TREASURE", LocalizationManager.Tr("HINT_TREASURE"));
        GameLog.Info($"[RegionEvents] Buried cache at {site}.");
        return true;
    }
}
