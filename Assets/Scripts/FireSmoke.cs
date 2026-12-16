using System.Collections;
using UnityEngine;

// A thin column of smoke over a fire.
//
// A flame with nothing rising from it reads as a sticker on the scenery: real
// fire throws heat, and heat carries smoke up and away, leaning with the air.
// That slow grey drift is most of what makes a campfire look lit from across a
// field, long before the flame itself is visible.
//
// Drop it on any fire. It measures the flames it sits on once they are
// burning, and sizes and places the smoke from that, so the same component
// works on a torch, a bonfire and a fire that a location scaled up threefold.
// The smoke material is Resources/VFX/M_FireSmoke: four soft, ragged puffs in
// a 2x2 sheet with clear space around each. The Polyart sheet it used before
// had blocky puffs filling their tiles edge to edge and a repeating wrap, so at
// a distance, where the small mip levels blend neighbouring texels, every puff
// read as a grey square.
//
// Cheap on purpose: a few slow particles, no lights, no shadows. It stops with
// the fire: if the flames are switched off, the smoke goes with them.
public class FireSmoke : MonoBehaviour
{
    [Tooltip("Overall density of the smoke. 1 is a thin wisp; 2 is a smoky bonfire.")]
    [Range(0.25f, 2.5f)] public float density = 1f;
    [Tooltip("How long a puff takes to drift up and away, in seconds.")]
    public float riseSeconds = 4f;

    private const string MaterialPath = "VFX/M_FireSmoke";
    private static Material s_mat;

    private ParticleSystem _smoke;
    private ParticleSystem[] _flames;

    private IEnumerator Start()
    {
        // The flames have to have been burning a moment before their bounds
        // describe the fire rather than an empty emitter.
        // Real time: a fire that comes on while the game is paused (the pause
        // location's campfire) must not wait for the clock to run.
        yield return new WaitForSecondsRealtime(0.8f);

        if (s_mat == null) s_mat = Resources.Load<Material>(MaterialPath);
        if (s_mat == null)
        {
            Debug.LogWarning($"[FireSmoke] No smoke material at Resources/{MaterialPath}; '{name}' stays smokeless.", this);
            yield break;
        }

        _flames = GetComponentsInChildren<ParticleSystem>();
        Bounds b = default;
        bool any = false;
        foreach (var r in GetComponentsInChildren<ParticleSystemRenderer>())
        {
            if (r == null || !r.enabled) continue;
            Bounds rb = r.bounds;
            if (rb.size.sqrMagnitude < 1e-6f) continue;
            if (!any) { b = rb; any = true; }
            else b.Encapsulate(rb);
        }
        if (!any) b = new Bounds(transform.position + Vector3.up * 0.3f, new Vector3(0.4f, 0.6f, 0.4f));

        float width = Mathf.Clamp(Mathf.Max(b.size.x, b.size.z), 0.15f, 3f);
        Build(new Vector3(b.center.x, b.max.y - b.size.y * 0.15f, b.center.z), width);
    }

    private void Build(Vector3 top, float width)
    {
        var go = new GameObject("Smoke");
        go.transform.SetParent(transform, false);
        go.transform.position = top;
        // The cone emits along +Z; pointing that straight up.
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

        _smoke = go.AddComponent<ParticleSystem>();
        _smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        float d = Mathf.Max(0.25f, density);

        var main = _smoke.main;
        main.loop = true;
        main.playOnAwake = true;
        // Already rising when it is first seen. Without this a fire that is
        // switched on in front of the camera (the pause location's campfire
        // appears the moment the game pauses) grew its column from nothing,
        // in plain view, every time.
        main.prewarm = true;
        main.duration = 5f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;   // trails off when the wind moves it
        // Sizes below are world metres measured off the flames, so the parent's
        // own scale must not multiply them a second time.
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(riseSeconds * 0.8f, riseSeconds * 1.15f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.6f) ;
        main.startSize = new ParticleSystem.MinMaxCurve(width * 0.55f, width * 0.85f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.30f, 0.29f, 0.28f, 0.34f),
            new Color(0.20f, 0.19f, 0.18f, 0.26f));
        main.gravityModifier = -0.03f;
        main.maxParticles = Mathf.RoundToInt(48 * d);

        var em = _smoke.emission;
        em.rateOverTime = Mathf.Lerp(3f, 7f, Mathf.InverseLerp(0.2f, 1.6f, width)) * d;

        var shape = _smoke.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 9f;
        shape.radius = width * 0.22f;

        // A slow, lazy wander rather than a straight column.
        var noise = _smoke.noise;
        noise.enabled = true;
        noise.strength = 0.28f;
        noise.frequency = 0.35f;
        noise.scrollSpeed = 0.15f;
        noise.damping = true;

        var size = _smoke.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.55f), new Keyframe(0.4f, 1.15f), new Keyframe(1f, 2.1f)));

        // The texture is a 2x2 sheet of four puffs. Shown whole, every particle was
        // a square tile of four puffs; each now takes one of them at random.
        var sheet = _smoke.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Grid;
        sheet.numTilesX = 2;
        sheet.numTilesY = 2;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.9999f);   // normalised over the sheet, as the asset stores it
        sheet.cycleCount = 1;

        var rot = _smoke.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

        var col = _smoke.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.85f, 0.85f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.55f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = s_mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sortingFudge = -2f;   // behind the flames it rises from

        _smoke.Play();
    }

    // The smoke follows the fire: when every flame has stopped, it stops too,
    // and comes back with them.
    private float _check;

    private void Update()
    {
        if (_smoke == null || _flames == null) return;
        _check -= Time.deltaTime;
        if (_check > 0f) return;
        _check = 0.5f;

        bool burning = false;
        for (int i = 0; i < _flames.Length; i++)
            if (_flames[i] != null && _flames[i].isEmitting) { burning = true; break; }

        if (burning && !_smoke.isEmitting) _smoke.Play();
        else if (!burning && _smoke.isEmitting) _smoke.Stop(false, ParticleSystemStopBehavior.StopEmitting);
    }
}
