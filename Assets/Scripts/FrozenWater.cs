using UnityEngine;
using UnityEngine.SceneManagement;

// ==== WINTER WATER IS ICE, AND ICE IS GROUND ====
//
// In a winter region the world water plane is frozen (WorldGenerator.
// SpawnWaterPlane): it wears the ice material and carries a collider, so the
// player — a CharacterController — simply walks on it. Enemies are grounded by
// a height lookup instead (EnemyAI ground height), which reads the TERRAIN, and
// under a lake the terrain is the lake bed: they would have walked along the
// bottom, up to their necks in ice. This is the one fact that lookup needs:
// wherever the ground lies below the frozen surface, the surface is the ground.
//
// Cleared whenever the active scene changes, and set again by the generator
// only in a winter region.
public static class FrozenWater
{
    public static bool Active { get; private set; }
    public static float SurfaceY { get; private set; }

    public static void Set(float surfaceY)
    {
        Active = true;
        SurfaceY = surfaceY;
    }

    public static void Clear() => Active = false;

    /// <summary>Raises a ground height to the ice where it lies under frozen water.</summary>
    public static float Floor(float groundY) => Active && groundY < SurfaceY ? SurfaceY : groundY;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Install()
    {
        Active = false;
        SceneManager.activeSceneChanged -= OnSceneChanged;
        SceneManager.activeSceneChanged += OnSceneChanged;
    }

    private static void OnSceneChanged(Scene from, Scene to) => Active = false;
}
