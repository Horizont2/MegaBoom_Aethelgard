using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-500)]
public class SettingsApplier : MonoBehaviour
{
    public static SettingsApplier Instance { get; private set; }

    [Tooltip("URP asset whose render scale gets driven by Settings_RenderScale. Auto-resolved if left null.")]
    public UniversalRenderPipelineAsset urpAsset;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;

        // ФІКС: Конвертуємо старі зламані збереження (1%) у нормальні (100%)
        SanitizeLegacyVolumes();

        // First-launch hardware detection — picks a graphics tier and
        // writes the Settings_* prefs BEFORE we apply them, so a fresh
        // install opens at a sane quality level for the player's PC
        // instead of whatever the project shipped as the default.
        GraphicsAutoConfig.EnsureFirstRun();
        MigrateSettings();

        GameObject go = new GameObject("[SettingsApplier]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<SettingsApplier>();
        Instance.ApplyAll();

        // ФІКС: Чекаємо завантаження AudioManager, щоб звук точно застосувався при старті
        Instance.StartCoroutine(Instance.WaitAndApplyVolumes());

        SceneManager.sceneLoaded += Instance.OnSceneLoaded;
        // The generated terrain does not exist yet when GameScene loads; its
        // grass settings have to be applied once the generator hands it over.
        WorldGenerator.OnWorldGenerationComplete += ApplyFoliageDetail;
    }

    // ==== EVERY SCENE BRINGS ITS OWN CAMERA, VOLUME, TERRAIN AND CANVASES ====
    //
    // ApplyAll runs once, from Bootstrap, BEFORE the first scene loads — when
    // there is no camera, no Volume, no terrain and no canvas in existence.
    // Everything that lives in a scene rather than on a global (the post
    // effects on that scene's own profile, the grass on its terrain, its
    // canvases, its fog) was therefore only ever set if the player happened to
    // press Apply while standing in that very scene, and was lost again on the
    // next load. Each scene now gets them as it arrives.
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ApplySceneSettings();

    public void ApplySceneSettings()
    {
        ApplyFoliageDetail();
        ApplyPostFX();
        ApplyVolumetrics();
        ApplyGrading();
        ApplyUIScale();
    }

    // Every Settings_* key the menu owns. MainMenuManager's "new game" wipe
    // keeps exactly these, so starting over never quietly resets the player's
    // mouse sensitivity, subtitles or photosensitivity mode.
    public static readonly string[] IntKeys =
    {
        "Settings_QualityLevel", "Settings_PresetBase", "Settings_AntiAliasing", "Settings_TextureQuality",
        "Settings_ShadowQuality", "Settings_DynamicShadows", "Settings_PostFX", "Settings_Bloom",
        "Settings_AO", "Settings_AOQuality", "Settings_Volumetrics", "Settings_MotionBlur",
        "Settings_DepthOfField", "Settings_FoliageDetail", "Settings_VSync", "Settings_FPSLimit",
        "Settings_FpsCapIndex", "Settings_WindowMode", "Settings_ResolutionIndex", "Settings_RefreshRateIndex",
        "Settings_Monitor", "Settings_MuteWhenUnfocused", "Settings_TutorialHints", "Settings_Colorblind",
        "Settings_AutoConfigured", "Settings_AutoTier", "Settings_Language", "Settings_VoiceLanguage",
        "Settings_Subtitles", "Settings_SubtitleSize", "Settings_SubtitleBg", "Settings_DamagePopups",
        "Settings_ScreenShake", "Settings_HitStop", "Settings_LowHpVignette", "Settings_ShowFPS",
        "Settings_InvertYAxis", "Settings_Difficulty", "Settings_HoldToggleSprint", "Settings_AutoSave",
        "Settings_HighContrast", "Settings_ReduceMotion", "Settings_Photosensitivity", "Settings_ControllerVibration",
        "Settings_Rev",
    };

    public static readonly string[] FloatKeys =
    {
        "Settings_MasterVol", "Settings_MusicVol", "Settings_SFXVol", "Settings_VoiceVol",
        "Settings_UIVol", "Settings_AmbientVol", "Settings_ShadowDistance", "Settings_RenderScale",
        "Settings_FieldOfView", "Settings_Brightness", "Settings_Gamma", "Settings_UIScale",
        "Settings_MouseSensitivity", "Settings_AimAssist",
    };

    // ==== ONE-TIME FIX-UPS FOR VALUES THE BROKEN MENU WROTE ====
    //
    // Revision 2: the old Ultra preset saved Motion Blur ON, but the switch
    // never reached a playable scene, so no one ever actually saw it — it is
    // a value nobody chose. Now that it works, it would suddenly smear every
    // Ultra player's fights. Reset once; anyone who wants it turns it on.
    private const int SettingsRevision = 2;

    private static void MigrateSettings()
    {
        int rev = PlayerPrefs.GetInt("Settings_Rev", 0);
        if (rev >= SettingsRevision) return;
        if (rev < 2) PlayerPrefs.SetInt("Settings_MotionBlur", 0);
        PlayerPrefs.SetInt("Settings_Rev", SettingsRevision);
        PlayerPrefs.Save();
    }

    private static void SanitizeLegacyVolumes()
    {
        string[] volKeys = { "Settings_MasterVol", "Settings_MusicVol", "Settings_SFXVol", "Settings_VoiceVol", "Settings_UIVol", "Settings_AmbientVol" };
        foreach (var key in volKeys)
        {
            if (PlayerPrefs.HasKey(key))
            {
                float val = PlayerPrefs.GetFloat(key);
                // Якщо збережене значення <= 1 (це залишилося від старого багу 0-1)
                if (val > 0f && val <= 1.0f)
                {
                    PlayerPrefs.SetFloat(key, val * 100f); // Перетворюємо на шкалу 0-100
                }
            }
        }
        PlayerPrefs.Save();
    }

    private System.Collections.IEnumerator WaitAndApplyVolumes()
    {
        while (AudioManager.Instance == null) yield return null;
        ApplyVolumes();
    }

    public void ApplyAll()
    {
        // Quality level FIRST: switching it swaps the whole pipeline asset and
        // resets every per-level value — vSyncCount, lodBias, shadow distance —
        // to what that level was authored with. Anything applied before it
        // would be silently undone the moment the level changed.
        ApplyQualityLevel();
        ApplyResolution();
        ApplyMonitor();
        ApplyFpsCap();
        ApplyVSync();
        ApplyAntiAliasing();
        ApplyTextureQuality();
        ApplyShadowQuality();
        ApplyShadowDistance();
        ApplyFoliageDetail();
        ApplyRenderScale();
        ApplyPostFX();          // master switch; re-runs the three below
        ApplyAmbientOcclusion();
        ApplyVolumetrics();
        ApplyGrading();
        ApplyUIScale();
        // Гучність тепер викликається з корутини
    }

    // ============================================================
    // VIDEO
    // ============================================================

    public static void ApplyResolution()
    {
        int widthIndex = PlayerPrefs.GetInt("Settings_ResolutionIndex", -1);
        // ==== BORDERLESS BY DEFAULT, AND THIS IS THE ALT-TAB CRASH ====
        //
        // The default here was 0, which is ExclusiveFullScreen — the one mode
        // where alt-tab forces a REAL display mode change and a D3D device
        // reset. Every new player started in it. Add the Steam overlay, which
        // hooks the same device, and that reset is the best-documented native
        // crash family on Windows; when it does not crash it still gives the
        // long black flicker people complain about.
        //
        // Player Settings already prefers a borderless window (fullscreenMode
        // is 1 there). This line was quietly overriding it on first launch.
        // FullScreenWindow costs nothing measurable on Windows 10 and 11 —
        // the compositor flips it like an exclusive surface — and alt-tab
        // becomes a focus change rather than a mode change.
        //
        // Exclusive stays available for anyone who wants it; it is just no
        // longer what a player gets without asking.
        int mode = PlayerPrefs.GetInt("Settings_WindowMode", 1);
        int rrIdx = PlayerPrefs.GetInt("Settings_RefreshRateIndex", -1);

        Resolution[] all = Screen.resolutions;
        int width = Screen.width;
        int height = Screen.height;
        if (widthIndex >= 0)
        {
            var list = new System.Collections.Generic.List<(int, int)>();
            var seen = new System.Collections.Generic.HashSet<(int, int)>();
            foreach (var r in all) if (seen.Add((r.width, r.height))) list.Add((r.width, r.height));
            if (widthIndex < list.Count) { width = list[widthIndex].Item1; height = list[widthIndex].Item2; }
        }

        // No rate picked yet means "whatever the monitor runs at", not 60: a
        // 144 Hz player in exclusive fullscreen was being dropped to 60 Hz by a
        // setting they had never touched.
        int refresh = Mathf.Max(1, (int)System.Math.Round(Screen.currentResolution.refreshRateRatio.value));
        var rates = new System.Collections.Generic.HashSet<int>();
        foreach (var r in all) rates.Add((int)System.Math.Round(r.refreshRateRatio.value));
        var rateList = new System.Collections.Generic.List<int>(rates);
        rateList.Sort();
        if (rrIdx >= 0 && rrIdx < rateList.Count) refresh = rateList[rrIdx];

        FullScreenMode fsMode = mode switch
        {
            0 => FullScreenMode.ExclusiveFullScreen,
            1 => FullScreenMode.FullScreenWindow,
            _ => FullScreenMode.Windowed,
        };

        // Already there: do nothing. ApplyAll now runs whenever the settings
        // panel closes, and a SetResolution to the mode the window is already
        // in still costs a swap-chain rebuild — a visible black flash in
        // exclusive fullscreen for a change nobody asked for.
        bool sameRate = fsMode != FullScreenMode.ExclusiveFullScreen ||
                        Mathf.Abs((float)Screen.currentResolution.refreshRateRatio.value - refresh) < 0.6f;
        if (Screen.width == width && Screen.height == height && Screen.fullScreenMode == fsMode && sameRate)
            return;
#if UNITY_2022_2_OR_NEWER
        Screen.SetResolution(width, height, fsMode, new RefreshRate { numerator = (uint)refresh, denominator = 1 });
#else
        Screen.SetResolution(width, height, fsMode, refresh);
#endif
    }

    // ==== "MONITOR" SWITCHED ON A SECOND RENDER TARGET INSTEAD OF MOVING ====
    //
    // Display.Activate is Unity's multi-display API: it opens an extra output
    // for a camera whose targetDisplay points at it. No camera here does, so
    // picking "Display 2" lit up an empty black screen at best and moved
    // nothing. Moving the game's own window is Screen.MoveMainWindowTo, and the
    // list it takes comes from Screen.GetDisplayLayout — which is also what the
    // dropdown lists now, so an index means the same monitor on both sides.
    public static void ApplyMonitor()
    {
        if (Application.isEditor) return;          // the editor's Game view is not a window to move
        if (!PlayerPrefs.HasKey("Settings_Monitor")) return;   // never chosen: stay where Windows opened us

        var layout = new System.Collections.Generic.List<DisplayInfo>();
        Screen.GetDisplayLayout(layout);
        int idx = PlayerPrefs.GetInt("Settings_Monitor", 0);
        if (idx < 0 || idx >= layout.Count) return;  // that monitor is unplugged today

        DisplayInfo target = layout[idx];
        if (Screen.mainWindowDisplayInfo.Equals(target)) return;

        Vector2Int pos = Vector2Int.zero;
        if (Screen.fullScreenMode == FullScreenMode.Windowed)
            pos = new Vector2Int(Mathf.Max(0, (target.width - Screen.width) / 2),
                                 Mathf.Max(0, (target.height - Screen.height) / 2));
        Screen.MoveMainWindowTo(target, pos);
    }

    // Index of the monitor the window is on right now, in GetDisplayLayout
    // order — what the dropdown should show before the player has chosen.
    public static int CurrentMonitorIndex()
    {
        var layout = new System.Collections.Generic.List<DisplayInfo>();
        Screen.GetDisplayLayout(layout);
        DisplayInfo here = Screen.mainWindowDisplayInfo;
        for (int i = 0; i < layout.Count; i++) if (layout[i].Equals(here)) return i;
        return 0;
    }

    // ==== VSYNC WAS SWITCHED OFF BY EVERY OTHER FRAME-RATE CALL ====
    //
    // The cap wrote vSyncCount = 0 on both of its branches, and the cap was
    // re-applied on its own toggle, its own dropdown, on closing the settings
    // and on every GlobalHUD start. So VSync stayed on for exactly as long as
    // it took any of those to run. The cap now owns only targetFrameRate and
    // VSync owns vSyncCount. With VSync on, Unity ignores targetFrameRate on
    // desktop by design, so the two never fight.
    public static void ApplyFpsCap()
    {
        // Default OFF (uncapped), like most AAA PC games — the player opts INTO a
        // cap. Auto-capping to 60 on first launch felt like the game was throttled.
        bool limited = PlayerPrefs.GetInt("Settings_FPSLimit", 0) == 1;
        if (!limited)
        {
            Application.targetFrameRate = -1;
            return;
        }
        int idx = PlayerPrefs.GetInt("Settings_FpsCapIndex", 2);
        int[] caps = { -1, 30, 60, 90, 120, 144, 240 };
        if (idx < 0 || idx >= caps.Length) idx = 2;
        Application.targetFrameRate = caps[idx];
    }

    public static void ApplyVSync()
    {
        QualitySettings.vSyncCount = PlayerPrefs.GetInt("Settings_VSync", 0) == 1 ? 1 : 0;
    }

    // ============================================================
    // GRAPHICS
    // ============================================================

    // ==== THE PRESET AND THE UNITY QUALITY LEVEL ARE NOT THE SAME NUMBER ====
    //
    // Settings_QualityLevel holds the menu's PRESET: 0 Low, 1 Medium, 2 High,
    // 3 Ultra, 4 Custom. The project has only two Unity quality levels —
    // Performance (the light pipeline asset) and Ultra — so Low runs on
    // Performance and every other preset on Ultra, with the individual
    // settings below doing the rest. That is the mapping the old Clamp
    // produced by accident; it is written down now.
    public const int PresetLow = 0, PresetUltra = 3, PresetCustom = 4;

    public static void ApplyQualityLevel()
    {
        int preset = PlayerPrefs.GetInt("Settings_QualityLevel", PresetUltra);
        int level = preset <= PresetLow ? 0 : QualitySettings.names.Length - 1;
        // Only on a real change: SetQualityLevel re-applies the level's own
        // lodBias, shadows and vSync even when the level is the same one.
        if (QualitySettings.GetQualityLevel() != level)
            QualitySettings.SetQualityLevel(level, true);
    }

    // The detail tier (grass distance, LOD bias, clutter culling) follows the
    // preset. Custom keeps the tier of the preset it was tuned from — the old
    // read clamped Custom's 4 to 3, so touching one shadow option on Low
    // quietly put the grass and draw distances on Ultra.
    public static int DetailTier
    {
        get
        {
            if (PlayerPrefs.HasKey("Settings_FoliageDetail"))
                return Mathf.Clamp(PlayerPrefs.GetInt("Settings_FoliageDetail"), 0, 3);
            int preset = PlayerPrefs.GetInt("Settings_QualityLevel", PresetUltra);
            if (preset >= PresetLow && preset <= PresetUltra) return preset;
            return Mathf.Clamp(PlayerPrefs.GetInt("Settings_PresetBase", PresetUltra), 0, 3);
        }
    }

    // ==== URP DOES NOT READ QualitySettings ====
    //
    // Every graphics option below used to write QualitySettings.antiAliasing,
    // .shadows, .shadowResolution and .shadowDistance. Under the Universal
    // pipeline none of those are read: MSAA, shadow distance, cascade count and
    // shadowmap resolution all live on the UniversalRenderPipelineAsset, and
    // ambient occlusion is a renderer feature. So every graphics slider in the
    // menu moved a number that nothing rendered from — the player could not
    // lower quality at all, which is why the only way to gain frames was to
    // degrade the top preset for everyone.
    //
    // They write the pipeline asset now. Ultra stays as rich as it was
    // authored; a player on weaker hardware finally has somewhere to go.
    private static UniversalRenderPipelineAsset Pipe =>
        UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

    public static void ApplyAntiAliasing()
    {
        int aa = PlayerPrefs.GetInt("Settings_AntiAliasing", 1);
        var p = Pipe;
        if (p != null) p.msaaSampleCount = aa switch { 0 => 1, 1 => 2, 2 => 4, _ => 8 };
        // Kept in step for anything still reading the legacy value.
        QualitySettings.antiAliasing = aa switch { 0 => 0, 1 => 2, 2 => 4, _ => 8 };
    }

    public static void ApplyTextureQuality()
    {
        // Default 3 = full-resolution textures (mipmap limit 0). AAA titles
        // ship full-res textures on by default; the auto-config tier lowers
        // this on weaker hardware.
        int q = PlayerPrefs.GetInt("Settings_TextureQuality", 3);
        QualitySettings.globalTextureMipmapLimit = Mathf.Clamp(3 - q, 0, 3);
    }

    public static void ApplyShadowQuality()
    {
        int q = PlayerPrefs.GetInt("Settings_ShadowQuality", 3);

        // ==== "DYNAMIC SHADOWS" WAS A TOGGLE THAT REMEMBERED ITSELF ====
        //
        // Settings_DynamicShadows was written and read by SettingsUI and by
        // nothing else in the project: the switch moved, the value was saved,
        // and no shadow was ever cast differently because of it.
        //
        // It is the master for the whole shadow group now. Off means quality 0,
        // which ApplyShadowDistance already turns into a shadow distance of zero
        // — the one route to "no shadows" that this URP version actually lets a
        // script take, since supportsMainLightShadows is read-only.
        if (PlayerPrefs.GetInt("Settings_DynamicShadows", 1) == 0) q = 0;

        _shadowQuality = q;

        var p = Pipe;
        if (p != null)
        {
            // supportsMainLightShadows and supportsAdditionalLightShadows are
            // read-only on the asset — they are authored, not driven. Turning
            // shadows OFF is done by taking the distance to zero in
            // ApplyShadowDistance, which reaches the same result through a
            // property that can actually be written.
            // Only properties verified to have a setter. additionalLights-
            // ShadowmapResolution is deliberately left alone: it is the same
            // family as the two read-only ones above and not worth a second
            // compile error to find out.
            p.mainLightShadowmapResolution = q switch { 0 => 512, 1 => 512, 2 => 1024, _ => 2048 };

            // ==== THE FOURTH CASCADE PAID FOR ALMOST NOTHING ====
            //
            // A cascade is a full re-render of every shadow caster inside the
            // shadow distance — four cascades means the region's trees, rocks
            // and buildings are drawn into the shadow map FOUR TIMES a frame,
            // on top of being drawn for the camera.
            //
            // URP packs three and four cascades into the same 2x2 atlas, so
            // both give a near cascade of identical resolution: the fourth buys
            // only a slightly finer split at the far end of 100 metres, where
            // the shadows are a few pixels across. Dropping to three removes a
            // quarter of the entire shadow pass and takes almost nothing off
            // what Ultra looks like.
            p.shadowCascadeCount = q switch { 0 => 1, 1 => 1, 2 => 2, _ => 3 };

            // Soft-shadow filtering tier: High only above Medium. The field is
            // private on the asset, so it goes through the same soft-failing
            // reflection the SSAO feature uses — if a URP version renames it,
            // nothing breaks, the tier simply stays where it was authored.
            SetMember(p, "m_SoftShadowQuality", q switch { 0 => 0, 1 => 0, 2 => 1, _ => 2 });
        }

        QualitySettings.shadows = q switch
        {
            0 => UnityEngine.ShadowQuality.Disable,
            1 => UnityEngine.ShadowQuality.HardOnly,
            _ => UnityEngine.ShadowQuality.All,
        };

        // The distance depends on the quality tier, so re-apply it whenever the
        // tier moves rather than only when the slider does.
        ApplyShadowDistance();
    }

    private static int _shadowQuality = -1;

    public static void ApplyShadowDistance()
    {
        // 100m default matches the authored Ultra asset. The slider can take it
        // down to 30 on weaker hardware, which is where the real saving is:
        // every caster inside the distance is redrawn once PER CASCADE.
        float d = PlayerPrefs.GetFloat("Settings_ShadowDistance", 100f);

        // Shadow quality 0 means OFF, and zero distance is how that is
        // expressed through a writable property: nothing is inside the range,
        // so no caster is drawn into the map at all.
        int q = _shadowQuality >= 0 ? _shadowQuality : PlayerPrefs.GetInt("Settings_ShadowQuality", 3);
        if (q == 0) d = 0f;

        var p = Pipe;
        if (p != null) p.shadowDistance = d;
        QualitySettings.shadowDistance = d;
    }

    // ==== GRASS IS THE BIGGEST DIAL ON THIS MAP ====
    //
    // Terrain detail is drawn per frame within detailObjectDistance, and this
    // map is meadow from edge to edge. Density is baked during generation and
    // cannot change without regenerating, but BOTH of the runtime dials can —
    // and they are what a quality preset should be moving, rather than the
    // richness of the top preset.
    public static void ApplyFoliageDetail()
    {
        // ==== A LEVER THE PLAYER COULD NOT REACH ====
        //
        // Settings_FoliageDetail is read here, and now by CameraCulling too, but
        // a search of the whole project finds NOTHING that writes it — the
        // settings screen has no control bound to it. So the grass density, the
        // detail draw distance, the LOD bias and the clutter cull distance were
        // all pinned at the Ultra default and no preset could move them, which
        // is a large part of why lowering quality gained so little.
        //
        // Until a control exists for it, it follows the overall quality level,
        // which the player CAN move. An explicit value still wins if one is ever
        // written, so adding the slider later needs no change here.
        int q = DetailTier;
        float dist    = q switch { 0 => 25f,  1 => 40f,  2 => 60f,  _ => 80f };
        float density = q switch { 0 => 0.35f, 1 => 0.55f, 2 => 0.7f, _ => 0.8f };

        // ==== ULTRA IS WHATEVER THE SCENE WAS AUTHORED WITH ====
        //
        // Until now this never reached a terrain at all (see ApplySceneSettings:
        // there was none when it ran). Now that it does, writing the table's
        // numbers straight in would CUT grass on Ultra wherever a scene was
        // authored richer than the table — Lvl_1 has density 1.0, the table
        // says 0.8. So each terrain's own values are remembered the first time
        // it is seen: Ultra keeps them untouched, and the lower presets can only
        // take away from them, never add.
        PurgeDestroyed(s_authoredDetail);
        foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (t == null) continue;
            if (!s_authoredDetail.TryGetValue(t, out Vector2 authored))
            {
                authored = new Vector2(t.detailObjectDistance, t.detailObjectDensity);
                s_authoredDetail[t] = authored;
            }
            bool ultra = q >= 3;
            t.detailObjectDistance = ultra ? authored.x : Mathf.Min(authored.x, dist);
            t.detailObjectDensity  = ultra ? authored.y : Mathf.Min(authored.y, density);
        }

        // ==== THE BUSHES WERE ON THEIR LOWEST LOD AT WALKING DISTANCE ====
        //
        // Bush01's LOD chain switches at screenRelativeHeight 0.16 / 0.08 / 0.03
        // / 0.015. For a bush about a metre tall at 75 degrees of FOV, 0.16 of
        // screen height is roughly four metres — so the full-detail mesh was only
        // ever visible if the player was practically standing in the shrub, and
        // by ten metres it was already two levels down. That is what "bad LODs
        // even when the player is close" is.
        //
        // lodBias scales every threshold at once, which is the right dial: it
        // costs nothing to author and it moves the whole chain outward together.
        // It was also backwards in the presets — Performance carried 2 and Ultra
        // carried 1, so the cheap preset was drawing MORE detail than the
        // expensive one. Ultra now holds the good mesh out to roughly sixteen
        // metres on a bush and proportionally further on a tree.
        //
        // ApplyQualityLevel runs before this in ApplyAll and SetQualityLevel
        // resets lodBias to the preset value, so this must stay downstream of it.
        QualitySettings.lodBias = q switch { 0 => 1f, 1 => 1.8f, 2 => 2.8f, _ => 4f };

        // Per-layer cull distance for small ground clutter. See CameraCulling:
        // the component was in no scene at all, so the Nature layer the generator
        // fills with rocks, logs and water plants was rendering to the camera's
        // 900m far plane. Ultra gets a generous 400m and is unchanged in what it
        // draws; the lower presets are where this actually saves anything.
        var cam = Camera.main;
        if (cam != null)
        {
            var cc = cam.GetComponent<CameraCulling>();
            if (cc == null) cc = cam.gameObject.AddComponent<CameraCulling>();
            cc.ApplyFromSettings();
        }

        // The object switch-off distance follows the same tier, but read it
        // only in its Start — a preset change waited for the next scene.
        if (DistanceOptimizer.Instance != null) DistanceOptimizer.Instance.ApplyFromSettings();
    }

    private static readonly System.Collections.Generic.Dictionary<Terrain, Vector2> s_authoredDetail =
        new System.Collections.Generic.Dictionary<Terrain, Vector2>();

    // Destroyed Unity objects compare equal to null but stay in a dictionary
    // as keys; drop them so a long session does not hold every scene's
    // terrains and canvases forever.
    private static readonly System.Collections.Generic.List<Object> s_purge = new System.Collections.Generic.List<Object>();
    private static void PurgeDestroyed<TKey, TValue>(System.Collections.Generic.Dictionary<TKey, TValue> map) where TKey : Object
    {
        s_purge.Clear();
        foreach (var k in map.Keys) if (k == null) s_purge.Add(k);
        foreach (var k in s_purge) map.Remove((TKey)k);
        s_purge.Clear();
    }

    public static void ApplyRenderScale()
    {
        float rs = Mathf.Clamp(PlayerPrefs.GetFloat("Settings_RenderScale", 1f), 0.5f, 2f);
        var asset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (asset != null) asset.renderScale = rs;
    }

    // ==== FIVE SWITCHES THAT MOVED A NUMBER NOTHING READ ====
    //
    // Bloom, motion blur, depth of field, AO and volumetrics each wrote a
    // shader global — _Settings_Bloom and friends. A search across every
    // .shader, .shadergraph, .hlsl, .cginc and .cs in the project finds NO
    // reader for any of the five. So all five were cosmetic switches: the
    // toggle moved, the value was saved and reloaded, and the picture did not
    // change.
    //
    // Post-processing in URP lives on a Volume Profile, and this project has
    // one — Settings/SampleSceneProfile, which GameScene's volume uses and which
    // carries real Bloom, MotionBlur, DepthOfField and Vignette overrides. That
    // is what the switches have to reach.
    //
    // Toggling `active` on an override is the correct lever: an inactive
    // override is skipped by the stack entirely, so the effect costs nothing
    // rather than running at zero intensity.
    //
    // The profile is a shared ASSET, so these writes persist into the project
    // in the editor. That is the same bargain SettingsApplier already makes with
    // the URP asset for MSAA and shadows, and it is why every one of these is
    // written on every ApplyAll rather than only on change — whatever the last
    // session left behind is corrected at startup.
    // ==== THE SWITCHES REACHED ONLY THE FIRST SCENE'S PROFILE ====
    //
    // The profile used to be found once and cached in a static for the rest
    // of the session. Every scene here has its OWN profile — the menu, the
    // camp, the shop, the tutorial and the region each point at a different
    // asset — so after the first lookup every toggle went on editing the menu's
    // profile while the player stood in a region whose bloom it never touched.
    // Looked up fresh now, across every volume in the loaded scenes.
    private static readonly System.Collections.Generic.List<VolumeProfile> s_profiles =
        new System.Collections.Generic.List<VolumeProfile>();

    private static System.Collections.Generic.List<VolumeProfile> SceneProfiles()
    {
        s_profiles.Clear();
        foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (v == null || v == s_gradingVolume) continue;
            // Never touch v.profile unless it already exists: reading it makes
            // a private copy and detaches the volume from its asset.
            VolumeProfile p = v.HasInstantiatedProfile() ? v.profile : v.sharedProfile;
            if (p != null && !s_profiles.Contains(p)) s_profiles.Add(p);
        }
        return s_profiles;
    }

    // Trailer scenes are authored shots: their own post stack and fog, driven
    // by their own directors (TrailerCinematicPolish, TrailerDoFFocus). Now
    // that settings reach every scene as it loads, they would otherwise switch
    // a trailer's bloom, blur and fog to match the player's preset mid-shot.
    private static bool InCinematicScene
    {
        get
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).name.IndexOf("Trailer", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }
    }

    private static void SetOverrideActive<T>(bool on) where T : VolumeComponent
    {
        if (InCinematicScene) return;
        foreach (var prof in SceneProfiles())
            if (prof.TryGet(out T comp) && comp != null) comp.active = on;
    }

    public static void ApplyMotionBlur()
    {
        bool on = PlayerPrefs.GetInt("Settings_MotionBlur", 0) == 1 && PostFXAllowed;
        Shader.SetGlobalFloat("_Settings_MotionBlur", on ? 1 : 0);
        SetOverrideActive<UnityEngine.Rendering.Universal.MotionBlur>(on);
    }

    // ==== DEPTH OF FIELD BELONGS TO THE PAUSE SCREEN ====
    //
    // No playable scene's profile has a Depth of Field override, and the
    // project default has it Off — the only DoF in the game is the blur
    // GlobalHUD switches on behind the pause menu and the shop. Driving it from
    // here would fight that (closing the settings from the pause menu turned
    // the pause blur off under it), so the setting no longer touches it and
    // the menu hides the row.
    public static void ApplyDepthOfField() { }

    public static void ApplyBloom()
    {
        bool on = PlayerPrefs.GetInt("Settings_Bloom", 1) == 1 && PostFXAllowed;
        Shader.SetGlobalFloat("_Settings_Bloom", on ? 1 : 0);
        SetOverrideActive<UnityEngine.Rendering.Universal.Bloom>(on);
    }

    // ==== THE MASTER POST-FX SWITCH WAS PURE UI STATE ====
    //
    // Settings_PostFX was written and read by SettingsUI and by nothing else in
    // the project — the toggle remembered its own position and meant nothing.
    // It is the master now: off, and every post effect above is skipped
    // regardless of its own switch, which is what a player turning post
    // processing off is asking for.
    private static bool PostFXAllowed => PlayerPrefs.GetInt("Settings_PostFX", 1) == 1;

    public static void ApplyPostFX()
    {
        bool on = PostFXAllowed;
        // Vignette and colour grading are cheap and are part of the look rather
        // than an effect the player is choosing, so they follow the master
        // switch only.
        SetOverrideActive<UnityEngine.Rendering.Universal.Vignette>(on);
        // Re-run the individual ones so turning the master back on restores
        // exactly what the player had chosen underneath it.
        ApplyBloom();
        ApplyMotionBlur();
        ApplyDepthOfField();
    }
    // ==== THE AO SLIDER MOVED A SHADER GLOBAL NOTHING READ THE COST OF ====
    //
    // Screen-space ambient occlusion in URP is a RENDERER FEATURE, not a quality
    // setting and not a shader keyword. Writing _Settings_AO tells the shaders
    // something, but the feature keeps running at exactly the cost it was
    // authored at whatever the player picks — and it is authored expensively:
    // full resolution (Downsample 0) with the high-quality bilateral blur
    // (BlurQuality 0), which is several full-screen passes every frame.
    //
    // Worse, Source is Depth with AfterOpaque off, so URP must produce AO BEFORE
    // opaques are lit and enqueues a depth prepass — every opaque renderer in
    // the scene is submitted a second time. So the Performance preset has been
    // paying Ultra's AO bill in full, twice over.
    //
    // Ultra keeps exactly what is authored. Only the lower presets move.
    public static void ApplyAmbientOcclusion()
    {
        // Settings_AO has always been an on/off and existing saves hold 0 or 1;
        // reinterpreting it as a 0..3 scale would silently demote everyone who
        // had AO on to the lowest tier. The quality lives in its own key.
        bool on = PlayerPrefs.GetInt("Settings_AO", 1) == 1;
        int q = on ? Mathf.Clamp(PlayerPrefs.GetInt("Settings_AOQuality", 3), 1, 3) : 0;
        Shader.SetGlobalFloat("_Settings_AO", on ? 1 : 0);

        var feature = FindRendererFeature("ScreenSpaceAmbientOcclusion");
        if (feature == null) return;

        // Off entirely at the bottom — which also removes the depth prepass,
        // since nothing else in this renderer asks for it.
        SetFeatureActive(feature, q > 0);
        if (q <= 0) return;

        // The two knobs worth moving, reached by reflection because URP does not
        // expose the settings object publicly and hard-referencing its internal
        // type would break on a package upgrade.
        var settings = feature.GetType()
            .GetField("m_Settings", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.GetValue(feature);
        if (settings == null) return;

        SetMember(settings, "Downsample", q < 3);          // Ultra full-res, everything else half
        SetMember(settings, "BlurQuality", q <= 1 ? 2 : 0); // Low blur at the bottom, high above
    }

    private static ScriptableRendererFeature FindRendererFeature(string nameContains)
    {
        var pipe = Pipe;
        if (pipe == null) return null;
        // rendererDataList is internal; the public indexer is scriptableRenderer,
        // which does not expose the features. Reflection is the supported-enough
        // route and it fails softly.
        var f = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (f?.GetValue(pipe) is not ScriptableRendererData[] datas) return null;
        foreach (var d in datas)
        {
            if (d == null) continue;
            foreach (var feat in d.rendererFeatures)
                if (feat != null && feat.GetType().Name.Contains(nameContains)) return feat;
        }
        return null;
    }

    private static void SetFeatureActive(ScriptableRendererFeature feature, bool on)
    {
        if (feature == null || feature.isActive == on) return;
        feature.SetActive(on);
    }

    private static void SetMember(object target, string name, object value)
    {
        var t = target.GetType();
        var fi = t.GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public
                                | System.Reflection.BindingFlags.NonPublic);
        if (fi != null) { fi.SetValue(target, Coerce(value, fi.FieldType)); return; }
        var pi = t.GetProperty(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public
                                   | System.Reflection.BindingFlags.NonPublic);
        if (pi != null && pi.CanWrite) pi.SetValue(target, Coerce(value, pi.PropertyType));
    }

    // Convert.ChangeType THROWS on an enum target, and several of the members
    // worth reaching this way (soft-shadow tier, SSAO quality) are enums. Ask
    // for the enum explicitly and let everything else take the old path.
    private static object Coerce(object value, System.Type targetType)
    {
        if (targetType.IsEnum) return System.Enum.ToObject(targetType, System.Convert.ToInt32(value));
        return System.Convert.ChangeType(value, targetType);
    }
    // ==== VOLUMETRICS WAS A SHADER GLOBAL NO SHADER READS ====
    //
    // The toggle wrote _Settings_Volumetrics and nothing in the project reads
    // it, so the fog drew whatever the switch said. The fog is Pure Volumetric
    // Fog, a component on the main camera that hooks its own rendering in
    // OnEnable and releases every texture it baked in OnDisable — so enabling
    // and disabling the component IS the switch, and off costs nothing at all.
    //
    // Reached by type name, like FogTerrainSync does, so this file still
    // compiles for anyone who removes the package.
    public static void ApplyVolumetrics()
    {
        if (InCinematicScene) return;
        bool on = PlayerPrefs.GetInt("Settings_Volumetrics", 1) == 1;
        System.Type t = System.Type.GetType("BKPureNature.PureVolumetricFog, BKPureNature.PureVolumetricFog");
        if (t == null) return;
        foreach (var found in Object.FindObjectsByType(t, FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (found is Behaviour b && b != null && b.enabled != on) b.enabled = on;
    }

    // ============================================================
    // CAMERA
    // ============================================================

    // ==== THE FOV SLIDER WAS OVERWRITTEN SIXTY TIMES A SECOND ====
    //
    // ApplyFOV set Camera.main.fieldOfView once; CameraFollow then lerped the
    // same property towards its own idle / run / combat targets on every
    // frame, so the slider's value lasted until the next LateUpdate. The
    // setting is now the BASE that CameraFollow builds on: idle sits at it, and
    // running and combat widen from it by the same few degrees as they always
    // did.
    //
    // A new key, because the old one cannot be trusted: Settings_FOV was
    // seeded with 75 on first launch and re-written by every close of the
    // settings panel, so every install holds a 75 nobody chose — while the
    // game has always actually played at the 60 every scene is authored with.
    // Reading it would have widened everyone's camera by fifteen degrees.
    public const float DefaultFieldOfView = 60f;
    public const float MinFieldOfView = 50f, MaxFieldOfView = 100f;

    public static float FieldOfView =>
        Mathf.Clamp(PlayerPrefs.GetFloat("Settings_FieldOfView", DefaultFieldOfView), MinFieldOfView, MaxFieldOfView);

    // ==== BRIGHTNESS AND GAMMA WROTE SHADER GLOBALS NO SHADER READS ====
    //
    // _Settings_Brightness and _Settings_Gamma have no reader anywhere in the
    // project; brightness also set the ambient light intensity, which lifts
    // only the unlit side of things and was undone by every scene's own
    // lighting settings on load. In URP the screen-wide brightness and gamma
    // controls are Color Adjustments (post exposure) and Lift Gamma Gain, so
    // that is what they drive now — on a volume of the settings' own, so no
    // scene's profile asset is ever edited.
    //
    // At the default 100 / 100 the volume is switched off entirely: what the
    // game looks like out of the box is exactly what it was.
    private static Volume s_gradingVolume;
    private static ColorAdjustments s_gradeExposure;
    private static LiftGammaGain s_gradeGamma;

    public static void ApplyBrightness() => ApplyGrading();
    public static void ApplyGamma() => ApplyGrading();

    public static void ApplyGrading()
    {
        float b = Mathf.Clamp(PlayerPrefs.GetFloat("Settings_Brightness", 1f), 0.5f, 1.5f);
        float g = Mathf.Clamp(PlayerPrefs.GetFloat("Settings_Gamma", 1f), 0.5f, 1.5f);

        if (Mathf.Abs(b - 1f) < 0.005f && Mathf.Abs(g - 1f) < 0.005f)
        {
            if (s_gradingVolume != null) s_gradingVolume.enabled = false;
            return;
        }
        EnsureGradingVolume();

        // A higher-priority volume REPLACES a parameter rather than adding to
        // it, and the menu's profile already carries +0.1 exposure of its own.
        // So start from whatever the scene authored and offset that, or moving
        // the slider by one notch would also throw away the scene's grade.
        float baseExposure = 0f;
        Vector4 baseGamma = new Vector4(1f, 1f, 1f, 0f);
        float bestE = float.NegativeInfinity, bestG = float.NegativeInfinity;
        foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (v == null || v == s_gradingVolume || !v.enabled || !v.isGlobal) continue;
            VolumeProfile p = v.HasInstantiatedProfile() ? v.profile : v.sharedProfile;
            if (p == null) continue;
            if (p.TryGet(out ColorAdjustments ca) && ca.active && ca.postExposure.overrideState && v.priority > bestE)
            { bestE = v.priority; baseExposure = ca.postExposure.value; }
            if (p.TryGet(out LiftGammaGain lgg) && lgg.active && lgg.gamma.overrideState && v.priority > bestG)
            { bestG = v.priority; baseGamma = lgg.gamma.value; }
        }

        // Exposure is in stops, so 150% is log2(1.5) = +0.58 EV, 50% is -1 EV.
        s_gradeExposure.postExposure.Override(baseExposure + Mathf.Log(b, 2f));
        // Lift Gamma Gain's w is the gamma offset: +0.5 lifts the midtones the
        // way a "gamma 150%" slider is expected to, -0.5 sinks them. Black and
        // white stay where they are, which is what separates it from exposure.
        s_gradeGamma.gamma.Override(new Vector4(baseGamma.x, baseGamma.y, baseGamma.z,
                                                Mathf.Clamp(baseGamma.w + (g - 1f), -0.9f, 0.9f)));
        s_gradingVolume.enabled = true;
    }

    private static void EnsureGradingVolume()
    {
        if (s_gradingVolume != null) return;
        var go = new GameObject("[SettingsGrading]");
        Object.DontDestroyOnLoad(go);
        s_gradingVolume = go.AddComponent<Volume>();
        s_gradingVolume.isGlobal = true;
        s_gradingVolume.priority = 10000f;
        s_gradingVolume.weight = 1f;

        var prof = ScriptableObject.CreateInstance<VolumeProfile>();
        prof.name = "SettingsGrading";
        s_gradeExposure = prof.Add<ColorAdjustments>(false);
        s_gradeGamma = prof.Add<LiftGammaGain>(false);
        s_gradingVolume.sharedProfile = prof;
    }

    // ============================================================
    // UI
    // ============================================================

    // ==== UI SCALE WROTE A FIELD THAT ONLY ONE SCALER MODE READS ====
    //
    // CanvasScaler.scaleFactor is used in Constant Pixel Size mode and ignored
    // in Scale With Screen Size — which is what this game's canvases use. So
    // the slider moved and the interface stayed the same size. For those
    // canvases the size comes from the reference resolution: a smaller
    // reference makes everything on it proportionally bigger. Each scaler's
    // authored values are remembered the first time it is seen, so 100% is
    // always exactly what was authored and repeated applies never compound.
    private static readonly System.Collections.Generic.Dictionary<UnityEngine.UI.CanvasScaler, Vector3> s_authoredScalers =
        new System.Collections.Generic.Dictionary<UnityEngine.UI.CanvasScaler, Vector3>();

    // The interface was laid out large for 1080p; 90 % is the default size.
    public const float DefaultUIScale = 0.9f;

    public static void ApplyUIScale()
    {
        float scale = Mathf.Clamp(PlayerPrefs.GetFloat("Settings_UIScale", DefaultUIScale), 0.5f, 2f);
        PurgeDestroyed(s_authoredScalers);
        foreach (var s in Object.FindObjectsByType<UnityEngine.UI.CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (s == null) continue;
            var canvas = s.GetComponent<Canvas>();
            if (canvas != null && canvas.renderMode == RenderMode.WorldSpace) continue;   // a sign in the world, not interface

            if (!s_authoredScalers.TryGetValue(s, out Vector3 a))
            {
                a = new Vector3(s.referenceResolution.x, s.referenceResolution.y, s.scaleFactor);
                s_authoredScalers[s] = a;
            }

            if (s.uiScaleMode == UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize)
                s.referenceResolution = new Vector2(a.x / scale, a.y / scale);
            else if (s.uiScaleMode == UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize)
                s.scaleFactor = a.z * scale;
        }
    }

    // ============================================================
    // AUDIO
    // ============================================================

    public static void ApplyVolumes()
    {
        if (AudioManager.Instance == null) return;
        // Defaults leave headroom — full-blast 100/100 everywhere had no
        // mix headroom and made UI clicks / dodges clip against the score.
        AudioManager.Instance.SetMasterVolume(PlayerPrefs.GetFloat("Settings_MasterVol", 80f) / 100f);
        AudioManager.Instance.SetMusicVolume(PlayerPrefs.GetFloat("Settings_MusicVol", 65f) / 100f);
        AudioManager.Instance.SetSFXVolume(PlayerPrefs.GetFloat("Settings_SFXVol", 90f) / 100f);
        AudioManager.Instance.SetUIVolume(PlayerPrefs.GetFloat("Settings_UIVol", 70f) / 100f);
        AudioManager.Instance.SetVoiceVolume(PlayerPrefs.GetFloat("Settings_VoiceVol", 100f) / 100f);
        AudioManager.Instance.SetAmbientVolume(PlayerPrefs.GetFloat("Settings_AmbientVol", 75f) / 100f);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (PlayerPrefs.GetInt("Settings_MuteWhenUnfocused", 1) != 1) return;

        // Smooth ramp — hard-snapping master to 0 on Alt-Tab clicked
        // the speakers audibly. The AudioManager fade multiplies on
        // top of the user's slider so we don't corrupt their setting.
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.FadeMasterVolume(hasFocus ? 1f : 0f, 0.35f);
        }
        else
        {
            AudioListener.volume = hasFocus ? (PlayerPrefs.GetFloat("Settings_MasterVol", 80f) / 100f) : 0f;
        }
    }
}