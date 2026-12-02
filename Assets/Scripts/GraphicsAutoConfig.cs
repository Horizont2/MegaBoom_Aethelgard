using UnityEngine;

// First-launch hardware auto-detection. AAA titles never boot a fresh
// install at whatever quality level the project ships with — they probe
// the GPU/CPU/RAM and pick a sensible tier so a weak laptop doesn't open
// on Ultra and chug. This runs ONCE (guarded by Settings_AutoConfigured),
// writes the Settings_* PlayerPrefs for the detected tier, then lets
// SettingsApplier apply them. The player can still override everything in
// the settings menu afterwards, and a "Recommended" button can re-run
// DetectAndApply() on demand.
public static class GraphicsAutoConfig
{
    public enum Tier { Low = 0, Medium = 1, High = 2, Ultra = 3 }

    private const string PP_DONE = "Settings_AutoConfigured";
    private const string PP_TIER = "Settings_AutoTier";

    // Called by SettingsApplier.Bootstrap BEFORE ApplyAll so the prefs are
    // already written when settings are first applied.
    public static void EnsureFirstRun()
    {
        if (PlayerPrefs.GetInt(PP_DONE, 0) == 1) return;
        Tier tier = DetectTier();
        WriteTierPrefs(tier);
        PlayerPrefs.SetInt(PP_DONE, 1);
        PlayerPrefs.SetInt(PP_TIER, (int)tier);
        PlayerPrefs.Save();
        GameLog.Info($"[GraphicsAutoConfig] First launch — detected tier {tier} " +
                  $"(GPU '{SystemInfo.graphicsDeviceName}', {SystemInfo.graphicsMemorySize}MB VRAM, " +
                  $"{SystemInfo.systemMemorySize}MB RAM, {SystemInfo.processorCount} threads). " +
                  "Applied recommended graphics settings.");
    }

    // Public entry point for a settings-menu "Auto-detect / Recommended"
    // button — recomputes and applies immediately.
    public static Tier DetectAndApply()
    {
        Tier tier = DetectTier();
        WriteTierPrefs(tier);
        PlayerPrefs.SetInt(PP_DONE, 1);
        PlayerPrefs.SetInt(PP_TIER, (int)tier);
        PlayerPrefs.Save();
        if (SettingsApplier.Instance != null) SettingsApplier.Instance.ApplyAll();
        return tier;
    }

    public static Tier CurrentTier() => (Tier)PlayerPrefs.GetInt(PP_TIER, (int)Tier.Medium);

    // ------------------------------------------------------------------
    //  Hardware scoring
    // ------------------------------------------------------------------
    private static Tier DetectTier()
    {
        int score = 0;

        // VRAM — the strongest single signal for a GPU's headroom.
        int vram = SystemInfo.graphicsMemorySize; // MB
        if (vram >= 8000) score += 4;
        else if (vram >= 6000) score += 3;
        else if (vram >= 4000) score += 2;
        else if (vram >= 2000) score += 1;
        // < 2GB → 0

        // System RAM.
        int ram = SystemInfo.systemMemorySize; // MB
        if (ram >= 32000) score += 3;
        else if (ram >= 16000) score += 2;
        else if (ram >= 8000) score += 1;

        // CPU logical cores.
        int threads = SystemInfo.processorCount;
        if (threads >= 12) score += 3;
        else if (threads >= 8) score += 2;
        else if (threads >= 4) score += 1;

        // GPU model heuristics — VRAM alone can't tell a modern mid-range
        // from an old card that happened to ship with a lot of memory.
        string gpu = (SystemInfo.graphicsDeviceName ?? "").ToLowerInvariant();
        if (gpu.Contains("rtx 40") || gpu.Contains("rtx 50") ||
            gpu.Contains("rx 79") || gpu.Contains("rx 78") || gpu.Contains("rx 77")) score += 3;
        else if (gpu.Contains("rtx 30") || gpu.Contains("rtx 20") ||
                 gpu.Contains("rx 66") || gpu.Contains("rx 67") || gpu.Contains("rx 68") ||
                 gpu.Contains("arc a")) score += 2;
        else if (gpu.Contains("gtx 16") || gpu.Contains("gtx 10") ||
                 gpu.Contains("rx 55") || gpu.Contains("rx 56") || gpu.Contains("rx 57") ||
                 gpu.Contains("rx 58") || gpu.Contains("m1") || gpu.Contains("m2") ||
                 gpu.Contains("m3") || gpu.Contains("apple")) score += 1;
        // Integrated graphics — clamp down hard.
        bool integrated = gpu.Contains("intel") &&
                          (gpu.Contains("uhd") || gpu.Contains("hd graphics") || gpu.Contains("iris"));
        if (integrated) score -= 3;
        if (gpu.Contains("vega") && gpu.Contains("radeon graphics")) score -= 1; // APU

        // Shader level floor — anything below SM4.5 can't run our stack well.
        if (SystemInfo.graphicsShaderLevel < 45) return Tier.Low;

        // Map the summed score (roughly 0..13) into a tier.
        if (score <= 2) return Tier.Low;
        if (score <= 6) return Tier.Medium;
        if (score <= 10) return Tier.High;
        return Tier.Ultra;
    }

    // ------------------------------------------------------------------
    //  Per-tier PlayerPrefs
    // ------------------------------------------------------------------
    private static void WriteTierPrefs(Tier t)
    {
        WritePreset((int)t);

        // The detected tier also picks a sensible first frame-rate cap. Only
        // here, on first launch / "Recommended" — choosing a preset in the
        // menu leaves the player's own cap alone.
        switch (t)
        {
            case Tier.Low:    SetFpsCap(2); break;   // 60
            case Tier.Medium: SetFpsCap(2); break;   // 60
            case Tier.High:   SetFpsCap(4); break;   // 120
            default:          SetFpsCap(5); break;   // 144
        }

        // Common AAA-correct defaults regardless of tier — only set when
        // the player hasn't already chosen (first launch).
        DefaultInt("Settings_VSync", 0);              // off — we cap FPS instead
        DefaultInt("Settings_FPSLimit", 1);           // cap enabled
        DefaultInt("Settings_MuteWhenUnfocused", 1);  // pause audio on alt-tab
        DefaultInt("Settings_WindowMode", 1);         // borderless fullscreen — safest default
    }

    // ==== ONE PRESET TABLE, NOT TWO ====
    //
    // There used to be two: this file wrote one set of values on first
    // launch, and the settings menu's preset dropdown snapped the controls to
    // a different set. A machine detected as "High" therefore ran settings no
    // menu preset produces — and it was labelled wrongly too: the preset index
    // was clamped to the number of Unity quality levels (two), so High and
    // Ultra were both saved as 1 and the menu showed them as "Medium", with
    // Medium's grass and draw distances to match.
    //
    // This is the menu's table — the one players actually get when they pick a
    // preset — and both paths use it now. The preset is stored as the preset
    // (0 Low .. 3 Ultra); SettingsApplier maps it onto the two Unity levels.
    public static void WritePreset(int preset)
    {
        int i = Mathf.Clamp(preset, 0, 3);
        SetInt("Settings_QualityLevel", i);
        SetInt("Settings_PresetBase", i);
        SetInt("Settings_AntiAliasing", i);           // off / 2x / 4x / 8x
        SetInt("Settings_TextureQuality", i);
        SetInt("Settings_ShadowQuality", i);
        SetFloat("Settings_RenderScale", new[] { 0.75f, 0.9f, 1f, 1f }[i]);
        SetFloat("Settings_ShadowDistance", new[] { 30f, 50f, 80f, 150f }[i]);
        SetInt("Settings_PostFX", i >= 1 ? 1 : 0);
        SetInt("Settings_DynamicShadows", i >= 1 ? 1 : 0);
        SetInt("Settings_Bloom", i >= 1 ? 1 : 0);
        SetInt("Settings_AO", i >= 1 ? 1 : 0);
        SetInt("Settings_Volumetrics", i >= 2 ? 1 : 0);
        // Motion blur is the player's opt-in, on no preset. The menu's table
        // had it on for Ultra, but until now it never reached the region's
        // profile, so Ultra has always been played and judged without it —
        // and now that the switch works, switching it on by preset would put
        // a heavy (0.6, high quality) smear over every Ultra fight. Depth of
        // field has nothing to drive in a playable scene (see SettingsApplier).
        SetInt("Settings_MotionBlur", 0);
        SetInt("Settings_DepthOfField", 0);
    }

    // The tier this machine would be given on a fresh install, without
    // writing anything — for a "reset graphics to recommended" button.
    public static Tier Recommended() => DetectTier();

    private static void SetFpsCap(int index)
    {
        SetInt("Settings_FPSLimit", 1);
        SetInt("Settings_FpsCapIndex", index);
    }

    private static void SetInt(string k, int v) => PlayerPrefs.SetInt(k, v);
    private static void SetFloat(string k, float v) => PlayerPrefs.SetFloat(k, v);
    private static void DefaultInt(string k, int v) { if (!PlayerPrefs.HasKey(k)) PlayerPrefs.SetInt(k, v); }
    private static void DefaultFloat(string k, float v) { if (!PlayerPrefs.HasKey(k)) PlayerPrefs.SetFloat(k, v); }
}
