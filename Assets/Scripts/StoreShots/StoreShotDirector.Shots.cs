#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

// ==== THE SHOTS ====
//
// Grounded in what the store page has to say (Docs/steam_assets/
// SCREENSHOTS_PLAN.md): the numbered stills follow the order the page uses,
// the clips are the loops that sit between the paragraphs of the About text.
//
//   01_horde          fight in a forest region, Stack counter high, sword mid-swing
//   02_camp_evening   the camp at dusk, lanterns lit
//   03_map_region     the kingdom map with the region panel open
//   04_totem          a winter totem shielded by its corruption anchors, snow falling
//   05_boss           the region boss, his health bar on screen
//   06_merchant       the wandering merchant's trade window
//   07_wagon          the broken-wagon ambush, skeletons rising out of the ground
//   08_army_deploy    the army deployment panel
//   09_level_up       the level-up cards in the middle of a fight
//   10_vista_*        one landscape per biome
//   11–14             notice board, shop, barracks, the castle
//
// A still that is a MOMENT (a swing, a rising skeleton) is taken with the
// game paused on that frame, so the interface and clean versions match.
public partial class StoreShotDirector
{
    private static KeyValuePair<string, Func<IEnumerator>> S(string name, Func<IEnumerator> body)
        => new KeyValuePair<string, Func<IEnumerator>>(name, body);

    private IEnumerable<KeyValuePair<string, Func<IEnumerator>>> ShotsFor(string id)
    {
        if (StoreShotPlan.IsTrailer(id)) return TrailerShotsFor(id);
        switch (id)
        {
            case "camp":
                return new[]
                {
                    S("camp setup", CampSetup),
                    S("02 camp evening", CampEvening),
                    S("camp day", CampDay),
                    S("clip camp dusk", CampDuskClip),
                    S("11 notice board", NoticeBoard),
                    S("13 barracks", Barracks),
                };
            case "map":
                return new[]
                {
                    S("map setup", MapSetup),
                    S("03 map + region panel", MapRegion),
                    S("clip map", MapClip),
                    S("08 army deployment", ArmyDeploy),
                };
            case "forest":
                return new[]
                {
                    S("forest setup", () => RegionSetup(17.6f, WeatherState.Clear)),
                    S("01 horde", Horde),
                    S("clip horde", HordeClip),
                    S("09 level up", LevelUp),
                    S("05 boss", Boss),
                    S("10 forest vista + clip", () => Vista("forest", 17.2f, WeatherState.Clear)),
                };
            case "winter":
                return new[]
                {
                    S("winter setup", () => RegionSetup(14.5f, WeatherState.Precipitation)),
                    S("04 totem", Totem),
                    S("clip totem", TotemClip),
                    S("10 winter vista + clip", () => Vista("winter", 15.0f, WeatherState.Precipitation)),
                };
            case "autumn":
                return new[]
                {
                    S("autumn setup", () => RegionSetup(16.8f, WeatherState.Clear)),
                    S("06 merchant", Merchant),
                    S("07 wagon ambush", Wagon),
                    S("10 autumn vista + sky clip", AutumnSky),
                };
            case "castle":
                return new[]
                {
                    S("castle setup", () => RegionSetup(18.6f, WeatherState.Storm)),
                    S("14 castle", Castle),
                };
            case "shop":
                return new[] { S("12 shop", Shop) };
        }
        if (StoreShotPlan.IsArt(id, out int artRegion))
            return new[] { S("region art " + artRegion, () => { TakeCamera(); return RegionArt(artRegion); }) };
        return Array.Empty<KeyValuePair<string, Func<IEnumerator>>>();
    }

    // ================================================================ camp

    private Bounds _campBounds;
    private float _campYaw, _campDist, _campHeight;

    private IEnumerator CampSetup()
    {
        // The guide's plate and its gold trail are for a player who has not
        // found their way yet; on a store shot they are a line across the camp.
        var guide = Object.FindFirstObjectByType<CampGuideDirector>(FindObjectsInactive.Include);
        if (guide != null)
        {
            if (guide.missionPlate != null) guide.missionPlate.gameObject.SetActive(false);
            var trail = GetPrivate<LineRenderer>(guide, "trailLine");
            if (trail != null) trail.enabled = false;
            var marker = GetPrivate<GameObject>(guide, "waypointMarker");
            if (marker != null) marker.SetActive(false);
            guide.enabled = false;
        }

        HireCompany();

        // The whole camp: everything that has been built, as one subject.
        bool any = false;
        foreach (var b in Object.FindObjectsByType<CampBuilding>(FindObjectsSortMode.None))
        {
            if (b == null) continue;
            Bounds bb = RendererBounds(b.transform);
            if (!any) { _campBounds = bb; any = true; } else _campBounds.Encapsulate(bb);
        }
        if (!any) throw Skip("no camp buildings in the scene");

        const float fov = 50f, pitch = 24f, fill = 0.6f;
        float h = Mathf.Max(_campBounds.size.y, 2f);
        float span = new Vector2(_campBounds.extents.x, _campBounds.extents.z).magnitude;
        _campDist = Mathf.Max(h / (2f * fill * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad)), span * 1.35f);
        _campHeight = _campDist * Mathf.Tan(pitch * Mathf.Deg2Rad);

        // From the side the hero walks in on — the way the camp was dressed to
        // be seen — swung until nothing tall stands between the lens and it.
        Vector3 c = _campBounds.center;
        float prefer = Hero != null ? YawOf(Hero.transform.position - c) : 0f;
        Vector3 pos = ClearView(c + Vector3.up * 6f, _campDist, _campHeight - 6f, prefer);
        _campYaw = YawOf(pos - c);

        ShowHero(false);
        TakeCamera();
        Place(pos, c, fov);
        yield return Seconds(1f);
    }

    private void HireCompany()
    {
        var roster = MercenaryRoster.Instance;
        if (roster == null) return;
        string[] want = { "militia", "ranger", "knight", "militia", "ranger" };
        foreach (string unit in want)
        {
            if (roster.IsAtCapacity) break;   // checked first: a refused hire pops a toast over the shot
            roster.Hire(unit);
        }
    }

    private void CampPose(float yawOffset)
    {
        Vector3 c = _campBounds.center;
        Place(Orbit(c, _campDist, _campHeight, _campYaw + yawOffset), c, 50f);
    }

    private IEnumerator CampEvening()
    {
        SetCampHour(19.6f);      // past 19:00 the lanterns and the windows are lit
        CampPose(0f);
        yield return Seconds(2.5f);
        yield return Still("02_camp_evening");
    }

    private IEnumerator CampDay()
    {
        SetCampHour(14f);
        CampPose(-18f);
        yield return Seconds(2f);
        yield return Still("02_camp_day");
    }

    private IEnumerator CampDuskClip()
    {
        SetCampHour(18.4f);
        yield return Seconds(1.5f);
        yield return Clip("clip_camp_dusk", 12f, false, t =>
        {
            SetCampHour(Mathf.Lerp(18.4f, 20.3f, t));
            CampPose(Mathf.Lerp(-22f, 22f, Mathf.SmoothStep(0f, 1f, t)));
        });
    }

    private IEnumerator NoticeBoard()
    {
        var board = NoticeBoardManager.Instance;
        if (board == null) throw Skip("no notice board in the camp");
        SetCampHour(15.5f);
        CampPose(0f);
        board.OpenBoard();
        Quiet();
        yield return Seconds(3f);            // the papers fly in
        yield return Still("11_notice_board", true, false);
        board.CloseBoard();
        yield return Seconds(1f);
    }

    private IEnumerator Barracks()
    {
        var panel = Object.FindFirstObjectByType<BarracksUpgradePanel>(FindObjectsInactive.Include);
        if (panel == null) throw Skip("no barracks panel in the camp");
        panel.Open();
        Quiet();
        yield return Seconds(1f);
        if (panel.tabHireButton != null) panel.tabHireButton.onClick.Invoke();
        yield return Seconds(1.2f);
        yield return Still("13_barracks_hire", true, false);
        if (panel.tabUpgradeUnitsButton != null)
        {
            panel.tabUpgradeUnitsButton.onClick.Invoke();
            yield return Seconds(1.2f);
            yield return Still("13_barracks_units", true, false);
        }
        panel.Close();
        yield return Seconds(1f);
    }

    // ================================================================ the map

    // The map table frames itself — its own camera move, its own panel — so
    // the lens is left to it here.
    private IEnumerator MapSetup()
    {
        HireCompany();
        var table = Object.FindFirstObjectByType<MapTableInteract>();
        if (table == null) throw Skip("no map table: the Scouts' Lodge has to be level 2");
        yield return Until(() => table.IsMapOpen, 25f);
        if (!table.IsMapOpen) throw Skip("the map did not open on its own");
        yield return Seconds(3f);            // the camera settles on the table, the armies start marching
    }

    private List<RegionUI> RegionsIn(RegionState state)
    {
        var list = new List<RegionUI>();
        foreach (var r in Object.FindObjectsByType<RegionUI>(FindObjectsSortMode.None))
            if (r != null && r.myRegionData != null && r.myRegionData.currentState == state) list.Add(r);
        list.Sort((a, b) => a.myRegionData.regionID.CompareTo(b.myRegionData.regionID));
        return list;
    }

    private IEnumerator MapRegion()
    {
        yield return Still("03_map", true, false);
        var open = RegionsIn(RegionState.Available);
        if (open.Count == 0) throw Skip("no available region on the map");
        // One with a totem: its panel shows the capture rewards and the boss.
        RegionUI pick = open.Find(r => r.myRegionData.regionTotemPrefab != null) ?? open[0];
        pick.OnPointerClick(null);
        Quiet();
        yield return Seconds(2f);
        yield return Still("03_map_region", true, false);
    }

    private IEnumerator MapClip()
    {
        var regions = RegionsIn(RegionState.Available);
        regions.AddRange(RegionsIn(RegionState.Conquered));
        if (regions.Count < 2) throw Skip("not enough regions to move between");
        RegionUI first = regions[regions.Count - 1], second = regions[0];
        bool a = false, b = false;
        yield return Clip("clip_map", 9f, true, t =>
        {
            if (!a && t > 0.05f) { a = true; first.OnPointerClick(null); }
            if (!b && t > 0.55f) { b = true; second.OnPointerClick(null); }
        });
    }

    private IEnumerator ArmyDeploy()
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
        yield return Still("08_army_deploy", true, false);
        panel.Close();
    }

    // ================================================================ regions

    private IEnumerator RegionSetup(float hour, WeatherState weather)
    {
        var pc = Hero;
        if (pc == null) throw Skip("no hero in the region");
        pc.isCinematicInvincible = true;     // the horde is set on him; he is not to lose
        ClearEnemies();
        SetSky(hour, weather);
        TakeCamera();
        Vector3 p = pc.transform.position;
        Place(p - pc.transform.forward * 6f + Vector3.up * 3f, p + Vector3.up, 55f);
        yield return Seconds(2f);            // the sky blends to the new hour and weather
    }

    // Behind and a little to the right of the hero, looking past him at `focus`.
    private void OverShoulder(Vector3 hero, Vector3 focus, float back = 5.6f, float up = 2.6f, float side = 1.3f, float fov = 55f)
    {
        Vector3 fwd = focus - hero; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        Vector3 pos = hero - fwd * back + right * side + Vector3.up * up;
        float g = GroundY(pos);
        if (pos.y < g + 1.2f) pos.y = g + 1.2f;
        Place(pos, Vector3.Lerp(hero, focus, 0.45f) + Vector3.up * 1.1f, fov);
    }

    private static EnemyAI NearestEnemy(Vector3 p)
    {
        EnemyAI best = null;
        float bd = float.MaxValue;
        foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
        {
            if (e == null || e.IsDead) continue;
            float d = (e.transform.position - p).sqrMagnitude;
            if (d < bd) { bd = d; best = e; }
        }
        return best;
    }

    // A moment: the frame is held while it is written, so the version with
    // the interface and the clean one are the same instant.
    private IEnumerator Moment(string name, bool withInterface = true, bool clean = true)
    {
        if (!WantStills) yield break;
        float was = Time.timeScale;
        Time.timeScale = 0f;
        try { yield return StoreShotCapture.Still(name, _cam, withInterface, clean); }
        finally { Time.timeScale = was; }
    }

    // ---- the horde

    private void RaiseHorde(Vector3 centre, int count, float inner, float outer, bool rise)
    {
        var pool = EnemyPrefabs();
        if (pool.Count == 0) throw Skip("the spawner has no enemy prefabs");
        for (int i = 0; i < count; i++)
        {
            // Golden-angle spiral: even all round, never in rings that read as staged.
            float a = i * 137.508f * Mathf.Deg2Rad;
            float r = Mathf.Lerp(inner, outer, Mathf.Sqrt((i + 0.5f) / count));
            Vector3 p = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
            Spawn(pool[i % pool.Count], p, centre, i % 9 == 4, rise);
        }
    }

    private Vector3 _arena;

    private IEnumerator Horde()
    {
        var pc = Hero;
        _arena = FindOpenGround(pc.transform.position, 220f);
        Teleport(pc, _arena, _arena + pc.transform.forward);
        // The Stack counter counts what stands within this radius; the horde
        // is staged a little wider than a real one so the number reads high.
        pc.stackRadius = 13f;

        RaiseHorde(_arena, 32, 3.2f, 11f, false);
        yield return Seconds(2.2f);          // they close in and start swinging

        var target = NearestEnemy(_arena);
        Vector3 focus = target != null ? target.transform.position : _arena + pc.transform.forward * 4f;
        Face(pc, focus);
        OverShoulder(_arena, focus);
        yield return Frames(20);
        Swing(pc, 1);
        yield return Seconds(0.22f);         // the blade at the top of its arc
        yield return Moment("01_horde");
    }

    private IEnumerator HordeClip()
    {
        var pc = Hero;
        if (CountAlive() < 20) RaiseHorde(_arena, 24, 4f, 11f, true);
        float baseYaw = YawOf(pc.transform.forward) + 180f;
        int f = 0, swing = 0;
        yield return Clip("clip_horde", 10f, false, t =>
        {
            f++;
            var pcNow = Hero;
            if (pcNow == null) return;
            Vector3 hero = pcNow.transform.position;
            var e = NearestEnemy(hero);
            if (e != null) Face(pcNow, e.transform.position);
            if (f % 17 == 0) Swing(pcNow, swing++);
            if (f % 30 == 0 && CountAlive() < 18) RaiseHorde(hero, 4, 8f, 11f, true);
            float yaw = baseYaw + Mathf.Lerp(-35f, 35f, Mathf.SmoothStep(0f, 1f, t));
            Place(Orbit(hero, 7f, 3f, yaw), hero + Vector3.up * 1.1f, 55f);
        });
    }

    private IEnumerator LevelUp()
    {
        var lm = Object.FindFirstObjectByType<LevelUpManager>(FindObjectsInactive.Include);
        if (lm == null) throw Skip("no level-up manager in this scene");
        var pc = Hero;
        if (CountAlive() < 12) RaiseHorde(pc.transform.position, 16, 3.5f, 9f, false);
        yield return Seconds(1.5f);
        lm.ShowMenu();
        Quiet();
        yield return Seconds(1.8f);          // unscaled: the cards deal in while the world is held
        yield return StoreShotCapture.Still("09_level_up", _cam, true, false);
        try { CallPrivate(lm, "ResumeGame"); }
        finally { Time.timeScale = 1f; }
        yield return Seconds(0.5f);
    }

    // ---- the boss

    private IEnumerator Boss()
    {
        var pc = Hero;
        ClearEnemies();
        RegionData region = StoreShotPlan.LoadRegion(_session.region);
        GameObject prefab = region != null && region.regionBossPrefabs != null && region.regionBossPrefabs.Length > 0
            ? region.regionBossPrefabs[0] : null;
        if (prefab == null) throw Skip("this region has no boss");

        Vector3 hero = pc.transform.position;
        Vector3 at = Walkable(hero + pc.transform.forward * 8f);
        var boss = Instantiate(prefab, at, Quaternion.LookRotation(Flat(hero - at)));
        var ai = boss.GetComponentInChildren<TutorialBossAI>();
        if (ai != null) { ai.InitializeBoss(1f, 1f); ai.ActivateBoss(); }

        // A few of his own at his flanks: a boss alone in a field is a statue.
        var pool = EnemyPrefabs();
        Vector3 right = Vector3.Cross(Vector3.up, Flat(at - hero));
        for (int i = 0; i < 4 && pool.Count > 0; i++)
            Spawn(pool[i % pool.Count], at + right * (i < 2 ? -1f : 1f) * (3f + (i % 2) * 2.5f) - Flat(at - hero) * 1.5f, hero, false, false);

        yield return Seconds(3f);            // his roar, the health bar
        Vector3 b = boss != null ? boss.transform.position : at;
        Face(pc, b);
        OverShoulder(pc.transform.position, b, 6.5f, 2.2f, 1.6f, 52f);
        yield return Frames(20);
        Swing(pc, 2);
        yield return Seconds(0.24f);
        yield return Moment("05_boss");

        int f = 0, swing = 0;
        float baseYaw = YawOf(Flat(pc.transform.position - b));
        yield return Clip("clip_boss", 8f, false, t =>
        {
            f++;
            var pcNow = Hero;
            if (pcNow == null) return;
            Vector3 h = pcNow.transform.position;
            Vector3 bb = boss != null ? boss.transform.position : at;
            Face(pcNow, bb);
            if (f % 19 == 0) Swing(pcNow, swing++);
            Vector3 mid = Vector3.Lerp(h, bb, 0.4f);
            float yaw = baseYaw + Mathf.Lerp(-25f, 25f, Mathf.SmoothStep(0f, 1f, t));
            Place(Orbit(mid, 9f, 3.2f, yaw), mid + Vector3.up * 1.6f, 52f);
        });
        if (boss != null) Destroy(boss);
        ClearEnemies();
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
    }

    // ---- the totem

    private RegionTotem MainTotem()
    {
        RegionTotem best = null;
        foreach (var t in Object.FindObjectsByType<RegionTotem>(FindObjectsSortMode.None))
            if (t != null && !t.isStandalone) { best = t; break; }
        return best;
    }

    private IEnumerator Totem()
    {
        var totem = MainTotem();
        if (totem == null) throw Skip("this region has no capture totem");
        var pc = Hero;

        Vector3 tp = totem.transform.position;
        Vector3 side = OpenSide(new Bounds(tp, Vector3.one * 16f));
        Vector3 hero = Walkable(tp + side * 14f);
        Teleport(pc, hero, tp);
        yield return Seconds(4f);            // inside the approach ring: the anchors rise and the plate updates

        Vector3 toT = Flat(tp - hero);
        Vector3 right = Vector3.Cross(Vector3.up, toT);
        Vector3 cam = hero - toT * 6.5f + right * 1.8f + Vector3.up * 3.4f;
        Place(cam, tp + Vector3.up * 2.2f, 56f);
        yield return Still("04_totem");
    }

    private IEnumerator TotemClip()
    {
        var pc = Hero;
        CorruptionAnchor anchor = null;
        float bd = float.MaxValue;
        foreach (var a in Object.FindObjectsByType<CorruptionAnchor>(FindObjectsSortMode.None))
        {
            if (a == null) continue;
            float d = (a.transform.position - pc.transform.position).sqrMagnitude;
            if (d < bd) { bd = d; anchor = a; }
        }
        if (anchor == null) throw Skip("no corruption anchors were raised");

        Vector3 ap = anchor.transform.position;
        Vector3 hero = Walkable(ap + Flat(pc.transform.position - ap) * 2.2f);
        Teleport(pc, hero, ap);
        float baseYaw = YawOf(Flat(hero - ap));
        int f = 0, swing = 0;
        yield return Clip("clip_totem", 8f, false, t =>
        {
            f++;
            var pcNow = Hero;
            if (pcNow == null) return;
            if (anchor != null) Face(pcNow, anchor.transform.position);
            if (f % 20 == 0) Swing(pcNow, swing++);
            Vector3 mid = Vector3.Lerp(pcNow.transform.position, ap, 0.4f);
            float yaw = baseYaw + Mathf.Lerp(-30f, 20f, Mathf.SmoothStep(0f, 1f, t));
            Place(Orbit(mid, 7.5f, 3f, yaw), mid + Vector3.up * 1.3f, 55f);
        });
    }

    // ---- the merchant

    private IEnumerator Merchant()
    {
        var events = RegionEventsDirector.Instance;
        var pc = Hero;
        WanderingMerchant m = Object.FindFirstObjectByType<WanderingMerchant>();
        if (m == null && events != null)
        {
            CallPrivate(events, "TrySpawnMerchant", pc.transform.position);
            yield return null;
            m = Object.FindFirstObjectByType<WanderingMerchant>();
        }
        if (m == null) throw Skip("no roadside spot for the merchant in this region");
        Transform npc = GetPrivate<Transform>(m, "_npc");
        if (npc == null) npc = m.transform;

        Vector3 hero = Walkable(npc.position + Flat(npc.forward) * 3f, 3f);
        Teleport(pc, hero, npc.position);
        SetSky(17.2f, WeatherState.Clear);
        yield return Seconds(2f);

        // The trade is a staged conversation with its own two-shot; the game
        // frames it better than a guess would.
        ReleaseCamera();
        if (CallPrivate(m, "Trade", pc) is IEnumerator trade) m.StartCoroutine(trade);
        yield return Until(() => DialogueChoices.IsOpen, 6f);
        if (!DialogueChoices.IsOpen) throw Skip("the trade window did not open");
        Quiet();
        yield return Seconds(2f);
        yield return Still("06_merchant");
        DialogueChoices.Close();
        yield return Seconds(2f);
        TakeCamera();
    }

    // ---- the wagon

    private IEnumerator Wagon()
    {
        var events = RegionEventsDirector.Instance;
        var pc = Hero;
        BrokenWagon wreck = Object.FindFirstObjectByType<BrokenWagon>();
        if (wreck == null && events != null)
        {
            CallPrivate(events, "TrySpawnWreck", pc.transform.position);
            yield return null;
            wreck = Object.FindFirstObjectByType<BrokenWagon>();
        }
        if (wreck == null) throw Skip("no roadside spot for the wagon in this region");

        // The wreck's +x is the ditch; the road, where he stands, is -x.
        Transform w = wreck.transform;
        Vector3 hero = Walkable(w.position - w.right * 3.6f + w.forward * 0.8f, 3f);
        Teleport(pc, hero, w.position);
        SetSky(17.9f, WeatherState.Clear);
        yield return Seconds(2f);

        var set = RegionEventSet.Load();
        var pool = new List<GameObject>();
        if (set != null && set.wagonAmbushPrefabs != null)
            foreach (var p in set.wagonAmbushPrefabs) if (p != null) pool.Add(p);
        if (pool.Count == 0) pool = EnemyPrefabs();
        if (pool.Count == 0) throw Skip("no ambush prefabs");

        Vector3 mid = Vector3.Lerp(hero, w.position, 0.45f);
        float roadYaw = YawOf(-w.right);
        Vector3 camPos = ClearView(mid + Vector3.up * 1.2f, 9.5f, 0.6f, roadYaw + 35f);
        Place(camPos, mid + Vector3.up * 1.3f, 52f);

        Action ambush = () =>
        {
            ClearEnemies();
            for (int i = 0; i < 4; i++)
            {
                float a = (i / 4f) * Mathf.PI * 2f + 0.4f;
                Spawn(pool[i % pool.Count], hero + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 5.5f, hero, i == 0, true);
            }
        };

        ambush();
        yield return Seconds(1.0f);          // half out of the ground
        yield return Moment("07_wagon");

        if (!WantClips) yield break;
        yield return Seconds(1f);
        int f = 0, swing = 0;
        float camYaw = YawOf(Flat(camPos - mid));
        yield return Clip("clip_wagon", 8f, false, t =>
        {
            f++;
            if (f == 1) ambush();
            var pcNow = Hero;
            if (pcNow != null && f > 50)
            {
                var e = NearestEnemy(pcNow.transform.position);
                if (e != null) Face(pcNow, e.transform.position);
                if (f % 18 == 0) Swing(pcNow, swing++);
            }
            float d = Mathf.Lerp(10.5f, 8f, Mathf.SmoothStep(0f, 1f, t));
            Vector3 p = Orbit(mid, d, 1.6f, camYaw + Mathf.Lerp(0f, 12f, t));
            Place(p, mid + Vector3.up * 1.3f, 52f);
        });
        ClearEnemies();
    }

    // ---- landscapes

    private Vector3 _vistaPos, _vistaLook;

    // A high point a third of the way out from the middle of the map, looking
    // back across it: the most land, the furthest horizon.
    private void PickVista()
    {
        Terrain t = Terrain.activeTerrain;
        if (t == null) throw Skip("no terrain");
        Vector3 size = t.terrainData.size, origin = t.transform.position;
        Vector3 centre = origin + new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
        centre.y = TerrainY(centre);

        float best = float.NegativeInfinity;
        for (int i = 0; i < 16; i++)
        {
            float a = i / 16f * Mathf.PI * 2f;
            Vector3 p = centre + new Vector3(Mathf.Cos(a) * size.x, 0f, Mathf.Sin(a) * size.z) * 0.3f;
            p.y = TerrainY(p);
            // Height above the middle, and nothing in the way of the view.
            Vector3 eye = p + Vector3.up * 26f;
            Vector3 look = centre + Vector3.up * 8f;
            bool blocked = Physics.Linecast(eye, Vector3.Lerp(eye, look, 0.35f), ~0, QueryTriggerInteraction.Ignore);
            float score = p.y - centre.y - (blocked ? 1000f : 0f);
            if (score > best) { best = score; _vistaPos = eye; _vistaLook = look; }
        }
    }

    private IEnumerator Vista(string biome, float hour, WeatherState weather)
    {
        ClearEnemies();
        ShowHero(false);
        SetSky(hour, weather);
        PickVista();
        Vector3 dir = Flat(_vistaLook - _vistaPos);
        Place(_vistaPos, Quaternion.Euler(9f, YawOf(dir), 0f), 58f);
        yield return Seconds(2.5f);
        yield return Still("10_vista_" + biome, false, true);

        // A slow drift forward over the land, the horizon held level.
        Vector3 start = _vistaPos, end = _vistaPos + dir * 70f;
        float startYaw = YawOf(dir);
        yield return Clip("clip_flyover_" + biome, 10f, false, t =>
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            Vector3 p = Vector3.Lerp(start, end, e);
            float g = TerrainY(p);
            p.y = Mathf.Max(p.y, g + 18f);
            Quaternion rot = Quaternion.Euler(Mathf.Lerp(10f, 6f, e), startYaw + Mathf.Lerp(-6f, 6f, e), 0f);
            Place(p, rot, 58f);
        });
        ShowHero(true);
    }

    private IEnumerator AutumnSky()
    {
        yield return Vista("autumn", 17.2f, WeatherState.Clear);

        // Afternoon into dusk, and a storm coming in over it.
        ClearEnemies();
        ShowHero(false);
        Vector3 dir = Flat(_vistaLook - _vistaPos);
        float yaw = YawOf(dir);
        SetSky(15.5f, WeatherState.Clear);
        yield return Seconds(1.5f);
        bool storm = false;
        yield return Clip("clip_sky", 12f, false, t =>
        {
            SetHour(Mathf.Lerp(15.5f, 20.2f, t));
            if (!storm && t > 0.6f)
            {
                storm = true;
                var c = Cycle();
                if (c != null) { c.isWeatherLocked = false; c.ForceWeather(WeatherState.Storm); c.isWeatherLocked = true; }
            }
            Place(_vistaPos, Quaternion.Euler(8f, yaw + Mathf.Lerp(-10f, 10f, t), 0f), 58f);
        });
        ShowHero(true);
    }

    // ---- the castle

    private IEnumerator Castle()
    {
        ClearEnemies();
        ShowHero(false);
        Transform castle = null;
        foreach (var sc in Object.FindObjectsByType<SelfContainedLocation>(FindObjectsSortMode.None))
            if (sc != null && sc.name.ToLowerInvariant().Contains("castle")) { castle = sc.transform; break; }
        if (castle == null) throw Skip("no castle in this region");

        Bounds b = RendererBounds(castle);
        FrameBounds(b, 0.72f, 42f, 4f, 28f);
        yield return Seconds(2.5f);
        yield return Still("14_castle", false, true);

        // A slow crane in on it, rising a little so it grows over the lens.
        Vector3 from = FramePosition(b, 0.72f, 42f, 8f, 22f, 1.45f);
        Vector3 to = FramePosition(b, 0.72f, 42f, 3f, 30f, 1.0f);
        Vector3 look = b.center + Vector3.up * b.extents.y * 0.15f;
        yield return Clip("clip_castle", 10f, false, t =>
        {
            Vector3 p = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            float g = GroundY(p);
            if (p.y < g + 2f) p.y = g + 2f;
            Place(p, look, 42f);
        });

        SetSky(7.5f, WeatherState.Precipitation);
        FrameBounds(b, 0.6f, 46f, 6f, -20f);
        yield return Seconds(3f);
        yield return Still("14_castle_dawn", false, true);
    }

    // ================================================================ the shop

    private IEnumerator Shop()
    {
        var shop = Object.FindFirstObjectByType<ShopManager>();
        if (shop == null) throw Skip("no shop in this scene");
        yield return Seconds(2f);
        shop.OpenWeaponCategory(ItemCategory.Sword);
        Quiet();
        yield return Seconds(2f);
        yield return Still("12_shop_weapons", true, false);
        shop.OpenArmorCategory(ArmorCategory.Chest);
        yield return Seconds(2f);
        yield return Still("12_shop_armor", true, false);
    }
}
#endif
