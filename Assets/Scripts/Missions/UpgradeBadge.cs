using System.Text.RegularExpressions;
using UnityEngine;

// ==== "THIS BUILDING CAN BE UPGRADED", SAID PLAINLY ====
//
// The old notice was a light sweeping over the building. Testers did not read
// it as anything, and with the new models it ended up inside the walls. This
// is a plate in the HUD's own look (the dark Map_bg disc, the gold Map_stroke
// ring) with a hammer and an up-arrow, floating over the roof.
//
// CampBuilding still decides WHEN: it points upgradeGlimmer at this object and
// switches it on when the next level is affordable and no upgrade is running,
// and off otherwise, with its chime. This only decides WHERE it floats and how
// it moves.
//
// Where: above the roof the building has NOW. The models grow a storey, a
// tower or a chimney per level, so a fixed height would sit inside a level-5
// roof or hang far over a level-1 hut. Each time it is shown, when the level
// changes, and once a second while it is up, it takes the combined bounds of
// the model's visible parts (the active tiers' LOD0 meshes; collision meshes,
// coarser LODs and switched-off renderers left out) and floats over their
// centre, clear of the highest point. A plot not built yet has no model: the
// construction plan stands in for it.
public class UpgradeBadge : MonoBehaviour
{
    [Header("Placement")]
    [Tooltip("Gap in metres between the highest point of the building and the bottom of the plate.")]
    public float clearance = 0.8f;
    [Tooltip("Plate diameter in metres; half of it is added so the gap is to its edge, not its centre.")]
    public float plateSize = 1.45f;
    [Tooltip("Height over the building's origin when there is no model to measure.")]
    public float fallbackHeight = 6f;

    [Header("Motion (as in the approved mockup)")]
    public float bobHeight = 0.07f;
    public float bobPeriod = 3f;
    [Tooltip("The highlight that runs once round the gold ring.")]
    public Transform ringGlint;
    public float glintPeriod = 3f;
    [Tooltip("The soft light behind the glyph; its alpha breathes between the two values.")]
    public SpriteRenderer glyphGlow;
    public float glowMin = 0.10f;
    public float glowMax = 0.80f;
    public float glowPeriod = 1.5f;

    private static readonly Regex CollisionName = new Regex(@"_col(\.\d+)?$", RegexOptions.IgnoreCase);
    private static readonly Regex LowerLod = new Regex(@"_LOD[1-9]\d*$");

    private CampBuilding _building;
    private Camera _cam;
    private Vector3 _anchor;
    private Vector3 _baseScale;
    private int _measuredLevel = int.MinValue;
    private float _nextMeasure;

    private void Awake()
    {
        _baseScale = transform.localScale;
        _building = GetComponentInParent<CampBuilding>();
    }

    private void OnEnable()
    {
        Measure();
        LateUpdate();   // in place on the first frame it is seen, not a frame late
    }

    private void LateUpdate()
    {
        if (_building != null && (_building.currentLevel != _measuredLevel || Time.time >= _nextMeasure))
            Measure();

        float t = Time.time;
        transform.position = _anchor + Vector3.up * (Mathf.Sin(t * 2f * Mathf.PI / bobPeriod) * bobHeight);

        if (_cam == null) _cam = Camera.main;
        if (_cam != null) transform.rotation = _cam.transform.rotation;

        // A parent scaled for its model must not resize the plate.
        Vector3 ps = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        transform.localScale = new Vector3(_baseScale.x / Safe(ps.x), _baseScale.y / Safe(ps.y), _baseScale.z / Safe(ps.z));

        if (ringGlint != null)
            ringGlint.localRotation = Quaternion.Euler(0f, 0f, 90f - 360f * Mathf.Repeat(t / glintPeriod, 1f));

        if (glyphGlow != null)
        {
            Color c = glyphGlow.color;
            c.a = Mathf.Lerp(glowMin, glowMax, 0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI / glowPeriod));
            glyphGlow.color = c;
        }
    }

    private void Measure()
    {
        _nextMeasure = Time.time + 1f;
        _measuredLevel = _building != null ? _building.currentLevel : int.MinValue;

        Bounds b;
        if ((_building != null && TryBounds(_building.realModel, out b)) ||
            (_building != null && TryBounds(_building.ghostModel, out b)))
        {
            _anchor = new Vector3(b.center.x, b.max.y + clearance + plateSize * 0.5f, b.center.z);
            return;
        }

        Transform root = _building != null ? _building.transform : transform.parent;
        _anchor = (root != null ? root.position : transform.position) + Vector3.up * fallbackHeight;
    }

    private static bool TryBounds(GameObject model, out Bounds bounds)
    {
        bounds = default;
        if (model == null || !model.activeInHierarchy) return false;

        bool any = false;
        foreach (var r in model.GetComponentsInChildren<Renderer>(false))
        {
            if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
            string n = r.name;
            if (CollisionName.IsMatch(n) || LowerLod.IsMatch(n)) continue;
            if (any) bounds.Encapsulate(r.bounds);
            else { bounds = r.bounds; any = true; }
        }
        return any;
    }

    private static float Safe(float v) => Mathf.Abs(v) < 0.0001f ? 1f : v;
}
