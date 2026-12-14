using UnityEngine;

// The props a camp building gathers around itself as it is upgraded.
//
// All from the RPGPP pack the buildings themselves come from, so the clutter
// matches the walls it leans on. Lives in Resources so BuildingDressing can
// find it without any scene wiring. See BuildingDressing for what goes where
// at which level.
[CreateAssetMenu(menuName = "Camp/Building Dressing Set")]
public class BuildingDressingSet : ScriptableObject
{
    [Header("Stores — barrels, crates, sacks")]
    public GameObject[] barrels;
    public GameObject[] crates;
    public GameObject[] sacks;
    public GameObject[] baskets;

    [Header("Work")]
    public GameObject[] logs;
    public GameObject[] tools;      // broom, rake: leant against a wall

    [Header("Comfort and standing")]
    public GameObject[] benches;
    [Tooltip("Wall banners: hung from their top edge on the front wall.")]
    public GameObject[] banners;
    [Tooltip("Wall shields: hung on the side walls.")]
    public GameObject[] shields;

    [Header("Night")]
    [Tooltip("Lantern stood on the doorstep of every built building and lit at dusk (CampHearth).")]
    public GameObject doorLantern;
    [Tooltip("The flame set inside the lantern glass.")]
    public GameObject lanternFlame;
    [Tooltip("Height of the lantern's glass above its base, where the flame and the light sit.")]
    public float lanternGlassHeight = 0.19f;
    [Tooltip("From this level on the household is bigger and the door light brighter. 0 = the same at every level.")]
    public int doorLightFromLevel = 4;
    public Color doorLightColor = new Color(1f, 0.72f, 0.42f);
    public float doorLightRange = 7f;
    public float doorLightIntensity = 1.6f;

    public static BuildingDressingSet Load() => Resources.Load<BuildingDressingSet>("BuildingDressingSet");
}
