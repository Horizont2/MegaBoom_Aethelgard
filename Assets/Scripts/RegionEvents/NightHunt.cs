using System.Collections.Generic;
using UnityEngine;

// A pack that comes looking for the player after dark.
//
// ==== WHY IT EXISTS ====
//
// Night already changed the numbers — enemies hit harder after dusk — but not
// what the player does. Now some nights something is out there for them
// specifically: a pack rises out of sight, behind them, and follows their
// trail. It does not know where they are; it searches where they were last,
// and closes in. The player can turn and fight it, or keep moving until dawn.
//
// The pack follows a leader, shown with the boss bar once it is close. Kill
// the leader and the hunt is won, with a reward to match. Survive to dawn
// instead, and whatever of the pack is still out in the dark withdraws.
public class NightHunt : MonoBehaviour
{
    public static bool Running { get; private set; }

    private RegionEventSet _set;
    private EnemyAI _leader;
    private readonly List<EnemyAI> _pack = new List<EnemyAI>();
    private float _nextTrack, _forceAggroAt;
    private bool _barShown, _over;
    private DayNightCycle _clock;
    private MapEventMarker _marker;

    public static bool IsNight(DayNightCycle c) => c != null && (c.timeOfDay < 5f || c.timeOfDay > 19f);

    public static NightHunt Begin(RegionEventSet set, PlayerController pc)
    {
        if (set == null || pc == null || Running) return null;
        var hunt = new GameObject("[NightHunt]").AddComponent<NightHunt>();
        if (!hunt.Spawn(set, pc)) { Destroy(hunt.gameObject); return null; }
        return hunt;
    }

    private bool Spawn(RegionEventSet set, PlayerController pc)
    {
        _set = set;
        _clock = FindFirstObjectByType<DayNightCycle>();
        Vector3 at = pc.transform.position;

        // Behind the player, out of the camera's view, on ground the pack can
        // stand on — they should be heard before they are seen.
        Vector3 back = Camera.main != null ? -Camera.main.transform.forward : -pc.transform.forward;
        back.y = 0f;
        if (back.sqrMagnitude < 0.01f) back = Vector3.back;
        back.Normalize();

        Vector3 lair = Vector3.zero;
        bool found = false;
        for (int i = 0; i < 40 && !found; i++)
        {
            float spread = i < 25 ? 70f : 180f;
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-spread, spread), 0f) * back;
            Vector3 p = at + dir * Random.Range(55f, 75f);
            if (RegionEventSites.IsGoodSite(p, 2.5f, 5f, 6f)) { lair = RegionEventSites.OnGround(p); found = true; }
        }
        if (!found) return false;

        float scale = RegionEventSites.RewardScale();
        GameObject leaderPrefab = set.huntLeaderPrefab;
        if (leaderPrefab == null && set.huntPackPrefabs != null && set.huntPackPrefabs.Length > 0) leaderPrefab = set.huntPackPrefabs[0];
        _leader = RegionEventSites.SpawnEnemy(leaderPrefab, lair, at, 1.15f, true, 1.15f);
        if (_leader == null) return false;
        _leader.maxHealth *= 1.6f;          // the leader is the fight
        _leader.moveSpeed *= 1.05f;
        Prepare(_leader);
        // The leader shows on the minimap once it is close — the pack is heard
        // first, then seen on the map, then seen.
        _marker = _leader.gameObject.AddComponent<MapEventMarker>();
        _marker.kind = MapEventIcons.Kind.NightHunt;
        _marker.hideWhenDone = true;

        int size = Mathf.Max(2, set.huntPackSize - 1);
        for (int i = 0; i < size; i++)
        {
            if (set.huntPackPrefabs == null || set.huntPackPrefabs.Length == 0) break;
            var prefab = set.huntPackPrefabs[Random.Range(0, set.huntPackPrefabs.Length)];
            float a = (i / (float)size) * Mathf.PI * 2f;
            Vector3 p = lair + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(2.5f, 4.5f);
            var ai = RegionEventSites.SpawnEnemy(prefab, p, at, 1.1f, false);
            if (ai == null) continue;
            Prepare(ai);
            _pack.Add(ai);
        }

        Running = true;
        if (AudioManager.Instance != null)
            AudioManager.Instance.ClaimMusic(this, AudioID.Music_NightHunt, AudioManager.MusicEvent, () => !_over);
        _nextTrack = Time.time + 0.6f;           // after their Start() has run
        _forceAggroAt = Time.time + 50f;         // a hunt that never arrives is no hunt

        if (CinematicTitleUI.Instance != null)
            CinematicTitleUI.Instance.ShowTitle(LocalizationManager.Tr("HUNT_TITLE"), LocalizationManager.Tr("HUNT_SUB"), false);
        if (AudioManager.Instance != null)
        {
            if (AudioManager.Instance.HasEvent(AudioID.Ambient_Howl)) AudioManager.Instance.PlaySFX3D(AudioID.Ambient_Howl, lair);
            else if (AudioManager.Instance.HasEvent(AudioID.Boss_Roar)) AudioManager.Instance.PlaySFX3D(AudioID.Boss_Roar, lair);
        }
        if (TutorialHints.Instance != null)
            TutorialHints.Instance.ShowIfNew("REGION_NIGHT_HUNT", LocalizationManager.Tr("HINT_NIGHT_HUNT"));
        return true;
    }

    private static void Prepare(EnemyAI ai)
    {
        ai.aggroRange = 26f;
        ai.leashRange = 400f;
        // EnemyAI.Start raises it out of the ground with its spawn effect.
    }

    private void Update()
    {
        if (_over) return;
        var pc = RegionEventSites.Player;
        if (pc == null || pc.IsDead) { Finish(false); return; }

        if (_leader == null || _leader.IsDead) { Win(pc); return; }

        // Follow the trail: every few seconds, anyone still searching is sent to
        // where the player is now. Those who have found the player ignore it.
        if (Time.time >= _nextTrack)
        {
            _nextTrack = Time.time + 4f;
            bool force = Time.time >= _forceAggroAt;
            Track(_leader, pc, force);
            for (int i = _pack.Count - 1; i >= 0; i--)
            {
                if (_pack[i] == null || _pack[i].IsDead) { _pack.RemoveAt(i); continue; }
                Track(_pack[i], pc, force);
            }
        }

        // The leader's bar, once the fight is close enough to matter.
        float d = (pc.transform.position - _leader.transform.position).magnitude;
        var hud = GlobalHUD.Instance;
        if (hud != null)
        {
            if (!_barShown && d < 30f) { _barShown = true; hud.ShowBossUI(_leader, LocalizationManager.Tr("HUNT_LEADER"), _leader.CurrentHealth, _leader.maxHealth); }
            else if (_barShown && d > 45f) { _barShown = false; hud.HideBossUI(_leader); }
            else if (_barShown) hud.UpdateBossHealth(_leader, _leader.CurrentHealth, _leader.maxHealth);
        }

        // Dawn: whatever is still out in the dark goes back into it.
        if (_clock != null && !IsNight(_clock) && d > 22f) Retreat(pc);
    }

    private static void Track(EnemyAI ai, PlayerController pc, bool force)
    {
        if (ai == null || ai.IsDead || ai.IsAggroed) return;
        if (force) ai.Aggro();
        else ai.AlertTo(pc.transform.position);
    }

    private void Win(PlayerController pc)
    {
        float scale = RegionEventSites.RewardScale();
        int diamonds = Mathf.RoundToInt(Random.Range(25, 36) * scale);
        int food = Mathf.RoundToInt(10 * scale);
        if (ResourceManager.Instance != null)
        {
            ResourceManager.Instance.AddDiamonds(diamonds);
            ResourceManager.Instance.AddRunResources(0, 0, food);
        }
        pc.GainXP(150f * scale);

        var rs = ReliquarySet.Load();
        var row = new List<(Sprite, int)>();
        if (rs != null) { row.Add((rs.diamondIcon, diamonds)); row.Add((rs.foodIcon, food)); }
        RegionChronicle.Note(RegionChronicle.NightHuntWon);
        RewardReveal.ShowHaul(rs != null ? rs.diamondIcon : null, LocalizationManager.Tr("HUNT_WON_TITLE"),
                              LocalizationManager.Tr("HUNT_WON_SUB"), new Color(0.86f, 0.42f, 0.32f), row);
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(AudioID.Region_VictoryStinger);

        // The pack loses its nerve without the leader: what is left stops
        // hunting and goes back to an ordinary night.
        foreach (var ai in _pack) if (ai != null && !ai.IsDead && !ai.IsAggroed) ai.canDeAggro = true;
        Finish(true);
    }

    private void Retreat(PlayerController pc)
    {
        var all = new List<EnemyAI>(_pack) { _leader };
        foreach (var ai in all)
        {
            if (ai == null || ai.IsDead) continue;
            float d = (ai.transform.position - pc.transform.position).magnitude;
            if (d > 22f) ai.gameObject.AddComponent<SinkAway>();
        }
        if (GlobalHUD.Instance != null)
            GlobalHUD.Instance.ShowPickupPopup(LocalizationManager.Tr("HUNT_DAWN"), new Color(0.95f, 0.85f, 0.6f));
        RegionChronicle.Note(RegionChronicle.NightHuntOutlived);
        Finish(false);
    }

    private void Finish(bool won)
    {
        _over = true;
        Running = false;
        if (_marker != null) _marker.MarkDone();
        if (_barShown && GlobalHUD.Instance != null && _leader != null) GlobalHUD.Instance.HideBossUI(_leader);
        _barShown = false;
        Destroy(gameObject, 1f);
    }

    private void OnDestroy()
    {
        if (!_over) Running = false;
    }
}
