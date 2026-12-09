using System;
using System.Collections;
using TMPro;
using UnityEngine;

// A found letter, read where it was found.
//
// ==== WHY IT STOPS THE WORLD ====
//
// A toast that says "New lore entry: The Pale King" is a receipt. Nobody reads
// a receipt, and the twelve entries the game already has — the forge-mother's
// sons, the snow on the gates that never melted — are written to be read. So a
// letter opens as a page, on the same torn dark paper the mission notices use,
// and the world waits while the player reads it. Time is held at zero for the
// length of a page, the way the level-up choice holds it; nothing can hit the
// player while their eyes are on the text.
//
// The page is the prefab in Resources/UI/LoreReader, built from the project's
// own paper sprite and fonts. This script only fills it and fades it.
public class LoreReader : MonoBehaviour
{
    public const string ResourcePath = "UI/LoreReader";

    [Header("Parts")]
    public CanvasGroup group;
    public RectTransform page;
    public TMP_Text kickerText;
    public TMP_Text titleText;
    public TMP_Text bodyText;
    public TMP_Text hintText;

    public static bool IsOpen => s_open != null;
    // Escape closes the page; the pause menu must not open on the same press.
    public static bool IsOpenOrJustClosed => IsOpen || Time.frameCount <= s_closedFrame + 1;

    private static LoreReader s_open;
    private static int s_closedFrame = -10;

    private Action _onClosed;
    private float _prevTimeScale = 1f;
    private float _openedAt;
    private bool _closing;
    private Vector2 _pageHome;

    // Opens a page for one LORE_* entry. `kicker` is the small line above the
    // title — where it was found, in the finder's words. Returns false if a
    // page is already open or the prefab is missing (then `onClosed` is called
    // straight away, so the caller's follow-up still happens).
    public static bool Open(string loreId, string kicker, Action onClosed)
    {
        if (s_open != null || string.IsNullOrEmpty(loreId)) { onClosed?.Invoke(); return false; }
        var prefab = Resources.Load<GameObject>(ResourcePath);
        if (prefab == null)
        {
            Debug.LogWarning("[LoreReader] Resources/" + ResourcePath + " is missing; the letter is filed without being shown.");
            onClosed?.Invoke();
            return false;
        }
        var reader = Instantiate(prefab).GetComponent<LoreReader>();
        if (reader == null) { onClosed?.Invoke(); return false; }
        reader.Show(loreId, kicker, onClosed);
        return true;
    }

    private void Show(string loreId, string kicker, Action onClosed)
    {
        s_open = this;
        _onClosed = onClosed;
        _openedAt = Time.unscaledTime;
        // Every line on this page is already translated; keep the scene-wide
        // label translator from treating any of it as a key.
        if (GetComponent<NoAutoLocalize>() == null) gameObject.AddComponent<NoAutoLocalize>();

        if (kickerText != null) kickerText.text = kicker ?? "";
        if (titleText != null) titleText.text = LocalizationManager.Tr(loreId + "_TITLE");
        if (bodyText != null) bodyText.text = LocalizationManager.Tr(loreId + "_BODY");
        if (hintText != null) hintText.text = LocalizationManager.Tr("LETTER_FOLD_HINT");

        _prevTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        if (GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.Board_PaperTake);

        if (page != null) _pageHome = page.anchoredPosition;
        StartCoroutine(FadeIn());
    }

    private IEnumerator FadeIn()
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.35f;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
            if (group != null) group.alpha = k;
            // The page comes up out of the player's hands, a little, rather
            // than appearing.
            if (page != null)
            {
                page.anchoredPosition = _pageHome + Vector2.down * (36f * (1f - k));
                page.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-2.2f, -0.6f, k));
            }
            yield return null;
        }
    }

    private void Update()
    {
        if (_closing) return;
        // Not on the press that opened it.
        if (Time.unscaledTime - _openedAt < 0.5f) return;
        if (InputCompat.SubmitDown() || InputCompat.CancelDown() || Input.GetMouseButtonDown(0))
            StartCoroutine(CloseRoutine());
    }

    private IEnumerator CloseRoutine()
    {
        _closing = true;
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_Close);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.22f;
            if (group != null) group.alpha = 1f - Mathf.Clamp01(t);
            if (page != null) page.anchoredPosition = _pageHome + Vector2.down * (24f * Mathf.Clamp01(t));
            yield return null;
        }
        Finish();
    }

    private void Finish()
    {
        if (s_open == this)
        {
            // Hand back exactly what was there, if nothing else has taken time
            // meanwhile. A page opened over a frozen world (it should not be)
            // only unfreezes it when nothing that legitimately freezes it is up.
            if (Time.timeScale == 0f)
            {
                bool heldElsewhere = PauseSceneController.IsPauseActive || LevelUpManager.IsMenuOpen;
                Time.timeScale = _prevTimeScale > 0f ? _prevTimeScale : (heldElsewhere ? 0f : 1f);
            }
            s_open = null;
            s_closedFrame = Time.frameCount;
        }
        var done = _onClosed;
        _onClosed = null;
        Destroy(gameObject);
        done?.Invoke();
    }

    private void OnDestroy()
    {
        // Torn down by a scene change mid-read: never leave the world frozen.
        if (s_open == this)
        {
            if (Time.timeScale == 0f) Time.timeScale = 1f;
            s_open = null;
            s_closedFrame = Time.frameCount;
        }
    }
}
