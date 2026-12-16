using UnityEngine;

// Thin wrapper around Steam initialisation + achievement / cloud
// hooks. The project imports Facepunch.Steamworks (Assets/Plugins/
// Facepunch.Steamworks.Win64.dll + steam_api64.dll) and defines
// FACEPUNCH_STEAMWORKS in Player Settings → Scripting Define Symbols.
// Every entry point is still wrapped so the codebase can call
// SteamManager.UnlockAchievement / SteamManager.IsRunning with no
// conditional compilation at the call sites, and the game degrades to
// a standalone (Steam-less) mode if the client isn't running.
//
// ─────────────────────────────────────────────────────────────────
//  App ID
// ─────────────────────────────────────────────────────────────────
// ==== THE NUMBER PASSED TO Init IS THE APP THE GAME IS ====
//
// This used to say the shipped build "gets its App ID injected by the Steam
// client". That is true of the raw Steam API and FALSE for Facepunch:
// SteamClient.Init(appid) writes the id it is given into the SteamAppId and
// SteamGameId environment variables before it initialises, overwriting
// whatever the client set. So the id passed here wins, every time, however the
// game was launched.
//
// With no steam_appid.txt beside the executable - and there is none in a
// build, the file lives in the project root and is not copied - the old code
// passed 480. A shipped game would have run as Valve's Spacewar test app:
// friends see "playing Spacewar", the overlay belongs to another product, and
// every achievement lands in Valve's app instead of this one. A reviewer
// launching the build sees exactly that.
//
// So the real id is compiled in, as ReleaseAppId. steam_appid.txt is still
// read first, as a development override, which is what it is for.
// Fallback480 is now only reachable in the editor or a development build: a
// release build with ReleaseAppId unset refuses to build at all (see
// Assets/Editor/SteamAppIdBuildGuard.cs), because shipping as Spacewar is worse
// than not shipping today.
public static class SteamManager
{
    // Hollow Siege's App ID on the Steamworks partner site.
    // (0 would mean "not set": a release build refuses to build with it.)
    public const uint ReleaseAppId = 5795680;

    private const uint Fallback480 = 480;

    private static uint ResolveAppId()
    {
        try
        {
            // Beside the executable in a build, and the project root in the
            // editor — dataPath's parent is both.
            string dir = System.IO.Directory.GetParent(Application.dataPath)?.FullName;
            if (!string.IsNullOrEmpty(dir))
            {
                string file = System.IO.Path.Combine(dir, "steam_appid.txt");
                if (System.IO.File.Exists(file) &&
                    uint.TryParse(System.IO.File.ReadAllText(file).Trim(), out uint fromFile) && fromFile != 0)
                    return fromFile;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[SteamManager] Could not read steam_appid.txt: " + e.Message);
        }
        return ReleaseAppId != 0 ? ReleaseAppId : Fallback480;
    }

    private static bool s_initialised;
    private static bool s_running;

    public static bool IsRunning => s_running;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (s_initialised) return;
        s_initialised = true;

#if UNITY_EDITOR
        // A store-shot run plays whole regions on its own. Nothing it does may
        // reach the developer's Steam account: no achievements, no stats.
        if (UnityEditor.SessionState.GetBool(StoreShotPlan.RunningKey, false))
        {
            GameLog.Info("[SteamManager] Store-shot run: Steam stays off.");
            return;
        }
#endif

        uint appId = ResolveAppId();
        if (appId == Fallback480)
        {
            // Not a warning anyone can miss, and not one that fires in the
            // editor a hundred times a day either: it matters when it ships.
            string where = Application.isEditor ? "in the editor" : "IN A BUILD";
            Debug.LogWarning($"[SteamManager] Running on Valve's Spacewar test App ID (480) {where}. " +
                             "Achievements go to Valve's test app, the ownership check means nothing and the " +
                             "overlay belongs to another product. Set SteamManager.ReleaseAppId to the real App ID.");
        }

        try
        {
#if FACEPUNCH_STEAMWORKS && (UNITY_STANDALONE || UNITY_EDITOR)
            // asyncCallbacks:false → we pump callbacks ourselves each
            // frame from SteamLifecycleTicker.RunCallbacks(). Init throws
            // if the Steam client isn't running / the app isn't owned —
            // the catch below drops us to standalone mode cleanly.
            Steamworks.SteamClient.Init(appId, asyncCallbacks: false);
            s_running = Steamworks.SteamClient.IsValid;
            if (s_running)
            {
                GameLog.Info($"[SteamManager] Steam initialised (AppID {appId}, user '{Steamworks.SteamClient.Name}').");
                // Achievements can only be set once this user's stats have
                // arrived from Steam; on older SDK builds SetAchievement fails
                // silently before that. Ask now, and resync shortly after.
                try { Steamworks.SteamUserStats.RequestCurrentStats(); }
                catch (System.Exception e) { Debug.LogWarning("[SteamManager] RequestCurrentStats failed: " + e.Message); }
                // The language the player chose for this game in Steam.
                try
                {
                    string lang = Steamworks.SteamApps.GameLanguage;
                    GameLog.Info($"[SteamManager] Steam game language: '{lang}'.");
                    LocalizationManager.ApplyPlatformLanguage(lang);
                }
                catch (System.Exception e) { Debug.LogWarning("[SteamManager] Could not read the Steam game language: " + e.Message); }
                s_resyncAt = Time.realtimeSinceStartup + 3f;
                s_resyncPasses = 0;
            }
            else
                GameLog.Info("[SteamManager] SteamClient.Init returned invalid — running standalone.");
#elif STEAMWORKS_NET && (UNITY_STANDALONE || UNITY_EDITOR)
            // ##STEAM_HOOK## Steamworks.NET init — use the official
            // SteamManager MonoBehaviour prefab or SteamAPI.Init().
            s_running = false;
#else
            s_running = false;
            GameLog.Info("[SteamManager] No Steamworks package present — running standalone. Achievements + Cloud are local-only stubs.");
#endif
        }
        catch (System.Exception e)
        {
            s_running = false;
            Debug.LogWarning($"[SteamManager] Init failed — falling back to standalone mode. {e.Message}");
        }
    }

    // -------------------------------------------------------------
    //  Achievements
    // -------------------------------------------------------------
    // AchievementSystem calls this whenever an achievement newly
    // unlocks. Steam handles idempotency internally — safe to call
    // even if already unlocked.
    public static void UnlockAchievement(string steamAchievementID)
    {
        if (string.IsNullOrEmpty(steamAchievementID)) return;
        if (!s_running) return; // silent no-op standalone
        try
        {
#if FACEPUNCH_STEAMWORKS && (UNITY_STANDALONE || UNITY_EDITOR)
            var ach = new Steamworks.Data.Achievement(steamAchievementID);
            if (!ach.State) ach.Trigger();
#elif STEAMWORKS_NET && (UNITY_STANDALONE || UNITY_EDITOR)
            // Steamworks.SteamUserStats.SetAchievement(steamAchievementID);
            // Steamworks.SteamUserStats.StoreStats();
#endif
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[SteamManager] UnlockAchievement '{steamAchievementID}' failed: {e.Message}");
        }
    }

    // ==== ACHIEVEMENTS EARNED BEFORE STEAM KNEW ABOUT THEM ====
    //
    // AchievementSystem forwards an unlock to Steam exactly once — the first
    // time it is earned — and records it in the save. Anything earned while
    // the game was not talking to this app (the editor, a build on the
    // Spacewar test id, Steam offline, stats not loaded yet) is marked done
    // in the save and never sent again, so Steam never hears of it. That is
    // "the game saves, but I got no achievements".
    //
    // So on every launch, once Steam has had a moment to deliver the user's
    // stats, every achievement the save says is earned is pushed again.
    // Trigger() is skipped for ones Steam already has, so this costs nothing
    // when everything is in step. Two passes: the first can land before the
    // stats arrive on a slow connection.
    private static float s_resyncAt = -1f;
    private static int s_resyncPasses;

    private static void ResyncAchievements()
    {
        s_resyncPasses++;
        s_resyncAt = s_resyncPasses < 2 ? Time.realtimeSinceStartup + 15f : -1f;
        int pushed = 0;
        try
        {
            foreach (var def in AchievementSystem.All())
            {
                if (!AchievementSystem.IsUnlocked(def.key)) continue;
                UnlockAchievement(def.key);
                pushed++;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[SteamManager] Achievement resync failed: " + e.Message);
        }
        if (pushed > 0 && s_resyncPasses == 1)
            GameLog.Info($"[SteamManager] Re-sent {pushed} achievement(s) the save already had to Steam.");
    }

    // -------------------------------------------------------------
    //  Cloud save hook (no-op stub — Steam Auto-Cloud picks the
    //  save_v1.json file automatically once configured in the web
    //  dashboard, so this is mostly a signal for manual sync).
    // -------------------------------------------------------------
    public static void FlushSaveToCloud()
    {
        if (!s_running) return;
        try
        {
#if FACEPUNCH_STEAMWORKS && (UNITY_STANDALONE || UNITY_EDITOR)
            // Steamworks.SteamRemoteStorage.FileWrite("save_v1.json", bytes);
#elif STEAMWORKS_NET && (UNITY_STANDALONE || UNITY_EDITOR)
            // Steamworks.SteamRemoteStorage.FileWrite("save_v1.json", bytes, bytes.Length);
#endif
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[SteamManager] FlushSaveToCloud failed: {e.Message}");
        }
    }

    // -------------------------------------------------------------
    //  Called from a "keep alive" Update on a persistent object.
    // -------------------------------------------------------------
    public static void RunCallbacks()
    {
        if (!s_running) return;
        if (s_resyncAt > 0f && Time.realtimeSinceStartup >= s_resyncAt) ResyncAchievements();
#if FACEPUNCH_STEAMWORKS && (UNITY_STANDALONE || UNITY_EDITOR)
        try { Steamworks.SteamClient.RunCallbacks(); }
        catch (System.Exception e) { Debug.LogWarning($"[SteamManager] RunCallbacks failed: {e.Message}"); }
#elif STEAMWORKS_NET && (UNITY_STANDALONE || UNITY_EDITOR)
        // Steamworks.SteamAPI.RunCallbacks();
#endif
    }

    public static void Shutdown()
    {
        if (!s_running) return;
#if FACEPUNCH_STEAMWORKS && (UNITY_STANDALONE || UNITY_EDITOR)
        try { Steamworks.SteamClient.Shutdown(); }
        catch (System.Exception e) { Debug.LogWarning($"[SteamManager] Shutdown failed: {e.Message}"); }
#elif STEAMWORKS_NET && (UNITY_STANDALONE || UNITY_EDITOR)
        // Steamworks.SteamAPI.Shutdown();
#endif
        s_running = false;
    }

    // -------------------------------------------------------------
    //  Rich Presence — shown in the Steam Friends list under the
    //  player's game entry ("In Camp", "Region 12: Forest…").
    //  Steam has a set of well-known keys (see Rich Presence docs):
    //   * "steam_display" — token in Steam Partner localisation table
    //   * "status"        — free-form fallback string
    //  We push both so a plain-text status shows even before the
    //  partner-side localisation is uploaded.
    // -------------------------------------------------------------
    public static void SetRichPresence(string status)
    {
        if (!s_running || string.IsNullOrEmpty(status)) return;
        try
        {
#if FACEPUNCH_STEAMWORKS && (UNITY_STANDALONE || UNITY_EDITOR)
            // "status" is the free-form fallback shown before a partner-side
            // localisation table exists. "steam_display" would point at a
            // localisation token — omitted until that table is uploaded so
            // Steam doesn't show a raw "#Status" token to friends.
            Steamworks.SteamFriends.SetRichPresence("status", status);
#elif STEAMWORKS_NET && (UNITY_STANDALONE || UNITY_EDITOR)
            // Steamworks.SteamFriends.SetRichPresence("steam_display", "#Status");
            // Steamworks.SteamFriends.SetRichPresence("status", status);
#endif
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[SteamManager] SetRichPresence failed: {e.Message}");
        }
    }
}
