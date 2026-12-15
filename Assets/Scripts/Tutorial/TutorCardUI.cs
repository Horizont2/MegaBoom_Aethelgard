using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

// The small card a tutorial step is shown on: the keys to press, a few words,
// and — when the hint has one — a short looping clip above it.
//
// It never pauses the game and never takes input. It slides up, stays while
// the step is open, ticks itself off with a check mark when the player has
// done the thing, and goes. The prefab is Resources/UI/TutorCard; this only
// lays out what it is given.
public class TutorCardUI : MonoBehaviour
{
    public CanvasGroup group;
    public RectTransform card;
    public Image[] keySlots;
    public TextMeshProUGUI label;
    public Image check;
    public RectTransform videoFrame;
    public RawImage videoImage;
    [Tooltip("The red band on the card's top edge: TRAINING for a step to do, TIP for one to know, DONE (green) once it is done.")]
    public Image band;
    public TextMeshProUGUI bandLabel;

    private static readonly Color BandStep = new Color(0.545f, 0.18f, 0.18f, 0.92f);
    private static readonly Color BandDone = new Color(0.25f, 0.38f, 0.18f, 0.92f);
    private static readonly Color LabelColor = new Color(0.953f, 0.925f, 0.878f, 1f);
    private static readonly Color LabelDone = new Color(0.91f, 0.94f, 0.85f, 1f);

    [Header("Key art (Assets/GameUI/Keys)")]
    public Sprite keyW, keyA, keyS, keyD, keyE, keyF, keyQ, keyShift;
    public Sprite mouseLeft, mouseRight, mouseWheel, mouseDrag;

    public Sprite SpriteFor(Tutor.Key k)
    {
        switch (k)
        {
            case Tutor.Key.W: return keyW;
            case Tutor.Key.A: return keyA;
            case Tutor.Key.S: return keyS;
            case Tutor.Key.D: return keyD;
            case Tutor.Key.E: return keyE;
            case Tutor.Key.F: return keyF;
            case Tutor.Key.Q: return keyQ;
            case Tutor.Key.Shift: return keyShift;
            case Tutor.Key.LMB: return mouseLeft;
            case Tutor.Key.RMB: return mouseRight;
            case Tutor.Key.Wheel: return mouseWheel;
            case Tutor.Key.Drag: return mouseDrag;
        }
        return null;
    }

    private const float PadX = 26f, KeyH = 46f, KeyGap = 8f, TextGap = 18f, CheckRoom = 52f;
    private const float MinWidth = 300f, MaxWidth = 820f;
    // The card grows with its words (up to two lines) instead of letting a
    // long line spill out of a fixed 86-pixel box.
    private const float MinHeight = 84f, PadY = 20f;

    private Vector2 _home;
    private Coroutine _anim;
    private VideoPlayer _video;
    private RenderTexture _videoRT;

    private static TutorCardUI s_inst;

    public static TutorCardUI Get()
    {
        if (s_inst != null) return s_inst;
        var prefab = Resources.Load<TutorCardUI>("UI/TutorCard");
        if (prefab == null) return null;
        s_inst = Instantiate(prefab);
        s_inst.name = "TutorCard";
        DontDestroyOnLoad(s_inst.gameObject);
        // The card writes its own words; the bulk translator must not.
        if (s_inst.GetComponent<NoAutoLocalize>() == null) s_inst.gameObject.AddComponent<NoAutoLocalize>();
        return s_inst;
    }

    private void Awake()
    {
        if (card != null) _home = card.anchoredPosition;
        if (group != null) group.alpha = 0f;
        if (check != null) check.gameObject.SetActive(false);
        if (videoFrame != null) videoFrame.gameObject.SetActive(false);
    }

    public bool Visible => group != null && group.alpha > 0.01f;

    public void Show(Sprite[] keys, string text, VideoClip clip, bool isStep = true)
    {
        if (_anim != null) StopCoroutine(_anim);
        Layout(keys, text);
        SetBand(isStep ? "TUT_CAPTION_STEP" : "TUT_CAPTION_TIP", BandStep);
        SetVideo(clip);
        if (check != null) check.gameObject.SetActive(false);
        if (label != null) label.color = LabelColor;
        _anim = StartCoroutine(Slide(true));
    }

    // Ticks the step off and takes the card away.
    public void Complete()
    {
        if (_anim != null) StopCoroutine(_anim);
        _anim = StartCoroutine(CompleteRoutine());
    }

    public void Hide()
    {
        if (_anim != null) StopCoroutine(_anim);
        _anim = StartCoroutine(Slide(false));
    }

    private void Layout(Sprite[] keys, string text)
    {
        float x = PadX;
        int used = 0;
        if (keySlots != null)
        {
            for (int i = 0; i < keySlots.Length; i++)
            {
                var img = keySlots[i];
                if (img == null) continue;
                Sprite s = keys != null && i < keys.Length ? keys[i] : null;
                img.gameObject.SetActive(s != null);
                if (s == null) continue;
                img.sprite = s;
                float aspect = s.rect.height > 0f ? s.rect.width / s.rect.height : 1f;
                var rt = img.rectTransform;
                rt.sizeDelta = new Vector2(KeyH * aspect, KeyH);
                rt.anchoredPosition = new Vector2(x, 0f);
                x += KeyH * aspect + KeyGap;
                used++;
            }
        }
        if (used > 0) x += TextGap - KeyGap;

        float textW = 0f;
        if (label != null)
        {
            label.text = text ?? "";
            label.enableWordWrapping = false;
            textW = Mathf.Min(label.GetPreferredValues(label.text).x, MaxWidth - x - CheckRoom - PadX);
            // Too long for one line: let it wrap at the widest the card goes.
            label.enableWordWrapping = textW >= MaxWidth - x - CheckRoom - PadX - 1f;
            label.rectTransform.anchoredPosition = new Vector2(x, 0f);
            label.rectTransform.sizeDelta = new Vector2(Mathf.Max(40f, textW), label.rectTransform.sizeDelta.y);
        }

        float width = Mathf.Clamp(x + textW + CheckRoom + PadX * 0.5f, MinWidth, MaxWidth);
        float height = MinHeight;
        if (label != null)
        {
            float textH = label.GetPreferredValues(label.text, Mathf.Max(40f, textW), 0f).y;
            label.rectTransform.sizeDelta = new Vector2(label.rectTransform.sizeDelta.x, textH + 4f);
            height = Mathf.Max(MinHeight, textH + PadY * 2f);
        }
        if (card != null)
        {
            card.sizeDelta = new Vector2(width, height);
            // The clip, when there is one, sits just above the card and its band.
            if (videoFrame != null) videoFrame.anchoredPosition = new Vector2(videoFrame.anchoredPosition.x, _home.y + height + 26f);
        }
    }

    private void SetBand(string key, Color color)
    {
        if (band != null) band.color = color;
        if (bandLabel == null) return;
        bandLabel.text = LocalizationManager.Tr(key);
        if (band != null)
        {
            float w = bandLabel.GetPreferredValues(bandLabel.text).x + 38f;
            band.rectTransform.sizeDelta = new Vector2(w, band.rectTransform.sizeDelta.y);
        }
    }

    private void SetVideo(VideoClip clip)
    {
        if (videoFrame == null || videoImage == null) return;
#if UNITY_WEBGL && !UNITY_EDITOR
        clip = null;
#endif
        if (clip == null)
        {
            if (_video != null) _video.Stop();
            videoFrame.gameObject.SetActive(false);
            return;
        }
        if (_video == null)
        {
            _video = videoImage.gameObject.AddComponent<VideoPlayer>();
            _video.playOnAwake = false;
            _video.isLooping = true;
            _video.audioOutputMode = VideoAudioOutputMode.None;
            _video.renderMode = VideoRenderMode.RenderTexture;
            _videoRT = new RenderTexture(640, 360, 0) { name = "TutorCardVideo" };
            _video.targetTexture = _videoRT;
            videoImage.texture = _videoRT;
        }
        videoFrame.gameObject.SetActive(true);
        _video.clip = clip;
        _video.Play();
    }

    private IEnumerator Slide(bool show)
    {
        float from = group != null ? group.alpha : 0f, to = show ? 1f : 0f;
        Vector2 off = new Vector2(0f, -26f);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.28f)
        {
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
            if (group != null) group.alpha = Mathf.Lerp(from, to, e);
            if (card != null) card.anchoredPosition = show ? Vector2.Lerp(_home + off, _home, e) : Vector2.Lerp(_home, _home + off, e);
            yield return null;
        }
        if (group != null) group.alpha = to;
        if (card != null) card.anchoredPosition = show ? _home : _home + off;
        if (!show && _video != null) { _video.Stop(); videoFrame.gameObject.SetActive(false); }
        _anim = null;
    }

    private IEnumerator CompleteRoutine()
    {
        if (check != null)
        {
            check.gameObject.SetActive(true);
            var rt = check.rectTransform;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.3f)
            {
                float k = Mathf.Clamp01(t);
                float e = 1f + 2.4f * Mathf.Pow(k - 1f, 3f) + 1.4f * Mathf.Pow(k - 1f, 2f);
                rt.localScale = Vector3.one * Mathf.Max(0f, e);
                yield return null;
            }
            rt.localScale = Vector3.one;
        }
        if (label != null) label.color = LabelDone;
        SetBand("TUT_CAPTION_DONE", BandDone);
        if (AudioManager.Instance != null && AudioManager.Instance.HasEvent(AudioID.UI_QuestComplete))
            AudioManager.Instance.PlayUI(AudioID.UI_QuestComplete);
        float wait = 0.85f;
        while (wait > 0f) { wait -= Time.unscaledDeltaTime; yield return null; }
        yield return Slide(false);
    }

    private void OnDestroy()
    {
        if (_videoRT != null) { _videoRT.Release(); Destroy(_videoRT); }
        if (s_inst == this) s_inst = null;
    }
}
