#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor.Media;
using Object = UnityEngine.Object;

// ==== TRAILER TAKES ====
//
// The store clips (StoreShotCapture.Clip) are short loops at 1170x658, 30 fps,
// for the page's About section. A trailer and the vertical shorts need more:
// full HD in both orientations, 60 fps so a cut can be slowed down, longer
// takes, and more than one take of the same shot to pick from. This records
// those, beside the store set, and lists every file in _takes.json so the edit
// can be assembled from the list instead of by opening every clip.
//
// THREE KINDS OF INTERFACE
//
//   Clean  every canvas off: the world alone. Rendered from the shot camera at
//          twice the size and halved (a 2x2 box filter on the GPU).
//   World  the health bars and names over heads stay, the screen HUD goes.
//          Also rendered from the camera, so it works in portrait.
//   Full   the screen as the player sees it, HUD included: a capture of the
//          Game view, which the menu sets to 1920x1080 for the run. Landscape
//          only — a portrait Full take falls back to World and says so.
//
// The game is filmed at a fixed frame rate through Time.captureFramerate, so a
// slow editor still gives smooth 60 fps: the game simply runs slower while it
// is being filmed. Nothing is recorded with sound: FMOD and the clip player
// both run on the wall clock, which no longer matches the picture. The sound
// is laid in the edit from the game's own files.
public static class StoreShotTakes
{
    public enum Ui { Clean, World, Full }

    public const int Fps = 60;
    public static readonly Vector2Int Landscape = new Vector2Int(1920, 1080);
    public static readonly Vector2Int Portrait = new Vector2Int(1080, 1920);

    [Serializable]
    public class Entry
    {
        public string file;          // T04_boss_slam_L_t1.mp4
        public string shot;          // T04_boss_slam
        public string orientation;   // landscape / portrait
        public int take;
        public int width, height, fps, frames;
        public float seconds;
        public string ui;
        public string session;
        public string scene;
        public int region;
        public string camera;        // what the lens does, from the storyboard
        public string note;          // anything that went differently from the plan
        public string recorded;      // local time
        public float realSeconds;    // how long the take took to film
    }

    [Serializable]
    private class Manifest { public List<Entry> takes = new List<Entry>(); }

    // ------------------------------------------------------------ interface

    private static readonly List<Canvas> s_screen = new List<Canvas>();

    /// <summary>Switches off the screen canvases (Overlay and Camera), keeps the world-space ones.</summary>
    private static void HideScreenCanvases()
    {
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c == null || !c.enabled || !c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) continue;
            c.enabled = false;
            s_screen.Add(c);
        }
    }

    private static void ShowScreenCanvases()
    {
        foreach (var c in s_screen) if (c != null) c.enabled = true;
        s_screen.Clear();
    }

    // ------------------------------------------------------------ recording

    /// <summary>
    /// Records folder/NAME.mp4: `seconds` of game at 60 fps, H.264, at `size`.
    /// `perFrame` is called before every frame with 0..1 progress.
    /// The entry is added to folder/_takes.json once the file is closed.
    /// </summary>
    public static IEnumerator Record(string folder, Entry entry, Camera cam, Vector2Int size, Ui ui, Action<float> perFrame)
    {
        if (ui == Ui.Full && size.y > size.x)
        {
            ui = Ui.World;
            entry.note = Join(entry.note, "portrait cannot capture the screen HUD; recorded with world-space UI");
        }
        if (cam == null) cam = PosterFrame.Shooting();
        if (cam == null) { Debug.LogWarning("[StoreShots] No camera for take " + entry.file); yield break; }

        int frames = Mathf.Max(2, Mathf.RoundToInt(entry.seconds * Fps));
        string path = Path.Combine(folder, entry.file);
        var attrs = new VideoTrackAttributes
        {
            frameRate = new MediaRational(Fps),
            width = (uint)size.x,
            height = (uint)size.y,
            includeAlpha = false,
            // An edit is cut, graded and re-encoded: give it the most to work with.
            bitRateMode = UnityEditor.VideoBitrateMode.High,
        };

        int wasCapture = Time.captureFramerate;
        if (ui == Ui.Clean) StoreShotCapture.HideInterface();
        else if (ui == Ui.World) HideScreenCanvases();

        bool screen = ui == Ui.Full;
        var small = new RenderTexture(size.x, size.y, 0, RenderTextureFormat.ARGB32,
            screen ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
        RenderTexture big = screen ? null
            : new RenderTexture(size.x * 2, size.y * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var frame = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false);
        MediaEncoder encoder = null;
        float startedReal = Time.realtimeSinceStartup;
        int written = 0;
        try
        {
            encoder = new MediaEncoder(path, attrs);
            Time.captureFramerate = Fps;

            // Two frames at the first pose, so the take does not open on the
            // last frame of the previous one.
            perFrame?.Invoke(0f);
            yield return null;
            yield return null;

            for (int i = 0; i < frames; i++)
            {
                perFrame?.Invoke(i / (float)(frames - 1));
                yield return new WaitForEndOfFrame();

                if (screen)
                {
                    Texture2D raw = ScreenCapture.CaptureScreenshotAsTexture(1);
                    if (raw == null) continue;
                    float want = (float)size.x / size.y, have = (float)raw.width / raw.height;
                    Vector2 scale = Vector2.one, offset = Vector2.zero;
                    if (have > want) { scale.x = want / have; offset.x = (1f - scale.x) * 0.5f; }
                    else { scale.y = have / want; offset.y = (1f - scale.y) * 0.5f; }
                    Graphics.Blit(raw, small, scale, offset);
                    Object.Destroy(raw);
                }
                else
                {
                    if (cam == null) break;
                    RenderInto(cam, big);
                    Graphics.Blit(big, small);
                }

                var was = RenderTexture.active;
                RenderTexture.active = small;
                frame.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                frame.Apply(false);
                RenderTexture.active = was;
                encoder.AddFrame(frame);
                written++;
            }
        }
        finally
        {
            encoder?.Dispose();
            Time.captureFramerate = wasCapture;
            Object.Destroy(frame);
            small.Release(); Object.Destroy(small);
            if (big != null) { big.Release(); Object.Destroy(big); }
            if (ui == Ui.Clean) StoreShotCapture.ShowInterface();
            else if (ui == Ui.World) ShowScreenCanvases();

            entry.width = size.x;
            entry.height = size.y;
            entry.fps = Fps;
            entry.frames = written;
            entry.ui = ui.ToString();
            entry.recorded = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            entry.realSeconds = Time.realtimeSinceStartup - startedReal;
            if (written < frames) entry.note = Join(entry.note, $"stopped after {written} of {frames} frames");
            AddToManifest(folder, entry);
            Debug.Log("[StoreShots] " + path);
        }
    }

    private static void RenderInto(Camera cam, RenderTexture target)
    {
        RenderTexture wasTarget = cam.targetTexture;
        float wasAspect = cam.aspect;
        try
        {
            cam.aspect = (float)target.width / target.height;
            cam.targetTexture = target;
            cam.Render();
        }
        finally
        {
            cam.targetTexture = wasTarget;
            cam.aspect = wasAspect;
        }
    }

    // ------------------------------------------------------------ the list

    public const string ManifestName = "_takes.json";

    private static void AddToManifest(string folder, Entry entry)
    {
        string path = Path.Combine(folder, ManifestName);
        var m = new Manifest();
        try
        {
            if (File.Exists(path))
            {
                var read = JsonUtility.FromJson<Manifest>(File.ReadAllText(path));
                if (read != null && read.takes != null) m = read;
            }
        }
        catch (Exception e) { Debug.LogWarning("[StoreShots] " + ManifestName + " could not be read and is started again: " + e.Message); }
        m.takes.RemoveAll(t => t.file == entry.file);
        m.takes.Add(entry);
        try { File.WriteAllText(path, JsonUtility.ToJson(m, true)); }
        catch (Exception e) { Debug.LogWarning("[StoreShots] " + ManifestName + " could not be written: " + e.Message); }
    }

    private static string Join(string a, string b) => string.IsNullOrEmpty(a) ? b : a + "; " + b;
}
#endif
