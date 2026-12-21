#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor.Media;

// The camera half of the store-shot director: stills and short looping clips,
// written straight to disk at the sizes Steam wants. Editor only — the clips
// use the editor's own H.264 encoder, so no build ever carries any of this.
//
// TWO WAYS OF TAKING A FRAME
//
// With the interface (NAME.png): the screen as the player sees it, HUD and
// panels included, captured at exactly the Game view's size. The menu sets the
// Game view to 1920x1080 for the run, so that is the delivered size.
//
// NOT AT A MULTIPLE OF THE GAME VIEW. ScreenCapture's superSize renders the
// frame in tiles, and Screen Space - Overlay canvases are not tiled with it:
// the minimap came out shifted and full-screen vignettes covered a corner of
// the picture. The interface is sharp at its own size; only the clean shots
// are supersampled, and they go through the camera, not the screen.
//
// Clean (NAME_clean.png, and every clip without interface): the shot camera
// is rendered straight into a texture at twice the delivered size, at exactly
// 16:9, with every canvas switched off — health bars over heads, building
// panels and prompts included. That does not depend on the Game view at all.
//
// Both are reduced with a box filter in linear light (PosterFrame.Downscale),
// which is the cleanest antialiasing there is. Clips are captured at a fixed
// 30 fps through Time.captureFramerate, so a slow editor still produces a
// smooth clip: the game simply runs slower while it is being filmed.
public static class StoreShotCapture
{
    public const int StillWidth = 1920, StillHeight = 1080;
    public const int ClipWidth = 1170, ClipHeight = 658;   // the width Steamworks recommends for description media
    public const int ClipFps = 30;

    public static string OutputFolder;

    // ------------------------------------------------------------ interface

    private static readonly List<Canvas> s_hidden = new List<Canvas>();

    /// <summary>Switches off every root canvas: HUD, prompts, health bars over heads, world-space panels.</summary>
    public static void HideInterface()
    {
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c == null || !c.enabled || !c.isRootCanvas) continue;
            c.enabled = false;
            s_hidden.Add(c);
        }
    }

    public static void ShowInterface()
    {
        foreach (var c in s_hidden) if (c != null) c.enabled = true;
        s_hidden.Clear();
    }

    // ------------------------------------------------------------ stills

    /// <summary>Writes NAME.png (with the interface) and/or NAME_clean.png (without). Call from a coroutine.</summary>
    public static IEnumerator Still(string name, Camera cam, bool withInterface, bool clean)
    {
        if (withInterface)
        {
            yield return new WaitForEndOfFrame();
            WriteScreen(name);
        }
        if (clean)
        {
            HideInterface();
            yield return null;                       // one frame for anything that reacts to its canvas going
            yield return new WaitForEndOfFrame();
            try { WriteCamera(withInterface ? name + "_clean" : name, cam); }
            finally { ShowInterface(); }
        }
    }

    /// <summary>Set when the Game view was smaller than the delivered size, so the shot was enlarged.</summary>
    public static string LastWarning;

    private static void WriteScreen(string name)
    {
        Texture2D raw = ScreenCapture.CaptureScreenshotAsTexture(1);
        if (raw == null) { Debug.LogWarning("[StoreShots] The screen capture came back empty for " + name); return; }
        try
        {
            Color32[] src = raw.GetPixels32();
            int sw = raw.width, sh = raw.height;
            CropTo16x9(ref src, ref sw, ref sh);
            if (sw < StillWidth)
                LastWarning = $"the Game view was {raw.width}x{raw.height}, so the interface shots are enlarged - set it to 1920x1080";
            Save(PosterFrame.Downscale(src, sw, sh, StillWidth, StillHeight), name);
        }
        finally { Object.Destroy(raw); }
    }

    private static void WriteCamera(string name, Camera cam)
    {
        if (cam == null) cam = PosterFrame.Shooting();
        if (cam == null) { Debug.LogWarning("[StoreShots] No camera to render for " + name); return; }

        int bw = StillWidth * 2, bh = StillHeight * 2;
        var big = new RenderTexture(bw, bh, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        big.Create();
        var full = new Texture2D(bw, bh, TextureFormat.RGBA32, false);
        try
        {
            RenderInto(cam, big);
            var was = RenderTexture.active;
            RenderTexture.active = big;
            full.ReadPixels(new Rect(0, 0, bw, bh), 0, 0);
            full.Apply(false);
            RenderTexture.active = was;
            Save(PosterFrame.Downscale(full.GetPixels32(), bw, bh, StillWidth, StillHeight), name);
        }
        finally
        {
            Object.Destroy(full);
            big.Release();
            Object.Destroy(big);   // deferred: the GPU may still be reading it this frame
        }
    }

    /// <summary>The camera, supersampled, written to `path` at w x h (the region portraits).</summary>
    public static void WriteCameraTo(string path, Camera cam, int w, int h)
    {
        int bw = w * 2, bh = h * 2;
        var big = new RenderTexture(bw, bh, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        big.Create();
        var full = new Texture2D(bw, bh, TextureFormat.RGBA32, false);
        try
        {
            RenderInto(cam, big);
            var was = RenderTexture.active;
            RenderTexture.active = big;
            full.ReadPixels(new Rect(0, 0, bw, bh), 0, 0);
            full.Apply(false);
            RenderTexture.active = was;
            var shot = new Texture2D(w, h, TextureFormat.RGBA32, false);
            shot.SetPixels32(PosterFrame.Downscale(full.GetPixels32(), bw, bh, w, h));
            shot.Apply(false);
            File.WriteAllBytes(path, shot.EncodeToPNG());
            Object.Destroy(shot);
            Debug.Log("[StoreShots] " + path);
        }
        finally
        {
            Object.Destroy(full);
            big.Release();
            Object.Destroy(big);
        }
    }

    // Renders the camera at exactly the target's aspect, then gives it back.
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

    private static void Save(Color32[] px, string name)
    {
        var shot = new Texture2D(StillWidth, StillHeight, TextureFormat.RGBA32, false);
        shot.SetPixels32(px);
        shot.Apply(false);
        string path = Path.Combine(OutputFolder, name + ".png");
        File.WriteAllBytes(path, shot.EncodeToPNG());
        Object.Destroy(shot);
        Debug.Log("[StoreShots] " + path);
    }

    // A Game view that is not 16:9 is trimmed to 16:9 around its centre rather
    // than squashed.
    private static void CropTo16x9(ref Color32[] px, ref int w, ref int h)
    {
        float want = 16f / 9f, have = (float)w / h;
        if (Mathf.Abs(have - want) < 0.01f) return;
        int cw = w, ch = h;
        if (have > want) cw = Mathf.RoundToInt(h * want); else ch = Mathf.RoundToInt(w / want);
        int x0 = (w - cw) / 2, y0 = (h - ch) / 2;
        var dst = new Color32[cw * ch];
        for (int y = 0; y < ch; y++) System.Array.Copy(px, (y + y0) * w + x0, dst, y * cw, cw);
        px = dst; w = cw; h = ch;
    }

    // ------------------------------------------------------------ clips

    /// <summary>
    /// Records NAME.mp4: `seconds` of game at 30 fps, 1170x658, H.264.
    /// `perFrame` is called before every frame with 0..1 progress — move the
    /// camera, the clock or the actors there.
    /// </summary>
    public static IEnumerator Clip(string name, Camera cam, float seconds, bool withInterface, System.Action<float> perFrame)
    {
        int frames = Mathf.Max(2, Mathf.RoundToInt(seconds * ClipFps));
        string path = Path.Combine(OutputFolder, name + ".mp4");
        var attrs = new VideoTrackAttributes
        {
            frameRate = new MediaRational(ClipFps),
            width = ClipWidth,
            height = ClipHeight,
            includeAlpha = false,
            // Medium keeps an eight-second clip at a few megabytes, which the
            // store page loads without a stall; High doubles it for little the
            // eye can see at this size.
            bitRateMode = UnityEditor.VideoBitrateMode.Medium,
        };

        int wasCapture = Time.captureFramerate;
        if (!withInterface) HideInterface();
        if (cam == null) cam = PosterFrame.Shooting();

        // With the interface the source is a screen capture, whose bytes are
        // already sRGB but whose texture is not flagged so. Shrinking it into
        // an sRGB target would encode it a second time and wash the clip out
        // (the same thing PosterFrame's framed grab once did), so that path
        // goes into a linear target that stores the bytes as they are. The
        // clean path renders the camera into an sRGB target and comes back out
        // of one, which is a matched pair.
        var small = new RenderTexture(ClipWidth, ClipHeight, 0, RenderTextureFormat.ARGB32,
            withInterface ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
        // Clean clips are rendered at twice the size and halved, which is a
        // 2x2 box filter on the GPU: no shimmer on the foliage.
        RenderTexture big = withInterface ? null
            : new RenderTexture(ClipWidth * 2, ClipHeight * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var frame = new Texture2D(ClipWidth, ClipHeight, TextureFormat.RGBA32, false);
        MediaEncoder encoder = null;
        try
        {
            encoder = new MediaEncoder(path, attrs);
            Time.captureFramerate = ClipFps;

            // Two frames at the first pose before recording, so the first
            // frame of the clip is not the last frame of the previous shot.
            perFrame?.Invoke(0f);
            yield return null;
            yield return null;

            for (int i = 0; i < frames; i++)
            {
                perFrame?.Invoke(i / (float)(frames - 1));
                yield return new WaitForEndOfFrame();

                if (withInterface)
                {
                    Texture2D raw = ScreenCapture.CaptureScreenshotAsTexture(1);
                    if (raw == null) continue;
                    // Fill 16:9 from the middle of the screen, then shrink on the GPU.
                    float want = (float)ClipWidth / ClipHeight, have = (float)raw.width / raw.height;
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
                frame.ReadPixels(new Rect(0, 0, ClipWidth, ClipHeight), 0, 0);
                frame.Apply(false);
                RenderTexture.active = was;
                encoder.AddFrame(frame);
            }
        }
        finally
        {
            encoder?.Dispose();
            Time.captureFramerate = wasCapture;
            Object.Destroy(frame);
            small.Release(); Object.Destroy(small);
            if (big != null) { big.Release(); Object.Destroy(big); }
            if (!withInterface) ShowInterface();
            Debug.Log("[StoreShots] " + path);
        }
    }
}
#endif
