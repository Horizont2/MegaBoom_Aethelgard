using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;
using System.Collections.Generic;

// Scene-wide TMP / UGUI translator.
//
// Most of the game's UI labels are authored English in the scene or
// prefab (button texts like "Achievements", "Settings", panel titles
// like "CAMP STASH", tab labels like "CONQUER REWARDS"). Those never
// pass through Tr(), so switching to Ukrainian left them stuck in
// English.
//
// This walker runs on every scene load: it scans every TMP_Text /
// TextMeshProUGUI / legacy UGUI Text, treats each text as a candidate
// loc key, and if LocalizationManager.HasKey(text) — replaces the
// label with Tr(text). Texts that aren't registered fall through
// untouched (numbers, dynamic values, user names, etc).
//
// A tiny LocalizedLabelKey component is attached to each successfully-
// translated label so a language change can re-translate from the
// ORIGINAL key (not from the already-translated Ukrainian text, which
// wouldn't map back).
public class LocalizedLabelKey : MonoBehaviour
{
    public string key;
    // What the walker last wrote. If the label says anything else, somebody
    // else wrote it since, and the walker must not put its old text back.
    public string applied;
}

// Ticker MonoBehaviour that periodically re-triggers the scene walker.
// Catches the case where a panel opens after the initial walker pass
// and resets its labels to Inspector-authored English via its own
// Refresh method — the walker's next tick puts them back on the
// active language.
public class AutoLocalizeRepeater : MonoBehaviour
{
    private const float INTERVAL = 0.5f;
    private float nextRun;

    private void Update()
    {
        if (Time.unscaledTime < nextRun) return;
        nextRun = Time.unscaledTime + INTERVAL;
        AutoLocalizeScene.RefreshAllScenesPublic();
    }
}

public static class AutoLocalizeScene
{
    private static readonly List<TMP_Text> s_tmpBuffer = new List<TMP_Text>(256);
    private static readonly List<Text> s_uguiBuffer = new List<Text>(64);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        LocalizationManager.OnLanguageChanged -= RefreshAllScenes;
        LocalizationManager.OnLanguageChanged += RefreshAllScenes;

        // Also translate whatever's already loaded (the bootstrap fires
        // AFTER SceneLoad in the initial scene, so its sceneLoaded event
        // has already come and gone).
        RefreshAllScenes();

        // Panels open, refresh themselves, and overwrite the walker's
        // translation with their Inspector-authored English text —
        // Settings/Quit/etc. flashed back to English right after the
        // walker's initial pass. Ticker re-scans every 500ms so any
        // reset gets caught within one frame of the player noticing.
        // The scan is cheap: HasKey is O(1), most labels early-out on
        // the stored-key path, so ~200 TMPs cost well under 1ms.
        if (s_ticker == null)
        {
            var go = new GameObject("[AutoLocalizeScene.Ticker]");
            Object.DontDestroyOnLoad(go);
            s_ticker = go.AddComponent<AutoLocalizeRepeater>();
        }
    }

    private static AutoLocalizeRepeater s_ticker;

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TranslateScene(scene);
    }

    private static void RefreshAllScenes()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            if (s.isLoaded) TranslateScene(s);
        }

        // ==== THE HUD LIVES WHERE THIS NEVER LOOKED ====
        //
        // SceneManager only lists ordinary scenes. HUD_Canvas is moved to
        // DontDestroyOnLoad, and the settings panel is nested inside it — so
        // every setting name and every tab stayed English whatever language
        // was picked, although every one of them has a translation. The
        // ticker object lives in that same scene, so its scene handle is the
        // way in.
        if (s_ticker != null)
        {
            var ddol = s_ticker.gameObject.scene;
            if (ddol.IsValid() && ddol.isLoaded) TranslateScene(ddol);
        }
    }

    // Exposed for the AutoLocalizeRepeater ticker.
    public static void RefreshAllScenesPublic() => RefreshAllScenes();

    private static void TranslateScene(Scene scene)
    {
        // Gather all labels — include inactive so panels hidden at
        // load-time still get translated before the player opens them.
        var roots = scene.GetRootGameObjects();
        s_tmpBuffer.Clear();
        s_uguiBuffer.Clear();
        for (int r = 0; r < roots.Length; r++)
        {
            roots[r].GetComponentsInChildren(true, s_tmpBuffer);
            for (int i = 0; i < s_tmpBuffer.Count; i++) TryTranslateTMP(s_tmpBuffer[i]);
            s_tmpBuffer.Clear();

            roots[r].GetComponentsInChildren(true, s_uguiBuffer);
            for (int i = 0; i < s_uguiBuffer.Count; i++) TryTranslateUgui(s_uguiBuffer[i]);
            s_uguiBuffer.Clear();
        }
    }

    // ==== ONLY EVER REPLACE TEXT THE WALKER ITSELF PUT THERE ====
    //
    // The key used to be captured once and re-applied every half second for
    // good. A label that code rewrites — a description that follows the
    // hovered option, a prompt, a dropdown caption — had its first text
    // pinned and was flipped back to it twice a second. NoAutoLocalize was
    // the patch for the ones that were noticed.
    //
    // Now the stored key is only trusted while the label still shows that
    // key or the walker's own translation of it. Anything else means someone
    // else wrote the label since: that text is taken as it is, translated if
    // it is a key, and never reverted. Returns the text to show, or null to
    // leave the label alone.
    private static string Resolve(GameObject go, string current)
    {
        var stored = go.GetComponent<LocalizedLabelKey>();
        string key;
        if (stored != null && stored.key != null && (current == stored.key || current == stored.applied))
            key = stored.key;
        else
            key = current;

        if (string.IsNullOrWhiteSpace(key) || !LocalizationManager.HasKey(key))
        {
            if (stored != null) { stored.key = null; stored.applied = null; }
            return null;
        }
        if (stored == null) stored = go.AddComponent<LocalizedLabelKey>();
        string translated = LocalizationManager.Tr(key);
        stored.key = key;
        stored.applied = translated;
        return translated;
    }

    private static void TryTranslateTMP(TMP_Text label)
    {
        if (label == null) return;
        // Respect the NoAutoLocalize marker. Code-driven labels (shop upgrade
        // price, building BUILD/UPGRADE hint, notice-board mission text) set
        // their own text every refresh; without this the 0.5s repeater kept
        // re-applying Tr(capturedKey) over the live value, so the text visibly
        // flipped every half-second. CompareTag-free ancestor check.
        if (label.GetComponentInParent<NoAutoLocalize>() != null) return;
        // Already-translated labels carry the original key on a sibling
        // component. Re-use it for language changes.
        string current = label.text;
        string translated = Resolve(label.gameObject, current);
        if (translated != null && current != translated) label.text = translated;
    }

    private static void TryTranslateUgui(Text label)
    {
        if (label == null) return;
        if (label.GetComponentInParent<NoAutoLocalize>() != null) return;
        string current = label.text;
        string translated = Resolve(label.gameObject, current);
        if (translated != null && current != translated) label.text = translated;
    }
}
