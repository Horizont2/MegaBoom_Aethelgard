using UnityEngine;

// Catch-all so NO particle/trail effect shows on the minimap.
//
// The minimap camera renders the Default layer (terrain/buildings), and most
// VFX spawn on Default too, so they cluttered the map as blips. Rather than
// tagging every one of the dozens of spawn sites, this singleton periodically
// moves every ParticleSystem / TrailRenderer that's still on the Default layer
// onto TransparentFX — which the main camera renders but the minimap camera
// does NOT. Mesh markers on the MinimapOnly layer (enemy dots, the caged-ally
// icon) are left alone, so real minimap icons still show.
public class MinimapEffectStripper : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (s_instance != null) return;
        var go = new GameObject("MinimapEffectStripper");
        s_instance = go.AddComponent<MinimapEffectStripper>();
        DontDestroyOnLoad(go);
    }

    private static MinimapEffectStripper s_instance;

    private int vfxLayer = -1;
    private const int DefaultLayer = 0;
    private int damageableLayer = -1;
    private float timer;

    private void Awake()
    {
        vfxLayer = LayerMask.NameToLayer("TransparentFX");
        // Enemies live on Damageable, which the minimap ALSO renders, so VFX
        // parented to / spawned on enemies (hit sparks, shatter debris, death
        // puffs) blipped on the map even though Default-layer effects were
        // already handled. Strip that layer too.
        damageableLayer = LayerMask.NameToLayer("Damageable");
    }

    // A particle/trail on any of these layers would show on the minimap.
    private bool IsMinimapVisibleVfxLayer(int layer)
    {
        return layer == DefaultLayer || (damageableLayer >= 0 && layer == damageableLayer);
    }

    private void Update()
    {
        if (vfxLayer < 0 || vfxLayer == DefaultLayer) return;
        timer -= Time.unscaledDeltaTime;
        if (timer > 0f) return;
        // 20 Hz — short-lived bursts (hit sparks, muzzle flashes) used to spawn
        // and die inside a single slow 0.35s window and flash on the map the
        // whole time. At 0.05s they're pulled off Default within ~one frame or
        // two, before they read as a blip.
        timer = 0.05f;
        Strip();
    }

    private void Strip()
    {
        // Once moved off Default a system is skipped forever (layer no longer 0),
        // so there's no need to track processed instances.
        var ps = FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None);
        for (int i = 0; i < ps.Length; i++)
        {
            var g = ps[i] != null ? ps[i].gameObject : null;
            if (g != null && IsMinimapVisibleVfxLayer(g.layer)) g.layer = vfxLayer;
        }
        var tr = FindObjectsByType<TrailRenderer>(FindObjectsSortMode.None);
        for (int i = 0; i < tr.Length; i++)
        {
            var g = tr[i] != null ? tr[i].gameObject : null;
            if (g != null && IsMinimapVisibleVfxLayer(g.layer)) g.layer = vfxLayer;
        }
        // Lines too: a world-space line (the grenade's ground ring and the like)
        // seen from straight above is a long bright strip across the map. The
        // minimap's own lines live on MinimapOnly and are left alone.
        var lr = FindObjectsByType<LineRenderer>(FindObjectsSortMode.None);
        for (int i = 0; i < lr.Length; i++)
        {
            var g = lr[i] != null ? lr[i].gameObject : null;
            if (g != null && IsMinimapVisibleVfxLayer(g.layer)) g.layer = vfxLayer;
        }
    }
}
