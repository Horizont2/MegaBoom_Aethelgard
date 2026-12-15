using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// ==== THE PLAYER IS NEVER LOST INSIDE A BUSH ====
//
// Walking into a bush hid the character completely: the camera sits behind
// and above, so the leaves between it and the player cover them.
//
// The Polyart foliage shader the bushes use already has a near fade: leaves
// closer to the camera than _Near_Fade_Start are dithered away over
// _Near_Fade_Range. It is driven here from the camera's distance to the
// player, so every bush leaf nearer to the camera than the player (and a
// little past them) thins out, and the bush the player stands in opens up
// around them. It works for painted bushes too — the terrain draws its tree
// instances with the same shared materials — and costs nothing per bush.
//
// Only bush materials are touched (Foliage shader, "Bush" in the name); trees,
// grass and flowers keep their look. The authored values are put back when the
// scene ends, so editor play sessions do not leave the material assets edited.
public class BushSeeThrough : MonoBehaviour
{
    [Tooltip("How far in front of the player (towards the camera) leaves are fully gone.")]
    public float clearAhead = 1.6f;
    [Tooltip("Over how many metres the leaves dither back in, ending past the player.")]
    public float fadeRange = 2.2f;

    private static readonly int IdStart = Shader.PropertyToID("_Near_Fade_Start");
    private static readonly int IdRange = Shader.PropertyToID("_Near_Fade_Range");

    private readonly List<Material> _mats = new List<Material>();
    private readonly List<Vector2> _authored = new List<Vector2>();
    private Transform _player;
    private float _lastStart = -999f;
    private float _nextLookup;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (FindFirstObjectByType<BushSeeThrough>() != null) return;
        new GameObject("[BushSeeThrough]").AddComponent<BushSeeThrough>();
    }

    private float _born;

    private void Start() { _born = Time.unscaledTime; Collect(); }

    // Bushes arrive after the scene loads (world generation paints them onto
    // the terrain), so the material list is refreshed for a while.
    private void Collect()
    {
        var seen = new HashSet<Material>(_mats);
        void Consider(Material m)
        {
            if (m == null || seen.Contains(m)) return;
            if (m.shader == null || !m.shader.name.Contains("Foliage")) return;
            if (m.name.IndexOf("Bush", System.StringComparison.OrdinalIgnoreCase) < 0) return;
            if (!m.HasProperty(IdStart) || !m.HasProperty(IdRange)) return;
            seen.Add(m);
            _mats.Add(m);
            _authored.Add(new Vector2(m.GetFloat(IdStart), m.GetFloat(IdRange)));
        }

        foreach (var t in Terrain.activeTerrains)
        {
            if (t == null || t.terrainData == null) continue;
            foreach (var proto in t.terrainData.treePrototypes)
            {
                if (proto == null || proto.prefab == null) continue;
                foreach (var r in proto.prefab.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials) Consider(m);
            }
        }
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (r == null || r.name.IndexOf("Bush", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            foreach (var m in r.sharedMaterials) Consider(m);
        }
        _lastStart = -999f;
    }

    private void LateUpdate()
    {
        // Keep looking while the world is still being generated (the first
        // half minute of the scene), then stop scanning for good.
        if (Time.unscaledTime - _born < 30f && Time.unscaledTime >= _nextLookup)
        {
            _nextLookup = Time.unscaledTime + 2f;
            Collect();
        }
        if (_mats.Count == 0) return;

        if (_player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            _player = p.transform;
        }
        var cam = CameraCache.MainTransform;
        if (cam == null) return;

        float d = Vector3.Distance(cam.position, _player.position + Vector3.up * 1.1f);
        float start = Mathf.Max(0f, d - clearAhead);
        if (Mathf.Abs(start - _lastStart) < 0.03f) return;
        _lastStart = start;
        for (int i = 0; i < _mats.Count; i++)
        {
            var m = _mats[i];
            if (m == null) continue;
            m.SetFloat(IdStart, start);
            m.SetFloat(IdRange, fadeRange);
        }
    }

    private void OnDestroy() => Restore();
    private void OnApplicationQuit() => Restore();

    private void Restore()
    {
        for (int i = 0; i < _mats.Count; i++)
        {
            if (_mats[i] == null) continue;
            _mats[i].SetFloat(IdStart, _authored[i].x);
            _mats[i].SetFloat(IdRange, _authored[i].y);
        }
    }
}
