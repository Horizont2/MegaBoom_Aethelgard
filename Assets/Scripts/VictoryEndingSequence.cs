using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

// Post-final-boss ending sequence. Plays once, in the camp, after the player
// has taken the final region (RegionData.isFinalRegion — The Throne Room).
// Flow:
//   1. Wait for the camp to settle: loading screen gone, and the map — which
//      opens on its own after a conquest to play the capture — closed again.
//   2. Fade to black (2 s).
//   3. Ending narration (typewriter, three beats + the final line). Any of
//      Space / Enter / Esc / click finishes the line being typed, then moves on.
//   4. Credits over the black.
//   5. Back to the main menu. The save stays: Continue returns to the camp,
//      where the regions still left can be taken.
//
// ==== WHAT THIS USED TO DO ====
//
// It waited for MapProgressionManager.OnMapStateChanged with a count of 24
// conquered regions. A hand-played win never raises that event, so after the
// final battle the player went home and nothing happened until they next
// upgraded a region; and a count of 24 meant the "Overlord falls" narration
// could follow whatever region happened to be the 24th, Throne Room or not.
// Afterwards it cleared HasCampSave (Continue vanished from the menu, and the
// "new journey" button that replaced it kept all progress and played the ending
// again), and its black overlay was never destroyed, so it sat over the main
// menu for the rest of the session. ConquestMilestones now leaves a note when
// the final region falls; this reads it when the camp loads.
public class VictoryEndingSequence : MonoBehaviour
{
    private static VictoryEndingSequence s_instance;
    private static bool s_running;

    private const string CampScene = "CampScene";
    private const string MenuScene = "Menu";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Bootstrap()
    {
        s_running = false;
        s_instance = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        // Kept as a second chance: a mercenary campaign that resolves while the
        // map is open can also take the final region.
        MapProgressionManager.OnMapStateChanged -= CheckVictory;
        MapProgressionManager.OnMapStateChanged += CheckVictory;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == CampScene) CheckVictory();
    }

    private static bool EndingDue()
    {
        if (PlayerPrefs.GetInt(ConquestMilestones.EndingSeenKey, 0) == 1) return false;
        if (PlayerPrefs.GetInt(ConquestMilestones.EndingPendingKey, 0) == 1) return true;

        // A save from before the ending was tied to the final region: the
        // region is already ours, but nobody ever left the note.
        var mpm = MapProgressionManager.Instance;
        if (mpm != null && mpm.allRegionsInGame != null)
        {
            foreach (var r in mpm.allRegionsInGame)
            {
                if (r != null && r.isFinalRegion
                    && PlayerPrefs.GetInt("RegionState_" + r.regionID, 0) == (int)RegionState.Conquered)
                    return true;
            }
        }
        return false;
    }

    private static void CheckVictory()
    {
        if (s_running) return;
        if (SceneManager.GetActiveScene().name != CampScene) return;
        if (!EndingDue()) return;

        s_running = true;
        var go = new GameObject("[VictoryEndingSequence]");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<VictoryEndingSequence>();
        s_instance.StartCoroutine(s_instance.RunSequence());
    }

    private CanvasGroup fadeGroup;
    private TextMeshProUGUI narrationText;

    private void Awake()
    {
        BuildOverlay();
    }

    private void BuildOverlay()
    {
        var canvasGO = new GameObject("EndingCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = canvasGO.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        // Full-screen black fade.
        var fadeGO = new GameObject("Fade", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(CanvasGroup));
        fadeGO.transform.SetParent(canvasGO.transform, false);
        var fadeRT = (RectTransform)fadeGO.transform;
        fadeRT.anchorMin = Vector2.zero;
        fadeRT.anchorMax = Vector2.one;
        fadeRT.offsetMin = Vector2.zero;
        fadeRT.offsetMax = Vector2.zero;
        fadeGO.GetComponent<UnityEngine.UI.Image>().color = Color.black;
        fadeGroup = fadeGO.GetComponent<CanvasGroup>();
        fadeGroup.alpha = 0f;
        fadeGroup.blocksRaycasts = false;

        // Centered narration TMP.
        var narrGO = new GameObject("Narration", typeof(RectTransform), typeof(TextMeshProUGUI));
        narrGO.transform.SetParent(fadeGO.transform, false);
        var narrRT = (RectTransform)narrGO.transform;
        narrRT.anchorMin = new Vector2(0.1f, 0.4f);
        narrRT.anchorMax = new Vector2(0.9f, 0.6f);
        narrRT.offsetMin = Vector2.zero;
        narrRT.offsetMax = Vector2.zero;
        narrationText = narrGO.GetComponent<TextMeshProUGUI>();
        narrationText.alignment = TextAlignmentOptions.Center;
        narrationText.fontSize = 52f;
        narrationText.color = new Color(0.95f, 0.9f, 0.75f);
        narrationText.text = "";
    }

    private IEnumerator RunSequence()
    {
        // 1. Let the camp settle first. Not a fixed delay: the loading screen
        // and the map's capture animation take as long as they take, and the
        // player may stand at the map table looking at the conquered kingdom.
        float settled = 0f, waited = 0f;
        while (settled < 1.5f)
        {
            if (SceneManager.GetActiveScene().name != CampScene)
            {
                // Left the camp before it was quiet; the note is still there,
                // so this runs again on the next return.
                s_running = false;
                Destroy(gameObject);
                yield break;
            }
            waited += Time.unscaledDeltaTime;
            bool busy = waited < 4f
                        || (LoadingManager.Instance != null && LoadingManager.Instance.isLoading)
                        || MapTableInteract.IsMapActive
                        || Time.timeScale == 0f;
            settled = busy ? 0f : settled + Time.unscaledDeltaTime;
            yield return null;
        }

        AchievementSystem.Unlock("THRONE_TAKEN");

        // Block player input for the full sequence. Cleared in the finally
        // below so a mid-cutscene scene teardown or Alt-F4-then-relaunch
        // can't leave the next spawned player permanently blocked.
        var pc = PlayerController.LocalInstance;
        if (pc != null) pc.isControlBlocked = true;

        try
        {
            // 2. Fade to black.
            yield return Fade(0f, 1f, 2f);

            // 3. Three narration beats and the final line.
            yield return TypeLine(LocalizationManager.Tr("ENDING_LINE_1"), 3.2f);
            yield return TypeLine(LocalizationManager.Tr("ENDING_LINE_2"), 3.2f);
            yield return TypeLine(LocalizationManager.Tr("ENDING_LINE_3"), 3.5f);
            yield return TypeLine(LocalizationManager.Tr("ENDING_LINE_FINAL"), 4f);

            // The story has been told: from here on it never plays again,
            // even if the credits are cut short.
            PlayerPrefs.SetInt(ConquestMilestones.EndingSeenKey, 1);
            PlayerPrefs.SetInt(ConquestMilestones.EndingPendingKey, 0);
            PlayerPrefs.Save();

            // 4. Open credits over the black background.
            narrationText.text = "";
            var creditsGO = new GameObject("EndingCredits", typeof(RectTransform), typeof(CanvasGroup));
            creditsGO.transform.SetParent(narrationText.transform.parent, false);
            var creditsRT = (RectTransform)creditsGO.transform;
            creditsRT.anchorMin = Vector2.zero; creditsRT.anchorMax = Vector2.one;
            creditsRT.offsetMin = Vector2.zero; creditsRT.offsetMax = Vector2.zero;
            var credits = creditsGO.AddComponent<CreditsUI>();
            credits.Open();

            // Wait until credits either close on their own or the player
            // presses Esc — CreditsUI deactivates itself when done.
            while (creditsGO != null && creditsGO.activeSelf) yield return null;
        }
        finally
        {
            // The region run is over; the CAMP save is not touched — Continue
            // must still bring the player back to their kingdom.
            PlayerPrefs.SetInt("IsRunActive", 0);
            PlayerPrefs.SetInt("IsContinuing", 0);
            PlayerPrefs.Save();
            if (pc != null) pc.isControlBlocked = false;
        }

        // 5. Main menu. The overlay stays black over the load and is removed
        // once the menu is up — it used to stay forever.
        SceneManager.sceneLoaded += OnMenuLoaded;
        SceneLoader.LoadScene(MenuScene);
    }

    private void OnMenuLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != MenuScene) return;
        SceneManager.sceneLoaded -= OnMenuLoaded;
        StartCoroutine(FadeOutAndDie());
    }

    private IEnumerator FadeOutAndDie()
    {
        // A beat for the loading screen to hand over before the black lifts.
        float t = 0f;
        while (t < 0.4f) { t += Time.unscaledDeltaTime; yield return null; }
        yield return Fade(fadeGroup != null ? fadeGroup.alpha : 1f, 0f, 0.8f);
        s_running = false;
        s_instance = null;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnMenuLoaded;
        if (s_instance == this) { s_instance = null; s_running = false; }
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            fadeGroup.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }
        fadeGroup.alpha = to;
    }

    private static bool SkipPressed()
    {
        return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)
            || Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(0);
    }

    private IEnumerator TypeLine(string text, float holdSeconds)
    {
        // Reveal-in-place via <alpha=#00> (full text laid out, untyped tail
        // transparent) — renders reliably here, unlike maxVisibleCharacters.
        // A key press finishes the line; a second one moves to the next.
        narrationText.maxVisibleCharacters = 99999;
        for (int i = 0; i <= text.Length; i++)
        {
            narrationText.text = text.Substring(0, i) + "<alpha=#00>" + text.Substring(i);
            narrationText.ForceMeshUpdate();
            float step = 0f;
            bool skip = false;
            while (step < 0.035f) { if (SkipPressed()) { skip = true; break; } step += Time.unscaledDeltaTime; yield return null; }
            if (skip) break;
        }
        narrationText.text = text;
        narrationText.ForceMeshUpdate();
        yield return null;   // the press that finished the line must not also end the hold
        float hold = 0f;
        while (hold < holdSeconds && !SkipPressed()) { hold += Time.unscaledDeltaTime; yield return null; }
    }
}
