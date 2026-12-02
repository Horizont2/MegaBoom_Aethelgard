using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

// Refuses to make a release build that would run as Valve's Spacewar app.
//
// ==== WHY A BUILD FAILURE AND NOT A WARNING ====
//
// Facepunch's SteamClient.Init writes the App ID it is given into SteamAppId and
// SteamGameId before it initialises, so the number SteamManager passes is the
// app the game IS, however it was launched. A release build has no
// steam_appid.txt beside it, so it falls back to SteamManager.ReleaseAppId - and
// if that was never filled in, to 480, Valve's Spacewar test app.
//
// A game that runs as Spacewar does not look broken on your own machine. It
// launches, it plays, Steam even says it is running. It is only wrong from the
// outside: friends see "playing Spacewar", the overlay belongs to another
// product, achievements land in Valve's app. The first person to notice would be
// the reviewer, or a player. A warning in a console nobody reads during a build
// is not enough for that, so the build stops.
//
// Development builds are let through: testing against 480 before the app is
// registered is exactly what 480 is for.
public class SteamAppIdBuildGuard : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        bool development = (report.summary.options & BuildOptions.Development) != 0;
        if (development) return;

        uint id = SteamManager.ReleaseAppId;
        if (id != 0 && id != 480) return;

        throw new BuildFailedException(
            "[Steam] This release build would run as Valve's Spacewar test app (App ID 480).\n\n" +
            "Open Assets/Scripts/SteamManager.cs and set ReleaseAppId to the game's real App ID - " +
            "the number on the app's page in the Steamworks partner site.\n\n" +
            "(Tick Development Build to build anyway for testing.)");
    }
}
