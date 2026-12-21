using UnityEngine;

// ==== ONE PLACE WHERE A CONQUEST COUNTS ====
//
// A region can fall three ways: by hand (RegionManager, in the region), by a
// mercenary campaign while the map is open (MapProgressionManager), or by a
// campaign that finishes while the player is elsewhere in the camp
// (MercenaryCampaignManager's own fallback). Only the second one ever looked at
// milestones, and hand-played wins are most wins — so "conquer your first
// region", "conquer 12", "conquer every region" and "take the Throne Room"
// fired only when that particular conquest happened to be a campaign resolved
// with the map open. The local achievement ladder (FIRST_REGION, FIVE_REGIONS,
// ALL_REGIONS) was never told about a conquest at all.
//
// It also decides that the ending is due. The ending used to fire on a count of
// 24 from a map event that a hand-played win never raises, so after the final
// battle the player was sent home and nothing happened until they next
// upgraded a region or a campaign came back. Taking the region marked
// isFinalRegion now leaves a note that VictoryEndingSequence reads when the
// camp loads.
public static class ConquestMilestones
{
    public const string EndingPendingKey = "Ending_Pending";
    public const string EndingSeenKey = "Ending_Seen";

    /// <summary>Call once, the first time a region is conquered, with the new total.</summary>
    public static void OnNewlyConquered(RegionData region, int newCount)
    {
        if (newCount >= 1)  AchievementSystem.Unlock("FIRST_BLOOD");
        if (newCount >= 12) AchievementSystem.Unlock("HALFWAY");
        if (newCount >= 24) AchievementSystem.Unlock("FULL_MAP");

        if (region != null)
        {
            // regionID is the file number minus one: 21 is Region_22.
            if (region.regionID == 21) AchievementSystem.Unlock("CITY_SIEGE");   // Citadel Outskirts
            if (region.isFinalRegion)
            {
                AchievementSystem.Unlock("THRONE_TAKEN");
                if (PlayerPrefs.GetInt(EndingSeenKey, 0) == 0) PlayerPrefs.SetInt(EndingPendingKey, 1);
            }
        }

        AchievementManager.Notify(AchievementManager.Tracker.RegionConquered, 1);
        PlayerPrefs.Save();
    }
}
