using UnityEngine;

// "This region was just taken and the map has not shown it yet."
//
// A region is won in the region scene, by a mercenary campaign, or through the
// map itself, and in every case the save only records the new state. The map
// then opened on a region that was simply already gold, and the capture — the
// thing the player spent the whole run on — happened off screen. This flag is
// set wherever a region becomes conquered for the first time and cleared once
// the map has played the capture on it (RegionUI), so the moment is shown
// exactly once. Saves made before it existed have no flags and animate nothing.
public static class RegionCapture
{
    private const string Prefix = "RegionJustConquered_";

    public static void Mark(int regionId)
    {
        PlayerPrefs.SetInt(Prefix + regionId, 1);
    }

    public static bool IsPending(int regionId) => PlayerPrefs.GetInt(Prefix + regionId, 0) == 1;

    public static void Clear(int regionId)
    {
        if (!PlayerPrefs.HasKey(Prefix + regionId)) return;
        PlayerPrefs.DeleteKey(Prefix + regionId);
        PlayerPrefs.Save();
    }

    // The conquered region whose capture will open `region`, if there is one:
    // its storm then waits for that capture instead of lifting on its own.
    public static RegionData PendingCaptorOf(RegionData region)
    {
        var mpm = MapProgressionManager.Instance;
        if (region == null || mpm == null || mpm.allRegionsInGame == null) return null;
        foreach (var r in mpm.allRegionsInGame)
        {
            if (r == null || r.currentState != RegionState.Conquered || !IsPending(r.regionID)) continue;
            if (r.neighboringRegions != null && r.neighboringRegions.Contains(region)) return r;
        }
        return null;
    }
}
