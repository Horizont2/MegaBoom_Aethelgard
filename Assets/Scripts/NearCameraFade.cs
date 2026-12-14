using UnityEngine;

// Mist that thins out as the camera comes close.
//
// The generator scatters Polyart fog cards and water mist through forests and
// snowfields. From a distance they are what they were made for: a layer of
// haze lying in a hollow. Up close a fog card is just a soft-edged sprite, and
// standing beside one it read as a fuzzy pink or orange blob on the ground —
// pink at night, orange at sunset, because it takes the colour of the sky —
// in every winter screenshot.
//
// So the mist keeps its full strength far away and fades out over the last
// stretch towards the camera, the way real mist does: you never get to stand
// inside the patch you could see from the hill. Works on mesh cards (the cloud
// card shader's _AlphaDensity) and on particle mist (_BaseColor / _Color
// alpha), through property blocks so the shared materials are untouched.
public class NearCameraFade : MonoBehaviour
{
    [Tooltip("Fully gone at or inside this distance from the camera.")]
    public float near = 7f;
    [Tooltip("Full strength from this distance out.")]
    public float far = 20f;

    private static readonly int IdAlphaDensity = Shader.PropertyToID("_AlphaDensity");
    private static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int IdColor = Shader.PropertyToID("_Color");

    private Renderer[] _renderers;
    private float[] _baseDensity;
    private Color[] _baseColor;
    private int[] _colorId;
    private MaterialPropertyBlock _mpb;
    private float _next, _last = -1f;

    private void Start()
    {
        _renderers = GetComponentsInChildren<Renderer>(true);
        _mpb = new MaterialPropertyBlock();
        _baseDensity = new float[_renderers.Length];
        _baseColor = new Color[_renderers.Length];
        _colorId = new int[_renderers.Length];
        for (int i = 0; i < _renderers.Length; i++)
        {
            var m = _renderers[i] != null ? _renderers[i].sharedMaterial : null;
            _baseDensity[i] = m != null && m.HasProperty(IdAlphaDensity) ? m.GetFloat(IdAlphaDensity) : -1f;
            _colorId[i] = m == null ? 0 : m.HasProperty(IdBaseColor) ? IdBaseColor : m.HasProperty(IdColor) ? IdColor : 0;
            _baseColor[i] = _colorId[i] != 0 ? m.GetColor(_colorId[i]) : Color.white;
        }
        _next = Random.value * 0.2f;
    }

    private void LateUpdate()
    {
        if (_renderers == null) return;
        _next -= Time.unscaledDeltaTime;
        if (_next > 0f) return;
        _next = 0.15f;

        var cam = CameraCache.MainTransform;
        if (cam == null) return;
        float d = float.MaxValue;
        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] == null) continue;
            Vector3 p = _renderers[i].bounds.ClosestPoint(cam.position);
            d = Mathf.Min(d, Vector3.Distance(p, cam.position));
        }
        float k = Mathf.InverseLerp(near, far, d);
        k = k * k * (3f - 2f * k);
        if (Mathf.Abs(k - _last) < 0.01f) return;
        _last = k;

        for (int i = 0; i < _renderers.Length; i++)
        {
            var r = _renderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(_mpb);
            if (_baseDensity[i] >= 0f) _mpb.SetFloat(IdAlphaDensity, _baseDensity[i] * k);
            else if (_colorId[i] != 0)
            {
                Color c = _baseColor[i]; c.a *= k;
                _mpb.SetColor(_colorId[i], c);
            }
            r.SetPropertyBlock(_mpb);
            // forceRenderingOff, not enabled: distance culling elsewhere owns
            // enabled, and fully faded mist need not be drawn at all.
            bool hide = k <= 0.01f;
            if (r.forceRenderingOff != hide) r.forceRenderingOff = hide;
        }
    }
}
