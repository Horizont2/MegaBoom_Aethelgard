using UnityEngine;

// A camp building that someone lives in, after dark.
//
// By day the camp works; by night it went dead — every building a dark shape,
// the only light the bonfire. A lived-in camp shows it at dusk: a lantern set
// out by the door. (Roof smoke was tried and taken out again: the houses have
// no chimneys, so smoke rising out of a bare roof read as a fault.)
//
// Built once per building by BuildingDressing, which already knows where the
// building's front, door side and roof are. Driven by the camp clock
// (CampSchedule), so it follows the sky the player is looking at:
//   the lantern flame and its light come up through dusk (17:30-19:00) and
//   go out after sunrise (06:00-07:30), with a slow candle flicker.
// The light is a plain point light with no shadows, one per building.
public class CampHearth : MonoBehaviour
{
    private Light _light;
    private GameObject _flame;
    private float _baseIntensity;
    private float _lit;          // 0..1, eased
    private float _check;
    private float _seed;
    private Color _lightColor = Color.white;
    private bool _glowOff;
    private readonly System.Collections.Generic.List<Material> _glowMats = new System.Collections.Generic.List<Material>();
    private static readonly int s_emissionColor = Shader.PropertyToID("_EmissionColor");
    private static readonly int s_emissionMap = Shader.PropertyToID("_EmissionMap");
    private static readonly int s_baseMap = Shader.PropertyToID("_BaseMap");

    public static CampHearth Create(Transform parent, Transform lantern, GameObject flamePrefab, float glassHeight,
                                    Color lightColor, float lightRange, float lightIntensity)
    {
        var go = new GameObject("Hearth");
        go.transform.SetParent(parent, false);
        var h = go.AddComponent<CampHearth>();
        h._seed = Random.value * 100f;
        h._baseIntensity = lightIntensity;
        h._lightColor = lightColor;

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

            // The lantern's glass is opaque and its light sits inside it, so
            // the lamp itself stayed dark. Its own material now glows with the
            // flame (one instance per lantern, a handful in the camp).
            h._lightColor = lightColor;
            foreach (var r in lantern.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = r.materials;
                foreach (var m in mats)
                {
                    if (m == null || !m.HasProperty(s_emissionColor)) continue;
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    if (m.HasProperty(s_emissionMap) && m.HasProperty(s_baseMap) && m.GetTexture(s_emissionMap) == null)
                        m.SetTexture(s_emissionMap, m.GetTexture(s_baseMap));
                    m.SetColor(s_emissionColor, Color.black);
                    h._glowMats.Add(m);
                }
            }
        }

        h.Refresh(true);
        return h;
    }

    public void SetIntensity(float intensity) => _baseIntensity = intensity;

    // Our own building models have their window panes in a separate "glow"
    // material. They light up with the door lamp at dusk and go dark by day,
    // on the same candle flicker. Inactive tiers are included, so a window
    // added by a later upgrade is already wired when it appears.
    public void AddWindows(GameObject model)
    {
        if (model == null) return;
        foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            bool any = false;
            foreach (var sm in r.sharedMaterials)
                if (sm != null && sm.name.IndexOf("glow", System.StringComparison.OrdinalIgnoreCase) >= 0) { any = true; break; }
            if (!any) continue;
            foreach (var m in r.materials)
            {
                if (m == null || m.name.IndexOf("glow", System.StringComparison.OrdinalIgnoreCase) < 0 || !m.HasProperty(s_emissionColor)) continue;
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (m.HasProperty(s_emissionMap) && m.HasProperty(s_baseMap) && m.GetTexture(s_emissionMap) == null)
                    m.SetTexture(s_emissionMap, m.GetTexture(s_baseMap));
                m.SetColor(s_emissionColor, Color.black);
                _glowMats.Add(m);
            }
        }
        _glowOff = false;
        Refresh(true);
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _glowMats.Count; i++) if (_glowMats[i] != null) Destroy(_glowMats[i]);
        _glowMats.Clear();
    }

    // 0 by day, 1 by night, ramping through dusk and dawn.
    private static float LanternAmount(float hours)
    {
        if (hours >= 19f || hours < 6f) return 1f;
        if (hours >= 17.5f) return Mathf.SmoothStep(0f, 1f, (hours - 17.5f) / 1.5f);
        if (hours < 7.5f) return Mathf.SmoothStep(1f, 0f, (hours - 6f) / 1.5f);
        return 0f;
    }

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
    }

    private void Update()
    {
        _check -= Time.deltaTime;
        if (_check <= 0f)
        {
            _check = 0.25f;
            Refresh(false);
        }

        // Lit: the lamp's light, or the windows alone where no lamp found a wall.
        if ((_light != null && _light.enabled) || (_glowMats.Count > 0 && _lit > 0.01f))
        {
            // A candle behind glass: a slow breathing and a faint quick tremor,
            // never a strobe.
            float t = Time.time + _seed;
            float flicker = 0.9f + 0.07f * Mathf.PerlinNoise(t * 1.3f, 0.5f) + 0.03f * Mathf.PerlinNoise(t * 7f, 2.1f);
            if (_light != null && _light.enabled) _light.intensity = _baseIntensity * _lit * flicker;
            if (_glowMats.Count > 0)
            {
                Color e = _lightColor * (0.9f * _lit * flicker);
                for (int i = 0; i < _glowMats.Count; i++) if (_glowMats[i] != null) _glowMats[i].SetColor(s_emissionColor, e);
            }
        }
        else if (_glowMats.Count > 0 && _lit <= 0.01f && _glowOff == false)
        {
            for (int i = 0; i < _glowMats.Count; i++) if (_glowMats[i] != null) _glowMats[i].SetColor(s_emissionColor, Color.black);
            _glowOff = true;
        }
        if (_lit > 0.01f) _glowOff = false;
    }
}
