using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tools > Hollow Siege > Store Shots — the whole store set in one click.
//
// "Capture everything" backs up the save, then walks every session in
// StoreShotPlan: writes the state that scene needs, opens it, enters Play
// Mode, and lets StoreShotDirector stage and capture its shots. When the
// director leaves Play Mode the next session starts. At the end the save is
// put back, the scene you had open is reopened and the output folder is
// shown: <project>/StoreShots/<date>_<language>/, with _log.txt listing every
// shot that was taken or skipped and why.
//
// Stopping Play Mode by hand in the middle of a session asks whether to go
// on with the next one or end the run; either way the save is restored.
[InitializeOnLoad]
public static class StoreShotsMenu
{
    private const string Root = "Tools/Hollow Siege/Store Shots/";
    private const string QueueKey = "StoreShots.Queue";
    private const string CurrentKey = "StoreShots.Current";
    private const string ReturnSceneKey = "StoreShots.ReturnScene";
    private const string GameViewKey = "StoreShots.GameViewIndex";
    private const string LanguagePref = "StoreShots.Language";   // EditorPrefs: LocalizationManager.Lang index (0 English … 7 Chinese)

    static StoreShotsMenu()
    {
        EditorApplication.playModeStateChanged -= OnPlayMode;
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    // ---------------------------------------------------------------- menu

    [MenuItem(Root + "Capture everything (stills + clips)", false, 1)]
    private static void CaptureAll() => Begin(AllIds(), 0);

    [MenuItem(Root + "Capture stills only", false, 2)]
    private static void CaptureStills() => Begin(AllIds(), 1);

    [MenuItem(Root + "Capture clips only", false, 3)]
    private static void CaptureClips() => Begin(AllIds(), 2);

    [MenuItem(Root + "One session/Camp (day, evening, board, barracks)", false, 20)]
    private static void OnlyCamp() => Begin(new[] { "camp" }, 0);

    [MenuItem(Root + "One session/Kingdom map and army", false, 21)]
    private static void OnlyMap() => Begin(new[] { "map" }, 0);

    [MenuItem(Root + "One session/Forest: horde, level-up, boss", false, 22)]
    private static void OnlyForest() => Begin(new[] { "forest" }, 0);

    [MenuItem(Root + "One session/Winter: totem and snow", false, 23)]
    private static void OnlyWinter() => Begin(new[] { "winter" }, 0);

    [MenuItem(Root + "One session/Autumn: merchant, wagon, dusk", false, 24)]
    private static void OnlyAutumn() => Begin(new[] { "autumn" }, 0);

    [MenuItem(Root + "One session/The castle", false, 25)]
    private static void OnlyCastle() => Begin(new[] { "castle" }, 0);

    [MenuItem(Root + "One session/Shop", false, 26)]
    private static void OnlyShop() => Begin(new[] { "shop" }, 0);

    // The kingdom map's region portraits: all 24 regions, about a minute each.
    // The pictures land in Assets/GameUI/RegionArt and are put into each
    // region's RegionData when the run ends.
    [MenuItem(Root + "Region art for the map (24 regions)", false, 30)]
    private static void RegionArt()
    {
        var ids = new string[StoreShotPlan.RegionCount];
        for (int i = 0; i < ids.Length; i++) ids[i] = StoreShotPlan.ArtId(i + 1);
        Begin(ids, 1);
    }

    [MenuItem(Root + "Language/English", false, 40)]
    private static void LangEn() => EditorPrefs.SetInt(LanguagePref, 0);
    [MenuItem(Root + "Language/English", true)]
    private static bool LangEnCheck() { Menu.SetChecked(Root + "Language/English", Language == 0); return true; }

    [MenuItem(Root + "Language/Українська", false, 41)]
    private static void LangUk() => EditorPrefs.SetInt(LanguagePref, 1);
    [MenuItem(Root + "Language/Українська", true)]
    private static bool LangUkCheck() { Menu.SetChecked(Root + "Language/Українська", Language == 1); return true; }

    [MenuItem(Root + "Language/Русский", false, 42)]
    private static void LangRu() => EditorPrefs.SetInt(LanguagePref, 2);
    [MenuItem(Root + "Language/Русский", true)]
    private static bool LangRuCheck() { Menu.SetChecked(Root + "Language/Русский", Language == 2); return true; }

    [MenuItem(Root + "Language/Español", false, 43)]
    private static void LangEs() => EditorPrefs.SetInt(LanguagePref, 3);
    [MenuItem(Root + "Language/Español", true)]
    private static bool LangEsCheck() { Menu.SetChecked(Root + "Language/Español", Language == 3); return true; }

    [MenuItem(Root + "Language/Deutsch", false, 44)]
    private static void LangDe() => EditorPrefs.SetInt(LanguagePref, 4);
    [MenuItem(Root + "Language/Deutsch", true)]
    private static bool LangDeCheck() { Menu.SetChecked(Root + "Language/Deutsch", Language == 4); return true; }

    [MenuItem(Root + "Language/Français", false, 45)]
    private static void LangFr() => EditorPrefs.SetInt(LanguagePref, 5);
    [MenuItem(Root + "Language/Français", true)]
    private static bool LangFrCheck() { Menu.SetChecked(Root + "Language/Français", Language == 5); return true; }

    [MenuItem(Root + "Language/Polski", false, 46)]
    private static void LangPl() => EditorPrefs.SetInt(LanguagePref, 6);
    [MenuItem(Root + "Language/Polski", true)]
    private static bool LangPlCheck() { Menu.SetChecked(Root + "Language/Polski", Language == 6); return true; }

    [MenuItem(Root + "Language/简体中文", false, 47)]
    private static void LangZh() => EditorPrefs.SetInt(LanguagePref, 7);
    [MenuItem(Root + "Language/简体中文", true)]
    private static bool LangZhCheck() { Menu.SetChecked(Root + "Language/简体中文", Language == 7); return true; }

    [MenuItem(Root + "Open output folder", false, 60)]
    private static void OpenFolder()
    {
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "StoreShots"));
        Directory.CreateDirectory(root);
        EditorUtility.RevealInFinder(root);
    }

    [MenuItem(Root + "Restore my save from the last backup", false, 61)]
    private static void RestoreMenu()
    {
        if (!StoreShotSaveGuard.HasBackup)
        {
            EditorUtility.DisplayDialog("Store Shots", "There is no backup waiting: the last run already put your save back.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Store Shots",
                $"Put back the save copied at {StoreShotSaveGuard.BackupTime:yyyy-MM-dd HH:mm}?\n\n" +
                "Anything played since then is replaced by that copy.", "Restore", "Cancel")) return;
        bool ok = StoreShotSaveGuard.Restore(out string err);
        EditorUtility.DisplayDialog("Store Shots", ok ? "Your save is back." : "Could not restore: " + err, "OK");
    }

    private static int Language => EditorPrefs.GetInt(LanguagePref, 0);
    // Same order as LocalizationManager.Lang; the tag names the output folder.
    private static readonly string[] LanguageTags = { "en", "uk", "ru", "es", "de", "fr", "pl", "zh" };
    private static string LanguageTag => Language >= 0 && Language < LanguageTags.Length ? LanguageTags[Language] : "en";
    private static string[] AllIds() => StoreShotPlan.All.Select(s => s.id).ToArray();

    // ---------------------------------------------------------------- the run

    private static void Begin(string[] ids, int mode)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Store Shots", "Stop Play Mode first.", "OK");
            return;
        }
        if (!StoreShotSaveGuard.Supported)
        {
            EditorUtility.DisplayDialog("Store Shots", "Backing up the save is implemented for Windows and macOS only, " +
                                        "and nothing is run without a backup.", "OK");
            return;
        }

        int minutes = Mathf.Max(2, ids.Length * 2 + (mode == 1 ? 0 : ids.Length));
        if (!EditorUtility.DisplayDialog("Store Shots",
                $"{ids.Length} session(s), about {minutes} minutes.\n\n" +
                "The editor enters and leaves Play Mode on its own for each scene: the camp, the map, " +
                "regions in three biomes, the castle and the shop. Leave the editor alone while it runs — " +
                "do not click into the Game view. The Game view is set to 1920x1080 for the run.\n\n" +
                "Your save (PlayerPrefs and the achievements file) is copied first and put back at the end.\n\n" +
                "Pictures and clips go to StoreShots/ beside the project.",
                "Start", "Cancel")) return;

        if (StoreShotSaveGuard.HasBackup)
        {
            int pick = EditorUtility.DisplayDialogComplex("Store Shots",
                $"A save backup from an interrupted run ({StoreShotSaveGuard.BackupTime:yyyy-MM-dd HH:mm}) was never put back.\n\n" +
                "If you have not played since then, restore it first. If you have, keep your current save.",
                "Restore it first", "Cancel", "Keep my current save");
            if (pick == 1) return;
            if (pick == 0 && !StoreShotSaveGuard.Restore(out string rerr))
            {
                EditorUtility.DisplayDialog("Store Shots", "Could not restore: " + rerr, "OK");
                return;
            }
            if (pick == 2) StoreShotSaveGuard.Discard();
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!StoreShotSaveGuard.Backup(out string err))
        {
            EditorUtility.DisplayDialog("Store Shots", "Your save could not be backed up, so nothing was run.\n\n" + err, "OK");
            return;
        }

        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "StoreShots",
            DateTime.Now.ToString("yyyy-MM-dd_HH-mm") + "_" + LanguageTag));
        Directory.CreateDirectory(folder);

        SessionState.SetString(StoreShotPlan.OutKey, folder);
        SessionState.SetInt(StoreShotPlan.ModeKey, mode);
        SessionState.SetBool(StoreShotPlan.RunningKey, true);
        SessionState.SetString(QueueKey, string.Join(",", ids));
        SessionState.SetString(ReturnSceneKey, SceneManager.GetActiveScene().path);
        SessionState.SetInt(GameViewKey, GameView.Select1080());

        Next();
    }

    private static void Next()
    {
        var queue = SessionState.GetString(QueueKey, string.Empty)
            .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        StoreShotPlan.Session session = null;
        while (queue.Count > 0 && session == null)
        {
            session = StoreShotPlan.Find(queue[0]);
            queue.RemoveAt(0);
        }
        SessionState.SetString(QueueKey, string.Join(",", queue));
        if (session == null) { Complete(false); return; }

        string scenePath = "Assets/Scenes/" + session.scene + ".unity";
        if (!File.Exists(scenePath))
        {
            Debug.LogWarning("[StoreShots] " + scenePath + " not found; skipping " + session.id);
            EditorApplication.delayCall += Next;
            return;
        }

        StoreShotPlan.Stage(session, Language);
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        SessionState.SetString(CurrentKey, session.id);
        SessionState.EraseString(StoreShotPlan.DoneKey);
        SessionState.SetString(StoreShotPlan.SessionKey, session.id);
        // The trailer recorder arms itself from its own key; it must not film this.
        SessionState.EraseString("Trailer.AutoRecord.Shot");

        Debug.Log("[StoreShots] Session: " + session.title);
        EditorApplication.isPlaying = true;
    }

    private static void OnPlayMode(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        if (!SessionState.GetBool(StoreShotPlan.RunningKey, false)) return;

        string current = SessionState.GetString(CurrentKey, string.Empty);
        string done = SessionState.GetString(StoreShotPlan.DoneKey, string.Empty);
        bool more = SessionState.GetString(QueueKey, string.Empty).Length > 0;

        if (done != current && more)
        {
            // Play Mode was stopped by hand (or the session broke) before it finished.
            bool goOn = EditorUtility.DisplayDialog("Store Shots",
                $"The '{current}' session stopped before it finished.\n\nGo on with the next one?",
                "Next session", "End the run");
            if (!goOn) { EditorApplication.delayCall += () => Complete(true); return; }
        }
        EditorApplication.delayCall += Next;
    }

    private static void Complete(bool stopped)
    {
        SessionState.EraseBool(StoreShotPlan.RunningKey);
        SessionState.EraseString(QueueKey);
        SessionState.EraseString(CurrentKey);
        SessionState.EraseString(StoreShotPlan.SessionKey);

        bool restored = StoreShotSaveGuard.Restore(out string err);
        int art = AssignRegionArt();
        GameView.Select(SessionState.GetInt(GameViewKey, -1));

        string back = SessionState.GetString(ReturnSceneKey, string.Empty);
        if (!string.IsNullOrEmpty(back) && File.Exists(back)) EditorSceneManager.OpenScene(back, OpenSceneMode.Single);

        string folder = SessionState.GetString(StoreShotPlan.OutKey, string.Empty);
        int pngs = 0, mp4s = 0;
        if (Directory.Exists(folder))
        {
            pngs = Directory.GetFiles(folder, "*.png").Length;
            mp4s = Directory.GetFiles(folder, "*.mp4").Length;
            EditorUtility.RevealInFinder(Path.Combine(folder, "_log.txt"));
        }

        EditorUtility.DisplayDialog("Store Shots",
            (stopped ? "Run ended early.\n\n" : "Done.\n\n") +
            $"{pngs} pictures and {mp4s} clips in\n{folder}\n\n" +
            (art > 0 ? $"{art} region portraits put on the kingdom map (Assets/GameUI/RegionArt).\n\n" : "") +
            "_log.txt in that folder lists every shot, and why any were skipped.\n\n" +
            (restored ? "Your save has been put back." : "YOUR SAVE WAS NOT RESTORED: " + err +
                "\nUse Tools > Hollow Siege > Store Shots > Restore my save."),
            "OK");
    }

    // ---------------------------------------------------------------- region art

    // Every Region_N.png the run wrote becomes a sprite and that region's
    // illustration on the map panel. Returns how many were assigned.
    private static int AssignRegionArt()
    {
        const string Dir = "Assets/GameUI/RegionArt";
        if (!Directory.Exists(Dir)) return 0;
        AssetDatabase.Refresh();
        int done = 0;
        for (int n = 1; n <= StoreShotPlan.RegionCount; n++)
        {
            string path = $"{Dir}/Region_{n}.png";
            if (!File.Exists(path)) continue;
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;
            if (imp.textureType != TextureImporterType.Sprite || imp.mipmapEnabled)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.maxTextureSize = 1024;
                imp.SaveAndReimport();
            }
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            var region = StoreShotPlan.LoadRegion(n);
            if (sprite == null || region == null) continue;
            if (region.regionIllustration != sprite)
            {
                region.regionIllustration = sprite;
                EditorUtility.SetDirty(region);
            }
            done++;
        }
        AssetDatabase.SaveAssets();
        return done;
    }

    // ---------------------------------------------------------------- the Game view

    // ==== 1920x1080 FOR THE RUN ====
    //
    // The pictures with the interface are a capture of the Game view, so its
    // size is their size. Unity has no public call for this; the Game view's
    // size list is reached by reflection, and if that ever fails the run goes
    // on with whatever the Game view is (the capture is still trimmed to 16:9).
    private static class GameView
    {
        private static readonly Assembly Ed = typeof(Editor).Assembly;

        public static int Select1080()
        {
            try
            {
                Type sizesType = Ed.GetType("UnityEditor.GameViewSizes");
                Type single = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
                object sizes = single.GetProperty("instance").GetValue(null, null);
                object group = sizesType.GetProperty("currentGroup").GetValue(sizes, null);
                Type groupType = group.GetType();
                int total = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null);
                MethodInfo getSize = groupType.GetMethod("GetGameViewSize");

                int index = -1;
                for (int i = 0; i < total; i++)
                {
                    object s = getSize.Invoke(group, new object[] { i });
                    Type st = s.GetType();
                    int w = (int)st.GetProperty("width").GetValue(s, null);
                    int h = (int)st.GetProperty("height").GetValue(s, null);
                    string kind = st.GetProperty("sizeType").GetValue(s, null).ToString();
                    if (w == 1920 && h == 1080 && kind == "FixedResolution") { index = i; break; }
                }
                if (index < 0)
                {
                    Type sizeType = Ed.GetType("UnityEditor.GameViewSize");
                    Type kindType = Ed.GetType("UnityEditor.GameViewSizeType");
                    object fixedKind = Enum.Parse(kindType, "FixedResolution");
                    object size = Activator.CreateInstance(sizeType, fixedKind, 1920, 1080, "Store Shots 1080p");
                    groupType.GetMethod("AddCustomSize").Invoke(group, new[] { size });
                    index = total;
                }

                EditorWindow view = GameViewWindow();
                int previous = (int)view.GetType().GetProperty("selectedSizeIndex",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(view, null);
                Select(index);
                return previous;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[StoreShots] Could not set the Game view to 1920x1080 (" + e.Message +
                                 "). Set it by hand for the sharpest pictures with the interface.");
                return -1;
            }
        }

        public static void Select(int index)
        {
            if (index < 0) return;
            try
            {
                EditorWindow view = GameViewWindow();
                MethodInfo m = view.GetType().GetMethod("SizeSelectionCallback",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                m.Invoke(view, new object[] { index, null });
            }
            catch (Exception) { }
        }

        private static EditorWindow GameViewWindow()
        {
            Type t = Ed.GetType("UnityEditor.GameView");
            return EditorWindow.GetWindow(t, false, null, false);
        }
    }
}
