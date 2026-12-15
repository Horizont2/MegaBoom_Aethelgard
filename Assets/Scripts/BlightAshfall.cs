using UnityEngine;

// Black ash drifting down through the cursed woods.
//
// Elias tells the player about it in the camp: "Did you notice the black ash
// falling in the woods? That is the physical form of the Blight." Nothing in
// the world ever fell, so the line described a thing the player had never seen.
//
// It falls where the Blight is: around the withered husks a cursed region
// grows (CursedTree). The denser the dead wood around the player, the thicker
// it comes down; in open ground or a healthy forest there is none, and when the
// victory bloom turns the husks back into living trees the ash simply stops,
// because there is nothing left for it to come from.
//
// One emitter for the whole region, following the player the way the snow
// does, rather than one per tree: a cursed region holds hundreds of husks.
// Created by the first cursed tree that wakes up, so no scene needs wiring.
public class BlightAshfall : MonoBehaviour
{
    private static BlightAshfall s_inst;

    public static void Ensure()
    {
        if (s_inst != null) return;
        var go = new GameObject("[BlightAshfall]");
        s_inst = go.AddComponent<BlightAshfall>();
    }

    private const string MaterialPath = "VFX/M_BlightAsh";
    [Tooltip("Flakes per second at the thickest, deep among the dead trees.")]
    public float maxRate = 150f;
    [Tooltip("How far around the player cursed trees are counted.")]
    public float senseRadius = 38f;
    [Tooltip("How many cursed trees within that radius make it fall at full strength.")]
    public int treesForFull = 12;
    [Tooltip("Height above the player the flakes start from.")]
    public float height = 15f;

    private ParticleSystem _ps;
    private Transform _player;
    private float _target, _current, _sample;

    private void Start()
    {
        var mat = Resources.Load<Material>(MaterialPath);
        if (mat == null)
        {
            Debug.LogWarning($"[BlightAshfall] No material at Resources/{MaterialPath}; the Blight's ash will not fall.");
            enabled = false;
            return;
        }

        _ps = gameObject.AddComponent<ParticleSystem>();
        _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = _ps.main;
        main.loop = true;
        main.duration = 10f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(13f, 17f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.08f, 0.075f, 0.07f, 0.95f),
            new Color(0.18f, 0.165f, 0.155f, 0.8f));
        main.maxParticles = 3000;

        var em = _ps.emission;
        em.rateOverTime = 0f;

        var shape = _ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(48f, 1f, 48f);

        // Ash does not drop like snow: it is light, it sways and it tumbles.
        var vel = _ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.1f, 0.45f);
        vel.y = new ParticleSystem.MinMaxCurve(-1.5f, -0.95f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);

        var noise = _ps.noise;
        noise.enabled = true;
        noise.strength = 0.45f;
        noise.frequency = 0.45f;
        noise.scrollSpeed = 0.25f;
        noise.damping = true;

        var rot = _ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);

        var col = _ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);

        var r = GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        _ps.Play();
    }

    // Ash falls about a metre a second, so a running player outruns it; the
    // flakes left behind are moved ahead instead (see WeatherWrap).
    private void LateUpdate()
    {
        if (_ps == null || _player == null) return;
        Vector2 h = WeatherWrap.HalfFootprint(_ps, 24f);
        WeatherWrap.Wrap(_ps, _player.position, h.x, h.y);
    }

    private void Update()
    {
        if (_ps == null) return;
        if (_player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            _player = p.transform;
        }

        transform.SetPositionAndRotation(_player.position + Vector3.up * height, Quaternion.identity);

        _sample -= Time.deltaTime;
        if (_sample <= 0f)
        {
            _sample = 0.5f;
            _target = Mathf.Clamp01(CursedTreesNear(_player.position) / (float)Mathf.Max(1, treesForFull));
        }

        // Eased, so walking into the dead wood is a thickening, not a switch.
        _current = Mathf.MoveTowards(_current, _target, Time.deltaTime * 0.25f);
        var em = _ps.emission;
        em.rateOverTime = _current * maxRate;
    }

    private int CursedTreesNear(Vector3 at)
    {
        float r2 = senseRadius * senseRadius;
        int n = 0;
        var list = CursedTree.Active;
        for (int i = 0; i < list.Count; i++)
        {
            var t = list[i];
            if (t == null) continue;
            Vector3 d = t.transform.position - at;
            if (d.x * d.x + d.z * d.z <= r2) n++;
        }
        return n;
    }

    private void OnDestroy() { if (s_inst == this) s_inst = null; }
}
