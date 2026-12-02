using System.Reflection;
using UnityEngine;

// Makes the volumetric fog re-measure the terrain once the world exists.
//
// ==== THE FOG IS FITTED TO A TERRAIN THAT IS NO LONGER THERE ====
//
// Pure Volumetric Fog decides where the ground is by baking the terrain's
// heightmap into a texture and caching the terrain's size and maximum height.
// It does that when it wakes up — which, in the game scene, is before
// WorldGenerator has done anything.
//
// The generator then rewrites the entire heightmap AND changes the terrain's
// vertical range outright:
//
//     terrainData.SetHeights(0, 0, heights);
//     terrainData.size = new Vector3(size.x, depth, size.z);
//
// So the fog spends the whole session fitted to the flat placeholder the scene
// shipped with. Its ground reference, its height limits and its rejection
// ceiling all describe land that was replaced seconds after it looked. On the
// low middle of a generated map that reads exactly as the fog failing to settle
// onto the ground while it still hangs correctly out at the raised rim.
//
// rebuildWhenTerrainChanges is on and Unity does fire a heightmap callback, but
// it does not fire for a change to terrainData.size, and the generator changes
// both. One explicit Refresh when generation reports finished settles it for
// certain rather than depending on which of the two the asset happened to
// notice.
//
// Reached by reflection, like every other touch of this asset in the project:
// the fog lives in its own assembly and a hard reference would stop this file
// compiling for anyone who removes the package.
public static class FogTerrainSync
{
    private static bool s_hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Hook()
    {
        if (!s_hooked)
        {
            s_hooked = true;
            WorldGenerator.OnWorldGenerationComplete += Resync;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => HideFromMinimap();
        }
        HideFromMinimap();
    }

    // ==== THE FOG WAS DRAWING ONTO THE MINIMAP ====
    //
    // PureVolumetricFog is not a post effect here. The renderer feature is not
    // installed on PC_Renderer, so the component draws itself, once per camera,
    // from RenderPipelineManager.beginCameraRendering — and it decides whether a
    // camera gets fog with exactly one test:
    //
    //     if ((camera.cullingMask & (1 << gameObject.layer)) == 0) return;
    //
    // Its GameObject is the Main Camera, which sits on Default. The minimap
    // camera renders Default too, because that is where the terrain and the
    // buildings are. So the fog passed that test for the minimap and was drawn
    // over the map, which is a top-down diagram and has no use for weather.
    //
    // The project already has an answer for this exact shape of problem, and it
    // is written out in MinimapEffectStripper, VFXAutoFade and SkeletonShatter:
    // TransparentFX is the layer the main camera renders and the minimap camera
    // does not. The stripper cannot catch the fog because it sweeps
    // ParticleSystems and TrailRenderers, and the fog is neither — it is a mesh
    // submitted through Graphics.RenderMesh with `layer = gameObject.layer`.
    //
    // So the layer is set here instead. The object carrying the component is a
    // camera, and a camera's own layer decides nothing about what it renders —
    // it is read by that one line in the fog and by nothing else in this
    // project. Moving it costs nothing and the fog's mesh lands on TransparentFX
    // along with every other effect the map is better off without.
    //
    // Re-applied on every scene load: the component lives in the scene, so each
    // one brings its own.
    private static void HideFromMinimap()
    {
        System.Type t = System.Type.GetType("BKPureNature.PureVolumetricFog, BKPureNature.PureVolumetricFog");
        if (t == null) return;

        int vfx = LayerMask.NameToLayer("TransparentFX");
        if (vfx < 0) return;

        foreach (var found in Object.FindObjectsByType(t, FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var fog = found as Component;
            if (fog == null || fog.gameObject.layer == vfx) continue;
            fog.gameObject.layer = vfx;
        }
    }

    private static void Resync()
    {
        System.Type t = System.Type.GetType("BKPureNature.PureVolumetricFog, BKPureNature.PureVolumetricFog");
        if (t == null) return;

        var fog = Object.FindFirstObjectByType(t) as Component;
        if (fog == null) return;
        // Switched off by the Volumetrics setting: baking now would allocate
        // the fog's textures for a component that draws nothing, and turning
        // it back on re-bakes against the current terrain in its OnEnable.
        if (fog is Behaviour b && !b.enabled) return;

        try
        {
            // FindActiveTerrains first: the generator can replace the terrain
            // object as well as its data, and a Refresh that re-measures the
            // wrong terrain is no better than not refreshing at all.
            MethodInfo find = t.GetMethod("FindActiveTerrains", BindingFlags.Instance | BindingFlags.Public);
            if (find != null) find.Invoke(fog, null);

            MethodInfo refresh = t.GetMethod("Refresh", BindingFlags.Instance | BindingFlags.Public);
            if (refresh == null)
            {
                Debug.LogWarning("[FogTerrainSync] PureVolumetricFog has no Refresh() any more — the fog will stay " +
                                 "fitted to the terrain as it was before the world was generated.");
                return;
            }
            refresh.Invoke(fog, null);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[FogTerrainSync] Could not re-fit the fog to the generated terrain: " + e.Message);
        }
    }
}
