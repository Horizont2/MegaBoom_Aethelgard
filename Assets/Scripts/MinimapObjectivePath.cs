using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// A route on the minimap from the player to whatever the region wants next.
//
// ==== WHY ====
//
// A generated region gives the player a beacon in the sky and a compass mark,
// both of which say "over there" — and "over there" across a river, a cliff
// or a forest is not a direction anyone can walk. On the minimap the route is
// drawn as the player would actually walk it, around what is in the way.
//
// ==== WHAT IT POINTS AT ====
//
//   1. The nearest region totem that is not yet purified (roadside altars are
//      optional side content and are left to their own markers),
//   2. but while that totem's corruption anchors still stand, the nearest
//      anchor — the shield has to come down first,
//   3. and once every totem is purified, the nearest extraction cart.
//
// While a capture fight is running at a totem the route hides: the player is
// standing on the objective.
//
// ==== HOW IT STAYS OFF THE MAIN VIEW ====
//
// The lines live on the MinimapOnly layer, which the minimap camera renders
// and the main camera does not, and they are drawn just under the minimap
// camera, above every tree and roof, so the top-down view never hides them.
// The route follows the navmesh; where no complete path exists it falls back
// to as much of the path as exists plus a straight finish.
//
// Created automatically in any scene that has a minimap; nothing to wire.
public class MinimapObjectivePath : MonoBehaviour
{
    // ==== A TRAIL OF DOTS, NOT A ROAD ====
    //
    // The route was a thick dashed band with a dark outline under it — the
    // loudest thing on the minimap, louder than the player. It is now a single
    // row of small round dots in the same warm gold, no outline, drifting
    // slowly toward the objective: enough to follow, quiet enough to ignore.
    [Header("Look")]
    public Color routeColor = new Color(1f, 0.66f, 0.16f, 0.95f);
    public Color outlineColor = new Color(0.08f, 0.05f, 0.03f, 0f);
    [Tooltip("Dot size as a fraction of the minimap's visible height.")]
    public float widthFraction = 0.016f;
    [Tooltip("Gap between dots, as a multiple of the dot size.")]
    public float dotSpacing = 2.4f;
    [Tooltip("Drift speed toward the objective, in dots per second.")]
    public float flowSpeed = 0.5f;

    [Header("Behaviour")]
    public float repathSeconds = 0.5f;
    public float targetRefreshSeconds = 1f;
    public float hideWithinMeters = 7f;
    [Tooltip("While a capture fight runs, the route hides only within this distance of its target, so it never clutters the melee but always leads back.")]
    public float captureFightHideWithin = 14f;

    private const int MinimapOnlyLayer = 10;

    private Camera _miniCam;
    private Transform _player;
    private LineRenderer _route, _outline;
    private Material _routeMat;
    private Transform _target;
    private float _repath, _retarget;
    private readonly NavMeshPath _path = new NavMeshPath();
    private Vector3[] _points = new Vector3[64];
    private float _flow;

    private static Texture2D s_dash;

    // ==== A GUIDE CAN NAME THE TARGET ====
    //
    // The first level has no totems and its objectives are a person and then a
    // horse, so it drew its own dotted trail on the ground to them. That trail
    // is gone; the level hands its target to this route instead, so the way is
    // shown once, on the minimap, the same way it is everywhere else.
    private static Transform s_guide;
    private static bool s_guideChanged;

    public static void SetGuideTarget(Transform target)
    {
        if (s_guide == target) return;
        s_guide = target;
        s_guideChanged = true;
    }

    public static void ClearGuideTarget(Transform ifTarget)
    {
        if (ifTarget == null || s_guide == ifTarget) { s_guide = null; s_guideChanged = true; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Hook()
    {
        SceneManager.sceneLoaded += (_, __) => EnsureInScene();
        EnsureInScene();
    }

    private static void EnsureInScene()
    {
        if (FindFirstObjectByType<MinimapObjectivePath>() != null) return;
        if (FindFirstObjectByType<MinimapCamera>() == null) return;
        new GameObject("[MinimapObjectivePath]").AddComponent<MinimapObjectivePath>();
    }

    private void Start()
    {
        var mc = FindFirstObjectByType<MinimapCamera>();
        if (mc != null) _miniCam = mc.GetComponent<Camera>();

        _outline = MakeLine("RouteOutline", outlineColor, null, 0);
        _routeMat = new Material(UnlitShader());
        _route = MakeLine("Route", routeColor, _routeMat, 1);
        _routeMat.mainTexture = DotTexture();
        if (_routeMat.HasProperty("_BaseMap")) _routeMat.SetTexture("_BaseMap", DotTexture());
    }

    private LineRenderer MakeLine(string name, Color c, Material mat, int order)
    {
        var go = new GameObject(name);
        go.layer = MinimapOnlyLayer;
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.numCornerVertices = 3;
        lr.numCapVertices = 3;
        lr.alignment = LineAlignment.TransformZ;   // flat on the ground plane, facing the top-down camera
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.textureMode = LineTextureMode.Tile;
        lr.sortingOrder = order;
        if (mat == null) mat = new Material(UnlitShader());
        SetupTransparent(mat, c);
        lr.material = mat;
        lr.startColor = lr.endColor = Color.white;
        lr.positionCount = 0;
        lr.enabled = false;
        return lr;
    }

    private static Shader UnlitShader()
    {
        var sh = Shader.Find("Universal Render Pipeline/Unlit");
        return sh != null ? sh : Shader.Find("Sprites/Default");
    }

    private static void SetupTransparent(Material mat, Color c)
    {
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        if (mat.HasProperty("_Surface"))
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 50;
    }

    // One round dot per tile, anti-aliased. A tile is dotSpacing dot-widths
    // long and one wide, so the dot is drawn as an ellipse in texture space
    // and comes out round on the map. Built for the default spacing; the
    // tiling below stretches it to whatever spacing is set.
    private Texture2D DotTexture()
    {
        if (s_dash != null) return s_dash;
        const int h = 32;
        int w = Mathf.Max(h, Mathf.RoundToInt(h * Mathf.Max(1f, dotSpacing)));
        s_dash = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        var px = new Color32[w * h];
        float r = h * 0.5f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f) - r, dy = (y + 0.5f) - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(r - 1f - d + 1f);   // one-pixel soft edge
                px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * a));
            }
        s_dash.SetPixels32(px);
        s_dash.Apply(false, true);
        return s_dash;
    }

    private void Update()
    {
        if (_miniCam == null)
        {
            var mc = FindFirstObjectByType<MinimapCamera>();
            if (mc != null) _miniCam = mc.GetComponent<Camera>();
            if (_miniCam == null) return;
        }
        if (_player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            _player = p.transform;
        }

        _retarget -= Time.deltaTime;
        if (_retarget <= 0f || s_guideChanged)
        {
            s_guideChanged = false;
            _retarget = targetRefreshSeconds;
            var picked = PickTarget();
            if (picked != _target) _repath = 0f;   // a new destination redraws at once
            _target = picked;
        }

        // During a capture fight the route used to vanish outright, on the
        // grounds that the player is standing on the objective. They often are
        // not: the anchors are spread round the totem, and a fight drags the
        // player off it. The route now stays until they are close — to the
        // next anchor while any stand, then back to the totem to hold it.
        float hideWithin = RegionTotem.AnyCaptureFightRunning
                         ? Mathf.Max(hideWithinMeters, captureFightHideWithin)
                         : hideWithinMeters;
        bool show = _target != null;
        if (show)
        {
            Vector3 d = _target.position - _player.position; d.y = 0f;
            if (d.sqrMagnitude < hideWithin * hideWithin) show = false;
        }
        if (!show)
        {
            if (_route.enabled) { _route.enabled = false; _outline.enabled = false; }
            return;
        }

        _repath -= Time.deltaTime;
        if (_repath <= 0f || !_route.enabled)
        {
            _repath = repathSeconds;
            Rebuild();
        }
        // The start of the route stays on the player every frame. It used to
        // be fixed where the player stood at the last repath, so between
        // repaths the line hung behind the arrow and then jumped to catch up.
        else if (_route.positionCount > 1)
        {
            Vector3 head = _player.position;
            head.y = _routeY;
            _route.SetPosition(0, head);
        }

        // Width follows the minimap zoom; the dashes flow toward the objective.
        float view = _miniCam.orthographic ? _miniCam.orthographicSize * 2f : 100f;
        float width = Mathf.Max(0.4f, view * widthFraction);
        _route.widthMultiplier = width;
        _outline.widthMultiplier = width * 1.7f;
        _flow -= flowSpeed * Time.deltaTime;
        Vector2 scale = new Vector2(1f / (width * Mathf.Max(1f, dotSpacing)), 1f);
        if (_routeMat.HasProperty("_BaseMap"))
        {
            _routeMat.SetTextureScale("_BaseMap", scale);
            _routeMat.SetTextureOffset("_BaseMap", new Vector2(_flow, 0f));
        }
        _routeMat.mainTextureScale = scale;
        _routeMat.mainTextureOffset = new Vector2(_flow, 0f);
    }

    private void Rebuild()
    {
        Vector3 from = _player.position, to = _target.position;
        int count = 0;

        bool havePath = false;
        if (NavMesh.SamplePosition(from, out NavMeshHit a, 4f, NavMesh.AllAreas)
            && NavMesh.SamplePosition(to, out NavMeshHit b, 8f, NavMesh.AllAreas)
            && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, _path)
            && _path.status != NavMeshPathStatus.PathInvalid && _path.corners.Length >= 2)
        {
            var c = _path.corners;
            EnsureCapacity(c.Length + 2);
            _points[count++] = from;
            for (int i = 1; i < c.Length; i++) _points[count++] = c[i];
            if (_path.status == NavMeshPathStatus.PathPartial) _points[count++] = to;   // finish the last stretch straight
            havePath = true;
        }
        if (!havePath)
        {
            EnsureCapacity(2);
            _points[count++] = from;
            _points[count++] = to;
        }

        // Lift the whole route to just under the minimap camera, above every
        // roof and canopy, so the top-down view always shows it.
        float y = _miniCam.transform.position.y - Mathf.Max(2f, _miniCam.nearClipPlane + 1.5f);
        _routeY = y;
        for (int i = 0; i < count; i++) _points[i].y = y;

        // ==== A ROUTE, NOT A ZIGZAG ====
        //
        // Navmesh corners are hard angles, and the dots turned each one like a
        // ruler. Corner cutting (Chaikin, three passes) rounds every bend into a
        // curve while keeping both ends where they are, so the dotted trail
        // reads as a path someone would walk.
        count = Smooth(count, 3);

        _route.positionCount = count;
        _route.SetPositions(_points);
        // The dark band under the dashes; sortingOrder keeps it beneath them.
        _outline.positionCount = count;
        _outline.SetPositions(_points);
        _route.enabled = true;
        // No band under the dots any more: the outline stays off.
        _outline.enabled = false;
    }

    private float _routeY;
    private Vector3[] _smoothBuf = new Vector3[256];

    private int Smooth(int count, int passes)
    {
        if (count < 3) return count;
        for (int pass = 0; pass < passes; pass++)
        {
            int n = 2 * (count - 1);
            if (n + 2 > 1024) break;   // long enough already
            if (_smoothBuf.Length < n + 2) _smoothBuf = new Vector3[Mathf.NextPowerOfTwo(n + 2)];
            int o = 0;
            _smoothBuf[o++] = _points[0];
            for (int i = 0; i < count - 1; i++)
            {
                Vector3 a = _points[i], b = _points[i + 1];
                // Keep the very first and last segment ends exact.
                if (i > 0) _smoothBuf[o++] = Vector3.Lerp(a, b, 0.25f);
                if (i < count - 2) _smoothBuf[o++] = Vector3.Lerp(a, b, 0.75f);
            }
            _smoothBuf[o++] = _points[count - 1];
            EnsureCapacity(o);
            System.Array.Copy(_smoothBuf, _points, o);
            count = o;
        }
        return count;
    }

    private void EnsureCapacity(int n)
    {
        if (_points.Length < n) _points = new Vector3[Mathf.NextPowerOfTwo(n)];
    }

    private Transform PickTarget()
    {
        if (s_guide != null && s_guide.gameObject.activeInHierarchy) return s_guide;
        Vector3 here = _player.position;

        // 1. The nearest main totem still to purify.
        RegionTotem totem = null;
        float best = float.MaxValue;
        foreach (var t in FindObjectsByType<RegionTotem>(FindObjectsSortMode.None))
        {
            if (t == null || t.isStandalone || t.isPurified) continue;
            float d = (t.transform.position - here).sqrMagnitude;
            if (d < best) { best = d; totem = t; }
        }

        if (totem != null)
        {
            // 2. While its shield anchors stand, the nearest anchor first.
            Transform anchor = null;
            float bestA = float.MaxValue;
            foreach (var an in FindObjectsByType<CorruptionAnchor>(FindObjectsSortMode.None))
            {
                if (an == null) continue;
                if ((an.transform.position - totem.transform.position).sqrMagnitude > 70f * 70f) continue;
                float d = (an.transform.position - here).sqrMagnitude;
                if (d < bestA) { bestA = d; anchor = an.transform; }
            }
            return anchor != null ? anchor : totem.transform;
        }

        // 3. Everything purified: the way home.
        Transform exit = null;
        best = float.MaxValue;
        foreach (var e in FindObjectsByType<ExtractionPoint>(FindObjectsSortMode.None))
        {
            if (e == null) continue;
            float d = (e.transform.position - here).sqrMagnitude;
            if (d < best) { best = d; exit = e.transform; }
        }
        return exit;
    }
}
