using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Credits scroll — a single scrolling TMP block over a CanvasGroup
// panel. Auto-scrolls at a steady speed, closes on Escape / click.
// Content is a compile-time constant so the game can never ship
// without credits (Steam requires attributions for licensed assets).
[DisallowMultipleComponent]
public class CreditsUI : MonoBehaviour
{
    [Header("UI (all optional — auto-wired if left null)")]
    public CanvasGroup panel;
    public RectTransform scrollContent;
    public TextMeshProUGUI creditsText;
    public Button closeButton;

    [Header("Behaviour")]
    [Tooltip("Vertical scroll speed in pixels/second.")]
    public float scrollSpeed = 45f;
    [Tooltip("Fade in / out duration in seconds.")]
    public float fadeDuration = 0.4f;
    [Tooltip("Pause between reaching the bottom and looping / closing.")]
    public float endHoldSeconds = 3f;

    private Coroutine scrollRoutine;
    private bool isOpen;

    private void Awake()
    {
        if (panel == null) panel = GetComponent<CanvasGroup>();
        if (panel != null) { panel.alpha = 0f; panel.blocksRaycasts = false; panel.interactable = false; }
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        gameObject.SetActive(false);
    }

    public void Open()
    {
        gameObject.SetActive(true);
        isOpen = true;
        EnsureUI();

        // Populate the credits body every open — cheap enough (one
        // TMP re-layout) and lets a language switch reflect immediately.
        if (creditsText != null) creditsText.text = BuildCredits();
        if (scrollContent != null) scrollContent.anchoredPosition = Vector2.zero;

        if (scrollRoutine != null) StopCoroutine(scrollRoutine);
        scrollRoutine = StartCoroutine(RunRoutine());
    }

    public void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        if (scrollRoutine != null) StopCoroutine(scrollRoutine);
        scrollRoutine = StartCoroutine(FadeAndDeactivate());
    }

    private void Update()
    {
        if (!isOpen) return;
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space)) Close();
    }

    private IEnumerator RunRoutine()
    {
        // Fade in.
        if (panel != null)
        {
            panel.blocksRaycasts = true;
            panel.interactable = true;
            float t = 0f;
            while (t < fadeDuration)
            {
                t += Time.unscaledDeltaTime;
                panel.alpha = Mathf.Clamp01(t / fadeDuration);
                yield return null;
            }
            panel.alpha = 1f;
        }

        // Scroll upward until the whole block passes.
        if (scrollContent != null && creditsText != null)
        {
            creditsText.ForceMeshUpdate();
            float distance = creditsText.preferredHeight;
            float travelled = 0f;
            while (travelled < distance)
            {
                float step = scrollSpeed * Time.unscaledDeltaTime;
                travelled += step;
                scrollContent.anchoredPosition += new Vector2(0f, step);
                yield return null;
            }
        }

        yield return new WaitForSecondsRealtime(endHoldSeconds);
        Close();
    }

    private IEnumerator FadeAndDeactivate()
    {
        if (panel != null)
        {
            float startAlpha = panel.alpha;
            float t = 0f;
            while (t < fadeDuration)
            {
                t += Time.unscaledDeltaTime;
                panel.alpha = Mathf.Lerp(startAlpha, 0f, t / fadeDuration);
                yield return null;
            }
            panel.alpha = 0f;
            panel.blocksRaycasts = false;
            panel.interactable = false;
        }
        gameObject.SetActive(false);
    }

    // ==== THE ENDING ROLLED AN EMPTY SCREEN ====
    //
    // "All optional — auto-wired if left null" was only true of the panel. The
    // victory sequence creates this component on a bare object and opens it,
    // so creditsText and scrollContent were null, Open() had nothing to write
    // into, and the player got three seconds of black. The credits are where
    // the FMOD licence's mandatory credit line lives, so a credits screen that
    // never shows text is a licence problem, not just a missing screen.
    //
    // Whatever was not wired is built here: a dark backdrop, a masked
    // viewport, and one text block in the font the surrounding UI already
    // uses (borrowing font AND material, as everywhere else in this project).
    private void EnsureUI()
    {
        if (creditsText != null && scrollContent != null) return;
        var self = transform as RectTransform;
        if (self == null) return;   // not under a Canvas: nothing sensible to build

        if (panel == null) panel = GetComponent<CanvasGroup>();
        if (panel == null) panel = gameObject.AddComponent<CanvasGroup>();
        if (GetComponent<Graphic>() == null)
        {
            var backdrop = gameObject.AddComponent<Image>();
            backdrop.color = new Color(0.02f, 0.02f, 0.03f, 0.94f);
        }

        var viewport = new GameObject("CreditsViewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        viewport.SetParent(self, false);
        viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(0f, 40f); viewport.offsetMax = new Vector2(0f, -40f);

        // Starts just below the viewport and rises through it.
        var content = new GameObject("CreditsContent", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0.5f, 0f); content.anchorMax = new Vector2(0.5f, 0f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = new Vector2(1100f, 10f);

        var text = new GameObject("CreditsText", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        var textRT = text.rectTransform;
        textRT.SetParent(content, false);
        textRT.anchorMin = new Vector2(0f, 1f); textRT.anchorMax = new Vector2(1f, 1f);
        textRT.pivot = new Vector2(0.5f, 1f);
        textRT.sizeDelta = new Vector2(0f, 10f);
        text.alignment = TextAlignmentOptions.Top;
        text.enableWordWrapping = true;
        text.overflowMode = TextOverflowModes.Overflow;
        text.richText = true;
        text.raycastTarget = false;
        text.color = new Color(0.94f, 0.89f, 0.80f, 1f);

        var canvas = GetComponentInParent<Canvas>();
        TMP_Text style = null;
        if (canvas != null)
            foreach (var t in canvas.GetComponentsInChildren<TMP_Text>(true))
                if (t != text && t.font != null) { style = t; break; }
        if (style != null)
        {
            text.font = style.font;
            text.fontSharedMaterial = style.fontSharedMaterial;
        }

        // The body is already run through Tr line by line; the scene-wide
        // auto-localiser must not capture it as a key and stamp over it.
        if (text.GetComponent<NoAutoLocalize>() == null) text.gameObject.AddComponent<NoAutoLocalize>();

        scrollContent = content;
        creditsText = text;
    }

    // Kept compile-time so a stray designer edit doesn't ship the game
    // with missing legally-required attributions. All strings pass
    // through Tr so translators can localise section headers.
    private static string BuildCredits()
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder(2048);
        void H(string k) => sb.Append("\n\n<size=48><b>").Append(LocalizationManager.Tr(k)).Append("</b></size>\n");
        // Wrap body lines in Tr too — brand names / product identifiers
        // (Unity 6, BITGEM, Cinemachine, etc.) fall through unchanged
        // since they aren't registered, but prose lines get localised.
        void L(string line) => sb.Append("<size=28>").Append(LocalizationManager.Tr(line)).Append("</size>\n");

        // Every name here is checked against the licence that came with the
        // asset (see Docs/legal/THIRD_PARTY_NOTICES.txt). The FMOD line is
        // REQUIRED by the FMOD licence, word for word: it must contain "FMOD"
        // and "Firelight Technologies Pty Ltd." — do not shorten it.
        H("CREDITS_HEADER_STUDIO");
        L("Horizon Games");
        L("Hollow Siege");

        H("CREDITS_HEADER_DESIGN");
        L("Horizon Games");

        H("CREDITS_HEADER_ENGINE");
        L("Unity 6 · Universal Render Pipeline");
        L("Cinemachine · Timeline");

        H("CREDITS_HEADER_AUDIO");
        L("Made with FMOD Studio by Firelight Technologies Pty Ltd.");
        // REQUIRED by CC BY: author, title, licence. Drop a line only together
        // with the sound it names (Docs/legal/AUDIO_SOURCES.md).
        L("Music by Kevin MacLeod · incompetech.com · CC BY 4.0");
        L("Clash Defiant · Final Battle of the Dark Wizards · Long Road Ahead · Ascending the Vale");
        L("Night Vigil · Drums of the Deep · Teller of the Tales");
        L("Annoyed Mhm — qubodup · freesound.org · CC BY 3.0");
        L("06_dictator_uitademing, 03_dictator_inademing — Greencouch · freesound.org · CC BY 3.0");
        L("Field recordings from the FSD50K dataset · freesound.org · CC0");

        H("CREDITS_HEADER_ASSETS");
        L("Facepunch.Steamworks © Garry Newman (MIT License)");
        L("KayKit — Kay Lousberg · kaylousberg.com");
        L("Stylized Nature MegaKit — Quaternius · quaternius.com");
        L("Dreamscape — Polyart Studio");
        L("Pure Volumetric Fog — BK");
        L("Additional models, textures and effects from the Unity Asset Store");
        L("Emoji: EmojiOne · emojione.com (CC BY 4.0)");

        H("CREDITS_HEADER_FONTS");
        L("Cinzel © The Cinzel Project Authors");
        L("Montserrat © The Montserrat Project Authors");
        L("Liberation Sans © Red Hat, Inc. & Google");
        L("Noto Sans SC © Google");
        L("SIL Open Font License 1.1");

        H("CREDITS_HEADER_LOCALISATION");
        L("English · Українська · Русский · Español · Deutsch · Français · Polski · 简体中文");

        H("CREDITS_HEADER_THANKS");
        L(LocalizationManager.Tr("CREDITS_THANKS_LINE"));

        H("CREDITS_HEADER_COPYRIGHT");
        L("© 2026 Horizon Games. All rights reserved.");
        L("Third-party licences: THIRD_PARTY_NOTICES.txt in the game folder.");
        L("");
        L(LocalizationManager.Tr("CREDITS_END_TAGLINE"));

        return sb.ToString();
    }
}
