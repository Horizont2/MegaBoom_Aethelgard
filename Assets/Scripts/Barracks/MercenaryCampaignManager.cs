using System;
using System.Collections.Generic;
using UnityEngine;

// Owner of every in-flight mercenary campaign. Ticks their timers on Update,
// resolves battles when a campaign reaches the Fighting phase, and hands
// survivors back to the roster when Returning finishes. Persists everything
// via PlayerPrefs so a session restart mid-flight resumes cleanly.
public class MercenaryCampaignManager : MonoBehaviour
{
    public static MercenaryCampaignManager Instance { get; private set; }

    public static event Action<MercenaryCampaign> OnCampaignStarted;
    public static event Action<MercenaryCampaign> OnCampaignResolved;
    public static event Action<MercenaryCampaign> OnCampaignReturned;

    [Header("Region Catalogue")]
    // All 24 RegionData assets — assigned in the bootstrap prefab so the
    // manager can look up a region by ID after loading a saved campaign.
    public List<RegionData> regionCatalogue = new List<RegionData>();

    [Header("Travel Timing")]
    // Nearest region gets minTravelSeconds; farthest gets maxTravelSeconds.
    // I use regionID rank as a stand-in for actual distance so we don't have
    // to place XY markers in Awake — designer can plug real markers later.
    // Bumped from 45/180 → 120/360 so a campaign is a real time commitment,
    // not a two-swing decision.
    public float minTravelSeconds = 120f;
    public float maxTravelSeconds = 360f;

    private const string PP_CAMPAIGNS = "MercCampaigns_v1";
    private const string PP_NEXT_ID = "MercCampNextID_v1";

    [SerializeField] private List<MercenaryCampaign> active = new List<MercenaryCampaign>();
    private int nextCampaignID = 1;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        LoadCampaigns();
    }

    private void Update()
    {
        // Iterate on a copy — Resolve/Complete mutate the active list.
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var c = active[i];
            var phase = c.CurrentPhase();

            if (!c.resolved && phase >= CampaignPhase.Fighting)
            {
                try { ResolveCampaign(c); }
                catch (Exception e) { Debug.LogWarning($"[MercenaryCampaignManager] ResolveCampaign failed for region {c.regionID}: {e.Message}"); c.resolved = true; }
                SaveCampaigns();
            }

            if (phase == CampaignPhase.Done)
            {
                // Remove FIRST, then award. If CompleteCampaign threw after
                // AddDiamonds but before the removal (a null toast / map-progression
                // path / neighbour entry), the campaign stayed in the list and
                // re-completed every frame — re-awarding its diamonds endlessly
                // (the "tens of thousands of diamonds" bug). Removing up front
                // plus the try/catch guarantees the reward is paid exactly once.
                active.RemoveAt(i);
                SaveCampaigns();
                try { CompleteCampaign(c); }
                catch (Exception e) { Debug.LogWarning($"[MercenaryCampaignManager] CompleteCampaign failed for region {c.regionID}: {e.Message}"); }
            }
        }
    }

    // --------- Public API ---------

    public IReadOnlyList<MercenaryCampaign> ActiveCampaigns => active;

    public MercenaryCampaign FindByRegion(int regionID)
    {
        for (int i = 0; i < active.Count; i++)
        {
            if (active[i].regionID == regionID) return active[i];
        }
        return null;
    }

    // Compute travel time in seconds for a given region. Uses regionID as a
    // proxy for map distance — later this can be swapped for a real XY
    // distance without touching callers.
    public float ComputeTravelSeconds(RegionData region, CampaignTactic tactic)
    {
        if (region == null) return maxTravelSeconds;

        // Normalise ID to 0..1 across the catalogue span. Missing catalogue
        // → assume linear over IDs 1..24.
        float t = 0.5f;
        if (regionCatalogue != null && regionCatalogue.Count > 1)
        {
            int minID = int.MaxValue, maxID = int.MinValue;
            for (int i = 0; i < regionCatalogue.Count; i++)
            {
                if (regionCatalogue[i] == null) continue;
                minID = Mathf.Min(minID, regionCatalogue[i].regionID);
                maxID = Mathf.Max(maxID, regionCatalogue[i].regionID);
            }
            if (maxID > minID) t = Mathf.InverseLerp(minID, maxID, region.regionID);
            else t = 0f;
        }
        else
        {
            // Regions are 0-indexed in this project (Region_1 → regionID 0,
            // Region_24 → regionID 23). InverseLerp(1, 24, x) was mis-scaled.
            t = Mathf.InverseLerp(0, 23, region.regionID);
        }

        float base_ = Mathf.Lerp(minTravelSeconds, maxTravelSeconds, t);
        return base_ * BattleResolver.TacticTravelMultiplier(tactic);
    }

    // ==== THE LESSON CANNOT BE FAILED ====
    //
    // The camp guide's "send an army" step is where the player learns what a
    // deployment is. It sends the three militia the guide just had them hire
    // against the second region, and the forecast for that read about 40%. A
    // lesson with a 60% chance of wiping out the whole company teaches the
    // player to stay away from the barracks. The first deployment ever made
    // is therefore a certain win with nobody lost, and the forecast says so.
    // Every deployment after it rolls the real odds.
    public static bool NextDeployIsGuaranteed => PlayerPrefs.GetInt("MercFirstDeployed", 0) == 0;

    // Start a fresh campaign. Caller (PreBattlePanel) must have already
    // charged diamonds if any and confirmed the army list.
    public MercenaryCampaign StartCampaign(RegionData region, List<int> armyUIDs, CampaignTactic tactic)
    {
        if (region == null) return null;

        float outbound = ComputeTravelSeconds(region, tactic);
        // Return trip is 80% of outbound — survivors are tired, but don't
        // want to double the wall-clock for a lost battle.
        float ret = outbound * 0.8f;

        var c = new MercenaryCampaign
        {
            campaignID = nextCampaignID++,
            regionID = region.regionID,
            armyUIDs = new List<int>(armyUIDs),
            tactic = tactic,
            startTimeBinary = DateTime.UtcNow.ToBinary(),
            outboundDuration = outbound,
            battleDuration = 6f,
            returnDuration = ret,
            cachedEnemyStrength = region.EffectiveEnemyStrength,   // includes the Eternal Return cycle
            cachedRewardOnWin = region.autoBattleDiamondReward,
            guaranteedWin = NextDeployIsGuaranteed,
        };
        active.Add(c);

        if (MercenaryRoster.Instance != null)
            MercenaryRoster.Instance.AssignToCampaign(armyUIDs, c.campaignID);

        SaveCampaigns();

        // Guide step 'send an army' keys off this flag.
        if (PlayerPrefs.GetInt("MercFirstDeployed", 0) == 0)
        {
            PlayerPrefs.SetInt("MercFirstDeployed", 1);
            PlayerPrefs.Save();
        }
        AchievementSystem.Unlock("MARCH_OF_WAR");
        Analytics.Event("merc_deploy", "region_id", region.regionID, "army_size", armyUIDs.Count);

        // Player-facing feedback so the deploy feels like something happened
        // instead of a silent scene-load.
        ToastManager.Show(
            LocalizationManager.Tr("MERC_TOAST_DEPLOYED", armyUIDs.Count, LocalizationManager.Tr(region.regionName)),
            ToastManager.ToastKind.Info);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_QuestAccept);

        OnCampaignStarted?.Invoke(c);
        return c;
    }

    // --------- Resolution ---------

    private void ResolveCampaign(MercenaryCampaign c)
    {
        // Don't flag resolved until we actually have the roster to run the
        // battle math. Setting it first meant a momentary null roster locked the
        // campaign in as an un-winnable default loss (won=false, 0 reward) that
        // could never re-resolve. Retry next tick instead.
        if (MercenaryRoster.Instance == null) return;
        var roster = MercenaryRoster.Instance;

        c.resolved = true;

        // Assemble the live instance list for the battle math.
        var armyInstances = new List<MercenaryUnitInstance>();
        foreach (int uid in c.armyUIDs)
        {
            var u = FindUnitByUID(roster, uid);
            if (u != null && u.alive) armyInstances.Add(u);
        }

        var catalogue = new List<MercenaryUnitData>(roster.catalogue);
        var result = BattleResolver.Resolve(
            armyInstances,
            catalogue,
            c.cachedEnemyStrength,
            c.tactic,
            c.cachedRewardOnWin,
            c.startTimeBinary
        );

        if (c.guaranteedWin)
        {
            result.won = true;
            result.lostUnitUIDs = new List<int>();
            result.diamondReward = c.cachedRewardOnWin;
        }

        c.won = result.won;
        c.lostUnitUIDs = result.lostUnitUIDs;
        c.diamondsAwarded = result.diamondReward;

        // Strategist achievement: won using the Siege tactic.
        if (c.won && c.tactic == CampaignTactic.Siege)
            AchievementSystem.Unlock("STRATEGIST");

        foreach (int uid in result.lostUnitUIDs) roster.KillUnit(uid);

        // ==== NOBODY MARCHES HOME FROM A DEFEAT ====
        //
        // The campaign always ran a return leg, win or lose, and only announced
        // the outcome when that leg finished. On a defeat that meant the player
        // watched an army they no longer had walk back across the map and then
        // learned, at the end of it, that the region was never taken. Now that
        // losing costs the whole company (see BattleResolver), there is nothing
        // left to make the trip.
        //
        // Collapsing the return to nothing puts the campaign into Done on this
        // same tick, so the defeat is reported the moment the battle is decided
        // rather than a march later.
        if (!c.won)
        {
            c.returnDuration = 0f;
            SaveCampaigns();
        }

        OnCampaignResolved?.Invoke(c);
    }

    // Called once the return trip finishes: release survivors, hand rewards,
    // and clear the campaign. Marks the region as Conquered on a win so the
    // world map updates the same way locations do.
    // ==== THE ARMY MUST COME HOME EVEN IF THE PARTY THROWS ====
    //
    // OnCampaignReturned was the last line of this method, after the region
    // conquest, two toasts, an audio call and a tutorial hint. Every one of
    // those can throw - a localisation string with the wrong number of format
    // arguments, a null region in the catalogue, a missing audio event - and
    // the caller catches the exception and writes a warning nobody reads.
    //
    // When that happened the event never fired, and the event is the only
    // thing that removes the army figurine from the world map. The campaign
    // had already been taken out of the active list by the caller, so nothing
    // would ever touch that marker again: it froze at the last place it was
    // drawn, which on the final frame of the return leg is the camp node. That
    // is the icon stuck on the camp.
    //
    // Releasing the units stays first, and the event now fires from a finally,
    // so the army is home and the marker is gone whatever else went wrong.
    private void CompleteCampaign(MercenaryCampaign c)
    {
        try
        {
            CompleteCampaignBody(c);
        }
        finally
        {
            OnCampaignReturned?.Invoke(c);
        }
    }

    private void CompleteCampaignBody(MercenaryCampaign c)
    {
        if (MercenaryRoster.Instance == null)
        {
            Debug.LogError($"[MercenaryCampaignManager] Campaign {c.campaignID} came home with no MercenaryRoster " +
                           "in the game. Its units cannot be released and will stay marked as away.");
        }
        else
        {
            MercenaryRoster.Instance.ReleaseFromCampaign(c.campaignID);
        }

        var region = FindRegionByID(c.regionID);
        string regionName = region != null ? LocalizationManager.Tr(region.regionName) : "?";
        int losses = c.lostUnitUIDs != null ? c.lostUnitUIDs.Count : 0;

        if (c.won)
        {
            if (ResourceManager.Instance != null && c.diamondsAwarded > 0)
                ResourceManager.Instance.AddDiamonds(c.diamondsAwarded);

            // ==== A REGION THAT CANNOT BE FOUND IS NOT A REASON TO GO QUIET ====
            //
            // FindRegionByID walks regionCatalogue, a list assigned by hand in
            // the inspector. A campaign whose region is missing from it fell
            // through this if, paid out the diamonds, announced a victory with
            // "?" for the region name and never conquered anything. The army
            // came home, one soldier short, and the map was unchanged - with
            // nothing anywhere saying why.
            if (region == null)
            {
                Debug.LogError($"[MercenaryCampaignManager] Won the campaign for region {c.regionID}, but no " +
                               "RegionData with that id is in regionCatalogue on this object. The region cannot " +
                               "be conquered. Assign the full list of regions in the inspector.", this);
            }
            else
            {
                // Route through MapProgressionManager when it's live —
                // that handles PlayerPrefs, neighbour unlock, and event.
                // But MapProgressionManager only exists on the map scene;
                // when a campaign completes while the player is in camp
                // the singleton is null and we have to persist the state
                // ourselves so the next map open reflects the win.
                if (MapProgressionManager.Instance != null)
                {
                    MapProgressionManager.Instance.ConquerRegionAndUnlockNeighbors(region);
                }
                else
                {
                    // Counted once: a region that was already ours must not
                    // bump the campaign counter a second time.
                    bool alreadyOurs = PlayerPrefs.GetInt("RegionState_" + region.regionID, 0) == (int)RegionState.Conquered;
                    region.currentState = RegionState.Conquered;
                    region.isNewlyUnlocked = true;
                    // Same PlayerPrefs key format MapProgressionManager uses.
                    PlayerPrefs.SetInt("RegionState_" + region.regionID, (int)RegionState.Conquered);
                    if (!alreadyOurs)
                    {
                        RegionCapture.Mark(region.regionID);   // the map plays the capture once
                        // Bump the total-conquered counter that dialogue triggers
                        // (Elias lore beats) key off.
                        int currentConquered = PlayerPrefs.GetInt("TotalConqueredRegions", 0);
                        PlayerPrefs.SetInt("TotalConqueredRegions", currentConquered + 1);
                        ConquestMilestones.OnNewlyConquered(region, currentConquered + 1);
                    }
                    // Pre-unlock neighbours so they're Available when the
                    // player opens the map next — MapProgressionManager will
                    // re-run SyncMapStatesWithSaves and pick these up.
                    if (region.neighboringRegions != null)
                    {
                        foreach (var neighbour in region.neighboringRegions)
                        {
                            if (neighbour == null) continue;
                            if (neighbour.currentState == RegionState.Locked)
                            {
                                neighbour.currentState = RegionState.Available;
                                neighbour.isNewlyUnlocked = true;
                                PlayerPrefs.SetInt("RegionState_" + neighbour.regionID, (int)RegionState.Available);
                            }
                        }
                    }
                    PlayerPrefs.Save();
                }

                // ==== SAY WHETHER IT ACTUALLY LANDED ====
                //
                // Two different code paths write this, one of them chosen by
                // whether a manager happens to exist in the current scene, and
                // the state itself only shows up the next time the map is
                // opened. Reading it straight back turns "the region did not
                // become conquered" from a guess into a fact, and says which
                // of the two paths was taken.
                int savedState = PlayerPrefs.GetInt("RegionState_" + region.regionID, -1);
                string via = MapProgressionManager.Instance != null ? "MapProgressionManager" : "PlayerPrefs directly";
                if (savedState == (int)RegionState.Conquered)
                {
                    GameLog.Info($"[Merc] '{region.regionName}' conquered via {via} " +
                                 $"(RegionState_{region.regionID} = Conquered).");
                }
                else
                {
                    Debug.LogError($"[MercenaryCampaignManager] Won '{region.regionName}' and wrote the state via " +
                                   $"{via}, but RegionState_{region.regionID} reads back as {savedState}. " +
                                   "The region will still look unconquered on the map.", this);
                }
            }

            // Player-facing feedback — a toast that lands regardless of what
            // scene the player is in when the campaign resolves. The
            // BattleResultPanel still appears on next MapCanvas open.
            ToastManager.Show(
                LocalizationManager.Tr("MERC_TOAST_VICTORY", regionName, c.diamondsAwarded),
                ToastManager.ToastKind.Achievement);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_QuestAccept);
        }
        else
        {
            ToastManager.Show(
                LocalizationManager.Tr("MERC_TOAST_DEFEAT", regionName, losses),
                ToastManager.ToastKind.Warning);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_Error);
        }

        // First-time hint the very first time a campaign completes —
        // teach the player what happens when armies come back.
        if (TutorialHints.Instance != null)
        {
            TutorialHints.Instance.ShowIfNew("MercCampaignReturned",
                c.won ? "TUT_MERC_WON" : "TUT_MERC_LOST",
                7f);
        }

    }

    private RegionData FindRegionByID(int id)
    {
        for (int i = 0; i < regionCatalogue.Count; i++)
        {
            if (regionCatalogue[i] != null && regionCatalogue[i].regionID == id) return regionCatalogue[i];
        }
        return null;
    }

    private MercenaryUnitInstance FindUnitByUID(MercenaryRoster roster, int uid)
    {
        var all = roster.GetAllUnits();
        for (int i = 0; i < all.Count; i++) if (all[i].uid == uid) return all[i];
        return null;
    }

    // --------- Debug (Context Menu) ---------

    // Right-click this component in the inspector at Play time → these
    // options appear. Lets you validate the whole hire → march → resolve
    // → return loop end-to-end WITHOUT the UI prefabs being wired.

    [ContextMenu("Debug/Hire 3 Militia (free)")]
    private void Debug_HireFreeMilitia()
    {
        if (MercenaryRoster.Instance == null) { Debug.LogWarning("MercenaryRoster not present"); return; }
        for (int i = 0; i < 3; i++) MercenaryRoster.Instance.Hire("militia");
        GameLog.Info($"[Merc DEBUG] Hired 3 militia. Alive total: {MercenaryRoster.Instance.CountAliveTotal()}");
    }

    [ContextMenu("Debug/Hire 2 Ranger (free)")]
    private void Debug_HireFreeRanger()
    {
        if (MercenaryRoster.Instance == null) return;
        for (int i = 0; i < 2; i++) MercenaryRoster.Instance.Hire("ranger");
        GameLog.Info($"[Merc DEBUG] Hired 2 ranger. Alive total: {MercenaryRoster.Instance.CountAliveTotal()}");
    }

    [ContextMenu("Debug/Hire 1 Knight (free)")]
    private void Debug_HireFreeKnight()
    {
        if (MercenaryRoster.Instance == null) return;
        MercenaryRoster.Instance.Hire("knight");
        GameLog.Info($"[Merc DEBUG] Hired 1 knight. Alive total: {MercenaryRoster.Instance.CountAliveTotal()}");
    }

    [ContextMenu("Debug/Send All Idle Units → First Auto-Battle Region")]
    private void Debug_SendAllToFirstAutoBattle()
    {
        SendAllToAutoBattle(forceUnlock: false);
    }

    // Same as above, but if every auto-battle region is still Locked
    // (nothing conquered yet) we forcibly unlock the lowest-ID one so the
    // debug loop works from a fresh save. Real gameplay unlocks regions
    // through MapProgressionManager as neighbours are conquered.
    [ContextMenu("Debug/Force-Unlock & Send All Idle Units → First Auto-Battle Region")]
    private void Debug_ForceUnlockAndSend()
    {
        SendAllToAutoBattle(forceUnlock: true);
    }

    private void SendAllToAutoBattle(bool forceUnlock)
    {
        if (MercenaryRoster.Instance == null) { Debug.LogWarning("No roster"); return; }

        RegionData target = null;
        for (int i = 0; i < regionCatalogue.Count; i++)
        {
            var r = regionCatalogue[i];
            if (r == null) continue;
            if (!r.UsesMercenaryAutoBattle) continue;
            if (r.currentState == RegionState.Available) { target = r; break; }
        }

        if (target == null && forceUnlock)
        {
            // Grab the lowest-ID auto-battle region and force it Available.
            RegionData lowest = null;
            for (int i = 0; i < regionCatalogue.Count; i++)
            {
                var r = regionCatalogue[i];
                if (r == null) continue;
                if (!r.UsesMercenaryAutoBattle) continue;
                if (lowest == null || r.regionID < lowest.regionID) lowest = r;
            }
            if (lowest != null)
            {
                lowest.currentState = RegionState.Available;
                lowest.isNewlyUnlocked = true;
                if (MapProgressionManager.Instance != null)
                    MapProgressionManager.Instance.RefreshMapState();
                target = lowest;
                GameLog.Info($"[Merc DEBUG] Force-unlocked '{target.regionName}' for testing.");
            }
        }

        if (target == null)
        {
            Debug.LogWarning("[Merc DEBUG] No Available auto-battle region found (use the Force-Unlock variant to unblock a Locked one for testing).");
            return;
        }

        var uids = new List<int>();
        foreach (var u in MercenaryRoster.Instance.GetAllUnits())
        {
            if (u.alive && u.activeCampaignID < 0) uids.Add(u.uid);
        }
        if (uids.Count == 0) { Debug.LogWarning("[Merc DEBUG] No idle units — hire some first"); return; }

        var c = StartCampaign(target, uids, CampaignTactic.Assault);
        GameLog.Info($"[Merc DEBUG] Sent {uids.Count} units to '{target.regionName}'. Outbound {c.outboundDuration:F1}s, return {c.returnDuration:F1}s. Watch for OnCampaignResolved / OnCampaignReturned in the log.");
    }

    [ContextMenu("Debug/Fast-Forward Active Campaigns By 30s")]
    private void Debug_FastForward30s()
    {
        // Shifts every active campaign's startTimeBinary 30 s into the past
        // so we don't have to wait real-time in the editor to see the resolve.
        var offset = TimeSpan.FromSeconds(30);
        for (int i = 0; i < active.Count; i++)
        {
            var c = active[i];
            var current = DateTime.FromBinary(c.startTimeBinary);
            c.startTimeBinary = current.Subtract(offset).ToBinary();
        }
        SaveCampaigns();
        GameLog.Info($"[Merc DEBUG] Fast-forwarded {active.Count} campaigns by 30 s.");
    }

    [ContextMenu("Debug/Wipe Mercenary Save")]
    private void Debug_WipeSave()
    {
        PlayerPrefs.DeleteKey(PP_CAMPAIGNS);
        PlayerPrefs.DeleteKey(PP_NEXT_ID);
        PlayerPrefs.DeleteKey("MercRoster_v1");
        PlayerPrefs.DeleteKey("MercUpgrades_v1");
        PlayerPrefs.DeleteKey("MercNextUID_v1");
        PlayerPrefs.Save();
        active.Clear();
        nextCampaignID = 1;
        GameLog.Info("[Merc DEBUG] Wiped mercenary save. Restart Play mode to see roster reset.");
    }

    // --------- Persistence ---------

    [Serializable]
    private class SaveBlob
    {
        public List<MercenaryCampaign> active;
        public int nextID;
    }

    private void SaveCampaigns()
    {
        var blob = new SaveBlob { active = active, nextID = nextCampaignID };
        PlayerPrefs.SetString(PP_CAMPAIGNS, JsonUtility.ToJson(blob));
        PlayerPrefs.SetInt(PP_NEXT_ID, nextCampaignID);
        PlayerPrefs.Save();
    }

    private void LoadCampaigns()
    {
        string json = PlayerPrefs.GetString(PP_CAMPAIGNS, "");
        if (string.IsNullOrEmpty(json)) return;
        try
        {
            var blob = JsonUtility.FromJson<SaveBlob>(json);
            if (blob != null)
            {
                if (blob.active != null) active = blob.active;
                nextCampaignID = Mathf.Max(1, blob.nextID);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[MercenaryCampaignManager] Load failed, starting fresh: {e.Message}");
        }
    }
}
