using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Puts the third-party licence texts next to the game's executable after
// every build, so the folder that is uploaded to Steam always carries them.
//
// ==== WHY THEY HAVE TO SHIP ====
//
// Several of the licences this game is built on are conditional on their
// text travelling with the binaries:
//
//   * FMOD's EULA requires the credit line (that is in CreditsUI) and
//     carries the BSD notice for the Ogg Vorbis codec and the Apache notice
//     for Resonance Audio, which FMOD bundles into the DLLs we ship.
//   * Facepunch.Steamworks is MIT: "this permission notice shall be included
//     in all copies or substantial portions of the Software".
//   * The SIL Open Font License asks for the copyright and licence to
//     accompany the font files, and Cinzel, Montserrat and Liberation Sans
//     are inside the build.
//
// Done as a build step rather than by hand so a rebuild can never quietly
// ship without them.
public class CopyLicensesOnBuild : IPostprocessBuildWithReport
{
    public int callbackOrder => 100;

    private static readonly (string from, string to)[] Files =
    {
        ("Docs/legal/THIRD_PARTY_NOTICES.txt",              "THIRD_PARTY_NOTICES.txt"),
        ("Assets/Plugins/FMOD/LICENSE.txt",                 "Licenses/FMOD-LICENSE.txt"),
        ("Docs/legal/Facepunch.Steamworks-LICENSE.txt",     "Licenses/Facepunch.Steamworks-LICENSE.txt"),
        ("Assets/DownloadedFonts/Cinzel/OFL.txt",           "Licenses/OFL-Cinzel.txt"),
        ("Assets/DownloadedFonts/Montserrat/OFL.txt",       "Licenses/OFL-Montserrat.txt"),
        ("Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt", "Licenses/OFL-LiberationSans.txt"),
    };

    public void OnPostprocessBuild(BuildReport report)
    {
        var target = report.summary.platform;
        if (target != BuildTarget.StandaloneWindows64 && target != BuildTarget.StandaloneWindows) return;

        string buildDir = Path.GetDirectoryName(report.summary.outputPath);
        if (string.IsNullOrEmpty(buildDir) || !Directory.Exists(buildDir)) return;

        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        int copied = 0;
        foreach (var (from, to) in Files)
        {
            string src = Path.Combine(projectRoot, from);
            string dst = Path.Combine(buildDir, to);
            if (!File.Exists(src))
            {
                Debug.LogWarning("[Licenses] Missing licence file, not copied into the build: " + from);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Copy(src, dst, true);
            copied++;
        }
        Debug.Log($"[Licenses] Copied {copied} licence file(s) next to the build in {buildDir}");
    }
}
