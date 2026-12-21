using System.IO;
using UnityEngine;

// Grabs the still that Steam shows on a video before anyone presses play.
//
// ==== WHY NOT JUST PULL A FRAME OUT OF THE VIDEO ====
//
// Because the video has already been through an encoder. A frame lifted out of
// an H.264 file carries every compression artefact of the frame it happened to
// land on — and on this trailer that means banding through the fog, which is
// the single thing a still shows off worst. It is also stuck at whatever
// resolution the trailer was cut at, with the letterbox burned in.
//
// Rendering the frame again from the engine costs nothing and gives a clean
// one: no encoder, no bars, and as many pixels as you ask for.
//
// ==== TWO KEYS, BECAUSE THERE ARE TWO KINDS OF STILL ====
//
// F9 renders the SHOT CAMERA straight to a texture. Screen-space overlays are
// not part of a camera's own render, so this comes out with no letterbox, no
// HUD and no title — a full-bleed image, which is what a video thumbnail wants.
//
// F11 captures the frame as it stands, bars and title and all, for when you
// want the card itself as the still.
//
// ==== RENDER BIG, DELIVER SMALL, AND DO THE SHRINKING HERE ====
//
// The file that lands on disk is 1920x1080, ready to upload — no resizing step
// in an image editor, because a step a person has to remember is a step that
// eventually gets skipped.
//
// It is still RENDERED at twice that and scaled down before it is written.
// These cameras have antialiasing off, and a two-to-one downscale averages
// exactly four source pixels into each delivered one: a box filter, which is
// the cheapest and best antialiasing available and better than anything the
// engine would have produced at 1080 directly. The cost is one extra buffer
// for the length of one frame.
public static class PosterFrame
{
    public static KeyCode cleanKey = KeyCode.F9;
    public static KeyCode framedKey = KeyCode.F11;   // F10 is the dev noclip toggle; the two fired together

    // What comes out. Steam wants a screenshot at the size it will be shown,
    // and for this game that is 1080p.
    public static int width = 1920;
    public static int height = 1080;

    [Tooltip("Rendered at this multiple of the output size, then scaled down. Two is a clean box filter; one switches supersampling off.")]
    public static int supersample = 2;

    private const string Folder = "PosterFrames";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
#if UNITY_EDITOR
        var go = new GameObject("PosterFrame");
        go.hideFlags = HideFlags.DontSave;
        Object.DontDestroyOnLoad(go);
        go.AddComponent<Listener>();
#endif
    }

    private static Listener s_listener;

    private sealed class Listener : MonoBehaviour
    {
        private void Awake() { s_listener = this; }

        private void Update()
        {
            if (Input.GetKeyDown(cleanKey)) GrabClean();
            else if (Input.GetKeyDown(framedKey)) GrabFramed();
        }
    }

    // ===================== the clean one =====================

    /// <summary>The shot camera at full size, without the letterbox or anything else screen-space.</summary>
    /// <param name="explicitCam">The camera to render. Left null, the one currently making the picture is found.</param>
    public static void GrabClean(Camera explicitCam = null)
    {
        if (s_listener == null)
        {
            Debug.LogWarning("[PosterFrame] Not in Play Mode, so there is nothing to render.");
            return;
        }
        s_listener.StartCoroutine(CleanRoutine(explicitCam));
    }

    // ==== WHY THIS WAITS, TOO ====
    //
    // It used to call cam.Render() straight out of Update. Under a scriptable
    // render pipeline that means asking a camera to render while the pipeline
    // is part-way through setting up the very frame that camera belongs to,
    // and it is not supported: sometimes a black frame, sometimes a corrupt
    // one, and sometimes the editor goes down with it. Screenshots taking the
    // game with them was this.
    //
    // After WaitForEndOfFrame the pipeline is finished and the camera is free.
    // GrabFramed already had to wait for its own reasons; now both keys behave
    // the same way and neither reaches into the middle of a frame.
    private static System.Collections.IEnumerator CleanRoutine(Camera explicitCam)
    {
        yield return new WaitForEndOfFrame();

        Camera cam = explicitCam != null ? explicitCam : Shooting();
        if (cam == null) { Debug.LogWarning("[PosterFrame] No enabled camera to render."); yield break; }

        int ss = Mathf.Clamp(supersample, 1, 4);
        int bigW = width * ss, bigH = height * ss;

        RenderTexture big = null;
        RenderTexture wasActive = RenderTexture.active;
        RenderTexture wasTarget = cam.targetTexture;
        float wasAspect = cam.aspect;

        try
        {
            big = new RenderTexture(bigW, bigH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            big.Create();

            // Without this the camera keeps the game view's aspect and the
            // framing quietly changes between what you saw and what you get.
            cam.aspect = (float)width / height;
            cam.targetTexture = big;
            cam.Render();

            // Read the rendered pixels straight back and shrink them here. See
            // Downscale for why this is not a GPU blit any more.
            RenderTexture.active = big;
            var full = new Texture2D(bigW, bigH, TextureFormat.RGBA32, false);
            full.ReadPixels(new Rect(0, 0, bigW, bigH), 0, 0);
            full.Apply(false);
            Color32[] px = Downscale(full.GetPixels32(), bigW, bigH, width, height);
            Object.Destroy(full);

            var shot = new Texture2D(width, height, TextureFormat.RGBA32, false);
            shot.SetPixels32(px);
            shot.Apply(false);

            Write(shot.EncodeToPNG(), "clean", bigW, bigH);
            Object.Destroy(shot);
        }
        finally
        {
            cam.targetTexture = wasTarget;
            cam.aspect = wasAspect;
            RenderTexture.active = wasActive;
            // ==== Destroy, NOT DestroyImmediate ====
            //
            // DestroyImmediate frees the memory on the spot. The GPU may still
            // be reading this surface for the frame that is being submitted,
            // and pulling it out from under the driver is a native crash with
            // no managed stack to explain it - the other half of "it crashes
            // when I take screenshots". Destroy defers to the end of the
            // frame, by which time nothing is using it.
            if (big != null) { big.Release(); Object.Destroy(big); }
        }
    }

    // ===================== the frame as it stands =====================

    /// <summary>Exactly what is on screen, letterbox and HUD included, delivered at the output size.</summary>
    public static void GrabFramed()
    {
        if (s_listener == null)
        {
            Debug.LogWarning("[PosterFrame] Not in Play Mode, so there is no frame to capture.");
            return;
        }
        s_listener.StartCoroutine(FramedRoutine());
    }

    // ==== WHY THIS ONE IS A COROUTINE ====
    //
    // It used to call ScreenCapture.CaptureScreenshot, which writes the file
    // itself — at the game view's size times the supersample, with no way to
    // scale it down. That is how the framed grab ended up being the one shot
    // that still needed resizing by hand.
    //
    // CaptureScreenshotAsTexture hands the pixels back instead, so they can be
    // scaled here like the clean grab is. It has one rule: it must be called
    // after everything has finished drawing, or it captures a half-built frame.
    // Hence the wait, and hence a coroutine.
    private static System.Collections.IEnumerator FramedRoutine()
    {
        yield return new WaitForEndOfFrame();

        // At the Game view's own size. A supersampled screen capture renders in
        // tiles that Screen Space - Overlay canvases do not follow, so the
        // minimap shifted and full-screen vignettes covered only part of the
        // shot. The clean grab is the supersampled one; this one is the screen.
        Texture2D raw = ScreenCapture.CaptureScreenshotAsTexture(1);
        if (raw == null)
        {
            Debug.LogWarning("[PosterFrame] The screen capture came back empty.");
            yield break;
        }

        int bigW = raw.width, bigH = raw.height;
        try
        {
            // ==== THIS IS WHERE THE STORE SHOTS CAME OUT WHITE ====
            //
            // This used to Graphics.Blit `raw` into an sRGB RenderTexture to
            // shrink it, and in a Linear-colour-space project that encodes the
            // picture twice. CaptureScreenshotAsTexture hands back bytes that are
            // already sRGB-encoded, but the texture is not flagged as sRGB, so
            // the GPU samples those gamma values as if they were linear light -
            // and then writing into an sRGB target gamma-encodes them again.
            //
            // Black stays black and white stays white, so nothing looks broken
            // in an obvious way. Everything in between is lifted: a mid grey of
            // 128 lands at 188. The whole frame goes milky and bright, as if lit
            // from the camera, which is exactly what every HUD screenshot for the
            // store page looked like - the totem, the camp, the horde, the boss.
            //
            // The bytes coming back are correct. They are now never handed to the
            // GPU colour path at all: read as they are, shrunk on the CPU, written
            // as they are.
            Color32[] px = Downscale(raw.GetPixels32(), bigW, bigH, width, height);
            var shot = new Texture2D(width, height, TextureFormat.RGBA32, false);
            shot.SetPixels32(px);
            shot.Apply(false);

            Write(shot.EncodeToPNG(), "framed", bigW, bigH);
            Object.Destroy(shot);
        }
        finally
        {
            Object.Destroy(raw);
        }
    }

    // ===================== the shrink =====================

    // ==== WHY THE DOWNSCALE IS ARITHMETIC AND NOT A BLIT ====
    //
    // Both grabs used to shrink the frame by blitting between RenderTextures.
    // That puts the pixels through the GPU's colour conversion twice - once on
    // read, once on write - and whether those two conversions cancel depends on
    // how each texture happens to be flagged. For the clean grab they did; for
    // the framed grab they did not, and every HUD shot came out washed out.
    //
    // Doing it here takes the question away. The pixels are the bytes that were
    // on screen; they go out as bytes.
    //
    // The averaging itself is done in LINEAR light: decode each byte, average,
    // encode once. Averaging the gamma bytes directly is what most tools do, but
    // it darkens thin bright detail against dark ground - and this game is
    // lightning, ember cracks and torchlight against night. A one-pixel ember
    // line keeps its brightness this way instead of being dulled by its
    // neighbours.
    private static float[] s_decode;   // sRGB byte -> linear light
    private static byte[] s_encode;    // linear light, 4096 steps -> sRGB byte
    private const int EncodeSteps = 4095;

    private static void EnsureLuts()
    {
        if (s_decode != null) return;
        s_decode = new float[256];
        for (int i = 0; i < 256; i++)
        {
            float c = i / 255f;
            s_decode[i] = c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);
        }
        s_encode = new byte[EncodeSteps + 1];
        for (int i = 0; i <= EncodeSteps; i++)
        {
            float l = i / (float)EncodeSteps;
            float c = l <= 0.0031308f ? l * 12.92f : 1.055f * Mathf.Pow(l, 1f / 2.4f) - 0.055f;
            s_encode[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(c * 255f), 0, 255);
        }
    }

    private static byte Enc(float linear)
    {
        int i = (int)(linear * EncodeSteps + 0.5f);
        return s_encode[i < 0 ? 0 : (i > EncodeSteps ? EncodeSteps : i)];
    }

    /// <summary>Area-average from sw x sh to dw x dh, in linear light, on the CPU.</summary>
    public static Color32[] Downscale(Color32[] src, int sw, int sh, int dw, int dh)
    {
        EnsureLuts();
        var dst = new Color32[dw * dh];
        for (int y = 0; y < dh; y++)
        {
            int y0 = y * sh / dh;
            int y1 = Mathf.Max(y0 + 1, (y + 1) * sh / dh);
            for (int x = 0; x < dw; x++)
            {
                int x0 = x * sw / dw;
                int x1 = Mathf.Max(x0 + 1, (x + 1) * sw / dw);

                float r = 0f, g = 0f, b = 0f, a = 0f;
                int n = 0;
                for (int sy = y0; sy < y1; sy++)
                {
                    int row = sy * sw;
                    for (int sx = x0; sx < x1; sx++)
                    {
                        Color32 c = src[row + sx];
                        r += s_decode[c.r]; g += s_decode[c.g]; b += s_decode[c.b]; a += c.a;
                        n++;
                    }
                }
                float inv = 1f / n;
                dst[y * dw + x] = new Color32(Enc(r * inv), Enc(g * inv), Enc(b * inv), (byte)(a * inv + 0.5f));
            }
        }
        return dst;
    }

    // ===================== plumbing =====================

    // The camera that is actually making the picture: enabled, and last in the
    // depth order. Camera.main would be wrong the moment a shot hands the frame
    // to a camera that is not tagged MainCamera.
    public static Camera Shooting()
    {
        Camera best = null;
        foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            if (c == null || !c.isActiveAndEnabled || c.targetTexture != null) continue;
            if (best == null || c.depth >= best.depth) best = c;
        }
        return best;
    }

    private static void Write(byte[] png, string kind, int renderedW, int renderedH)
    {
        string path = Path(kind);
        File.WriteAllBytes(path, png);
        Debug.Log($"[PosterFrame] {width}x{height}, rendered at {renderedW}x{renderedH} and scaled down " +
                  $"-> {path}\nReady to upload as it is.");
    }

    private static string Path(string kind)
    {
        // Beside the project rather than inside Assets, so a pile of PNGs never
        // ends up in the asset database being imported as textures.
        string dir = System.IO.Path.Combine(Directory.GetCurrentDirectory(), Folder);
        Directory.CreateDirectory(dir);

        string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        string stamp = System.DateTime.Now.ToString("HHmmss");
        return System.IO.Path.Combine(dir, scene + "_" + kind + "_" + stamp + ".png");
    }
}
