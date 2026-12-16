using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

// ==== THE DEVELOPER'S SAVE IS NOT THE TOOL'S TO KEEP ====
//
// Everything the game remembers lives in PlayerPrefs (the live save, every
// setting, the save slots' own metadata) plus one JSON file for achievements
// and stats. A store-shot run builds up a camp, conquers regions, hires
// mercenaries and plays whole regions, and the game writes all of that down
// as it goes — so the run starts by copying all of it, untouched and
// complete, and ends by putting the copy back.
//
// The copy is taken from the store itself rather than key by key: on Windows
// the registry key the editor's PlayerPrefs live in, exported with reg.exe;
// on macOS the preferences domain, exported with `defaults`. That keeps every
// key the run creates or changes covered, including the ones nobody thought
// to list. The copy stays in Library/StoreShotsBackup until it has been put
// back, so a run that is interrupted (or an editor that crashes mid-run) can
// be undone later from the menu.
public static class StoreShotSaveGuard
{
    private const string Canary = "StoreShots.Canary";

    private static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "StoreShotsBackup"));
    private static string Marker => Path.Combine(Dir, "backup.txt");
    private static string PrefsFile => Path.Combine(Dir, Application.platform == RuntimePlatform.WindowsEditor ? "prefs.reg" : "prefs.plist");
    private static string DataDir => Path.Combine(Dir, "data");

    public static bool HasBackup => File.Exists(Marker);
    public static DateTime BackupTime => HasBackup ? File.GetLastWriteTime(Marker) : DateTime.MinValue;

    private static string RegistryKey =>
        $@"HKCU\Software\Unity\UnityEditor\{PlayerSettings.companyName}\{PlayerSettings.productName}";
    private static string MacDomain => $"unity.{PlayerSettings.companyName}.{PlayerSettings.productName}";

    public static bool Supported =>
        Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.OSXEditor;

    /// <summary>Copies the whole save aside. False (with a reason) if it could not, in which case nothing may run.</summary>
    public static bool Backup(out string error)
    {
        error = null;
        if (!Supported) { error = "saving a backup of PlayerPrefs is only implemented for Windows and macOS"; return false; }
        try
        {
            PlayerPrefs.Save();
            if (Directory.Exists(Dir)) Directory.Delete(Dir, true);
            Directory.CreateDirectory(DataDir);

            bool hadPrefs;
            if (Application.platform == RuntimePlatform.WindowsEditor)
            {
                hadPrefs = Run("reg", $"query \"{RegistryKey}\"", out _) == 0;
                if (hadPrefs && Run("reg", $"export \"{RegistryKey}\" \"{PrefsFile}\" /y", out string o) != 0)
                { error = "reg export failed: " + o; return false; }
            }
            else
            {
                hadPrefs = Run("defaults", $"read \"{MacDomain}\"", out _) == 0;
                if (hadPrefs && Run("defaults", $"export \"{MacDomain}\" \"{PrefsFile}\"", out string o) != 0)
                { error = "defaults export failed: " + o; return false; }
            }
            if (hadPrefs && (!File.Exists(PrefsFile) || new FileInfo(PrefsFile).Length == 0))
            { error = "the exported preferences file is empty"; return false; }

            // The achievements and stats file (SaveSystem) and its backup.
            string data = Application.persistentDataPath;
            var copied = new System.Text.StringBuilder();
            if (Directory.Exists(data))
                foreach (string f in Directory.GetFiles(data, "save_*"))
                {
                    File.Copy(f, Path.Combine(DataDir, Path.GetFileName(f)), true);
                    copied.Append(Path.GetFileName(f)).Append('\n');
                }

            File.WriteAllText(Marker,
                "prefs=" + (hadPrefs ? "1" : "0") + "\n" +
                "taken=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n" +
                "data=\n" + copied);

            // Not in the backup, so after a restore it must be gone. If it is
            // still there, the restore did not reach the editor's prefs.
            PlayerPrefs.SetInt(Canary, 1);
            PlayerPrefs.Save();
            return true;
        }
        catch (Exception e) { error = e.Message; return false; }
    }

    /// <summary>Puts the copy back and removes it. True when the editor reads the restored values.</summary>
    public static bool Restore(out string error)
    {
        error = null;
        if (!HasBackup) { error = "there is no backup to restore"; return false; }
        try
        {
            PlayerPrefs.Save();
            string marker = File.ReadAllText(Marker);
            bool hadPrefs = marker.Contains("prefs=1");

            if (Application.platform == RuntimePlatform.WindowsEditor)
            {
                // Delete first: keys the run created must not survive the restore.
                Run("reg", $"delete \"{RegistryKey}\" /f", out _);
                if (hadPrefs && Run("reg", $"import \"{PrefsFile}\"", out string o) != 0)
                { error = "reg import failed: " + o + "\nThe exported file is kept at " + PrefsFile; return false; }
            }
            else
            {
                Run("defaults", $"delete \"{MacDomain}\"", out _);
                if (hadPrefs && Run("defaults", $"import \"{MacDomain}\" \"{PrefsFile}\"", out string o) != 0)
                { error = "defaults import failed: " + o + "\nThe exported file is kept at " + PrefsFile; return false; }
            }

            string data = Application.persistentDataPath;
            if (Directory.Exists(data))
                foreach (string f in Directory.GetFiles(data, "save_*"))
                    if (!File.Exists(Path.Combine(DataDir, Path.GetFileName(f)))) File.Delete(f);
            Directory.CreateDirectory(data);
            foreach (string f in Directory.GetFiles(DataDir))
                File.Copy(f, Path.Combine(data, Path.GetFileName(f)), true);

            if (PlayerPrefs.HasKey(Canary))
            {
                error = "the preferences were restored on disk, but the editor still reads the run's values. " +
                        "Restart Unity and check the save; the backup is kept in " + Dir;
                return false;
            }

            Directory.Delete(Dir, true);
            return true;
        }
        catch (Exception e) { error = e.Message + "\nThe backup is kept in " + Dir; return false; }
    }

    /// <summary>Forgets a backup without restoring it (the save on disk is the one to keep).</summary>
    public static void Discard()
    {
        if (Directory.Exists(Dir)) Directory.Delete(Dir, true);
        PlayerPrefs.DeleteKey(Canary);
    }

    private static int Run(string exe, string args, out string output)
    {
        var psi = new ProcessStartInfo(exe, args)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        using (var p = Process.Start(psi))
        {
            string so = p.StandardOutput.ReadToEnd();
            string se = p.StandardError.ReadToEnd();
            p.WaitForExit(30000);
            output = (so + se).Trim();
            return p.HasExited ? p.ExitCode : -1;
        }
    }
}
