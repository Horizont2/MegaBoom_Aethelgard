using System.Collections.Generic;
using UnityEngine;

// A cart on its side at the edge of the road, its horse dead in the ditch,
// its load spilled across the verge.
//
// ==== BAIT, MOSTLY ====
//
// Most of these are what they look like from a distance: too good to walk
// past. The dead learned that the living stop for a spilled cart, so most of
// the time they are waiting under the road around it, and climb out once the
// player is up to the elbows in the wreck. Sometimes it is only a wreck.
//
// Either way the goods are the player's — but with an ambush, only once the
// last of the dead is down. Taking the haul mid-fight would make the fight
// optional, and then it is not a trap, it is a delay.
public class BrokenWagon : MonoBehaviour
{
    private RegionEventSet _set;
    private HoldToAct _hold;
    private bool _searched, _paid;
    private readonly List<EnemyAI> _ambush = new List<EnemyAI>();

    public void Init(RegionEventSet set)
    {
        _set = set;
        _hold = new HoldToAct
        {
            seconds = 2.0f,
            range = 3.4f,
            promptKey = "PROMPT_SEARCH_WAGON",
            barKey = "SEARCHING",
        };
    }

    private void Update()
    {
        if (_paid || _set == null) return;

        if (!_searched)
        {
            if (_hold.Tick(transform.position)) Spring();
            return;
        }

        _ambush.RemoveAll(e => e == null || e.IsDead);
        if (_ambush.Count == 0) Pay(trap: true);
    }

    private void Spring()
    {
        _searched = true;
        bool trap = Random.value < _set.wagonAmbushChance
                    && _set.wagonAmbushPrefabs != null && _set.wagonAmbushPrefabs.Length > 0;
        if (!trap) { Pay(trap: false); return; }

        int count = 3 + (RegionEventSites.RewardScale() > 1.35f ? 1 : 0);
        var pc = RegionEventSites.Player;
        Vector3 centre = pc != null ? pc.transform.position : transform.position;
        for (int i = 0; i < count; i++)
        {
            // Around the player, not around the cart: they were waiting for
            // whoever came to the wreck.
            float a = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.35f, 0.35f);
            Vector3 pos = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(5f, 7.5f);
            var prefab = _set.wagonAmbushPrefabs[Random.Range(0, _set.wagonAmbushPrefabs.Length)];
            var ai = RegionEventSites.SpawnEnemy(prefab, pos, centre, 1f, i == 0 && count > 3);
            if (ai == null) continue;
            ai.aggroRange = 30f;
            ai.leashRange = 90f;
            _ambush.Add(ai);
        }
        if (_ambush.Count == 0) { Pay(trap: false); return; }

        if (GlobalHUD.Instance != null)
            GlobalHUD.Instance.ShowPickupPopup(LocalizationManager.Tr("WAGON_AMBUSH"), new Color(0.85f, 0.4f, 0.3f));
        if (AudioManager.Instance != null && AudioManager.Instance.HasEvent(AudioID.Enemy_Spawn))
            AudioManager.Instance.PlaySFX3D(AudioID.Enemy_Spawn, centre);
        CameraShakeUtil.TryShake(0.45f, 0.3f);
    }

    private void Pay(bool trap)
    {
        _paid = true;
        _hold.Stop();
        float s = RegionEventSites.RewardScale();
        // The bait is worth the fight: a trap pays more than an honest wreck.
        float k = trap ? 1.5f : 1f;
        int diamonds = Mathf.RoundToInt(Random.Range(6, 11) * s * k);
        int wood = Mathf.RoundToInt(Random.Range(14, 24) * s * k);
        int stone = Mathf.RoundToInt(Random.Range(6, 12) * s * k);
        int food = Mathf.RoundToInt(Random.Range(10, 18) * s * k);

        if (ResourceManager.Instance != null) ResourceManager.Instance.AddDiamonds(diamonds);
        var pc = RegionEventSites.Player;
        if (pc != null && trap) pc.GainXP(50f * s);

        var rs = ReliquarySet.Load();
        Vector3 mouth = transform.position + Vector3.up * 1.0f;
        int lw = TreasureDigSite.Scatter(rs != null ? rs.woodDrop : null, ResourceDrop.ResourceType.Wood, wood, mouth);
        int ls = TreasureDigSite.Scatter(rs != null ? rs.stoneDrop : null, ResourceDrop.ResourceType.Stone, stone, mouth);
        int lf = TreasureDigSite.Scatter(rs != null ? rs.foodDrop : null, ResourceDrop.ResourceType.Food, food, mouth);
        if ((lw | ls | lf) != 0 && ResourceManager.Instance != null) ResourceManager.Instance.AddRunResources(lw, ls, lf);

        var row = new List<(Sprite, int)>();
        if (rs != null)
        {
            row.Add((rs.diamondIcon, diamonds));
            row.Add((rs.woodIcon, wood));
            row.Add((rs.stoneIcon, stone));
            row.Add((rs.foodIcon, food));
        }
        RewardReveal.ShowHaul(null, LocalizationManager.Tr(trap ? "WAGON_TRAP_TITLE" : "WAGON_TITLE"),
                              LocalizationManager.Tr(trap ? "WAGON_TRAP_SUB" : "WAGON_SUB"),
                              new Color(0.86f, 0.7f, 0.42f), row);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.Reward_Reveal);
        RegionChronicle.Note(trap ? RegionChronicle.WagonTrap : RegionChronicle.WagonLooted);
    }

    private void OnDisable() => _hold?.Stop();
}
