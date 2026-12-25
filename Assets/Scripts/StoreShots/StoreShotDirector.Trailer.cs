#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

// ==== TRAILER TAKES ====
//
// The shots of the launch trailer and the six vertical shorts, as takes for the
// edit (the storyboard, with what each shot is for, sits with the marketing
// files: marketing/video/storyboard.md). Every take is recorded at 60 fps and
// written as SHOTID_L_tN.mp4 (landscape 1920x1080) or SHOTID_P_tN.mp4
// (portrait 1080x1920, framed for a phone, not cut out of the landscape one),
// and listed in _takes.json.
//
//   F  Old Lumberyard (forest)   horde, rising dead, the Bone Woodsman, vista
//   A  Ironpeak Pass (autumn)    the Iron Sentinel, a dusk flight
//   W  Shattered Bridge (winter) the totem broken and purified, ice, the warrior
//   B  Abyssal Descent           the Abyss Herald
//   C  The Throne Room           the castle, the Pale King
//   K  the camp                  the forge goes up, its five levels, dusk, day
//   M  the kingdom map           armies on the march, the deployment panel
//
// A take that is a moment in time (a boss move, an anchor breaking) is staged
// again before every take, so the second take is a second chance at the same
// moment, not the aftermath of the first.
public partial class StoreShotDirector
{
    private sealed class TakePlan
    {
        public string id;
        public string camera;                     // one line, copied into _takes.json
        public float seconds;
        public bool landscape = true, portrait = true;
        public int takes = 1;
        public StoreShotTakes.Ui uiL = StoreShotTakes.Ui.Clean, uiP = StoreShotTakes.Ui.Clean;
        public Func<IEnumerator> stage;           // before every take
        public Func<bool, Action<float>> frames;  // portrait -> what happens on each frame
        public Action after;                      // after every take
    }

    private string _takeNote;

    private IEnumerable<KeyValuePair<string, Func<IEnumerator>>> TrailerShotsFor(string id)
    {
        Func<IEnumerator> setup;
        List<TakePlan> plans;
        switch (id)
        {
            case "tr_forest": setup = () => TrRegionSetup(17.4f, WeatherState.Clear); plans = ForestTakes(); break;
            case "tr_autumn": setup = () => TrRegionSetup(17.6f, WeatherState.Clear); plans = AutumnTakes(); break;
            case "tr_winter": setup = () => TrRegionSetup(14.5f, WeatherState.Precipitation); plans = WinterTakes(); break;
            case "tr_abyss":  setup = () => TrRegionSetup(16.2f, WeatherState.Clear); plans = AbyssTakes(); break;
            case "tr_castle": setup = () => TrRegionSetup(18.6f, WeatherState.Storm); plans = CastleTakes(); break;
            case "tr_camp":   setup = TrCampSetup; plans = CampTakes(); break;
            case "tr_map":    setup = MapSetup; plans = MapTakes(); break;
            default: return Array.Empty<KeyValuePair<string, Func<IEnumerator>>>();
        }

        var list = new List<KeyValuePair<string, Func<IEnumerator>>> { S(id + " setup", setup) };
        foreach (var plan in plans)
        {
            var p = plan;
            for (int o = 0; o < 2; o++)
            {
                bool portrait = o == 1;
                if (portrait ? !p.portrait : !p.landscape) continue;
                for (int k = 1; k <= Mathf.Max(1, p.takes); k++)
                {
                    int take = k;
                    list.Add(S($"{p.id} {(portrait ? "P" : "L")} take {take}", () => RunTake(p, portrait, take)));
                }
            }
        }
        return list;
    }

    private IEnumerator RunTake(TakePlan plan, bool portrait, int take)
    {
        _takeNote = null;
        if (plan.stage != null) yield return plan.stage();
        var entry = new StoreShotTakes.Entry
        {
            file = $"{plan.id}_{(portrait ? "P" : "L")}_t{take}.mp4",
            shot = plan.id,
            orientation = portrait ? "portrait" : "landscape",
            take = take,
            seconds = plan.seconds,
            session = _session.id,
            scene = _session.scene,
            region = _session.region,
            camera = plan.camera,
            note = _takeNote,
        };
        _filming = true;
        _sightDist = float.MaxValue;
        try
        {
            yield return StoreShotTakes.Record(StoreShotCapture.OutputFolder, entry, _cam,
                portrait ? StoreShotTakes.Portrait : StoreShotTakes.Landscape,
                portrait ? plan.uiP : plan.uiL, plan.frames(portrait));
        }
        finally { _filming = false; }
        plan.after?.Invoke();
        if (!string.IsNullOrEmpty(entry.note)) Log("NOTE    " + entry.file + ": " + entry.note);
    }

    // A phone frame is narrow: the same subject needs a wider vertical angle
    // and a closer lens to fill it.
    private static float Fov(bool portrait, float fov) => portrait ? Mathf.Min(78f, fov * 1.32f) : fov;
    private static float Dist(bool portrait, float d) => portrait ? d * 0.82f : d;
    private static float Ease(float t) => Mathf.SmoothStep(0f, 1f, t);

    // ================================================================ regions

    private Vector3 _focus;
    private Vector3 _lensMid;
    private int _f;

    private IEnumerator TrRegionSetup(float hour, WeatherState weather)
    {
        yield return RegionSetup(hour, weather);
        var pc = Hero;
        _arena = FindOpenGround(pc.transform.position, 220f);
        Teleport(pc, _arena, _arena + pc.transform.forward);
        pc.stackRadius = 13f;
        yield return Seconds(1f);
    }

    private IEnumerator HeroToArena(int horde, bool rise)
    {
        ClearEnemies();
        ShowHero(true);
        var pc = Hero;
        Teleport(pc, _arena, _arena + Flat(pc.transform.forward));
        _focus = _arena + Flat(pc.transform.forward) * 4f;
        if (horde > 0) RaiseHorde(_arena, horde, 3.2f, 11f, rise);
        _f = 0;
        yield return Seconds(horde > 0 ? 2.2f : 0.6f);
    }

    // The hero fights whatever is nearest: turns to it, swings about twice a second.
    private void HeroFights(float fromT, float t)
    {
        var pc = Hero;
        if (pc == null || t < fromT) return;
        var e = NearestEnemy(pc.transform.position);
        if (e != null) Face(pc, e.transform.position);
        if (_f % 34 == 0) Swing(pc, _f / 34);
    }

    private List<TakePlan> ForestTakes() => new List<TakePlan>
    {
        new TakePlan
        {
            id = "F01_horde_push", seconds = 6f, takes = 2,
            camera = "over the right shoulder, pushing in from 7.5 m to 4.6 m, into the horde",
            stage = () => HeroToArena(30, false),
            frames = p => t =>
            {
                _f++;
                HeroFights(0f, t);
                float e = Ease(t);
                OverShoulder(Hero.transform.position, _focus, Mathf.Lerp(Dist(p, 7.5f), Dist(p, 4.6f), e),
                             Mathf.Lerp(2.9f, 2.3f, e), p ? 0.6f : 1.3f, Fov(p, 55f));
            },
        },
        new TakePlan
        {
            id = "F02_horde_orbit", seconds = 9f, takes = 2,
            uiL = StoreShotTakes.Ui.Full, uiP = StoreShotTakes.Ui.World,
            camera = "orbit 120 degrees round the hero at 7.5 m, 3 m up; landscape with the HUD (Stack counter)",
            stage = () => HeroToArena(32, false),
            frames = p =>
            {
                float baseYaw = YawOf(Hero.transform.forward) + 180f;
                return t =>
                {
                    _f++;
                    HeroFights(0f, t);
                    if (_f % 60 == 0 && CountAlive() < 18) RaiseHorde(Hero.transform.position, 4, 8f, 11f, true);
                    Vector3 h = Hero.transform.position;
                    float yaw = baseYaw + Mathf.Lerp(-60f, 60f, Ease(t));
                    Place(Orbit(h, Dist(p, 7.5f), 3f, yaw), h + Vector3.up * 1.1f, Fov(p, 55f));
                };
            },
        },
        new TakePlan
        {
            id = "F03_dead_rise", seconds = 6f, takes = 2,
            camera = "low, 0.8 m to 1.7 m, easing in from 9 m to 7 m as ten skeletons claw out of the ground",
            stage = () => HeroToArena(0, false),
            frames = p =>
            {
                float yaw = YawOf(Flat(Hero.transform.forward)) + 200f;
                return t =>
                {
                    _f++;
                    Vector3 h = Hero.transform.position;
                    if (_f == 1)
                    {
                        var pool = EnemyPrefabs();
                        for (int i = 0; i < 10 && pool.Count > 0; i++)
                        {
                            float a = i * 137.508f * Mathf.Deg2Rad;
                            float r = Mathf.Lerp(4.5f, 8f, (i + 0.5f) / 10f);
                            Spawn(pool[i % pool.Count], h + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, h, i == 3, true);
                        }
                    }
                    HeroFights(0.55f, t);
                    float e = Ease(t);
                    Place(Orbit(h, Mathf.Lerp(Dist(p, 9f), Dist(p, 7f), e), Mathf.Lerp(0.8f, 1.7f, e), yaw), h + Vector3.up * 1.2f, Fov(p, 52f));
                };
            },
        },
        BossTake("F04_woodsman_slam", "SlamAttackRoutine", 0.2f, 7f, 3,
                 "low three-quarter on hero and boss, easing in, the slam at 1.4 s"),
        VistaTake("F05_vista_forest", 17.2f, WeatherState.Clear, 9f, 0f, 0f),
    };

    private List<TakePlan> AutumnTakes() => new List<TakePlan>
    {
        BossTake("A01_sentinel_cleave", "CleaveAttackRoutine", 0.22f, 7f, 3,
                 "low three-quarter, the sentinel's sweeping cleave at 1.5 s"),
        VistaTake("A02_dusk_flight", 16.5f, WeatherState.Clear, 10f, 16.5f, 19.8f),
    };

    private List<TakePlan> AbyssTakes() => new List<TakePlan>
    {
        BossTake("B01_herald", "SlamAttackRoutine", 0.45f, 7f, 2,
                 "slow low dolly onto the herald and his staff, the slam at 3 s"),
    };

    // ---- a boss move

    private GameObject _boss;
    private TutorialBossAI _bossAI;
    private bool _moveFired;

    private TakePlan BossTake(string id, string routine, float at, float seconds, int takes, string camera) => new TakePlan
    {
        id = id, seconds = seconds, takes = takes, camera = camera,
        stage = () => StageRegionBoss(false),
        frames = p =>
        {
            float baseYaw = _boss != null ? YawOf(Flat(Hero.transform.position - _boss.transform.position)) + 70f : 0f;
            float look = _boss != null ? RendererBounds(_boss.transform).size.y * 0.55f : 1.6f;
            return t =>
            {
                _f++;
                if (_bossAI != null)
                {
                    if (t < at) HoldBossAttacks(_bossAI);
                    else if (!_moveFired) { _moveFired = true; ForceBossMove(_bossAI, routine); }
                }
                var pc = Hero;
                Vector3 h = pc.transform.position;
                Vector3 b = _boss != null ? _boss.transform.position : h + Flat(pc.transform.forward) * 6f;
                Face(pc, b);
                if (_f % 40 == 0) Swing(pc, _f / 40);
                Vector3 mid = Vector3.Lerp(h, b, 0.45f);
                _lensMid = _f == 1 ? mid : Vector3.Lerp(_lensMid, mid, 0.08f);
                float e = Ease(t);
                Place(Orbit(_lensMid, Mathf.Lerp(Dist(p, 9.5f), Dist(p, 8f), e), Mathf.Lerp(1.5f, 2.2f, e), baseYaw + Mathf.Lerp(20f, 5f, e)),
                      _lensMid + Vector3.up * look, Fov(p, 50f));
            };
        },
        after = DropBoss,
    };

    private IEnumerator StageRegionBoss(bool final)
    {
        yield return HeroToArena(0, false);
        RegionData region = StoreShotPlan.LoadRegion(_session.region);
        GameObject prefab = final ? (region != null ? region.finalBossPrefab : null)
            : (region != null && region.regionBossPrefabs != null && region.regionBossPrefabs.Length > 0 ? region.regionBossPrefabs[0] : null);
        if (prefab == null) throw Skip(final ? "this region has no final boss" : "this region has no boss");

        var pc = Hero;
        Vector3 at = Walkable(pc.transform.position + Flat(pc.transform.forward) * 6f);
        if (final)
        {
            // The game raises him by the last totem (RegionManager.FinalBossRoutine):
            // he stands in front of it, the hero on its open side.
            var totem = MainTotem();
            if (totem == null) _takeNote = "no totem in the region: he was raised by the hero instead";
            Vector3 around = totem != null ? totem.transform.position : pc.transform.position;
            Vector3 side = OpenSide(new Bounds(around, Vector3.one * 16f));
            at = Walkable(around + side * 5f);
            Teleport(pc, Walkable(around + side * 15f), at);
        }
        _boss = Instantiate(prefab, at, Quaternion.LookRotation(Flat(pc.transform.position - at)));
        _bossAI = _boss.GetComponentInChildren<TutorialBossAI>();
        if (final && region != null)
        {
            // As RegionManager.FinalBossRoutine dresses him.
            _boss.transform.localScale *= Mathf.Max(0.5f, region.finalBossScale);
            if (_bossAI != null)
            {
                _bossAI.bossName = region.finalBossNameKey;
                _bossAI.ApplyBaseTint(new Color(0.80f, 0.87f, 1f), 0.85f);
            }
        }
        if (_bossAI != null) { _bossAI.InitializeBoss(1f, 1f); _bossAI.ActivateBoss(); }
        _moveFired = false;
        _f = 0;
        yield return Seconds(2f);            // his roar, the bar
    }

    private void DropBoss()
    {
        if (_boss != null) Destroy(_boss);
        _boss = null;
        _bossAI = null;
        ClearEnemies();
    }

    private static readonly BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    // He would pick his own attack the moment the hero is in reach; until the
    // cue, his cooldown is kept full.
    private static void HoldBossAttacks(TutorialBossAI ai)
    {
        var f = typeof(TutorialBossAI).GetField("lastAttackTime", AnyInstance);
        if (f != null) f.SetValue(ai, Time.time);
    }

    private void ForceBossMove(TutorialBossAI ai, string routine)
    {
        var busy = typeof(TutorialBossAI).GetField("isPreparingAttack", AnyInstance);
        if (busy != null && (bool)busy.GetValue(ai)) { _takeNote = "the boss was already mid-attack at the cue"; return; }
        if (CallPrivate(ai, routine) is IEnumerator r) ai.StartCoroutine(r);
    }

    // ---- a landscape

    private TakePlan VistaTake(string id, float hour, WeatherState weather, float seconds, float hourFrom, float hourTo) => new TakePlan
    {
        id = id, seconds = seconds,
        camera = hourTo > hourFrom ? $"a slow flight over the region, the sky going from {hourFrom:0.0} h to {hourTo:0.0} h"
                                   : "a slow flight forward over the region, the horizon level",
        stage = () => StageVista(hour, weather),
        frames = p =>
        {
            Vector3 dir = Flat(_vistaLook - _vistaPos);
            Vector3 start = _vistaPos, end = _vistaPos + dir * 70f;
            float yaw0 = YawOf(dir);
            return t =>
            {
                if (hourTo > hourFrom) SetHour(Mathf.Lerp(hourFrom, hourTo, t));
                float e = Ease(t);
                Vector3 pos = Vector3.Lerp(start, end, e);
                pos.y = Mathf.Max(pos.y, TerrainY(pos) + 18f);
                Place(pos, Quaternion.Euler(Mathf.Lerp(p ? 13f : 10f, p ? 9f : 6f, e), yaw0 + Mathf.Lerp(-6f, 6f, e), 0f), Fov(p, 58f));
            };
        },
        after = () => ShowHero(true),
    };

    private IEnumerator StageVista(float hour, WeatherState weather)
    {
        ClearEnemies();
        ShowHero(false);
        SetSky(hour, weather);
        PickVista();
        yield return Seconds(2f);
    }

    // ================================================================ winter

    private Material _coreMaterial;
    private Renderer _core;
    private Color _fogColor;
    private float _fogDensity;
    private readonly List<CorruptionAnchor> _anchors = new List<CorruptionAnchor>();

    private List<TakePlan> WinterTakes() => new List<TakePlan>
    {
        new TakePlan
        {
            id = "W01_totem_break", seconds = 10f, takes = 1,
            camera = "wide orbit round the totem at 16 m; three anchors shatter, then the totem turns blue and the fog lifts",
            stage = () => StageTotem(3),
            frames = p => TotemFrames(p, true),
        },
        new TakePlan
        {
            id = "W02_totem_core", seconds = 6f, takes = 2,
            camera = "close crane up the totem to its core as it turns from violet to blue",
            stage = () => StageTotem(0),
            frames = p => TotemFrames(p, false),
        },
        new TakePlan
        {
            id = "W03_ice_lake", seconds = 8f, takes = 1,
            camera = "a low glide over a frozen lake toward the hero standing on the ice, snow falling",
            stage = StageIce,
            frames = p =>
            {
                Vector3 h = Hero.transform.position;
                Vector3 back = -Flat(Hero.transform.forward);
                return t =>
                {
                    float e = Ease(t);
                    Vector3 pos = h + back * Mathf.Lerp(Dist(p, 16f), Dist(p, 6f), e) + Vector3.up * Mathf.Lerp(0.9f, 1.8f, e);
                    Place(pos, h + Vector3.up * 1.2f, Fov(p, 50f));
                };
            },
        },
        BossTake("W04_warrior_charge", "ChargeAttackRoutine", 0.15f, 7f, 2,
                 "low three-quarter as the warrior lowers his shield and charges"),
        VistaTake("W05_vista_winter", 15f, WeatherState.Precipitation, 9f, 0f, 0f),
    };

    private IEnumerator StageTotem(int anchors)
    {
        var totem = MainTotem();
        if (totem == null) throw Skip("this region has no capture totem");
        ClearEnemies();
        ShowHero(true);

        if (_core == null)
        {
            foreach (var r in totem.GetComponentsInChildren<Renderer>(true))
                if (r.name == "Totem_Core") { _core = r; break; }
            if (_core != null) _coreMaterial = _core.sharedMaterial;
            _fogColor = RenderSettings.fogColor;
            _fogDensity = RenderSettings.fogDensity;
        }
        if (_core != null && _coreMaterial != null) _core.sharedMaterial = _coreMaterial;
        else _takeNote = "the totem has no Totem_Core, so the purified glow cannot show";
        RenderSettings.fogColor = _fogColor;
        RenderSettings.fogDensity = _fogDensity;

        // The first anchor down would free a captured ally into the shot.
        var freed = typeof(RegionTotem).GetField("_allyFreed", AnyInstance);
        if (freed != null) freed.SetValue(totem, true);

        foreach (var a in Object.FindObjectsByType<CorruptionAnchor>(FindObjectsSortMode.None))
            if (a != null) Destroy(a.gameObject);
        _anchors.Clear();
        yield return null;

        Vector3 tp = totem.transform.position;
        Vector3 side = OpenSide(new Bounds(tp, Vector3.one * 16f));
        Vector3 hero = Walkable(tp + side * 9f);
        Teleport(Hero, hero, tp);

        // The totem's own anchors, raised the way it raises them, at three
        // bearings on the side the camera sees.
        for (int i = 0; i < anchors; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, -50f + 50f * i, 0f) * side;
            try { CallPrivate(totem, "SpawnAnchor", Walkable(tp + dir * 7f, 3f), 400f); }
            catch (Exception e) { _takeNote = "anchors could not be raised: " + e.Message; break; }
        }
        yield return Seconds(1.5f);
        foreach (var a in Object.FindObjectsByType<CorruptionAnchor>(FindObjectsSortMode.None)) if (a != null) _anchors.Add(a);
        _anchors.Sort((x, y) => YawOf(Flat(x.transform.position - tp)).CompareTo(YawOf(Flat(y.transform.position - tp))));
        _f = 0;
    }

    private Action<float> TotemFrames(bool portrait, bool wide)
    {
        var totem = MainTotem();
        Vector3 tp = totem != null ? totem.transform.position : Hero.transform.position;
        float height = totem != null ? Mathf.Max(3f, RendererBounds(totem.transform).size.y) : 4f;
        float baseYaw = YawOf(Flat(Hero.transform.position - tp));
        int broken = 0;
        bool purified = false;
        float purifyAt = wide ? 0.68f : 0.42f;
        return t =>
        {
            _f++;
            var pc = Hero;
            // An anchor breaks at each of these moments, then the totem is purified.
            if (broken < _anchors.Count && t >= 0.2f + 0.16f * broken)
            {
                var a = _anchors[broken++];
                if (a != null)
                {
                    Face(pc, a.transform.position);
                    Swing(pc, broken);
                    a.TakeDamage(new DamageInfo { Amount = 1e7f, HitPoint = a.transform.position + Vector3.up, PushDirection = Flat(a.transform.position - pc.transform.position) });
                }
            }
            if (!purified && t >= purifyAt)
            {
                purified = true;
                if (totem != null)
                {
                    totem.ShowPurifiedGlow();
                    try { if (CallPrivate(totem, "WorldHealRoutine") is IEnumerator heal) totem.StartCoroutine(heal); }
                    catch (Exception) { }
                }
            }
            float e = Ease(t);
            if (wide)
            {
                Place(Orbit(tp, Dist(portrait, 16f), Mathf.Lerp(6f, 4f, e), baseYaw + Mathf.Lerp(-25f, 25f, e)), tp + Vector3.up * height * 0.45f, Fov(portrait, 52f));
            }
            else
            {
                Vector3 look = tp + Vector3.up * Mathf.Lerp(height * 0.35f, height * 0.62f, e);
                Place(Orbit(tp, Dist(portrait, 5.5f), Mathf.Lerp(0.8f, height * 0.6f, e), baseYaw + 15f), look, Fov(portrait, 48f));
            }
        };
    }

    // ---- ice

    private IEnumerator StageIce()
    {
        ClearEnemies();
        ShowHero(true);
        if (!FrozenWater.Active) throw Skip("this region's water is not frozen");
        Terrain t = Terrain.activeTerrain;
        if (t == null) throw Skip("no terrain");
        Vector3 origin = t.transform.position, size = t.terrainData.size;
        float ice = FrozenWater.SurfaceY;

        // The deepest lake bed found on a coarse grid: the middle of a lake,
        // with ice all round and the far shore in the background.
        Vector3 best = Vector3.zero;
        float deepest = 0.6f;
        for (int x = 1; x < 48; x++)
            for (int z = 1; z < 48; z++)
            {
                Vector3 p = origin + new Vector3(size.x * x / 48f, 0f, size.z * z / 48f);
                float depth = ice - TerrainY(p);
                if (depth > deepest) { deepest = depth; best = p; }
            }
        if (best == Vector3.zero) throw Skip("no frozen lake deep enough to stand in the middle of");
        best.y = ice + 0.05f;

        Vector3 toCentre = Flat(origin + size * 0.5f - best);
        Teleport(Hero, best, best + toCentre);
        yield return Seconds(1f);
    }

    // ================================================================ the castle

    private List<TakePlan> CastleTakes() => new List<TakePlan>
    {
        new TakePlan
        {
            id = "C01_castle_crane", seconds = 10f, takes = 1,
            camera = "a slow crane in on the castle in the storm, rising so it grows over the lens",
            stage = () => { ClearEnemies(); ShowHero(false); return Seconds(2f); },
            frames = p =>
            {
                Transform castle = null;
                foreach (var sc in Object.FindObjectsByType<SelfContainedLocation>(FindObjectsSortMode.None))
                    if (sc != null && sc.name.ToLowerInvariant().Contains("castle")) { castle = sc.transform; break; }
                if (castle == null) throw Skip("no castle in this region");
                Bounds b = RendererBounds(castle);
                float fov = Fov(p, 42f);
                Vector3 from = FramePosition(b, p ? 0.55f : 0.72f, fov, 8f, 22f, 1.45f);
                Vector3 to = FramePosition(b, p ? 0.55f : 0.72f, fov, 3f, 30f, 1f);
                Vector3 look = b.center + Vector3.up * b.extents.y * 0.15f;
                return t =>
                {
                    Vector3 pos = Vector3.Lerp(from, to, Ease(t));
                    float g = GroundY(pos);
                    if (pos.y < g + 2f) pos.y = g + 2f;
                    Place(pos, look, fov);
                };
            },
            after = () => ShowHero(true),
        },
        new TakePlan
        {
            id = "C02_pale_king", seconds = 8f, takes = 2,
            camera = "from the ground, looking up at the Pale King as he comes on; his slam at 4 s",
            stage = () => StageRegionBoss(true),
            frames = p =>
            {
                float look = _boss != null ? RendererBounds(_boss.transform).size.y * 0.6f : 3f;
                Vector3 b0 = _boss != null ? _boss.transform.position : Hero.transform.position;
                float yaw = YawOf(Flat(Hero.transform.position - b0)) + 25f;
                return t =>
                {
                    _f++;
                    if (_bossAI != null)
                    {
                        if (t < 0.5f) HoldBossAttacks(_bossAI);
                        else if (!_moveFired) { _moveFired = true; ForceBossMove(_bossAI, "SlamAttackRoutine"); }
                    }
                    Vector3 b = _boss != null ? _boss.transform.position : b0;
                    Face(Hero, b);
                    float e = Ease(t);
                    Place(Orbit(b, Mathf.Lerp(Dist(p, 11f), Dist(p, 8f), e), 0.7f, yaw), b + Vector3.up * look, Fov(p, 48f));
                };
            },
        },
        new TakePlan
        {
            id = "C03_pale_king_bar", seconds = 6f, takes = 1, portrait = false,
            uiL = StoreShotTakes.Ui.Full,
            camera = "over the hero's shoulder at the Pale King, his name and health bar on screen",
            stage = () => _boss != null ? Seconds(0.5f) : StageRegionBoss(true),
            frames = p => t =>
            {
                _f++;
                var pc = Hero;
                Vector3 b = _boss != null ? _boss.transform.position : pc.transform.position + Flat(pc.transform.forward) * 8f;
                Face(pc, b);
                if (_f % 40 == 0) Swing(pc, _f / 40);
                OverShoulder(pc.transform.position, b, 7f, 2.2f, 1.6f, 52f);
            },
            after = DropBoss,
        },
    };

    // ================================================================ the camp

    private CampBuilding _forge;
    private Bounds _forgeBounds;

    private IEnumerator TrCampSetup()
    {
        yield return CampSetup();
        foreach (var b in Object.FindObjectsByType<CampBuilding>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (b != null && b.buildingID == "Forge_01") { _forge = b; break; }
        if (_forge != null && _forge.realModel != null) _forgeBounds = RendererBounds(_forge.realModel.transform);
        Quiet();
    }

    private List<TakePlan> CampTakes() => new List<TakePlan>
    {
        new TakePlan
        {
            id = "K01_forge_build", seconds = 10f, takes = 2,
            camera = "a slow 35-degree orbit as the forge goes up plank by plank from nothing; it stands at about 7 s",
            stage = () => StageForge(0),
            frames = p => ForgeFrames(p, 1),
        },
        new TakePlan
        {
            id = "K02_forge_levels", seconds = 16f, takes = 1,
            camera = "held three-quarter, easing back: the forge from level 1 to level 5, each upgrade built in turn",
            stage = () => StageForge(1),
            frames = p => ForgeFrames(p, 4),
        },
        new TakePlan
        {
            id = "K03_camp_dusk", seconds = 12f, takes = 1,
            camera = "a slow sweep across the whole camp from 18:12 to 20:24, the lanterns and the windows coming on",
            stage = () => { ShowHero(false); SetCampHour(18.2f); return Seconds(1.5f); },
            frames = p => t =>
            {
                SetCampHour(Mathf.Lerp(18.2f, 20.4f, t));
                Vector3 c = _campBounds.center;
                Place(Orbit(c, Dist(p, _campDist), _campHeight, _campYaw + Mathf.Lerp(-22f, 22f, Ease(t))), c, Fov(p, 50f));
            },
        },
        new TakePlan
        {
            id = "K04_camp_day", seconds = 8f, takes = 1,
            camera = "a low drift across the camp at midday, the workers at their jobs",
            stage = () => { ShowHero(false); SetCampHour(11.5f); return Seconds(1.5f); },
            frames = p => t =>
            {
                Vector3 c = _campBounds.center;
                float e = Ease(t);
                Place(Orbit(c, Dist(p, _campDist * 0.7f), _campHeight * 0.45f, _campYaw + Mathf.Lerp(-35f, -5f, e)), c + Vector3.up * 1.5f, Fov(p, 48f));
            },
        },
        new TakePlan
        {
            id = "K05_barracks", seconds = 5f, takes = 1, portrait = false,
            uiL = StoreShotTakes.Ui.Full,
            camera = "the barracks panel, the hire tab",
            stage = OpenBarracks,
            frames = p => t => { },
            after = () =>
            {
                var panel = Object.FindFirstObjectByType<BarracksUpgradePanel>(FindObjectsInactive.Include);
                if (panel != null) panel.Close();
            },
        },
    };

    // ---- the forge

    private IEnumerator StageForge(int level)
    {
        if (_forge == null) throw Skip("no Forge_01 in the camp");
        ShowHero(false);                      // the director puts him back after every shot
        SetCampHour(15f);
        ResetBuilding(_forge, level);
        yield return Seconds(1.5f);
        if (BuildingTiers.Of(_forge) == null) _takeNote = "the forge has no BuildingTiers: its levels will not change its shape";
        _f = 0;
    }

    private void ResetBuilding(CampBuilding b, int level)
    {
        string id = b.buildingID;
        PlayerPrefs.SetInt("SaveBld_" + id, level);
        PlayerPrefs.SetInt("IsUpgrading_" + id, 0);
        PlayerPrefs.SetInt("UpgradeFinished_" + id, 0);
        PlayerPrefs.DeleteKey("UpgradeStart_" + id);
        b.currentLevel = level;
        try { CallPrivate(b, "FinishAssembly"); } catch (Exception) { }
        try { CallPrivate(b, "RefreshUpgradeFlags", true); } catch (Exception) { }
        BuildingTiers.Apply(b, level, false);
        try { CallPrivate(b, "SetupVisualsForCurrentLevel"); } catch (Exception) { }
    }

    // Drives the building's own upgrade: the start time is written so that
    // `progress` of the build time has passed, and the building does the rest
    // (the plank-by-plank assembly, the finish, the new tier growing in).
    private void SetBuildProgress(CampBuilding b, float progress)
    {
        if (b.levels == null || b.currentLevel >= b.levels.Length) return;
        float total = Mathf.Max(0.1f, b.levels[b.currentLevel].buildTime);
        long start = DateTime.UtcNow.AddSeconds(-progress * total).ToBinary();
        PlayerPrefs.SetInt("IsUpgrading_" + b.buildingID, 1);
        PlayerPrefs.SetString("UpgradeStart_" + b.buildingID, start.ToString());
        try { CallPrivate(b, "RefreshUpgradeFlags", true); } catch (Exception) { }
    }

    private Action<float> ForgeFrames(bool portrait, int upgrades)
    {
        Bounds fb = _forgeBounds;
        float fov = Fov(portrait, 46f);
        float height = Mathf.Max(fb.size.y, 3f);
        float span = new Vector2(fb.extents.x, fb.extents.z).magnitude;
        float dist = Mathf.Max(height / (2f * (portrait ? 0.5f : 0.62f) * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad)), span * 1.6f);
        float yaw0 = _campYaw;
        int startLevel = _forge != null ? _forge.currentLevel : 0;
        int done = -1;
        // Each upgrade gets an equal slice of the take: built over the first
        // 75% of it, the rest for the finish and the new tier growing in.
        // Nothing is written once a slice has reached 100%: the building then
        // finishes on its own, and a start time written after that would make
        // it finish the next level too.
        return t =>
        {
            _f++;
            if (_forge != null)
            {
                float slice = 0.92f / upgrades;
                int k = Mathf.Min(upgrades - 1, Mathf.FloorToInt(t / slice));
                int want = startLevel + k;          // the level this slice builds from
                float local = Mathf.Clamp01((t - k * slice) / (slice * 0.75f));
                if (k > done && _forge.currentLevel == want && local > 0f)
                {
                    SetBuildProgress(_forge, local);
                    if (local >= 1f) done = k;
                }
            }
            float e = Ease(t);
            Vector3 c = fb.center;
            float yaw = upgrades == 1 ? yaw0 + Mathf.Lerp(-18f, 17f, e) : yaw0 - 10f;
            float d = upgrades == 1 ? Mathf.Lerp(dist * 0.95f, dist * 0.85f, e) : Mathf.Lerp(dist * 0.85f, dist, e);
            Place(Orbit(c, d, d * Mathf.Tan(22f * Mathf.Deg2Rad), yaw), c, fov);
        };
    }

    private IEnumerator OpenBarracks()
    {
        var panel = Object.FindFirstObjectByType<BarracksUpgradePanel>(FindObjectsInactive.Include);
        if (panel == null) throw Skip("no barracks panel in the camp");
        ShowHero(false);
        panel.Open();
        Quiet();
        yield return Seconds(1f);
        if (panel.tabHireButton != null) panel.tabHireButton.onClick.Invoke();
        yield return Seconds(1.2f);
    }

    // ================================================================ the map

    private List<TakePlan> MapTakes() => new List<TakePlan>
    {
        new TakePlan
        {
            id = "M01_armies", seconds = 10f, takes = 1, portrait = false,
            uiL = StoreShotTakes.Ui.Full,
            camera = "the map table as the game frames it, two companies setting out on the march",
            stage = SendArmies,
            frames = p => t => { },
        },
        new TakePlan
        {
            id = "M02_deploy", seconds = 5f, takes = 1, portrait = false,
            uiL = StoreShotTakes.Ui.Full,
            camera = "the army deployment panel: roster, tactic, the odds",
            stage = OpenDeploy,
            frames = p => t => { },
            after = () =>
            {
                var panel = Object.FindFirstObjectByType<PreBattlePanel>(FindObjectsInactive.Include);
                if (panel != null) panel.Close();
            },
        },
    };

    // Two companies sent to two open regions. The march runs on the wall clock,
    // and the game is filmed slower than that, so on film it is a time-lapse.
    private IEnumerator SendArmies()
    {
        var mgr = MercenaryCampaignManager.Instance;
        var roster = MercenaryRoster.Instance;
        if (mgr == null || roster == null) throw Skip("no mercenary manager or roster in the camp");
        var free = new List<int>();
        foreach (var u in roster.GetAllUnits()) if (u != null && u.alive && u.activeCampaignID < 0) free.Add(u.uid);
        var open = RegionsIn(RegionState.Available);
        if (free.Count < 2 || open.Count < 1) throw Skip("not enough free mercenaries or open regions to send");
        int half = Mathf.Max(1, free.Count / 2);
        mgr.StartCampaign(open[0].myRegionData, free.GetRange(0, half), CampaignTactic.Assault);
        if (open.Count > 1 && free.Count > half)
            mgr.StartCampaign(open[open.Count - 1].myRegionData, free.GetRange(half, free.Count - half), CampaignTactic.Ambush);
        Quiet();
        yield return Seconds(1.5f);
    }

    private IEnumerator OpenDeploy()
    {
        var map = Object.FindFirstObjectByType<MapPanelUI>(FindObjectsInactive.Include);
        PreBattlePanel panel = map != null && map.preBattlePanel != null
            ? map.preBattlePanel
            : Object.FindFirstObjectByType<PreBattlePanel>(FindObjectsInactive.Include);
        if (panel == null) throw Skip("no army deployment panel");
        var open = RegionsIn(RegionState.Available);
        RegionUI pick = open.Find(r => r.myRegionData.UsesMercenaryAutoBattle);
        RegionData region = pick != null ? pick.myRegionData : (open.Count > 0 ? open[0].myRegionData : null);
        if (region == null) throw Skip("no region to send the army to");
        if (pick != null) { pick.OnPointerClick(null); yield return Seconds(1.5f); }
        panel.Open(region);
        Quiet();
        yield return Seconds(2f);
    }
}
#endif
