#if UNITY_EDITOR
using System;
using UnityEngine;

// ==== WHAT GETS SHOT, AND WHERE ====
//
// The store set is taken in SESSIONS. A session is one entry into Play Mode
// in one scene: the camp, the map table, a region of a given biome, the
// castle, the shop. Between sessions the editor leaves Play Mode and opens
// the next scene, so every region is generated fresh from its own data —
// exactly as the game does it — instead of being swapped in under a world
// that was built for something else.
//
// Before a session starts, Stage() writes the PlayerPrefs that scene reads
// on its first frame (the camp's buildings, which regions are taken, that the
// tutorials are done, English, 90% interface). The whole save is backed up
// before the first session and put back after the last (StoreShotSaveGuard),
// so none of this stays in the developer's own game.
//
// The shots inside each session are in StoreShotDirector.Shots.cs.
public static class StoreShotPlan
{
    public sealed class Session
    {
        public string id;
        public string title;      // for the menu and the log
        public string scene;      // scene name, as in Build Settings
        public int region;        // Region_N to generate, or 0 for none
        public int seed;          // fixed, so a re-run gives the same map
        public Action stage;      // PlayerPrefs this session needs, written before Play
    }

    public const string SessionKey = "StoreShots.Session";   // the session to run in this Play Mode
    public const string DoneKey = "StoreShots.Done";         // set by the director when a session finished on its own
    public const string ModeKey = "StoreShots.Mode";         // 0 everything, 1 stills, 2 clips
    public const string OutKey = "StoreShots.Out";           // output folder of this run
    public const string RunningKey = "StoreShots.Running";   // a run is in progress (the editor drives the queue)

    public static readonly Session[] All =
    {
        new Session { id = "camp",   title = "Camp — day, evening, notice board, barracks", scene = "CampScene", stage = StageCamp },
        new Session { id = "map",    title = "Kingdom map — region panel, army deployment", scene = "CampScene", stage = StageMap },
        new Session { id = "forest", title = "Forest region — horde, level-up, boss, vista", scene = "GameScene", region = 1,  seed = 41017, stage = StageRegion },
        new Session { id = "winter", title = "Winter region — totem and anchors, snow vista", scene = "GameScene", region = 18, seed = 18233, stage = StageRegion },
        new Session { id = "autumn", title = "Autumn region — merchant, wagon ambush, dusk", scene = "GameScene", region = 9,  seed = 90121, stage = StageRegion },
        new Session { id = "castle", title = "The Throne Room — the castle", scene = "GameScene", region = 24, seed = 24007, stage = StageRegion },
        new Session { id = "shop",   title = "Shop — weapons and armour", scene = "ShopScene", stage = StageShop },
    };

    // ==== TRAILER TAKES ====
    //
    // The launch trailer and the vertical shorts (the storyboard lives with the
    // marketing files). Not part of "Capture everything": a trailer session is
    // long, and is run from its own menu (Store Shots > Trailer takes). The
    // shots of each are in StoreShotDirector.Trailer.cs.
    public const int TrailerMode = 3;

    public static readonly Session[] Trailer =
    {
        new Session { id = "tr_camp",   title = "Trailer: camp — the forge goes up, five levels, dusk", scene = "CampScene", stage = StageCampTrailer },
        new Session { id = "tr_map",    title = "Trailer: kingdom map — armies on the march", scene = "CampScene", stage = StageMap },
        new Session { id = "tr_forest", title = "Trailer: Old Lumberyard — the horde, the Bone Woodsman", scene = "GameScene", region = 1,  seed = 41017, stage = StageRegion },
        new Session { id = "tr_autumn", title = "Trailer: Ironpeak Pass — the Iron Sentinel at dusk", scene = "GameScene", region = 11, seed = 11071, stage = StageRegion },
        new Session { id = "tr_winter", title = "Trailer: Shattered Bridge — totem, ice, the warrior", scene = "GameScene", region = 18, seed = 18233, stage = StageRegion },
        new Session { id = "tr_abyss",  title = "Trailer: Abyssal Descent — the Abyss Herald", scene = "GameScene", region = 21, seed = 21017, stage = StageRegion },
        new Session { id = "tr_castle", title = "Trailer: The Throne Room — the castle, the Pale King", scene = "GameScene", region = 24, seed = 24007, stage = StageRegion },
    };

    public static bool IsTrailer(string id) => id != null && id.StartsWith("tr_");

    public static Session Find(string id)
    {
        foreach (var s in All) if (s.id == id) return s;
        foreach (var s in Trailer) if (s.id == id) return s;
        if (IsArt(id, out int n))
            return new Session { id = id, title = "Region art — Region_" + n, scene = "GameScene", region = n, seed = 7000 + n, stage = StageRegion };
        return null;
    }

    // The map portraits: one session per region, "art_1" … "art_24".
    public const int RegionCount = 24;
    public static string ArtId(int region) => "art_" + region;

    public static bool IsArt(string id, out int region)
    {
        region = 0;
        return id != null && id.StartsWith("art_") && int.TryParse(id.Substring(4), out region) && region >= 1 && region <= RegionCount;
    }

    /// <summary>Everything a session's scene reads before its first frame. Call outside Play Mode.</summary>
    public static void Stage(Session s, int language)
    {
        // The same for every shot: the store set is English unless asked
        // otherwise, at the default interface scale, with nothing on screen
        // that the shipped game would not show a new player.
        PlayerPrefs.SetInt("Settings_Language", language);
        PlayerPrefs.SetFloat("Settings_UIScale", 0.9f);
        PlayerPrefs.SetInt("Settings_ShowFPS", 0);
        PlayerPrefs.SetInt("Settings_TutorialHints", 0);   // no hint cards over the picture
        PlayerPrefs.SetInt("Settings_ScreenShake", 0);     // a shaking frame is a blurred frame, and it jitters a clip
        PlayerPrefs.SetInt("Settings_MotionBlur", 0);
        PlayerPrefs.SetInt("Settings_LowHpVignette", 0);
        PlayerPrefs.SetInt("TutorialCompleted", 1);
        PlayerPrefs.SetInt("StoryIntroPlayed", 1);

        s.stage?.Invoke();
        if (s.region > 0) StageRegionBiome(LoadRegion(s.region));
        PlayerPrefs.Save();
    }

    // ---------------------------------------------------------------- camp

    // A camp a few regions into the game: every building up, the tutorial and
    // Elias's first conversations behind, the helmet quest done (otherwise the
    // shop spotlights its first upgrade), and the guide's first steps ticked.
    private static void StageCamp()
    {
        PlayerPrefs.SetInt("CampTutorialPlayed", 1);
        PlayerPrefs.SetInt("AutoOpenMap", 0);

        Build("ScoutsLodge", 3);
        Build("Forge_01", 4);
        Build("Hunter_01", 3);
        Build("Lumberjack_01", 4);
        Build("Storage_01", 3);
        Build("BarracksBuilding", 3);

        foreach (string k in new[] { "Elias_Intro", "Elias_TableBuilt", "Elias_Helmet", "Elias_WarChest",
                                     "Elias_Lore1", "Elias_Lore2", "Elias_Lore3", "Elias_Lore4",
                                     "Elias_DesertBuilt", "Elias_WinterBuilt" })
            PlayerPrefs.SetInt(k, 1);

        PlayerPrefs.SetInt("HelmetQuest_Active", 0);
        PlayerPrefs.SetInt("HelmetQuest_Done", 1);
        PlayerPrefs.SetInt("MapOpenedOnce", 1);
        PlayerPrefs.SetInt("HasInteractedWithBoard", 1);
        PlayerPrefs.SetInt("ShopFirstPurchase", 1);
        PlayerPrefs.SetInt("MercFirstDeployed", 1);

        // Summer: the camp as it was authored, fireflies at dusk. The hour is
        // set again on the first frame; this only stops the camp opening on
        // whatever the last playtest left it at.
        PlayerPrefs.SetInt("SavedSeason", 0);
        PlayerPrefs.SetFloat("SavedTimer", 0f);
        PlayerPrefs.SetFloat("SavedTimeOfDay", 0.6f);

        // Five regions taken: the map then shows all three states at once,
        // and their neighbours open on their own when the map syncs.
        Conquer(5);
    }

    // The camp for the trailer: the forge not built yet (it goes up on camera,
    // plank by plank, then through its five levels), everything else well on.
    private static void StageCampTrailer()
    {
        StageCamp();
        Build("Forge_01", 0);
        Build("Lumberjack_01", 5);
        Build("Hunter_01", 4);
        Build("Storage_01", 4);
        Build("BarracksBuilding", 4);
        Build("ScoutsLodge", 4);
    }

    private static void StageMap()
    {
        StageCamp();
        PlayerPrefs.SetInt("AutoOpenMap", 1);   // MapTableInteract opens the table 1.5 s after it starts
    }

    private static void Build(string id, int level)
    {
        PlayerPrefs.SetInt("SaveBld_" + id, level);
        PlayerPrefs.DeleteKey("IsUpgrading_" + id);
        PlayerPrefs.DeleteKey("UpgradeFinished_" + id);
    }

    private static void Conquer(int count)
    {
        for (int id = 0; id < 24; id++)
        {
            if (id < count) PlayerPrefs.SetInt("RegionState_" + id, 2);
            else PlayerPrefs.DeleteKey("RegionState_" + id);   // back to the asset's authored default
        }
        PlayerPrefs.SetInt("TotalConqueredRegions", count);
    }

    // ---------------------------------------------------------------- regions

    // What the map's own "attack" button writes before it loads GameScene.
    // The region itself is forced again in the director's boot, which runs
    // before the generator reads it.
    private static void StageRegion()
    {
        PlayerPrefs.SetInt("IsRegionMission", 1);
        PlayerPrefs.SetInt("IsRunActive", 1);
        PlayerPrefs.SetInt("IsContinuing", 0);
        PlayerPrefs.SetInt("CampTutorialPlayed", 1);
    }

    // DayNightCycle reads the biome from here and nowhere else: snow only
    // falls in a Winter region, dust only in a Desert one.
    private static void StageRegionBiome(RegionData region)
    {
        if (region != null) PlayerPrefs.SetInt("RegionBiomeType", (int)region.regionBiome);
    }

    // ---------------------------------------------------------------- shop

    private static void StageShop()
    {
        PlayerPrefs.SetInt("HelmetQuest_Active", 0);
        PlayerPrefs.SetInt("HelmetQuest_Done", 1);
    }

    // ---------------------------------------------------------------- regions on disk

    public static RegionData LoadRegion(int number)
    {
        var byPath = UnityEditor.AssetDatabase.LoadAssetAtPath<RegionData>($"Assets/RegionData/Region_{number}.asset");
        if (byPath != null) return byPath;
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:RegionData"))
        {
            var r = UnityEditor.AssetDatabase.LoadAssetAtPath<RegionData>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            if (r != null && r.regionID == number - 1) return r;
        }
        return null;
    }
}
#endif
