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
        bool busy = RegionTotem.AnyCaptureFightRunning || DialogueChoices.IsOpen || NightHunt.Running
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
        site = RegionEventSites.Level(site, 4.5f);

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
        AddLanternLight(lantern);
        var npc = RegionEventSites.Place(_set.merchantPrefab, root, new Vector3(0f, 0f, 0.8f), 0f);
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
    private static void AddLanternLight(GameObject lantern)
    {
        if (lantern == null) return;
        var go = new GameObject("Glow");
        go.transform.SetParent(lantern.transform, false);
        go.transform.localPosition = new Vector3(0f, 0.45f, 0f);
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

        RegionEventSites.Place(_set.campfirePrefab, root, Vector3.zero, 0f);
        RegionEventSites.Place(_set.bedrollPrefab, root, new Vector3(-1.8f, 0f, 0.6f), 70f);
        RegionEventSites.Place(_set.backpackPrefab, root, new Vector3(1.4f, 0f, 1.1f), -30f);
        RegionEventSites.Place(_set.lanternPrefab, root, new Vector3(1.6f, 0f, -0.8f), 0f);
        // The scout who never came back — the reliquaries' remains, if the set has any.
        var rs = ReliquarySet.Load();
        if (rs != null && rs.remains != null && rs.remains.Length > 0)
            RegionEventSites.Place(rs.remains[Random.Range(0, rs.remains.Length)], root, new Vector3(-0.6f, 0f, 2.1f), Random.Range(0f, 360f));

        root.gameObject.AddComponent<ScoutCamp>();
        _taken.Add(site);
        GameLog.Info($"[RegionEvents] Scout camp at {site}.");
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
