using UnityEngine;
using System.Collections.Generic;

public enum RegionState { Locked, Available, Conquered }
public enum RegionBiome { Forest, Desert, Winter }

// How the player captures this region. Auto = decide by regionTotemPrefab
// (if present → player, if empty → mercenary auto-battle). Set to a specific
// value when you want to override that heuristic — e.g. a region with a
// totem model that you still want handled by the army system, or a totem-
// less region you want the player to raid personally.
public enum RegionCombatMode { Auto, PlayerCombat, MercenaryAutoBattle }

[System.Serializable]
public class RegionLevelData
{
    [Header("Upgrade Cost")]
    public int costWood;
    public int costStone;
    public int costFood;

    [Header("Passive Income (Per Hour)")]
    public int passiveWood;
    public int passiveStone;
    public int passiveFood;
    public int passiveDiamonds;
}

[CreateAssetMenu(fileName = "NewRegion", menuName = "Map/Region Data")]
public class RegionData : ScriptableObject
{
    [Header("Lore & UI")]
    public int regionID;
    public string regionName = "New Territory";
    [TextArea(3, 5)] public string loreDescription;
    public Sprite regionIllustration;

    [Header("Generation Settings")]
    public RegionBiome regionBiome = RegionBiome.Forest;
    [Tooltip("Optional: name of a dedicated, HAND-AUTHORED scene to load for this region instead of the procedurally-generated GameScene. Use for special regions that don't fit procedural generation — e.g. the final castle/village with its own terrain + water. Leave EMPTY for normal procedural regions. The scene must be added to Build Settings and contain its own player spawn, RegionTotem, boss spawn and the usual managers (GameManager / GlobalHUD / EnemySpawner).")]
    public string customSceneName = "";

    [Header("Map Logic")]
    [Tooltip("The ONE authored fact about where the map starts. Tick for the region(s) that are open before the player has conquered anything; everything else begins Locked and opens only as a neighbour of something taken.")]
    public bool startsAvailable = false;
    // Runtime state. This is mutated during play, and a ScriptableObject mutated
    // in the editor is written back to the asset on disk -- so this field drifts
    // to whatever the last playtest happened to reach and must NEVER be treated
    // as the authored starting value. That is what startsAvailable is for.
    public RegionState currentState = RegionState.Locked;
    public List<RegionData> neighboringRegions;
    [HideInInspector] public bool isNewlyUnlocked = false;

    [Header("Difficulty & Combat System")]
    public int recommendedPower = 150;
    public float enemyHpMultiplier = 1f;
    public float enemyDamageMultiplier = 1f;

    [Header("Mercenary Auto-Battle (regions without a totem)")]
    [Tooltip("Як цей регіон захоплюється. Auto = вирішується автоматично: є тотем → гравець атакує, немає → армія найманців. Обидва інші значення явно перевизначають цю логіку.")]
    public RegionCombatMode combatMode = RegionCombatMode.Auto;
    [Tooltip("Гарнізонна сила регіону — база для розрахунку авто-битви найманців. Використовується тільки коли гравець посилає армію (MercenaryAutoBattle або Auto без тотема).")]
    public int enemyStrength = 200;

    // Strength a mercenary army actually faces: the authored value times the
    // Eternal Return cycle's multiplier (+25% per cycle), the same one enemies
    // and bosses take in a hand-played region.
    public int EffectiveEnemyStrength => Mathf.RoundToInt(enemyStrength * SaveSlotManager.EnemyScalingMultiplier());
    [Tooltip("Скільки діамантів гравець отримає за перемогу авто-битви найманців.")]
    public int autoBattleDiamondReward = 15;

    // Handy resolver used by MapPanelUI so the branch decision lives in one place.
    public bool UsesMercenaryAutoBattle
    {
        get
        {
            switch (combatMode)
            {
                case RegionCombatMode.PlayerCombat: return false;
                case RegionCombatMode.MercenaryAutoBattle: return true;
                default: return regionTotemPrefab == null;
            }
        }
    }

    // --- ����� ����: ������� ��Ѳ� �� ����Ҳ� ---
    [Header("Region Objective (Totem & Bosses)")]
    [Tooltip("������ ������/�������, ���� ������� �� ������ �� �������")]
    public GameObject regionTotemPrefab;
    [Tooltip("Vertical nudge (metres) applied to this region's location prefab after it is placed on the ground. Use it to fix prefabs whose pivot is not at their base — positive lifts up, negative sinks down. Leave 0 if the prefab pivot is authored at ground level.")]
    public float locationYOffset = 0f;
    [Tooltip("The last region of the campaign. Taking it by hand plays the ending (VictoryEndingSequence).")]
    public bool isFinalRegion = false;
    [Tooltip("The land's character, on top of its biome: Drowned (more rivers, a bigger lake), OldGrowth (deep forest, giant trees), Scoured (bare rock, sharp ridges), OpenDowns (wide grass, long sightlines). Typical = the map as tuned.")]
    public WorldGenerator.RegionArchetype terrainArchetype = WorldGenerator.RegionArchetype.Typical;
    [Tooltip("Localisation key of the lore line shown under the region's title card the first time the player enters it (REGION_INTRO_*). Empty = none.")]
    public string introKey = "";
    [Tooltip("Final region only: appears once every totem is purified, and the region falls when it dies (RegionManager.FinalBoss). Empty = no final boss.")]
    public GameObject finalBossPrefab;
    [Tooltip("Localisation key of the final boss's name (health bar and title card).")]
    public string finalBossNameKey = "FINAL_BOSS_NAME";
    public float finalBossScale = 1.45f;
    [Tooltip("Base health before the region multiplier, as on a boss prefab (the warrior skeleton is 1500).")]
    public float finalBossHealth = 2400f;
    public float finalBossDamage = 28f;
    [Tooltip("������ ����, �� ������������ �� ��� ��������� ������")]
    public GameObject[] regionBossPrefabs;
    [Tooltip("The region's bosses come one at a time: the next arrives when the last one falls. Off = all of them together.")]
    public bool bossesOneAtATime = false;
    [Tooltip("Extra capture LOCATIONS beyond the main totem. When > 0, that many " +
             "additional totems are placed at spread-out clearings as bonus " +
             "capture points (side objectives that reward but don't gate the " +
             "region). 0 = only the main totem, unchanged.")]
    [Range(0, 5)] public int extraCaptureLocations = 0;

    [Header("Reliquaries (exploration POIs)")]
    [Tooltip("Шанс, що в цьому регіоні взагалі є реліквіарій. -1 = взяти значення з ReliquaryDirector. Нижче 1 навмисно: регіон, у якому нічого немає, і робить силует наступного вартим уваги.")]
    [Range(-1f, 1f)] public float reliquaryChance = -1f;
    [Tooltip("Максимум реліквіаріїв, якщо кидок вдався. -1 = значення директора.")]
    public int maxReliquaries = -1;
    [Tooltip("Шанс, що майданчик — Святилище з вартовим, а не проста придорожня схованка. -1 = значення директора.")]
    [Range(-1f, 1f)] public float shrineChance = -1f;
    [Tooltip("Шанс, що майданчик — Курган: четверо вартових, дев'ять секунд утримання і хвиля. Найрідкісніше в системі — піднімати це означає міняти економіку, а не крутити налаштування. -1 = значення директора.")]
    [Range(-1f, 0.5f)] public float barrowChance = -1f;

    [Header("One-Time Rewards (�� �����������)")]
    public int woodReward = 100;
    public int stoneReward = 50;
    public int foodReward = 20;
    public int diamondReward = 5;

    [Header("Upgrade System (5 Levels)")]
    [Tooltip("��������� 5 ��������. Element 0 = Level 1 (�����������)")]
    public RegionLevelData[] upgradeLevels = new RegionLevelData[5];
}