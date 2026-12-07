using UnityEngine;

// The art and the odds for the region events: the wandering merchant, the
// treasure map and the night hunt.
//
// Kept in one asset (Resources/RegionEventSet) for the same reason the
// reliquaries keep theirs: the events are built from code after the world is
// generated, and code can only reach assets through Resources. Everything here
// is a prefab that already ships with the game and already renders under URP,
// so swapping any of it is a drag in the inspector, not a code change.
[CreateAssetMenu(fileName = "RegionEventSet", menuName = "World/Region Event Set")]
public class RegionEventSet : ScriptableObject
{
    public const string ResourceName = "RegionEventSet";

    [Header("Wandering merchant")]
    [Tooltip("Chance that a region has a merchant camped beside one of its roads.")]
    [Range(0f, 1f)] public float merchantChance = 0.45f;
    public GameObject merchantPrefab;
    public GameObject wagonPrefab;
    public GameObject cratePrefab;
    public GameObject barrelPrefab;
    public GameObject lanternPrefab;
    public GameObject bannerPrefab;
    public GameObject signPrefab;
    public GameObject stoolPrefab;

    [Header("Treasure map")]
    [Tooltip("Chance that a region has an abandoned scout camp with a map in it.")]
    [Range(0f, 1f)] public float scoutCampChance = 0.5f;
    [Tooltip("Chance that digging up a cache wakes guards around it.")]
    [Range(0f, 1f)] public float treasureAmbushChance = 0.4f;
    public GameObject bedrollPrefab;
    public GameObject backpackPrefab;
    public GameObject campfirePrefab;
    public GameObject chestPrefab;
    public GameObject digEffectPrefab;
    [Tooltip("What stands over the spot on the map — a post the player can see from a distance.")]
    public GameObject digMarkerPrefab;
    public GameObject[] treasureGuardPrefabs;

    [Header("Night hunt")]
    [Tooltip("Chance, each night, that a pack picks up the player's trail.")]
    [Range(0f, 1f)] public float nightHuntChance = 0.6f;
    public GameObject huntLeaderPrefab;
    public GameObject[] huntPackPrefabs;
    [Range(3, 8)] public int huntPackSize = 5;

    private static RegionEventSet _cached;

    public static RegionEventSet Load()
    {
        if (_cached == null) _cached = Resources.Load<RegionEventSet>(ResourceName);
        return _cached;
    }
}
