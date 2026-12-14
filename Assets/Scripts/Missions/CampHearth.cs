using UnityEngine;

// A camp building that someone lives in, after dark.
//
// By day the camp works; by night it went dead — every building a dark shape,
// the only light the bonfire. A lived-in camp shows it at dusk: a lantern set
// out by the door and smoke from the roof, where the hearth inside is lit for
// the evening meal and kept in until morning.
//
// Built once per building by BuildingDressing, which already knows where the
// building's front, door side and roof are. Driven by the camp clock
// (CampSchedule), so it follows the sky the player is looking at:
//   - the lantern flame and its light come up through dusk (17:30-19:00) and
//     go out after sunrise (06:00-07:30), with a slow candle flicker;
//   - the roof smoke starts in the late afternoon and stops mid-morning.
// The light is a plain point light with no shadows, one per building.
public class CampHearth : MonoBehaviour
{
    private const string SmokeMaterialPath = "VFX/M_FireSmoke";
    private static Material s_smokeMat;

    private Light _light;
    private GameObject _flame;
    private ParticleSystem _smoke;
    private float _baseIntensity;
    private float _lit;          // 0..1, eased
    private float _check;
    private float _seed;

    public static CampHearth Create(Transform parent, Vector3 smokeTop, float smokeWidth,
                                    Transform lantern, GameObject flamePrefab, float glassHeight,
                                    Color lightColor, float lightRange, float lightIntensity)
    {
        var go = new GameObject("Hearth");
        go.transform.SetParent(parent, false);
        var h = go.AddComponent<CampHearth>();
        h._seed = Random.value * 100f;
        h._baseIntensity = lightIntensity;

        if (lantern != null)
        {
            if (flamePrefab != null)
            {
                h._flame = Instantiate(flamePrefab, lantern, false);
                h._flame.name = "Flame";
                h._flame.transform.localPosition = new Vector3(0f, glassHeight - 0.04f, 0f);
                h._flame.transform.localRotation = Quaternion.identity;
                h._flame.transform.localScale = Vector3.one * 0.35f;
                h._flame.SetActive(false);
            }
            var lg = new GameObject("Glow");
            lg.transform.SetParent(lantern, false);
            lg.transform.localPosition = new Vector3(0f, glassHeight, 0f);
            h._light = lg.AddComponent<Light>();
            h._light.type = LightType.Point;
            h._light.color = lightColor;
            h._light.range = lightRange;
            h._light.intensity = 0f;
            h._light.shadows = LightShadows.None;
            h._light.enabled = false;
        }

        h.BuildSmoke(smokeTop, smokeWidth);
        h.Refresh(true);
        return h;
    }

    public void SetIntensity(float intensity) => _baseIntensity = intensity;

    // 0 by day, 1 by night, ramping through dusk and dawn.
    private static float LanternAmount(float hours)
    {
        if (hours >= 19f || hours < 6f) return 1f;
        if (hours >= 17.5f) return Mathf.SmoothStep(0f, 1f, (hours - 17.5f) / 1.5f);
        if (hours < 7.5f) return Mathf.SmoothStep(1f, 0f, (hours - 6f) / 1.5f);
        return 0f;
    }

    private static bool HearthLit(float hours) => hours >= 16.5f || hours < 9f;

    private void Refresh(bool snap)
    {
        float hours = CampSchedule.TimeOfDay();
        float target = LanternAmount(hours);
        _lit = snap ? target : Mathf.MoveTowards(_lit, target, 0.25f * 0.25f);

        if (_flame != null)
        {
            bool on = _lit > 0.35f;
            if (_flame.activeSelf != on) _flame.SetActive(on);
        }
        if (_light != null)
        {
            bool on = _lit > 0.01f;
            if (_light.enabled != on) _light.enabled = on;
        }
        if (_smoke != null)
        {
            bool smoke = HearthLit(hours);
            if (smoke && !_smoke.isEmitting) _smoke.Play();
            else if (!smoke && _smoke.isEmitting) _smoke.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void Update()
    {
        _check -= Time.deltaTime;
        if (_check <= 0f)
        {
            _check = 0.25f;
            Refresh(false);
        }

        if (_light != null && _light.enabled)
        {
            // A candle behind glass: a slow breathing and a faint quick tremor,
            // never a strobe.
            float t = Time.time + _seed;
            float flicker = 0.9f + 0.07f * Mathf.PerlinNoise(t * 1.3f, 0.5f) + 0.03f * Mathf.PerlinNoise(t * 7f, 2.1f);
            _light.intensity = _baseIntensity * _lit * flicker;
        }
    }

    private void BuildSmoke(Vector3 top, float width)
    {
        if (s_smokeMat == null) s_smokeMat = Resources.Load<Material>(SmokeMaterialPath);
        if (s_smokeMat == null) return;

        var go = new GameObject("RoofSmoke");
        go.transform.SetParent(transform, false);
        go.transform.position = top;
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

        _smoke = go.AddComponent<ParticleSystem>();
        _smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = _smoke.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 5f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 7.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
        main.startSize = new ParticleSystem.MinMaxCurve(width * 0.6f, width * 0.9f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        // Lighter than fire smoke: against a night sky a dark plume is invisible,
        // and hearth smoke is wood smoke, pale and thin.
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.46f, 0.45f, 0.45f, 0.30f),
            new Color(0.36f, 0.36f, 0.37f, 0.24f));
        main.gravityModifier = -0.02f;
        main.maxParticles = 40;

        var em = _smoke.emission;
        em.rateOverTime = 3.2f;

        var shape = _smoke.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 7f;
        shape.radius = width * 0.2f;

        var noise = _smoke.noise;
        noise.enabled = true;
        noise.strength = 0.3f;
        noise.frequency = 0.3f;
        noise.scrollSpeed = 0.12f;
        noise.damping = true;

        var size = _smoke.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.5f), new Keyframe(0.4f, 1.2f), new Keyframe(1f, 2.4f)));

        var rot = _smoke.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);

        var col = _smoke.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.88f, 0.88f, 0.9f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = s_smokeMat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }
}
