using System.Collections.Generic;
using UnityEngine;

// A camp building that goes up plank by plank.
//
// Construction used to sink the finished model twelve metres into the ground
// and slide it up as the timer ran — a whole house rising out of the earth like
// a lift. The building models are single meshes, but inside each one the boards,
// beams, posts and roof pieces are separate islands of geometry (121 in the
// barracks), which is all it takes to build them the way a building is built.
//
// On the first frame of construction the mesh is split into those islands.
// Neighbouring small bits (nails, trim, shingles) are grouped so a building is
// a few dozen pieces rather than hundreds, and each piece is re-centred so it
// turns around itself, not around the building's pivot. They are ordered from
// the ground up and spread over the build time. When the timer reaches a
// piece, it swings in from above and to the side, settles into place and
// knocks out a small puff of dust. The ghost of the finished building stays
// up the whole time, so the part not yet built still reads as a plan.
//
// Progress comes from the building's own saved timer, so a camp loaded halfway
// through a build shows exactly the half that is done, with no flights replayed.
// When the build completes the pieces are thrown away and the original mesh,
// with its lightmaps and batching, is switched back on.
public class BuildAssembly : MonoBehaviour
{
    private const int MaxPieces = 72;
    private const float FlightSeconds = 0.8f;
    // The last few percent of the timer has everything already standing, so the
    // completion pop never happens over a half-built house.
    private const float DoneBy = 0.96f;

    private sealed class Piece
    {
        public GameObject go;
        public Transform t;
        public Vector3 home;          // local position in its parent
        public Vector3 from;          // local start of the flight
        public Quaternion fromRot;
        public float threshold;
        public float started = -1f;
        public bool landed;
        public float bottomY;         // local, for the dust puff
        public GameObject ghost;      // the plan of this piece, until it lands
    }

    [Tooltip("Translucent plan material. When set, the plan of the building is drawn piece by piece and each piece of it disappears as the real piece lands, so the plan only ever shows what is still to be built.")]
    public Material ghostMaterial;
    [Tooltip("Only assemble parts under this transform (an upgrade tier, see BuildingTiers). Empty = the whole model.")]
    public Transform onlyUnder;
    private static readonly System.Text.RegularExpressions.Regex LowerLod = new System.Text.RegularExpressions.Regex(@"_LOD[1-9]\d*$");
    public bool HasGhost => _ok && ghostMaterial != null;

    private readonly List<Piece> _pieces = new List<Piece>();
    private readonly List<Renderer> _hidden = new List<Renderer>();
    private readonly List<GameObject> _containers = new List<GameObject>();
    private bool _prepared, _ok, _anyProgressSeen;
    private ParticleSystem _dust;

    // Splits the model. False when nothing could be split (an unreadable mesh),
    // in which case the caller falls back to the old rise.
    public bool Prepare()
    {
        if (_prepared) return _ok;
        _prepared = true;

        var islandsAll = new List<(MeshFilter mf, MeshRenderer mr, Mesh mesh, List<int>[] perSub, Vector3 center, Bounds b)>();
        // A model with LODs (Name_LOD0, Name_LOD1): the pieces are cut from LOD0;
        // the coarser levels are only hidden while the building goes up.
        var lowerLods = new List<MeshRenderer>();
        foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
        {
            var mr = mf.GetComponent<MeshRenderer>();
            var mesh = mf.sharedMesh;
            if (mr == null || !mr.enabled || mesh == null || !mesh.isReadable) continue;
            if (onlyUnder != null && !mf.transform.IsChildOf(onlyUnder)) continue;
            if (BuildingTiers.HiddenByTier(mf.transform, transform)) continue;
            if (LowerLod.IsMatch(mf.name)) { lowerLods.Add(mr); continue; }
            SplitIntoIslands(mf, mr, mesh, islandsAll);
        }
        if (islandsAll.Count == 0) { _ok = false; return false; }

        islandsAll = SubdivideLargeIslands(islandsAll);

        // Group neighbouring islands so the piece count stays sensible.
        var groups = GroupIslands(islandsAll);

        // Bottom first; along a row, the centre outwards.
        groups.Sort((a, b) => a.bounds.min.y.CompareTo(b.bounds.min.y));

        int n = groups.Count;
        for (int i = 0; i < n; i++)
        {
            var piece = BuildPiece(groups[i]);
            if (piece == null) continue;
            piece.threshold = Mathf.Lerp(0.01f, DoneBy - 0.02f, n <= 1 ? 0f : i / (float)(n - 1));
            _pieces.Add(piece);
        }
        if (_pieces.Count == 0) { _ok = false; return false; }

        // Only what was actually split is hidden; anything that could not be
        // read stays as it is rather than vanishing.
        foreach (var isl in islandsAll)
        {
            var mr = isl.mr;
            if (mr == null || mr.forceRenderingOff || _hidden.Contains(mr)) continue;
            mr.forceRenderingOff = true;
            _hidden.Add(mr);
        }
        foreach (var mr in lowerLods)
        {
            if (mr.forceRenderingOff || _hidden.Contains(mr)) continue;
            mr.forceRenderingOff = true;
            _hidden.Add(mr);
        }

        BuildDust();
        _ok = true;
        return true;
    }

    // ---- splitting ----------------------------------------------------------

    private static void SplitIntoIslands(MeshFilter mf, MeshRenderer mr, Mesh mesh,
        List<(MeshFilter, MeshRenderer, Mesh, List<int>[], Vector3, Bounds)> outList)
    {
        Vector3[] v = mesh.vertices;
        int vc = v.Length;
        if (vc == 0) return;

        // Weld by position: hard edges split vertices, and an island is a
        // board, not a face of a board.
        var weld = new Dictionary<Vector3Int, int>(vc);
        var rep = new int[vc];
        for (int i = 0; i < vc; i++)
        {
            var k = new Vector3Int(Mathf.RoundToInt(v[i].x * 1000f), Mathf.RoundToInt(v[i].y * 1000f), Mathf.RoundToInt(v[i].z * 1000f));
            if (!weld.TryGetValue(k, out int r)) { r = i; weld[k] = i; }
            rep[i] = r;
        }
        var parent = new int[vc];
        for (int i = 0; i < vc; i++) parent[i] = i;
        int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }

        int subCount = mesh.subMeshCount;
        var tris = new int[subCount][];
        for (int s = 0; s < subCount; s++)
        {
            tris[s] = mesh.GetTriangles(s);
            var t = tris[s];
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                int a = Find(rep[t[i]]), b = Find(rep[t[i + 1]]), c = Find(rep[t[i + 2]]);
                if (a != b) parent[b] = a;
                c = Find(c); a = Find(a);
                if (a != c) parent[c] = a;
            }
        }

        var byRoot = new Dictionary<int, List<int>[]>();
        for (int s = 0; s < subCount; s++)
        {
            var t = tris[s];
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                int root = Find(rep[t[i]]);
                if (!byRoot.TryGetValue(root, out var per))
                {
                    per = new List<int>[subCount];
                    for (int q = 0; q < subCount; q++) per[q] = new List<int>();
                    byRoot[root] = per;
                }
                per[s].Add(t[i]); per[s].Add(t[i + 1]); per[s].Add(t[i + 2]);
            }
        }

        foreach (var per in byRoot.Values)
        {
            Bounds lb = default; bool any = false;
            foreach (var list in per)
                foreach (int idx in list)
                {
                    if (!any) { lb = new Bounds(v[idx], Vector3.zero); any = true; }
                    else lb.Encapsulate(v[idx]);
                }
            if (!any) continue;
            // World bounds, so islands from different meshes order together.
            Bounds wb = TransformBounds(mf.transform, lb);
            outList.Add((mf, mr, mesh, per, lb.center, wb));
        }
    }

    // ==== A HOUSE THAT IS ONE BOARD ====
    //
    // Some models are welded almost whole: in the forge one island holds 86% of
    // the building, in the hunter's lodge 73%, the lumberjack's is two big
    // islands. Split by islands alone, such a house went up as a couple of
    // flights — the whole model dropping into place at once. An island holding
    // more than an eighth of the building is cut into sections on the same grid
    // the small pieces are grouped on, by where each triangle sits, so it goes
    // up section by section from the ground like the rest. Boards, posts and
    // wall panels that are already their own island are left whole.
    private const float MaxIslandShare = 0.12f;

    private static List<(MeshFilter mf, MeshRenderer mr, Mesh mesh, List<int>[] perSub, Vector3 center, Bounds b)> SubdivideLargeIslands(
        List<(MeshFilter mf, MeshRenderer mr, Mesh mesh, List<int>[] perSub, Vector3 center, Bounds b)> islands)
    {
        int total = 0;
        foreach (var isl in islands) foreach (var l in isl.perSub) total += l.Count / 3;
        if (total == 0) return islands;
        int limit = Mathf.Max(24, Mathf.RoundToInt(total * MaxIslandShare));

        Bounds all = islands[0].b;
        foreach (var i in islands) all.Encapsulate(i.b);
        float vol = Mathf.Max(0.001f, all.size.x * all.size.y * all.size.z);
        float cell = Mathf.Max(0.35f, Mathf.Pow(vol / (MaxPieces * 2.5f), 1f / 3f));

        var result = new List<(MeshFilter mf, MeshRenderer mr, Mesh mesh, List<int>[] perSub, Vector3 center, Bounds b)>(islands.Count);
        var vertCache = new Dictionary<Mesh, Vector3[]>();
        foreach (var isl in islands)
        {
            int tris = 0;
            foreach (var l in isl.perSub) tris += l.Count / 3;
            if (tris <= limit) { result.Add(isl); continue; }

            if (!vertCache.TryGetValue(isl.mesh, out var v)) { v = isl.mesh.vertices; vertCache[isl.mesh] = v; }
            Transform tr = isl.mf.transform;
            int subCount = isl.perSub.Length;
            var cells = new Dictionary<Vector3Int, List<int>[]>();
            for (int s = 0; s < subCount; s++)
            {
                var list = isl.perSub[s];
                for (int i = 0; i + 2 < list.Count; i += 3)
                {
                    Vector3 c = tr.TransformPoint((v[list[i]] + v[list[i + 1]] + v[list[i + 2]]) / 3f) - all.min;
                    var key = new Vector3Int(Mathf.FloorToInt(c.x / cell), Mathf.FloorToInt(c.y / cell), Mathf.FloorToInt(c.z / cell));
                    if (!cells.TryGetValue(key, out var per))
                    {
                        per = new List<int>[subCount];
                        for (int q = 0; q < subCount; q++) per[q] = new List<int>();
                        cells[key] = per;
                    }
                    per[s].Add(list[i]); per[s].Add(list[i + 1]); per[s].Add(list[i + 2]);
                }
            }
            foreach (var per in cells.Values)
            {
                Bounds lb = default; bool any = false;
                foreach (var l in per)
                    foreach (int idx in l)
                    {
                        if (!any) { lb = new Bounds(v[idx], Vector3.zero); any = true; }
                        else lb.Encapsulate(v[idx]);
                    }
                if (any) result.Add((isl.mf, isl.mr, isl.mesh, per, lb.center, TransformBounds(tr, lb)));
            }
        }
        return result;
    }

    private sealed class Group
    {
        public MeshFilter mf;
        public MeshRenderer mr;
        public Mesh mesh;
        public List<int>[] perSub;
        public Bounds bounds;       // world
        public Bounds local;        // in mf space
    }

    private static List<Group> GroupIslands(List<(MeshFilter mf, MeshRenderer mr, Mesh mesh, List<int>[] perSub, Vector3 center, Bounds b)> islands)
    {
        Bounds all = islands[0].b;
        foreach (var i in islands) all.Encapsulate(i.b);
        // A grid fine enough to leave about MaxPieces occupied cells. Big
        // islands (a wall, a roof slope) stay whole; small ones in the same
        // cell travel together.
        float vol = Mathf.Max(0.001f, all.size.x * all.size.y * all.size.z);
        float cell = Mathf.Max(0.35f, Mathf.Pow(vol / (MaxPieces * 2.5f), 1f / 3f));

        var cells = new Dictionary<(MeshFilter, Vector3Int), Group>();
        var result = new List<Group>();
        foreach (var isl in islands)
        {
            Vector3 c = isl.b.center - all.min;
            var key = (isl.mf, new Vector3Int(Mathf.FloorToInt(c.x / cell), Mathf.FloorToInt(c.y / cell), Mathf.FloorToInt(c.z / cell)));
            if (!cells.TryGetValue(key, out var g))
            {
                g = new Group { mf = isl.mf, mr = isl.mr, mesh = isl.mesh, perSub = new List<int>[isl.perSub.Length], bounds = isl.b };
                for (int s = 0; s < g.perSub.Length; s++) g.perSub[s] = new List<int>();
                cells[key] = g;
                result.Add(g);
            }
            else g.bounds.Encapsulate(isl.b);
            for (int s = 0; s < isl.perSub.Length; s++) g.perSub[s].AddRange(isl.perSub[s]);
        }
        return result;
    }

    private Piece BuildPiece(Group g)
    {
        Mesh src = g.mesh;
        Vector3[] v = src.vertices;
        Vector3[] nrm = src.normals;
        Vector4[] tan = src.tangents;
        Vector2[] uv = src.uv;
        Vector2[] uv2 = src.uv2;
        Color32[] col = src.colors32;

        var remap = new Dictionary<int, int>();
        var nv = new List<Vector3>();
        var nn = new List<Vector3>();
        var nt = new List<Vector4>();
        var nu = new List<Vector2>();
        var nu2 = new List<Vector2>();
        var nc = new List<Color32>();
        var subs = new List<int>[g.perSub.Length];

        for (int s = 0; s < g.perSub.Length; s++)
        {
            subs[s] = new List<int>(g.perSub[s].Count);
            foreach (int idx in g.perSub[s])
            {
                if (!remap.TryGetValue(idx, out int ni))
                {
                    ni = nv.Count;
                    remap[idx] = ni;
                    nv.Add(v[idx]);
                    if (nrm.Length == v.Length) nn.Add(nrm[idx]);
                    if (tan.Length == v.Length) nt.Add(tan[idx]);
                    if (uv.Length == v.Length) nu.Add(uv[idx]);
                    if (uv2.Length == v.Length) nu2.Add(uv2[idx]);
                    if (col.Length == v.Length) nc.Add(col[idx]);
                }
                subs[s].Add(ni);
            }
        }
        if (nv.Count == 0) return null;

        // Re-centre so the piece turns about itself.
        Vector3 center = Vector3.zero;
        foreach (var p in nv) center += p;
        center /= nv.Count;
        float minY = float.MaxValue;
        for (int i = 0; i < nv.Count; i++) { nv[i] -= center; minY = Mathf.Min(minY, nv[i].y); }

        var m = new Mesh { name = src.name + "_piece" };
        if (nv.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(nv);
        if (nn.Count == nv.Count) m.SetNormals(nn);
        if (nt.Count == nv.Count) m.SetTangents(nt);
        if (nu.Count == nv.Count) m.SetUVs(0, nu);
        if (nu2.Count == nv.Count) m.SetUVs(1, nu2);
        if (nc.Count == nv.Count) m.SetColors(nc);
        m.subMeshCount = subs.Length;
        for (int s = 0; s < subs.Length; s++) m.SetTriangles(subs[s], s, false);
        m.RecalculateBounds();

        // One container per source mesh, sharing its transform, so piece
        // coordinates are the source mesh's own.
        Transform host = ContainerFor(g.mf.transform);
        var go = new GameObject("Piece");
        go.layer = g.mf.gameObject.layer;
        go.transform.SetParent(host, false);
        go.transform.localPosition = center;
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = g.mr.sharedMaterials;
        r.shadowCastingMode = g.mr.shadowCastingMode;
        r.receiveShadows = g.mr.receiveShadows;
        r.lightmapIndex = g.mr.lightmapIndex;
        r.lightmapScaleOffset = g.mr.lightmapScaleOffset;
        r.lightProbeUsage = g.mr.lightProbeUsage;
        go.SetActive(false);

        // The plan of this piece, in place from the start.
        GameObject ghost = null;
        if (ghostMaterial != null)
        {
            ghost = new GameObject("Plan");
            ghost.layer = g.mf.gameObject.layer;
            ghost.transform.SetParent(host, false);
            ghost.transform.localPosition = center;
            ghost.AddComponent<MeshFilter>().sharedMesh = m;
            var gr = ghost.AddComponent<MeshRenderer>();
            var mats = new Material[subs.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = ghostMaterial;
            gr.sharedMaterials = mats;
            gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            gr.receiveShadows = false;
        }

        // Where it flies in from: up, out from the middle of the building, and
        // a little turned, all in world terms and converted back to local.
        Vector3 worldHome = host.TransformPoint(center);
        Vector3 buildingMid = transform.position;
        Vector3 outward = worldHome - buildingMid; outward.y = 0f;
        if (outward.sqrMagnitude < 0.01f) outward = Random.insideUnitSphere;
        outward.y = 0f;
        outward = outward.normalized;
        Vector3 worldFrom = worldHome + outward * Random.Range(1.6f, 3.2f) + Vector3.up * Random.Range(2.4f, 4.2f);

        return new Piece
        {
            go = go,
            t = go.transform,
            home = center,
            from = host.InverseTransformPoint(worldFrom),
            fromRot = Quaternion.Euler(Random.Range(-55f, 55f), Random.Range(-80f, 80f), Random.Range(-55f, 55f)),
            bottomY = minY,
            ghost = ghost,
        };
    }

    private readonly Dictionary<Transform, Transform> _hostFor = new Dictionary<Transform, Transform>();

    private Transform ContainerFor(Transform src)
    {
        if (_hostFor.TryGetValue(src, out var h)) return h;
        var go = new GameObject("[Assembly]");
        go.transform.SetParent(src, false);
        _containers.Add(go);
        _hostFor[src] = go.transform;
        return go.transform;
    }

    private static Bounds TransformBounds(Transform t, Bounds b)
    {
        Vector3 c = t.TransformPoint(b.center);
        Vector3 e = b.extents;
        Vector3 ax = t.TransformVector(new Vector3(e.x, 0, 0));
        Vector3 ay = t.TransformVector(new Vector3(0, e.y, 0));
        Vector3 az = t.TransformVector(new Vector3(0, 0, e.z));
        Vector3 ext = new Vector3(
            Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x),
            Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y),
            Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
        return new Bounds(c, ext * 2f);
    }

    // ---- driving ------------------------------------------------------------

    public void SetProgress(float progress)
    {
        if (!_ok) return;
        bool firstLook = !_anyProgressSeen;
        _anyProgressSeen = true;
        for (int i = 0; i < _pieces.Count; i++)
        {
            var p = _pieces[i];
            if (p.landed || p.started >= 0f || progress < p.threshold) continue;
            p.go.SetActive(true);
            // Already well past it when the camp was loaded: it is simply there.
            if (firstLook || progress - p.threshold > 0.08f)
            {
                p.t.localPosition = p.home;
                p.t.localRotation = Quaternion.identity;
                p.landed = true;
                if (p.ghost != null) p.ghost.SetActive(false);
                continue;
            }
            p.started = Time.time;
            p.t.localPosition = p.from;
            p.t.localRotation = p.fromRot;
        }
    }

    private void Update()
    {
        if (!_ok) return;
        for (int i = 0; i < _pieces.Count; i++)
        {
            var p = _pieces[i];
            if (p.started < 0f || p.landed) continue;
            float k = Mathf.Clamp01((Time.time - p.started) / FlightSeconds);
            // Ease out with a small overshoot, so a board lands and settles
            // rather than stopping dead.
            float e = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f);
            Vector3 pos = Vector3.LerpUnclamped(p.from, p.home, e);
            pos.y += Mathf.Sin(k * Mathf.PI) * 0.35f;
            p.t.localPosition = pos;
            p.t.localRotation = Quaternion.SlerpUnclamped(p.fromRot, Quaternion.identity, e);
            if (k >= 1f)
            {
                p.t.localPosition = p.home;
                p.t.localRotation = Quaternion.identity;
                p.landed = true;
                if (p.ghost != null) p.ghost.SetActive(false);
                Puff(p.t.parent.TransformPoint(p.home + Vector3.up * p.bottomY));
            }
        }
    }

    // Puts the real building back and drops the pieces.
    public void Finish()
    {
        foreach (var r in _hidden) if (r != null) r.forceRenderingOff = false;
        _hidden.Clear();
        foreach (var p in _pieces)
        {
            if (p.go == null) continue;
            var mf = p.go.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh);
        }
        _pieces.Clear();
        foreach (var c in _containers) if (c != null) Destroy(c);
        _containers.Clear();
        _hostFor.Clear();
        if (_dust != null) Destroy(_dust.gameObject);
        _ok = false;
        _prepared = false;
        _anyProgressSeen = false;
    }

    private void OnDestroy() => Finish();

    // ---- dust ---------------------------------------------------------------

    private void BuildDust()
    {
        var mat = Resources.Load<Material>("VFX/M_FireSmoke");
        if (mat == null) return;
        var go = new GameObject("[AssemblyDust]");
        go.transform.SetParent(transform, false);
        _dust = go.AddComponent<ParticleSystem>();
        _dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = _dust.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.62f, 0.54f, 0.43f, 0.5f), new Color(0.5f, 0.44f, 0.36f, 0.38f));
        main.gravityModifier = -0.02f;
        main.maxParticles = 160;
        var em = _dust.emission; em.enabled = false;
        var shape = _dust.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.3f;
        var size = _dust.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.6f)));
        // The smoke texture is a 2x2 sheet of puffs; one puff per particle,
        // or every speck of dust is a square tile of four.
        var sheet = _dust.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Grid;
        sheet.numTilesX = 2;
        sheet.numTilesY = 2;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.9999f);   // normalised over the sheet, as the asset stores it
        sheet.cycleCount = 1;
        var col = _dust.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    private void Puff(Vector3 at)
    {
        if (_dust == null) return;
        var ep = new ParticleSystem.EmitParams { position = at, applyShapeToPosition = true };
        _dust.Emit(ep, Random.Range(4, 7));
    }
}
