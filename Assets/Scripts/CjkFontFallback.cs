using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

// ==== CHINESE GLYPHS FOR EVERY TEXT IN THE GAME ====
//
// None of the game's fonts (Cinzel, Montserrat, Liberation Sans) has a
// single Han character, so Chinese text would render as empty boxes.
// Noto Sans SC Medium ships in Resources/Fonts (SIL OFL 1.1) and is wrapped
// here, before the first scene loads, in a dynamic TMP font asset that
// TextMesh Pro fills glyph by glyph as text asks for them.
//
// It hangs at the END of the default font's fallback chain, behind
// Montserrat, never in front of it: Noto SC has its own Latin and basic
// Cyrillic but no є, ł or ś, so in front it would mix two typefaces inside
// one Ukrainian or Polish word. Behind Montserrat only what no game font
// has reaches it — Han characters and full-width punctuation.
//
// It is installed in every language, not only Chinese: the language list
// shows "简体中文" whichever language is active.
public static class CjkFontFallback
{
    private const string FontPath = "Fonts/NotoSansSC-Medium";

    // Sampling size and padding of the SDF glyphs. Han characters have many
    // thin strokes; at 64 px with a 6 px spread they stay crisp from small
    // HUD labels up to title sizes. One 2048 atlas holds about 700 glyphs and
    // TMP opens another when it fills (multi-atlas).
    private const int SamplingSize = 64;
    private const int Padding = 6;
    private const int AtlasSize = 2048;

    private static TMP_FontAsset s_font;
    private static TMP_FontAsset s_host;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        if (s_font != null) return;

        Font source = Resources.Load<Font>(FontPath);
        if (source == null)
        {
            Debug.LogWarning("[CjkFontFallback] Resources/" + FontPath + " is missing — Chinese text will show boxes.");
            return;
        }

        s_font = TMP_FontAsset.CreateFontAsset(source, SamplingSize, Padding, GlyphRenderMode.SDFAA,
                                               AtlasSize, AtlasSize, AtlasPopulationMode.Dynamic, true);
        if (s_font == null)
        {
            Debug.LogWarning("[CjkFontFallback] Could not build a font asset from " + FontPath + ".");
            return;
        }
        s_font.name = "Noto Sans SC (runtime)";

        s_host = TMP_Settings.defaultFontAsset;
        if (s_host != null)
        {
            if (s_host.fallbackFontAssetTable == null)
                s_host.fallbackFontAssetTable = new List<TMP_FontAsset>();
            if (!s_host.fallbackFontAssetTable.Contains(s_font))
                s_host.fallbackFontAssetTable.Add(s_font);
        }
        else if (TMP_Settings.fallbackFontAssets != null && !TMP_Settings.fallbackFontAssets.Contains(s_font))
        {
            TMP_Settings.fallbackFontAssets.Add(s_font);
        }

        // In the editor the default font and TMP Settings are project assets:
        // a reference to this runtime object must not outlive Play mode, or a
        // later save writes a broken entry into them.
        Application.quitting -= Uninstall;
        Application.quitting += Uninstall;
    }

    private static void Uninstall()
    {
        Application.quitting -= Uninstall;
        if (s_host != null && s_host.fallbackFontAssetTable != null)
            s_host.fallbackFontAssetTable.Remove(s_font);
        if (TMP_Settings.fallbackFontAssets != null)
            TMP_Settings.fallbackFontAssets.Remove(s_font);
        s_host = null;
        s_font = null;
    }
}
