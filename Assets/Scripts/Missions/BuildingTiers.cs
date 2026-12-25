using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

// ==== A LEVEL THE PLAYER CAN SEE ====
//
// A camp building used to look the same at level 1 and level 5; only the props
// BuildingDressing piles round it changed. Our own building models carry their
// upgrades as groups instead:
//
//   Tier1 … Tier5   added on top of each other: level N shows Tier1..TierN
//   Until2 … Until5 shown only below that level: the thatch a level-3 tile roof
//                   replaces lives in Until3
//   FromAToB        shown from level A to level B (a lean-to that a later
//                   extension swallows)
//
// Put this component on the realModel (or anywhere under it). A model without it
// behaves exactly as before.
//
// Collision comes with the model as meshes named *_col, one set per group, so a
// tier's walls only block once the tier stands: on wake they become colliders
// and NavMesh holes (the camp NavMesh is baked without the later tiers), and
// their renderers go off. A construction-plan ghost uses the same model with
// `solid` off, `fixedLevel` 1 and the plan material.
//
// Upgrading to level N builds only TierN plank by plank (BuildAssembly.onlyUnder);
// what already stands stays standing. The first build (level 1) assembles the
// whole level-1 house, as before.
[DefaultExecutionOrder(-200)]
public class BuildingTiers : MonoBehaviour
{
    [Tooltip("Show this level on wake and keep it (a construction-plan ghost). 0: the building drives it.")]
    public int fixedLevel = 0;
    [Tooltip("Turn the *_col meshes into colliders and NavMesh holes. Off for a ghost.")]
    public bool solid = true;
    [Tooltip("Put this material on every renderer of the model (the ghost's plan material). Empty: keep the model's.")]
    public Material overrideMaterial;

    private static readonly Regex ColName = new Regex(@"_col(\.\d+)?$", RegexOptions.IgnoreCase);
    private static readonly Regex TierName = new Regex(@"^Tier(\d)$");
    private static readonly Regex UntilName = new Regex(@"^Until(\d)$");
    private static readonly Regex RangeName = new Regex(@"^From(\d)To(\d)$");

    private readonly List<(Transform t, int n)> _tiers = new List<(Transform, int)>();
    private readonly List<(Transform t, int n)> _untils = new List<(Transform, int)>();
    private readonly List<(Transform t, int a, int b)> _ranges = new List<(Transform, int, int)>();
    private bool _scanned;
    private int _shown = -1;

    private static readonly Regex LowerLod = new Regex(@"_LOD[1-9]\d*$");

    private void Awake()
    {
        foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
        {
            // A coarser LOD with no LODGroup above it would draw on top of
            // LOD0 (an import that did not group them): keep only LOD0 then.
            if (LowerLod.IsMatch(mf.name) && mf.GetComponentInParent<LODGroup>(true) == null)
            {
                var lr = mf.GetComponent<MeshRenderer>();
                if (lr != null) lr.enabled = false;
                continue;
            }
            var mr = mf.GetComponent<MeshRenderer>();
            if (!ColName.IsMatch(mf.name))
            {
                if (overrideMaterial != null && mr != null)
                {
                    var mats = mr.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = overrideMaterial;
                    mr.sharedMaterials = mats;
                }
                continue;
            }
            if (mr != null) mr.enabled = false;
            if (!solid || mf.sharedMesh == null) continue;
            var mc = mf.GetComponent<MeshCollider>();
            if (mc == null) mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            if (mf.GetComponent<UnityEngine.AI.NavMeshObstacle>() == null)
            {
                var b = mf.sharedMesh.bounds;
                var ob = mf.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                ob.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                ob.center = b.center;
                ob.size = b.size;
                ob.carving = true;
                ob.carveOnlyStationary = true;
            }
        }
        if (fixedLevel > 0) Show(fixedLevel, false);
    }

    // Collision meshes are not building parts: the assembly must not lay them.
    public static bool IsCollisionMesh(Transform t) => t != null && ColName.IsMatch(t.name);

    private void Scan()
    {
        if (_scanned) return;
        _scanned = true;
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            var m = TierName.Match(t.name);
            if (m.Success) { _tiers.Add((t, int.Parse(m.Groups[1].Value))); continue; }
            m = UntilName.Match(t.name);
            if (m.Success) { _untils.Add((t, int.Parse(m.Groups[1].Value))); continue; }
            m = RangeName.Match(t.name);
            if (m.Success) _ranges.Add((t, int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)));
        }
    }

    public static BuildingTiers Of(CampBuilding b)
    {
        if (b == null || b.realModel == null) return null;
        return b.realModel.GetComponentInChildren<BuildingTiers>(true);
    }

    // Show what this level has. With animate, groups that were not there grow in.
    public static void Apply(CampBuilding b, int level, bool animate)
    {
        var tiers = Of(b);
        if (tiers != null) tiers.Show(level, animate);
    }

    public void Show(int level, bool animate)
    {
        Scan();
        int before = _shown;
        foreach (var (t, n) in _tiers)
        {
            bool on = n <= level;
            if (t.gameObject.activeSelf == on) continue;
            t.gameObject.SetActive(on);
            if (on && animate && before >= 0 && n > before && isActiveAndEnabled) StartCoroutine(GrowIn(t));
        }
        foreach (var (t, n) in _untils)
        {
            bool on = level < n;
            if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
        }
        foreach (var (t, a, b) in _ranges)
        {
            bool on = level >= a && level <= b;
            if (t.gameObject.activeSelf == on) continue;
            t.gameObject.SetActive(on);
            if (on && animate && before >= 0 && a > before && isActiveAndEnabled) StartCoroutine(GrowIn(t));
        }
        _shown = level;
    }

    // Called as the build of `targetLevel` starts: the new tier is switched on
    // so the assembly can build it, and returned as the only thing to assemble.
    // Level 1 returns null: the whole first house is built, as it always was.
    public static Transform BeginBuild(CampBuilding b, int targetLevel)
    {
        var tiers = Of(b);
        if (tiers == null || targetLevel <= 1) return null;
        tiers.Scan();
        Transform root = null;
        foreach (var (t, n) in tiers._tiers)
        {
            if (n != targetLevel) continue;
            t.gameObject.SetActive(true);
            root = t;
        }
        return root;
    }

    // True for a part whose tier group is switched off: the assembly must not
    // pull a level-4 tower out of the ground during the level-1 build.
    public static bool HiddenByTier(Transform part, Transform modelRoot)
    {
        if (IsCollisionMesh(part)) return true;
        for (var t = part; t != null && t != modelRoot; t = t.parent)
            if (!t.gameObject.activeSelf && (TierName.IsMatch(t.name) || UntilName.IsMatch(t.name) || RangeName.IsMatch(t.name))) return true;
        return false;
    }

    private static IEnumerator GrowIn(Transform t)
    {
        Vector3 to = t.localScale;
        float d = 0.55f, e = 0f;
        while (e < d && t != null)
        {
            e += Time.deltaTime;
            float k = Mathf.Clamp01(e / d);
            // a little overshoot, then settle
            float s = 1f + 0.12f * Mathf.Sin(k * Mathf.PI) - (1f - k) * (1f - k) * 0.9f;
            t.localScale = to * Mathf.Max(0.05f, s);
            yield return null;
        }
        if (t != null) t.localScale = to;
    }
}
