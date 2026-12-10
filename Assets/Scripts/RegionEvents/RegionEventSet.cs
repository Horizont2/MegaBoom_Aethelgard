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
    [Tooltip("A small flame set inside the merchant's lantern glass.")]
    public GameObject lanternFlamePrefab;
    [Tooltip("Scale for the merchant model. The Nolant peasant stands a head taller than the hero at 1.")]
    public float merchantScale = 0.88f;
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

    [Header("Letters")]
    [Tooltip("The rolled paper a found letter lies as.")]
    public GameObject letterPrefab;

    [Header("Where the roads give out")]
    [Tooltip("Chance that any one dead end of the road network has something at it.")]
    [Range(0f, 1f)] public float deadEndFindChance = 0.6f;
    [Range(0, 6)] public int maxDeadEndFinds = 3;
    public GameObject travellerBottlePrefab;
    public GameObject prospectorPickaxePrefab;
    public GameObject prospectorShovelPrefab;
    public GameObject prospectorCratePrefab;
    public GameObject prospectorLanternPrefab;
    [Tooltip("A boulder, squashed flat into a heap of dug earth and stone.")]
    public GameObject spoilHeapPrefab;
    public GameObject gemClusterPrefab;
    public GameObject meatRackPrefab;
    public GameObject hidePrefab;
    public GameObject firewoodPrefab;
    public GameObject axePrefab;
    public GameObject shrineStonePrefab;
    public GameObject candlePrefab;
    public GameObject tallCandlePrefab;
    public GameObject offeringBowlPrefab;

    [Header("On the road")]
    [Tooltip("Chance that a region has a wounded scout sitting beside a road.")]
    [Range(0f, 1f)] public float woundedScoutChance = 0.4f;
    public GameObject scoutPrefab;
    [Tooltip("The rock he sits against.")]
    public GameObject leanRockPrefab;
    [Range(5, 40)] public int scoutFoodAsked = 15;
    [Tooltip("Chance that a region has a wrecked cart on one of its roads.")]
    [Range(0f, 1f)] public float brokenWagonChance = 0.45f;
    [Tooltip("Chance the wreck is bait, with the dead waiting under the road.")]
    [Range(0f, 1f)] public float wagonAmbushChance = 0.7f;
    public GameObject brokenCartPrefab;
    public GameObject looseWheelPrefab;
    public GameObject[] wagonAmbushPrefabs;

    private static RegionEventSet _cached;

    public static RegionEventSet Load()
    {
        if (_cached == null) _cached = Resources.Load<RegionEventSet>(ResourceName);
        return _cached;
    }
}
