using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

[RequireComponent(typeof(CanvasGroup))]
public class MissionUIElement : MonoBehaviour
{
    [Header("UI References")]
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI descriptionText;

    public Image backgroundImage; // �� ��� ��'��� Bg, ���� �� ������ ������

    [Header("Progress (optional - plates without these keep the inline counter)")]
    [Tooltip("The \"3/10\" on the right of the objective line.")]
    public TextMeshProUGUI progressText;
    [Tooltip("The bar under the objective; hidden for one-step objectives.")]
    public GameObject progressBar;
    public Image progressFill;
    [Tooltip("Shown instead of the counter once the objective is done.")]
    public GameObject doneChip;
    public TextMeshProUGUI doneChipText;
    [Tooltip("The small stroke over the title; turns gold when done.")]
    public Image accentStroke;
    public Color doneColour = new Color(0.886f, 0.769f, 0.431f, 1f);

    [Header("Settings")]
    [Tooltip("RETIRED — every objective now animates in. Kept only so existing prefabs and scenes do not lose a serialized field; setting it does nothing.")]
    public bool animateAppearance = false;
    public float animationDuration = 0.5f;

    private CanvasGroup canvasGroup;
    public bool isCompleted = false;

    private string baseDescription = "";
    // Cache the background image's authored colour so we can restore it if
    // the CompleteMission flash coroutine gets StopAllCoroutines'd mid-flash
    // (which happened when Setup was called during the 0.5s white flash —
    // the flash never lerped back and the tile stayed pure white).
    private Color originalBgColor = Color.white;
    private bool originalBgCached = false;

    private bool _setupCalled = false;

    [Header("Polish")]
    [Tooltip("Reveal the objective text a character at a time. Motion in the corner of the screen is what actually gets a new objective noticed — a line that simply appears does not.")]
    public bool typewriter = true;
    public float typeSpeed = 55f;

    private Coroutine _typing;

    // ==== WHERE THE PLATE ACTUALLY LIVES, READ ONCE ====
    //
    // Both animations used to take the card's CURRENT local position as its
    // home. Setup StopAllCoroutines() first, so a new objective arriving while
    // the last one was still sliding caught the card mid-flight — 180px left of
    // home, say — and adopted that as home. Every interrupted objective walked
    // the plate up to another 300px left, permanently, until it was sitting in
    // the middle of the screen instead of in the container it was authored in.
    //
    // The authored position is a fact about the prefab, so it is read once,
    // before anything has had a chance to move it, and every animation returns
    // to that.
    private Vector3 _home;
    private bool _homeCached;

    private void Awake()
    {
        // Declared and used but never fetched — the fade-in has never actually
        // run, despite the RequireComponent above guaranteeing one is present.
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        CacheHome();
        CacheAuthoredLook();
        // The plate writes its own words; the bulk localiser must not treat
        // whatever they say at the moment it looks as a key to put back later.
        if (GetComponent<NoAutoLocalize>() == null) gameObject.AddComponent<NoAutoLocalize>();
    }

    // ==== THE PLATE OWNS ITS TEXT ====
    //
    // During Level 1 the line flickered back to the very first objective,
    // "Investigate the Outpost", for a frame at a time while the player was
    // already gathering wood. Something outside this class was writing a stale
    // string into the label. The plate now remembers exactly what it last
    // wrote to its title and line, and if either says anything else when the
    // frame is about to be drawn, puts its own text straight back — so a stale
    // write can never reach the screen, whoever makes it.
    private string _shownTitle, _shownDesc;

    private void WriteTitle(string text)
    {
        if (titleText == null) return;
        _shownTitle = text;
        titleText.text = text;
    }

    private void WriteDesc(string text)
    {
        if (descriptionText == null) return;
        _shownDesc = text;
        descriptionText.text = text;
    }

    private void LateUpdate()
    {
        if (titleText != null && _shownTitle != null && titleText.text != _shownTitle) titleText.text = _shownTitle;
        if (descriptionText != null && _shownDesc != null && descriptionText.text != _shownDesc) descriptionText.text = _shownDesc;

        // ==== THE PLATE STEPS ASIDE FOR A CONVERSATION ====
        //
        // Dialogue choices (the merchant, the scout, Elias) open on the left
        // half of the screen, right where the objective plates sit, and drew
        // straight over them. While a choice is open the plates fade out, and
        // come back when it closes. The entrance animation's own fade is kept
        // and multiplied in, so neither undoes the other.
        float target = DialogueChoices.IsOpen ? 0f : 1f;
        _dialogueFade = Mathf.MoveTowards(_dialogueFade, target, Time.unscaledDeltaTime * 6f);
        if (canvasGroup != null) canvasGroup.alpha = _appearAlpha * _dialogueFade;
    }

    private float _dialogueFade = 1f;
    private float _appearAlpha = 1f;

    // ==== THE PLATE THAT STAYED WHITE ====
    //
    // The completion effect used to set the background to pure white and fade
    // it back over half a second, reading "the colour to return to" from the
    // plate at that moment. Level 1 hides the plate the instant an objective
    // is ticked off (the horde cutscene starts on the same frame), hiding
    // stops the coroutine, and the plate was left white. The next completion
    // then read WHITE as the colour to return to, and the restore in Setup
    // never ran because the authored colour was never actually cached.
    //
    // The authored look is now read once, before any effect can touch it, and
    // every path — finishing, being interrupted, being hidden, a new objective
    // arriving — puts exactly that back.
    private Color _titleColour = Color.white;
    private bool _titleCached;

    private void CacheAuthoredLook()
    {
        if (!originalBgCached && backgroundImage != null)
        {
            originalBgColor = backgroundImage.color;
            originalBgCached = true;
        }
        if (!_titleCached && titleText != null)
        {
            _titleColour = titleText.color;
            _titleCached = true;
        }
    }

    private void RestoreAuthoredLook()
    {
        if (originalBgCached && backgroundImage != null) backgroundImage.color = originalBgColor;
        if (_titleCached && titleText != null) titleText.color = TitleRestColour();
        if (_sweepRoot != null) { Destroy(_sweepRoot.gameObject); _sweepRoot = null; }
    }

    // A plate with the progress parts shows "done" in gold (title, stroke,
    // bar and a chip) rather than by striking the title through; it rests in
    // that colour once the completion beat is over.
    private bool HasProgressParts => progressText != null;
    private Color TitleRestColour() => (isCompleted && HasProgressParts) ? doneColour : _titleColour;
    private Color _accentColour;
    private bool _accentCached;
    private Color _fillColour;
    private bool _fillCached;

    private void UpdateProgressParts()
    {
        if (!HasProgressParts) return;
        bool counted = _progressTarget > 1;
        progressText.gameObject.SetActive(counted && !isCompleted);
        if (counted)
            progressText.text = $"<b>{_progressCurrent}</b><size=80%><color=#A89F90>/{_progressTarget}</color></size>";
        if (progressBar != null) progressBar.SetActive(counted);
        if (progressFill != null)
        {
            if (!_fillCached) { _fillColour = progressFill.color; _fillCached = true; }
            progressFill.fillAmount = isCompleted ? 1f : (counted ? Mathf.Clamp01((float)_progressCurrent / _progressTarget) : 0f);
            progressFill.color = isCompleted ? doneColour : _fillColour;
        }
        if (doneChip != null) doneChip.SetActive(isCompleted);
        if (doneChipText != null && isCompleted) doneChipText.text = LocalizationManager.Tr("MISSION_DONE_TAG");
        KeepObjectiveClearOfRightColumn();
        if (accentStroke != null)
        {
            if (!_accentCached) { _accentColour = accentStroke.color; _accentCached = true; }
            accentStroke.color = isCompleted ? doneColour : _accentColour;
        }
        if (titleText != null && _titleCached && !_completing) titleText.color = TitleRestColour();
    }

    // ==== THE OBJECTIVE LINE STOPS WHERE THE COUNTER STARTS ====
    //
    // The objective ran the full width of the plate, and the counter or the
    // DONE chip sat on top of its right end: "Collect crystals" came out as
    // "Collect crystal[DONE]". The chip is fitted to its word, and the line
    // ends a little before whichever of the two is showing.
    private float _descRightAuthored = float.NaN;
    private const float RightGap = 8f;

    private void KeepObjectiveClearOfRightColumn()
    {
        if (descriptionText == null) return;
        RectTransform desc = descriptionText.rectTransform;
        if (float.IsNaN(_descRightAuthored)) _descRightAuthored = desc.offsetMax.x;

        float taken = 0f;   // how far in from the plate's right edge the right column reaches
        if (doneChip != null && doneChip.activeSelf)
        {
            var chip = (RectTransform)doneChip.transform;
            if (doneChipText != null)
            {
                doneChipText.ForceMeshUpdate();
                float w = Mathf.Clamp(doneChipText.preferredWidth + 26f, 56f, 112f);
                chip.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, w);
            }
            taken = -chip.anchoredPosition.x + chip.rect.width;
        }
        else if (progressText != null && progressText.gameObject.activeSelf)
        {
            progressText.ForceMeshUpdate();
            RectTransform pr = progressText.rectTransform;
            taken = -pr.anchoredPosition.x + Mathf.Min(pr.rect.width, progressText.preferredWidth);
        }

        Vector2 max = desc.offsetMax;
        max.x = taken > 0f ? Mathf.Min(_descRightAuthored, -(taken + RightGap)) : _descRightAuthored;
        desc.offsetMax = max;
    }

    private void OnDisable()
    {
        // Coroutines die with the object; whatever they were half-way through
        // must not be left on screen when it comes back.
        if (_completing)
        {
            _completing = false;
            if (_homeCached && backgroundImage != null) backgroundImage.transform.localPosition = _home;
        }
        RestoreAuthoredLook();
    }

    private void CacheHome()
    {
        if (_homeCached || backgroundImage == null) return;
        _home = backgroundImage.transform.localPosition;
        _homeCached = true;
    }

    // ==== SWAPPING LANGUAGE MUST NOT RESTART THE CARD ====
    //
    // Setup rewinds everything: it stops the coroutines, puts the plate back
    // home, clears the completed flash and re-types the description from zero.
    // That is right when a mission begins and wrong when the player only
    // changed language in the options - the card would replay its entrance and
    // lose its struck-through completed state.
    //
    // This writes the two strings and nothing else. Progress, animation state
    // and completion are left exactly as they are.
    public void Relabel(string title, string description)
    {
        if (isCompleted) return;   // the struck-through card keeps what it has
        WriteTitle(title);
        baseDescription = description;
        ApplyDescription();
    }

    public void Setup(string title, string description, int current, int target)
    {
        isCompleted = false;
        _setupCalled = true;
        CacheHome();
        StopAllCoroutines();
        _typing = null;

        // Whatever the interrupted coroutines were part-way through, the card
        // belongs at home before the next one starts from it.
        if (_homeCached) backgroundImage.transform.localPosition = _home;

        // Put the authored look back if a completion effect was cut short.
        CacheAuthoredLook();
        _completing = false;
        RestoreAuthoredLook();

        WriteTitle(title);

        baseDescription = description;
        _progressCurrent = current;
        _progressTarget = target;

        // A stopped TypeRoutine leaves maxVisibleCharacters part-way, and
        // nothing else ever puts it back — the rest of the line would simply
        // never appear.
        if (descriptionText != null) descriptionText.maxVisibleCharacters = int.MaxValue;
        ApplyDescription();

        // EVERY new objective slides in, not only the first.
        //
        // animateAppearance used to switch itself off after one use, so the
        // opening step arrived with a flourish and every step after it silently
        // swapped its text — which is the one moment the player most needs to
        // notice, and the one that got the least attention.
        // A plate hidden by a cutscene cannot run coroutines; the entrance
        // plays when it is shown again instead of erroring and being skipped.
        if (!isActiveAndEnabled) { _pendingAppear = true; return; }
        PlayEntrance();
    }

    private bool _pendingAppear;

    private void PlayEntrance()
    {
        _pendingAppear = false;
        StartCoroutine(AppearRoutine());
        if (typewriter && descriptionText != null)
            _typing = StartCoroutine(TypeRoutine());
    }

    private void OnEnable()
    {
        if (_pendingAppear && !isCompleted) PlayEntrance();
    }

    // ==== ONE PLACE BUILDS THE LINE ====
    //
    // There used to be three: Setup composed it with the progress counter,
    // TypeRoutine then overwrote it with the bare label so the counter was
    // typed away, and UpdateProgress — the one that would have put it back —
    // was gated behind `_typing == null` and so could not. That is why the
    // plates stopped showing progress.
    //
    // The typewriter no longer touches the text at all. It reveals whatever is
    // there, so progress can change mid-reveal and the counter simply appears
    // with the rest of the line.
    private int _progressCurrent;
    private int _progressTarget;

    private string ComposeDescription()
    {
        // The counter and the done mark have parts of their own on the
        // current plate; the line is then just the objective.
        if (HasProgressParts) return baseDescription;
        if (isCompleted)
            return $"{baseDescription} <color=#E2C46E>({LocalizationManager.Tr("MISSION_DONE_TAG")})</color>";
        if (_progressTarget > 1)
            return $"{baseDescription} (<color=#FFD700>{_progressCurrent}</color>/{_progressTarget})";
        return baseDescription;
    }

    private void ApplyDescription()
    {
        if (descriptionText == null) return;
        WriteDesc(ComposeDescription());
        UpdateProgressParts();
        // While the typewriter is running it owns the reveal; otherwise the
        // whole line is visible.
        if (_typing == null) descriptionText.maxVisibleCharacters = int.MaxValue;
    }

    // Reveals the objective a character at a time. Unscaled: objectives are
    // handed out during dialogue and menus, where the game clock is often
    // stopped, and a line that never finishes typing is worse than none.
    private IEnumerator TypeRoutine()
    {
        // Glyph count, not string length: maxVisibleCharacters counts rendered
        // characters, so the <color> markup around the counter must not be
        // included or the line finishes typing early and looks truncated.
        descriptionText.maxVisibleCharacters = 0;
        descriptionText.ForceMeshUpdate();
        int total = descriptionText.textInfo.characterCount;

        if (total <= 0)
        {
            descriptionText.maxVisibleCharacters = int.MaxValue;
            _typing = null;
            yield break;
        }

        float shown = 0f;
        try
        {
            while (shown < total)
            {
                shown += Time.unscaledDeltaTime * typeSpeed;
                descriptionText.maxVisibleCharacters = Mathf.Clamp(Mathf.FloorToInt(shown), 0, total);
                yield return null;
            }
        }
        finally
        {
            // Interrupted or finished, the line ends up fully readable.
            if (descriptionText != null) descriptionText.maxVisibleCharacters = int.MaxValue;
            _typing = null;
        }
    }

    private IEnumerator AppearRoutine()
    {
        // ��ò� ���: �� �� ������ �������� ��'��� (���� ����� Layout Group).
        // �� ������ ����� �������� ������� (Bg) � ������ ��!
        if (backgroundImage == null) yield break;

        Transform visualTransform = backgroundImage.transform;

        CacheHome();
        Vector3 targetPos = _home;

        // ³������� �� �� 300 ������ ���� ��� ������
        Vector3 startPos = targetPos + new Vector3(-300f, 0, 0);

        float t = 0;
        while (t < 1)
        {
            // Unscaled: objectives are handed out mid-dialogue and mid-menu,
            // where the game clock is often stopped, and a plate frozen halfway
            // through sliding in is worse than one that simply appeared.
            t += Time.unscaledDeltaTime / Mathf.Max(0.05f, animationDuration);
            float curve = Mathf.SmoothStep(0, 1, t);

            // ������ ���������� �������� ��'���
            _appearAlpha = curve;

            // ������ �������� �������
            visualTransform.localPosition = Vector3.Lerp(startPos, targetPos, curve);
            yield return null;
        }
        visualTransform.localPosition = targetPos;
    }

    public void UpdateProgress(int current, int target)
    {
        if (isCompleted) return;

        _progressCurrent = current;
        _progressTarget = target;
        ApplyDescription();
    }

    public void CompleteMission()
    {
        if (isCompleted) return;
        isCompleted = true;

        if (titleText != null && !HasProgressParts) WriteTitle($"<s>{(_shownTitle ?? titleText.text)}</s>");

        // A half-typed line must not be left half-typed by being ticked off.
        if (_typing != null) { StopCoroutine(_typing); _typing = null; }
        ApplyDescription();

        if (isActiveAndEnabled) StartCoroutine(CompleteAnimationRoutine());
        else if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_QuestComplete);
    }

    public void SetCompletedStateInstant()
    {
        isCompleted = true;
        _setupCalled = true;
        CacheHome();
        if (_homeCached) backgroundImage.transform.localPosition = _home;
        CacheAuthoredLook();
        if (titleText != null && !HasProgressParts) WriteTitle($"<s>{(_shownTitle ?? titleText.text)}</s>");

        if (_typing != null) { StopCoroutine(_typing); _typing = null; }
        ApplyDescription();

        _appearAlpha = 1f;
    }

    // ==== THE COMPLETION BEAT ====
    //
    // Was: the whole plate turned pure white and faded back — a camera flash
    // on a dark, hand-drawn card, and the one that got stuck. Now the card
    // warms instead of blanching: the background takes on a little gold, a
    // soft band of light crosses it once, the title glints gold, and the card
    // gives a small nudge. Everything is temporary; the card ends exactly as
    // it was authored. Nothing permanent is added to it.
    [Header("Completion")]
    public Color completeGlow = new Color(0.86f, 0.68f, 0.28f, 1f);
    [Range(0f, 1f)] public float completeGlowAmount = 0.35f;
    public float completeDuration = 0.9f;

    private bool _completing;
    private RectTransform _sweepRoot;
    private static Sprite s_band;

    private IEnumerator CompleteAnimationRoutine()
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_QuestComplete);

        CacheAuthoredLook();
        _completing = true;
        Transform visual = backgroundImage != null ? backgroundImage.transform : transform;
        CacheHome();
        Vector3 restPos = _homeCached ? _home : visual.localPosition;

        Image band = BuildSweep();
        float width = _sweepRoot != null ? _sweepRoot.rect.width : 300f;

        float t = 0f;
        float dur = Mathf.Max(0.2f, completeDuration);
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            float swell = Mathf.Sin(k * Mathf.PI);              // 0 -> 1 -> 0

            if (backgroundImage != null && originalBgCached)
            {
                Color warm = Color.Lerp(originalBgColor, completeGlow, completeGlowAmount * swell);
                warm.a = originalBgColor.a;
                backgroundImage.color = warm;
            }
            if (titleText != null && _titleCached)
                titleText.color = Color.Lerp(_titleColour, completeGlow, 0.8f * swell);

            if (band != null)
            {
                float s01 = Mathf.SmoothStep(0f, 1f, k);
                band.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-70f, width + 70f, s01), 0f);
                band.color = new Color(1f, 0.9f, 0.7f, 0.22f * swell);
            }

            // A small nudge to the right and back: the card reacts to being
            // ticked off.
            visual.localPosition = restPos + new Vector3(swell * 8f, 0f, 0f);
            yield return null;
        }

        visual.localPosition = restPos;
        _completing = false;
        RestoreAuthoredLook();
    }

    // A strip of light clipped to the card, under its text. Built for the
    // beat and destroyed after it.
    private Image BuildSweep()
    {
        if (backgroundImage == null) return null;
        if (_sweepRoot != null) Destroy(_sweepRoot.gameObject);

        var root = new GameObject("CompleteSweep", typeof(RectTransform), typeof(RectMask2D), typeof(LayoutElement));
        root.GetComponent<LayoutElement>().ignoreLayout = true;
        _sweepRoot = (RectTransform)root.transform;
        _sweepRoot.SetParent(backgroundImage.transform, false);
        _sweepRoot.SetAsFirstSibling();
        _sweepRoot.anchorMin = Vector2.zero; _sweepRoot.anchorMax = Vector2.one;
        _sweepRoot.offsetMin = Vector2.zero; _sweepRoot.offsetMax = Vector2.zero;

        var go = new GameObject("Band", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(_sweepRoot, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(80f, Mathf.Max(60f, _sweepRoot.rect.height * 2.2f));
        rt.localRotation = Quaternion.Euler(0f, 0f, -20f);
        var img = go.GetComponent<Image>();
        img.sprite = BandSprite();
        img.raycastTarget = false;
        img.color = new Color(1f, 0.9f, 0.7f, 0f);
        return img;
    }

    private static Sprite BandSprite()
    {
        if (s_band != null) return s_band;
        const int w = 64, h = 4;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[w * h];
        for (int x = 0; x < w; x++)
        {
            float u = (x + 0.5f) / w - 0.5f;
            byte a = (byte)Mathf.RoundToInt(Mathf.Exp(-(u * u) / (2f * 0.16f * 0.16f)) * 255f);
            for (int y = 0; y < h; y++) px[y * w + x] = new Color32(255, 255, 255, a);
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        s_band = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        s_band.name = "MissionCompleteBand";
        return s_band;
    }
}