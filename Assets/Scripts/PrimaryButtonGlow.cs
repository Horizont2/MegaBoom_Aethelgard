using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

// Makes the main menu's primary button ("Start new journey!" / "Continue")
// read as THE button: a warm ember glow around it that breathes slowly,
// brightens under the cursor, a soft light that sweeps across its face every
// few seconds, and a gold label instead of the white the other buttons use.
//
// ==== WHY IT IS BUILT LIKE THIS ====
//
// Everything is drawn as children of the button, so it follows the button
// wherever the menu's vertical layout puts it and grows with the hover scale.
// The button carries a HorizontalLayoutGroup for its label, so every added
// child is marked ignoreLayout — otherwise the layout would squeeze the label
// to make room for the glow.
//
// Children draw over their parent, so the glow is a RING: its middle is fully
// transparent and only the band outside the button's edge (plus a thin rim on
// the edge itself) is lit. The dark face of the button stays dark.
//
// The two textures are made once, in code, and shared: a 9-sliced glow ring
// that fits any button size without stretching its corners, and a soft
// vertical band for the sweep. No assets to import, nothing to wire.
//
// Reduce Motion (Settings) turns the breathing and the sweep off; the glow
// stays, steady.
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class PrimaryButtonGlow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Glow")]
    public Color glowColor = new Color(1f, 0.59f, 0.2f, 1f);
    [Range(0f, 1f)] public float idleGlow = 0.55f;
    [Range(0f, 1f)] public float hoverGlow = 1f;
    [Tooltip("How far the glow reaches past the button's edge, in UI units.")]
    public float glowReach = 42f;
    public float pulseSeconds = 2.8f;
    [Range(0f, 1f)] public float pulseDepth = 0.35f;

    [Header("Light sweep")]
    public float sweepEverySeconds = 4.5f;
    public float sweepDuration = 1.1f;
    [Range(0f, 1f)] public float sweepStrength = 0.14f;

    [Header("Label")]
    public Color labelColor = new Color(1f, 0.85f, 0.52f, 1f);

    private const float CornerRadius = 8f;    // close to the menu button sprite's rounded corners

    private Image _glow;
    private RectTransform _sweep;
    private Image _sweepImage;
    private Button _button;
    private float _hover, _hoverTarget;
    private float _sweepClock, _sweepT = -1f;

    private static Sprite s_ring, s_band;

    private void Start()
    {
        var rt = (RectTransform)transform;
        _button = GetComponent<Button>();

        // ---- glow ring, under everything else inside the button ----
        var g = NewChild("PrimaryGlow", rt);
        g.SetAsFirstSibling();
        g.anchorMin = Vector2.zero; g.anchorMax = Vector2.one;
        g.offsetMin = new Vector2(-glowReach, -glowReach);
        g.offsetMax = new Vector2(glowReach, glowReach);
        _glow = g.gameObject.AddComponent<Image>();
        _glow.sprite = RingSprite(glowReach);
        _glow.type = Image.Type.Sliced;
        _glow.raycastTarget = false;

        // ---- light sweep, clipped to the button, above the glow and below the label ----
        var mask = NewChild("PrimarySweepMask", rt);
        mask.SetSiblingIndex(1);
        mask.anchorMin = Vector2.zero; mask.anchorMax = Vector2.one;
        mask.offsetMin = new Vector2(4f, 4f); mask.offsetMax = new Vector2(-4f, -4f);
        mask.gameObject.AddComponent<RectMask2D>();

        _sweep = NewChild("PrimarySweep", mask);
        _sweep.anchorMin = new Vector2(0f, 0.5f); _sweep.anchorMax = new Vector2(0f, 0.5f);
        _sweep.pivot = new Vector2(0.5f, 0.5f);
        _sweep.sizeDelta = new Vector2(70f, 260f);
        _sweep.localRotation = Quaternion.Euler(0f, 0f, -22f);
        _sweepImage = _sweep.gameObject.AddComponent<Image>();
        _sweepImage.sprite = BandSprite();
        _sweepImage.raycastTarget = false;
        _sweepImage.color = new Color(1f, 0.93f, 0.78f, 0f);

        // ---- gold label ----
        var label = GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.color = labelColor;

        _sweepClock = sweepEverySeconds * 0.5f;   // first sweep soon after the menu appears
    }

    private static RectTransform NewChild(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
        go.GetComponent<LayoutElement>().ignoreLayout = true;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    public void OnPointerEnter(PointerEventData e) => _hoverTarget = 1f;
    public void OnPointerExit(PointerEventData e) => _hoverTarget = 0f;

    private void Update()
    {
        if (_glow == null) return;
        float dt = Time.unscaledDeltaTime;
        bool calm = GameplaySettings.ReduceMotion;
        bool live = _button == null || _button.interactable;

        _hover = Mathf.MoveTowards(_hover, live ? _hoverTarget : 0f, dt * 6f);

        float breathe = calm ? 0.5f : 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (2f * Mathf.PI / Mathf.Max(0.1f, pulseSeconds)));
        float idle = idleGlow * (1f - pulseDepth + pulseDepth * breathe);
        float a = live ? Mathf.Lerp(idle, hoverGlow, _hover) : 0f;
        _glow.color = new Color(glowColor.r, glowColor.g, glowColor.b, a);

        // Sweep: a soft band crosses the face, then waits.
        if (calm || !live)
        {
            _sweepT = -1f;
            _sweepImage.color = new Color(1f, 0.93f, 0.78f, 0f);
            return;
        }
        if (_sweepT < 0f)
        {
            _sweepClock += dt;
            if (_sweepClock >= sweepEverySeconds) { _sweepClock = 0f; _sweepT = 0f; }
        }
        if (_sweepT >= 0f)
        {
            _sweepT += dt / Mathf.Max(0.1f, sweepDuration);
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_sweepT));
            float w = ((RectTransform)_sweep.parent).rect.width;
            _sweep.anchoredPosition = new Vector2(Mathf.Lerp(-80f, w + 80f, t), 0f);
            float fade = Mathf.Sin(Mathf.Clamp01(_sweepT) * Mathf.PI);
            _sweepImage.color = new Color(1f, 0.93f, 0.78f, sweepStrength * fade);
            if (_sweepT >= 1f) _sweepT = -1f;
        }
    }

    // ==== TEXTURES ====

    // A 9-sliced ring: transparent inside the button, a thin bright rim on the
    // edge, and a soft falloff that reaches `reach` units outside it. Drawn at
    // 2x and given twice the pixels-per-unit, so it stays smooth on large
    // screens while its borders still measure `reach + radius` UI units.
    private static Sprite RingSprite(float reach)
    {
        if (s_ring != null) return s_ring;
        const int scale = 2;
        float border = reach + CornerRadius;
        int size = Mathf.CeilToInt(border) * 2 * scale + 4;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[size * size];
        float half = size / (2f * scale);           // in UI units
        float inner = half - reach;                  // half-size of the button edge box
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float ux = (x + 0.5f) / scale - half, uy = (y + 0.5f) / scale - half;
            float qx = Mathf.Abs(ux) - (inner - CornerRadius), qy = Mathf.Abs(uy) - (inner - CornerRadius);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            float d = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - CornerRadius;   // signed distance to the edge

            float alpha;
            if (d >= 0f)
            {
                float k = d / (reach * 0.45f);
                alpha = 0.75f * Mathf.Exp(-k * k);
            }
            else
            {
                alpha = 0.32f * Mathf.Exp(d / 2.5f);   // faint rim just inside the edge
            }
            px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        float b = border * scale;
        s_ring = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f * scale, 0,
                               SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        s_ring.name = "PrimaryButtonGlowRing";
        return s_ring;
    }

    // A soft vertical band: bright in the middle, gone at both sides.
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
        s_band.name = "PrimaryButtonSweepBand";
        return s_band;
    }
}
