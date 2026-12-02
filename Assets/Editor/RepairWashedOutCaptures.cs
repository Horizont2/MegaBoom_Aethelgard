using System.IO;
using UnityEditor;
using UnityEngine;

// Undoes the washed-out look on screenshots that were already taken.
//
// ==== WHAT WENT WRONG, EXACTLY ====
//
// PosterFrame's framed grab shrank the frame with a GPU blit into an sRGB
// RenderTexture. In a Linear-colour-space project that encodes the picture
// twice: the captured bytes were already sRGB, the GPU read them as linear, and
// the sRGB target encoded them again. Every byte b on disk is therefore
//
//     b = srgbEncode(correct)
//
// which lifts the shadows hard - a true 32 was written as 99, a true 128 as
// 188 - while black and white stay put. That is the "lit by a torch from the
// camera" look on the totem, camp, horde and boss shots.
//
// Because the damage is one exact, known curve, one exact inverse puts it back:
// decode each byte once. Checked across all 256 values, the round trip lands
// within one byte of the original everywhere.
//
// ==== WHAT IT TOUCHES ====
//
// Only files with "_framed_" in the name, which is how PosterFrame names the
// grab that had the bug. Clean grabs (F9, the castle, the tundra, the
// reliquary) went through a path whose two conversions did cancel, and running
// this on them would make them too dark.
//
// It never overwrites. Each repaired picture is written beside its original as
// "<name>_repaired.png", so the two can be compared before anything is uploaded.
public static class RepairWashedOutCaptures
{
    private const string Folder = "PosterFrames";

    [MenuItem("Tools/Store Screenshots/Repair washed-out HUD captures", priority = 50)]
    private static void RepairFolder()
    {
        string dir = Path.Combine(Directory.GetCurrentDirectory(), Folder);
        if (!Directory.Exists(dir))
        {
            EditorUtility.DisplayDialog("Repair captures", "There is no " + Folder + " folder beside the project.", "OK");
            return;
        }

        string[] files = Directory.GetFiles(dir, "*_framed_*.png");
        int done = 0, skipped = 0;
        foreach (string f in files)
        {
            if (f.EndsWith("_repaired.png")) { skipped++; continue; }
            if (File.Exists(RepairedPath(f))) { skipped++; continue; }
            if (Repair(f)) done++;
        }

        string msg = done > 0
            ? $"Repaired {done} HUD screenshot(s). Each was written beside its original as *_repaired.png.\n\n" +
              "Compare them, then upload the repaired ones."
            : "Nothing to repair: no *_framed_*.png files without a repaired copy were found.\n\n" +
              "If a broken screenshot was renamed or moved, use \"Repair one screenshot...\" instead.";
        if (skipped > 0) msg += $"\n\n({skipped} already repaired, left alone.)";
        EditorUtility.DisplayDialog("Repair captures", msg, "OK");
        if (done > 0) EditorUtility.RevealInFinder(dir);
    }

    [MenuItem("Tools/Store Screenshots/Repair one screenshot...", priority = 51)]
    private static void RepairOne()
    {
        string f = EditorUtility.OpenFilePanel("Pick a washed-out HUD screenshot", Directory.GetCurrentDirectory(), "png");
        if (string.IsNullOrEmpty(f)) return;

        if (Repair(f))
        {
            EditorUtility.DisplayDialog("Repair captures", "Written beside the original as:\n" + Path.GetFileName(RepairedPath(f)), "OK");
            EditorUtility.RevealInFinder(RepairedPath(f));
        }
    }

    private static string RepairedPath(string f) =>
        Path.Combine(Path.GetDirectoryName(f), Path.GetFileNameWithoutExtension(f) + "_repaired.png");

    private static byte[] s_fix;

    private static bool Repair(string path)
    {
        if (s_fix == null)
        {
            // The inverse of the extra encode: one sRGB decode per byte.
            s_fix = new byte[256];
            for (int i = 0; i < 256; i++)
            {
                float c = i / 255f;
                float lin = c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);
                s_fix[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(lin * 255f), 0, 255);
            }
        }

        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!tex.LoadImage(File.ReadAllBytes(path)))
            {
                Debug.LogWarning("[RepairCaptures] Could not read " + path);
                return false;
            }

            Color32[] px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                Color32 c = px[i];
                px[i] = new Color32(s_fix[c.r], s_fix[c.g], s_fix[c.b], c.a);
            }
            tex.SetPixels32(px);
            tex.Apply(false);

            File.WriteAllBytes(RepairedPath(path), tex.EncodeToPNG());
            Debug.Log("[RepairCaptures] " + Path.GetFileName(path) + " -> " + Path.GetFileName(RepairedPath(path)));
            return true;
        }
        finally
        {
            Object.DestroyImmediate(tex);
        }
    }
}
