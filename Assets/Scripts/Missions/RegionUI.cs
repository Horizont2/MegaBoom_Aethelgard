using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using System.Collections;
using System.Collections.Generic;

[RequireComponent(typeof(Image))]
public class RegionUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, ICanvasRaycastFilter
{
    [Header("Region Data")]
    public RegionData myRegionData;

    [Header("UI References")]
    public GameObject lockIcon;
    public Image borderImage;
    [Tooltip("��� ��� ����������� ������ ��� ��� ��� �������")]
    public Image stormLayer;

    [Header("Map Label (Ink on Paper)")]
    public TextMeshProUGUI mapLabelText;

    [Header("Level Indicator")]
    public Image levelIconImage;
    [Tooltip("���� ��������� 5 �������� ������� (Lv1, Lv2, Lv3, Lv4, Lv5)")]
    public Sprite[] levelSprites;

    [Header("AAA Polish")]
    public Image lightningFlashImage;
    public Sprite forestStorm;
    public Sprite desertStorm;
    public Sprite winterStorm;

    private Image regionImage;
    private MapPanelUI mainMapUI;

    [Header("Colors - Fill States")]
    public Color lockedColor = new Color(0.1f, 0.12f, 0.18f, 0.8f);
    public Color availableColor = new Color(1f, 0.9f, 0.6f, 0.15f);
    [Tooltip("Gold ink: a taken region is the player's, in the same gold as the capture that marked it.")]
    public Color conqueredColor = new Color(0.87f, 0.69f, 0.28f, 0.30f);

    [Header("Colors - Hover")]
    public Color hoverAvailableColor = new Color(0.6f, 0.4f, 1f, 0.4f);
    public Color hoverLockedColor = new Color(0.8f, 0.2f, 0.2f, 0.4f);
    public Color hoverConqueredColor = new Color(1f, 0.8f, 0.2f, 0.4f);

    [Header("Storm Visuals")]
    public Color darkFogColor = new Color(0.08f, 0.1f, 0.15f, 0.95f);
    public Color lightFogColor = new Color(0.15f, 0.18f, 0.25f, 0.95f);

    [Header("Mercenary Campaign Overlay (optional)")]
    // Toggled true whenever this region has an active mercenary campaign
    // marching against it. Drag a small icon/text GameObject that reads
    // "IN SIEGE" or similar. Left null → no visible indicator.
    public GameObject campaignOverlayObject;
    // Optional TMP that shows "MM:SS remaining". Updated per frame.
    public TextMeshProUGUI campaignTimerText;

    private float breathSpeed;
    private float breathOffset;
    private Color targetImageColor;
    private bool isHovered = false;
    // The biome tint of the fog, kept so the hover tint can be laid over it
    // each frame without building up.
    private Color stormTint = Color.white;

    void Awake()
    {
        regionImage = GetComponent<Image>();
        // Which region owns a point is decided in IsRaycastLocationValid. The
        // image's own alpha test would veto clicks on this region's lock, seal
        // and name wherever they stick out past the fill, so it is off.
        regionImage.alphaHitTestMinimumThreshold = 0f;
        if (stormLayer != null) stormTint = stormLayer.color;
        mainMapUI = FindFirstObjectByType<MapPanelUI>(FindObjectsInactive.Include);

        AddClickHandle(lockIcon);
        AddClickHandle(levelIconImage);
        AddClickHandle(mapLabelText);
        AddClickHandle(campaignOverlayObject);

        breathSpeed = Random.Range(0.4f, 0.8f);
        breathOffset = Random.Range(0f, 10f);
    }

    void OnEnable()
    {
        s_regions.Add(this);
        s_pickFrame = -1;

        MapTableInteract.OnMapFullyOpened += TriggerRevealAnimation;
        MapProgressionManager.OnMapStateChanged += RefreshUIState;

        UpdateRegionVisuals(false);
        RefreshUIState();
    }

    void OnDisable()
    {
        s_regions.Remove(this);
        s_pickFrame = -1;

        MapTableInteract.OnMapFullyOpened -= TriggerRevealAnimation;
        MapProgressionManager.OnMapStateChanged -= RefreshUIState;
    }

    void Update()
    {
        regionImage.color = Color.Lerp(regionImage.color, targetImageColor, Time.deltaTime * 10f);

        // Mercenary campaign overlay + countdown.
        RefreshCampaignOverlay();

        if (myRegionData != null && myRegionData.currentState == RegionState.Locked && stormLayer != null)
        {
            float stormPulse = (Mathf.Sin(Time.time * breathSpeed + breathOffset) + 1f) / 2f;

            Color storm;
            if (myRegionData.regionBiome == RegionBiome.Forest)
            {
                storm = Color.Lerp(darkFogColor, lightFogColor, stormPulse);
            }
            else
            {
                storm = stormTint;
                storm.a = Mathf.Lerp(0.7f, 0.95f, stormPulse);
            }

            // The fog is drawn over the region's own fill, so the hover tint on
            // the fill alone never shows on a locked region. Tint the fog too.
            if (isHovered)
                storm = Color.Lerp(storm, new Color(hoverLockedColor.r, hoverLockedColor.g, hoverLockedColor.b, storm.a), 0.35f);

            stormLayer.color = storm;
        }

        bool isSelected = mainMapUI != null && mainMapUI.GetCurrentRegion() == myRegionData && mainMapUI.IsPanelOpen();
        if (isSelected)
        {
            float pulse = (Mathf.Sin(Time.time * 4f) + 1.2f) * 0.5f;
            transform.localScale = Vector3.one * (1f + pulse * 0.05f);
        }
        else
        {
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one, Time.deltaTime * 10f);
        }
    }

    private void RefreshUIState()
    {
        RefreshLevelIcon();
        UpdateMapLabel();
    }

    // Toggles the campaign overlay + writes remaining-time to the timer TMP.
    // Throttled to 4 Hz — 24 RegionUI instances each doing a campaign scan
    // + potential TMP re-layout every frame added up on the map screen.
    // A MM:SS countdown only changes once a second anyway.
    private float overlayThrottle = 0f;
    private int lastShownSecond = -1;

    private void RefreshCampaignOverlay()
    {
        if (myRegionData == null) return;

        overlayThrottle -= Time.deltaTime;
        if (overlayThrottle > 0f) return;
        overlayThrottle = 0.25f;

        MercenaryCampaign c = null;
        if (MercenaryCampaignManager.Instance != null)
            c = MercenaryCampaignManager.Instance.FindByRegion(myRegionData.regionID);

        bool active = c != null && !c.resolved;

        if (campaignOverlayObject != null && campaignOverlayObject.activeSelf != active)
            campaignOverlayObject.SetActive(active);

        if (campaignTimerText != null)
        {
            if (active)
            {
                float remain = Mathf.Max(0f, c.TotalPhaseDuration - c.SecondsSinceStart());
                int totalSeconds = Mathf.FloorToInt(remain);
                if (totalSeconds != lastShownSecond)
                {
                    lastShownSecond = totalSeconds;
                    campaignTimerText.text = $"{totalSeconds / 60}:{totalSeconds % 60:D2}";
                }
            }
            else if (campaignTimerText.text.Length > 0)
            {
                campaignTimerText.text = string.Empty;
                lastShownSecond = -1;
            }
        }
    }

    private void UpdateMapLabel()
    {
        if (mapLabelText == null || myRegionData == null) return;

        if (myRegionData.currentState == RegionState.Locked)
        {
            mapLabelText.text = LocalizationManager.Tr("REGION_UNKNOWN_LABEL");
            mapLabelText.alpha = 0.3f;
        }
        else
        {
            mapLabelText.text = LocalizationManager.Tr(myRegionData.regionName).ToUpper();
            mapLabelText.alpha = 0.8f;
        }
    }

    private void UpdateRegionVisuals(bool hover)
    {
        isHovered = hover;
        RegionState state = myRegionData != null ? myRegionData.currentState : RegionState.Locked;

        if (lockIcon != null) lockIcon.SetActive(state == RegionState.Locked);

        if (state == RegionState.Locked)
        {
            targetImageColor = hover ? hoverLockedColor : lockedColor;

            if (stormLayer != null && !myRegionData.isNewlyUnlocked)
            {
                stormLayer.gameObject.SetActive(true);

                if (myRegionData != null)
                {
                    switch (myRegionData.regionBiome)
                    {
                        case RegionBiome.Forest:
                            if (forestStorm != null) stormLayer.sprite = forestStorm;
                            stormLayer.color = darkFogColor;
                            break;
                        case RegionBiome.Desert:
                            if (desertStorm != null) stormLayer.sprite = desertStorm;
                            stormLayer.color = new Color(0.8f, 0.6f, 0.3f, 0.9f);
                            break;
                        case RegionBiome.Winter:
                            if (winterStorm != null) stormLayer.sprite = winterStorm;
                            stormLayer.color = new Color(0.7f, 0.85f, 1f, 0.9f);
                            break;
                    }
                    stormTint = stormLayer.color;
                }
            }
        }
        else if (state == RegionState.Available)
        {
            targetImageColor = hover ? hoverAvailableColor : availableColor;
            if (stormLayer != null && !myRegionData.isNewlyUnlocked) stormLayer.gameObject.SetActive(false);
        }
        else if (state == RegionState.Conquered)
        {
            // Until the ink has spread the region still reads as it was.
            targetImageColor = InkPending ? availableColor : (hover ? hoverConqueredColor : conqueredColor);
            if (stormLayer != null) stormLayer.gameObject.SetActive(false);
        }
    }

    public void RefreshLevelIcon()
    {
        if (myRegionData == null || levelIconImage == null) return;

        if (myRegionData.currentState != RegionState.Conquered)
        {
            levelIconImage.gameObject.SetActive(false);
            return;
        }

        // The capture stamps the seal itself; until then it is not there.
        if (SealPending) { levelIconImage.gameObject.SetActive(false); return; }

        levelIconImage.gameObject.SetActive(true);
        int currentLevel = PlayerPrefs.GetInt("RegionLevel_" + myRegionData.regionID, 1);

        if (levelSprites != null && levelSprites.Length >= currentLevel && currentLevel > 0)
        {
            levelIconImage.sprite = levelSprites[currentLevel - 1];
        }

        // An upgrade bought on the map re-stamps the seal with the new level,
        // the same press that put the first one down.
        if (_shownLevel > 0 && currentLevel > _shownLevel && isActiveAndEnabled)
            StartCoroutine(StampSeal());
        _shownLevel = currentLevel;
    }

    public void DoLightningFlash()
    {
        if (lightningFlashImage != null && myRegionData.currentState == RegionState.Locked)
        {
            StartCoroutine(LightningFlashRoutine());
        }
    }

    private IEnumerator LightningFlashRoutine()
    {
        float duration = 0.2f;

        for (int i = 0; i < 2; i++)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float alpha = Mathf.Lerp(0.6f, 0f, elapsed / duration);
                lightningFlashImage.color = new Color(1, 1, 1, alpha);
                yield return null;
            }
            yield return new WaitForSeconds(0.05f);
        }

        lightningFlashImage.color = new Color(1, 1, 1, 0f);
    }

    private void TriggerRevealAnimation()
    {
        if (myRegionData == null) return;

        if (myRegionData.currentState == RegionState.Conquered && RegionCapture.IsPending(myRegionData.regionID))
        {
            if (!_capturing) StartCoroutine(CaptureRoutine());
            return;
        }

        if (myRegionData.currentState == RegionState.Available && myRegionData.isNewlyUnlocked)
        {
            // A neighbour that was just taken opens this one as part of its
            // own capture — the storm waits for it rather than lifting first.
            if (RegionCapture.PendingCaptorOf(myRegionData) != null) return;
            if (stormLayer != null) StartCoroutine(DissolveStormRoutine());
            myRegionData.isNewlyUnlocked = false;
        }
    }

    // ==== THE CAPTURE, SHOWN ONCE ====
    //
    // When the map opens on a region the player has just taken (RegionCapture):
    // the map glides to it (MapInteractiveViewer), gold ink spreads out from its
    // centre to its borders, and the region's level seal — the same icon that
    // stays there and changes with upgrades — is pressed down onto it with a
    // puff of dust and a "CAPTURED" line that fades. Then the storms over the
    // neighbours it opened lift one after another, each with a flash and a
    // dotted path drawn to it. All of it is the authored RegionCaptureFX.
    private const string CaptureFxPath = "UI/RegionCaptureFX";
    private bool _capturing;
    private bool _inkDone;
    private bool _sealStamped;

    private bool CapturePending => _capturing || (myRegionData != null && RegionCapture.IsPending(myRegionData.regionID));
    // Until the ink and the seal have each had their moment, the region looks
    // as it did before it was taken — including in the frames before the map
    // has finished opening.
    private bool InkPending => !_inkDone && CapturePending;
    private bool SealPending => !_sealStamped && CapturePending;
    private int _shownLevel = -1;

    private static float Ease(float k) { k = Mathf.Clamp01(k); return 1f - Mathf.Pow(1f - k, 3f); }

    private IEnumerator Wait(float seconds)
    {
        float t = 0f;
        while (t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
    }

    private IEnumerator CaptureRoutine()
    {
        _capturing = true;
        _inkDone = false;
        _sealStamped = false;
        int id = myRegionData.regionID;
        regionImage.color = availableColor;
        UpdateRegionVisuals(false);
        if (levelIconImage != null) levelIconImage.gameObject.SetActive(false);

        GameObject fxPrefab = Resources.Load<GameObject>(CaptureFxPath);
        GameObject fx = null;
        try
        {
            if (fxPrefab != null)
            {
                fx = Instantiate(fxPrefab, transform, false);
                // Above the region fill and its border, beneath the seal and the name.
                int under = levelIconImage != null ? levelIconImage.transform.GetSiblingIndex() : transform.childCount - 1;
                fx.transform.SetSiblingIndex(Mathf.Max(0, under));
            }
        }
        catch (System.Exception e) { Debug.LogError("[Map] Capture effect failed to build. " + e); fx = null; }

        RectTransform self = (RectTransform)transform;
        Vector2 size = self.rect.size;
        Image shape = fx != null ? fx.transform.Find("ShapeMask")?.GetComponent<Image>() : null;
        CanvasGroup shapeGroup = shape != null ? shape.GetComponent<CanvasGroup>() : null;
        RectTransform circle = fx != null ? fx.transform.Find("ShapeMask/InkCircle") as RectTransform : null;
        RectTransform fill = fx != null ? fx.transform.Find("ShapeMask/InkCircle/InkFill") as RectTransform : null;
        Image ring = fx != null ? fx.transform.Find("ShapeMask/InkRing")?.GetComponent<Image>() : null;
        Image dust = fx != null ? fx.transform.Find("Dust")?.GetComponent<Image>() : null;
        TextMeshProUGUI label = fx != null ? fx.transform.Find("CapturedLabel")?.GetComponent<TextMeshProUGUI>() : null;
        if (shape != null) { shape.sprite = regionImage.sprite; shape.preserveAspect = regionImage.preserveAspect; }
        if (fill != null) fill.sizeDelta = size;
        if (label != null) label.text = LocalizationManager.Tr("REGION_CAPTURED_STAMP");

        // The map's glide onto the region gets a moment first.
        yield return Wait(0.45f);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_QuestComplete);

        // Ink, from the centre out to the far corner.
        float maxR = size.magnitude * 0.5f + 20f;
        const float spread = 1.15f;
        for (float t = 0f; t < spread; t += Time.unscaledDeltaTime)
        {
            float r = maxR * Ease(t / spread);
            if (circle != null) circle.sizeDelta = new Vector2(r * 2f, r * 2f);
            if (ring != null)
            {
                ((RectTransform)ring.transform).sizeDelta = new Vector2(r * 2f + 26f, r * 2f + 26f);
                Color rc = ring.color; rc.a = 0.95f * (1f - Mathf.Clamp01((t / spread - 0.75f) / 0.25f)); ring.color = rc;
            }
            yield return null;
        }

        // The region takes the gold for itself; the ink layer bows out.
        _inkDone = true;
        UpdateRegionVisuals(false);
        StartCoroutine(FadeGroup(shapeGroup, 0.45f));

        // The seal.
        _sealStamped = true;
        RefreshLevelIcon();
        yield return StampSeal(dust);

        if (label != null) StartCoroutine(FadeLabel(label, 0.3f, 2.2f));

        // The neighbours it opened, one after another.
        yield return Wait(0.35f);
        yield return OpenNeighbours(fx);

        yield return Wait(1.6f);
        RegionCapture.Clear(id);
        _capturing = false;
        if (fx != null) Destroy(fx);
    }

    private IEnumerator StampSeal(Image dust = null)
    {
        if (levelIconImage == null || !levelIconImage.gameObject.activeInHierarchy) yield break;
        Transform icon = levelIconImage.transform;
        Vector3 rest = Vector3.one;
        Color c = levelIconImage.color;
        const float press = 0.42f;
        for (float t = 0f; t < press; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / press);
            float s = 2.2f - 1.2f * Ease(k) + Mathf.Sin(k * Mathf.PI) * 0.06f;
            icon.localScale = rest * s;
            c.a = Mathf.Clamp01(k * 3f); levelIconImage.color = c;
            yield return null;
        }
        icon.localScale = rest;
        c.a = 1f; levelIconImage.color = c;
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.Camp_BuildDone);

        // A ring of dust knocked out by the press.
        if (dust == null) yield break;
        var drt = (RectTransform)dust.transform;
        drt.position = icon.position;
        Color dc = dust.color;
        for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.6f;
            drt.localScale = Vector3.one * (0.6f + 0.9f * Ease(k));
            dc.a = 0.55f * (1f - k); dust.color = dc;
            yield return null;
        }
        dc.a = 0f; dust.color = dc;
    }

    private IEnumerator OpenNeighbours(GameObject fx)
    {
        if (myRegionData.neighboringRegions == null) yield break;
        var all = FindObjectsByType<RegionUI>(FindObjectsSortMode.None);
        foreach (var n in myRegionData.neighboringRegions)
        {
            if (n == null || !n.isNewlyUnlocked || n.currentState != RegionState.Available) continue;
            RegionUI node = null;
            foreach (var r in all) if (r != null && r.myRegionData == n) { node = r; break; }
            if (node == null) { n.isNewlyUnlocked = false; continue; }

            node.OpenFromCapture();
            if (fx != null) StartCoroutine(DrawPath(fx.transform as RectTransform, node));
            yield return Wait(0.4f);
        }
    }

    // Called by the captor: lightning across the storm, then it lifts.
    public void OpenFromCapture()
    {
        if (myRegionData == null) return;
        myRegionData.isNewlyUnlocked = false;
        if (lightningFlashImage != null) StartCoroutine(LightningFlashRoutine());
        if (stormLayer != null) StartCoroutine(DissolveStormRoutine());
    }

    private IEnumerator DrawPath(RectTransform fx, RegionUI target)
    {
        var dotTpl = fx.Find("PathDot")?.gameObject;
        var labelTpl = fx.Find("OpenedLabel")?.gameObject;
        Vector2 a = new Vector2(0f, 40f);
        Vector2 b = fx.InverseTransformPoint(target.transform.position);
        Vector2 dir = b - a;
        Vector2 mid = (a + b) * 0.5f + new Vector2(-dir.y, dir.x).normalized * dir.magnitude * 0.12f;
        b += -dir.normalized * 40f;   // stop short of the name written at its centre

        if (dotTpl != null)
        {
            int count = Mathf.Clamp(Mathf.RoundToInt(dir.magnitude / 26f), 4, 40);
            for (int i = 0; i <= count; i++)
            {
                float u = i / (float)count;
                Vector2 p = (1 - u) * (1 - u) * a + 2 * (1 - u) * u * mid + u * u * b;
                var dot = Instantiate(dotTpl, fx, false);
                dot.SetActive(true);
                ((RectTransform)dot.transform).anchoredPosition = p;
                yield return Wait(0.8f / count);
            }
        }
        if (labelTpl != null)
        {
            var lbl = Instantiate(labelTpl, fx, false);
            lbl.SetActive(true);
            ((RectTransform)lbl.transform).anchoredPosition = (Vector2)fx.InverseTransformPoint(target.transform.position) + new Vector2(0f, 46f);
            var tmp = lbl.GetComponent<TextMeshProUGUI>();
            if (tmp != null) { tmp.text = LocalizationManager.Tr("REGION_OPENED_STAMP"); StartCoroutine(FadeLabel(tmp, 0.3f, 2.4f)); }
        }
    }

    private IEnumerator FadeGroup(CanvasGroup g, float seconds)
    {
        if (g == null) yield break;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { g.alpha = 1f - t / seconds; yield return null; }
        g.alpha = 0f;
    }

    private IEnumerator FadeLabel(TextMeshProUGUI l, float fadeIn, float hold)
    {
        Color c = l.color;
        for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime) { c.a = t / fadeIn; l.color = c; yield return null; }
        c.a = 1f; l.color = c;
        yield return Wait(hold);
        for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime) { if (l == null) yield break; c.a = 1f - t / 0.5f; l.color = c; yield return null; }
        if (l != null) { c.a = 0f; l.color = c; }
    }

    private IEnumerator DissolveStormRoutine()
    {
        stormLayer.gameObject.SetActive(true);
        float duration = 2.5f;
        float elapsed = 0f;

        Vector3 startScale = stormLayer.transform.localScale;
        Vector3 targetScale = startScale * 1.4f;

        Color startColor = stormLayer.color;
        Color targetTransparent = new Color(startColor.r, startColor.g, startColor.b, 0f);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float smoothT = 1f - Mathf.Pow(1f - t, 3f);

            stormLayer.transform.localScale = Vector3.Lerp(startScale, targetScale, smoothT);
            stormLayer.color = Color.Lerp(startColor, targetTransparent, smoothT);

            yield return null;
        }

        stormLayer.gameObject.SetActive(false);
        stormLayer.transform.localScale = startScale;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_Click);
        UpdateRegionVisuals(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        // Moving onto this region's own lock, seal or name is not leaving it.
        GameObject now = eventData.pointerCurrentRaycast.gameObject;
        if (now != null && now.transform.IsChildOf(transform)) return;
        UpdateRegionVisuals(false);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (mainMapUI != null && myRegionData != null)
        {
            // Cinematic dolly to the clicked region before opening the
            // detail panel — the smooth zoom is what reads as AAA. The
            // viewer's Update() lerps localScale + anchoredPosition over
            // its own smoothing window, so we just set the target and
            // let it glide.
            MapInteractiveViewer viewer = FindFirstObjectByType<MapInteractiveViewer>();
            if (viewer != null) viewer.FocusOnNode(GetComponent<RectTransform>(), false);

            mainMapUI.OpenPanel(myRegionData, transform.position);
        }
    }

    // ==== WHICH REGION IS UNDER THE POINTER ====
    //
    // Every region's image covers its whole bounding rect, and the rects
    // overlap. The image's alpha test only knew the fill sprite, so the lock,
    // the level seal, the name and the status badge - placed by the rect's
    // centre and corner, not by the shape - often sat over a neighbour or over
    // empty map, and a click on them went there. The fog and outline are also
    // stretched to the rect while the fill keeps its aspect, so their edges
    // did not match the fill either.
    //
    // So one map-wide pick decides which region owns a point, and each region
    // accepts a raycast (for its fill and for its children) only when it is
    // that region. Regions are walked top-down in draw order: a region's
    // handles win, then the first region whose drawn shape solidly covers the
    // point. A fogged region hides anything drawn beneath it.

    private const float SolidAlpha = 0.5f;
    private const float EdgeAlpha = 0.1f;
    private const float HandlePad = 4f;

    private static readonly List<RegionUI> s_regions = new List<RegionUI>();
    private static readonly HashSet<Texture2D> s_unreadable = new HashSet<Texture2D>();
    private static int s_pickFrame = -1;
    private static Vector2 s_pickPoint;
    private static Camera s_pickCamera;
    private static RegionUI s_picked;

    // All regions are siblings under the map, so sibling order is draw order.
    private sealed class DrawOrder : IComparer<RegionUI>
    {
        public int Compare(RegionUI a, RegionUI b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex());
    }
    private static readonly DrawOrder s_drawOrder = new DrawOrder();

    private readonly List<RectTransform> handleRects = new List<RectTransform>();
    private readonly List<Graphic> handleGraphics = new List<Graphic>();

    // Something drawn on the region that the player will aim at (its lock,
    // seal, name, a status badge). A click on it acts on this region even
    // where it overhangs a neighbour. It is made raycastable so the pointer
    // is caught past the region's own rect; the pick still decides.
    public void AddClickHandle(Component handle)
    {
        if (handle != null) AddClickHandle(handle.gameObject);
    }

    public void AddClickHandle(GameObject handle)
    {
        if (handle == null) return;
        RectTransform rt = handle.transform as RectTransform;
        if (rt == null || handleRects.Contains(rt)) return;
        Graphic g = handle.GetComponent<Graphic>();
        if (g != null) g.raycastTarget = true;
        handleRects.Add(rt);
        handleGraphics.Add(g);
        s_pickFrame = -1;
    }

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        return PickAt(screenPoint, eventCamera) == this;
    }

    public static RegionUI PickAt(Vector2 screenPoint, Camera cam)
    {
        // The raycaster asks once per graphic; the answer is the same for all.
        if (s_pickFrame == Time.frameCount && s_pickPoint == screenPoint && s_pickCamera == cam) return s_picked;
        s_pickFrame = Time.frameCount;
        s_pickPoint = screenPoint;
        s_pickCamera = cam;

        s_regions.Sort(s_drawOrder);

        RegionUI handleOwner = null, shapeOwner = null, edgeOwner = null;
        float edgeBest = EdgeAlpha;
        for (int i = s_regions.Count - 1; i >= 0; i--)
        {
            RegionUI r = s_regions[i];
            if (r == null || !r.isActiveAndEnabled) continue;
            if (r.HandleContains(screenPoint, cam)) { handleOwner = r; break; }

            float c = r.Coverage(screenPoint, cam);
            if (c >= SolidAlpha)
            {
                if (shapeOwner == null) shapeOwner = r;
                if (r.IsFogged) break;
            }
            else if (shapeOwner == null && c > edgeBest)
            {
                // Antialiased rim only: keep the strongest, in case nothing solid is here.
                edgeOwner = r;
                edgeBest = c;
            }
        }

        s_picked = handleOwner != null ? handleOwner : (shapeOwner != null ? shapeOwner : edgeOwner);
        return s_picked;
    }

    private bool IsFogged => stormLayer != null && stormLayer.isActiveAndEnabled && stormLayer.color.a >= SolidAlpha;

    private bool HandleContains(Vector2 screenPoint, Camera cam)
    {
        for (int i = 0; i < handleRects.Count; i++)
        {
            RectTransform h = handleRects[i];
            if (h == null || !h.gameObject.activeInHierarchy) continue;
            Graphic g = handleGraphics[i];
            if (g != null && (!g.enabled || g.color.a < 0.05f)) continue;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(h, screenPoint, cam, out Vector2 local)) continue;

            // Kept inside the handle's own rect: that rect is what the raycaster
            // tests the handle against, so a point outside it would never arrive.
            Rect area = h.rect;
            if (g is TMP_Text text && text.textInfo != null && text.textInfo.characterCount > 0)
            {
                // A name is as wide as its letters (and a little slack), not its box.
                Bounds b = text.textBounds;
                area = Rect.MinMaxRect(Mathf.Max(area.xMin, b.min.x - HandlePad), Mathf.Max(area.yMin, b.min.y - HandlePad),
                                       Mathf.Min(area.xMax, b.max.x + HandlePad), Mathf.Min(area.yMax, b.max.y + HandlePad));
            }
            if (area.Contains(local)) return true;
        }
        return false;
    }

    // How solidly this region's drawn shape covers the point, 0..1. The fog and
    // the outline count too: they are what a locked region and a border look
    // like, and each is sampled the way it is drawn.
    private float Coverage(Vector2 screenPoint, Camera cam)
    {
        // Only inside the region's own rect: that is what the raycaster tests
        // its fill against (the fog grows past it while it lifts).
        if (!RectTransformUtility.RectangleContainsScreenPoint(regionImage.rectTransform, screenPoint, cam)) return 0f;

        float c = LayerCoverage(regionImage, screenPoint, cam);
        if (c < 1f && IsFogged)
            c = Mathf.Max(c, LayerCoverage(stormLayer, screenPoint, cam));
        if (c < 1f && borderImage != null && borderImage.isActiveAndEnabled)
            c = Mathf.Max(c, LayerCoverage(borderImage, screenPoint, cam));
        return c;
    }

    private static float LayerCoverage(Image img, Vector2 screenPoint, Camera cam)
    {
        if (img == null) return 0f;
        RectTransform rt = img.rectTransform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPoint, cam, out Vector2 local)) return 0f;

        Sprite sprite = img.overrideSprite;
        Rect rect = img.GetPixelAdjustedRect();
        if (sprite != null && img.preserveAspect && img.type == Image.Type.Simple)
            rect = FitAspect(rect, sprite.rect.size, rt.pivot);
        if (!rect.Contains(local)) return 0f;

        // Nothing to go by but the rect.
        if (sprite == null || img.type != Image.Type.Simple) return 1f;
        Texture2D tex = sprite.texture;
        if (tex == null || s_unreadable.Contains(tex)) return 1f;

        float u = (local.x - rect.x) / rect.width;
        float v = (local.y - rect.y) / rect.height;
        try
        {
            Rect tr = sprite.textureRect;
            return tex.GetPixelBilinear((tr.x + u * tr.width) / tex.width, (tr.y + v * tr.height) / tex.height).a;
        }
        catch (System.Exception)
        {
            // Not Read/Write enabled, or packed tight in an atlas.
            s_unreadable.Add(tex);
            Debug.LogWarning("[Map] Region sprite '" + sprite.name + "' cannot be read, so its whole rect counts as the region. " +
                             "Turn on Read/Write in its import settings.", img);
            return 1f;
        }
    }

    // The rect a Simple image with Preserve Aspect actually draws into.
    private static Rect FitAspect(Rect r, Vector2 spriteSize, Vector2 pivot)
    {
        if (spriteSize.x <= 0f || spriteSize.y <= 0f || r.width <= 0f || r.height <= 0f) return r;
        float spriteRatio = spriteSize.x / spriteSize.y;
        if (spriteRatio > r.width / r.height)
        {
            float h = r.width / spriteRatio;
            r.y += (r.height - h) * pivot.y;
            r.height = h;
        }
        else
        {
            float w = r.height * spriteRatio;
            r.x += (r.width - w) * pivot.x;
            r.width = w;
        }
        return r;
    }
}