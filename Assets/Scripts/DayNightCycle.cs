using UnityEngine;
using System.Collections;
using UnityEngine.SceneManagement;

public enum WeatherState { Clear, Precipitation, Storm }

public class DayNightCycle : MonoBehaviour
{
    [Header("Time Settings")]
    public float dayDurationInSeconds = 300f;
    [Range(0f, 24f)] public float timeOfDay = 12f;
    [Tooltip("How much faster the clock runs while the sun is down. Night still comes, but the player spends most of a cycle in daylight instead of half of it in the dark.")]
    [Range(1f, 4f)] public float nightTimeScale = 2.2f;

    [Header("AAA Skyboxes")]
    public Material daySkybox;
    public Material nightSkybox;
    public Material stormSkybox;
    public float skyboxFadeSpeed = 0.8f;

    [Header("Light Sources")]
    public Light sunLight;
    [Tooltip("The sun/moon light never sits lower than this many degrees above the horizon, so it can never light (or cast shadows) from below.")]
    public float minLightElevation = 8f;
    private float _authoredShadowStrength = -1f;
    public Light moonLight;
    public Light lightningLight;

    [Header("Atmosphere (Gradients)")]
    public Gradient sunColor;
    public Gradient fogColorClear;
    public Gradient fogColorStorm;

    [Header("Intensity Curves")]
    public AnimationCurve sunIntensity;
    public AnimationCurve moonIntensity;

    [Header("Weather System")]
    public WeatherState currentWeather = WeatherState.Clear;
    public float weatherChangeInterval = 15f;
    public float weatherTransitionSpeed = 0.05f;
    [HideInInspector] public bool isWeatherLocked = false;

    [Header("Fog Settings (Linear)")]
    public float fogStartDistance = 50f;
    public float fogEndDistance = 800f;

    [Header("VFX & Particles")]
    public ParticleSystem starsParticles;
    public GameObject firefliesVFX;
    public ParticleSystem rainVFX;
    [Tooltip("God-ray / sun-shaft effect (e.g. P_Sunshaft). Fades in at dawn & dusk, orients along the sun, hidden at midday/night. Assign like firefliesVFX.")]
    public GameObject godRaysObject;
    [Tooltip("OFF by default — the procedural camera-follow placement read as a strange cluster of vertical beams. Re-enable only after a P_Sunshaft instance is hand-placed in the scene.")]
    public bool enableGodRays = false;
    [Tooltip("Peak scale of the god-ray effect at the height of golden hour.")]
    public float godRayMaxScale = 1f;
    public ParticleSystem snowVFX;
    // ==== SWAPPING THE SNOW WITHOUT REBUILDING THE SCENE OBJECT ====
    //
    // The snowfall in the scene reads as a ragged disc rather than as weather.
    // Assign a better snow prefab here and it replaces the scene one at
    // startup: the old object is switched off, the prefab is instantiated in
    // its place, and everything downstream — the emission-rate blend, the
    // world-space volume, the follow-the-player reposition — keeps working,
    // because they all operate on whatever snowVFX points at.
    //
    // A prefab rather than a second scene object so the same effect can be
    // named once and used by both the region and the camp.
    [Tooltip("Optional. If set, this prefab is spawned at startup and used INSTEAD of the snowVFX object above.")]
    public GameObject snowVFXPrefab;
    public ParticleSystem dustVFX;

    [Header("Winter biome")]
    [Tooltip("Winter needs its own light, or it is just a summer scene painted white. Applies only when the region biome is Winter.")]
    public bool winterLighting = true;
    [Tooltip("Highest the sun is allowed to climb in winter, in degrees. A winter sun stays low even at noon — that long raking light is most of what makes a winter landscape read as one.")]
    [Range(15f, 90f)] public float winterMaxSunElevation = 34f;
    [Tooltip("Winter sunlight is colder than any gradient authored for summer.")]
    public Color winterSunTint = new Color(0.74f, 0.83f, 1f);
    [Range(0f, 1f)] public float winterSunTintBlend = 0.55f;
    [Tooltip("Snow reflects the moon, so a real winter night is BRIGHTER than a summer one — the opposite of what it was doing. This is added to the night ambient lift in winter.")]
    public float winterNightAmbientBonus = 0.10f;
    public Color winterNightTint = new Color(0.62f, 0.74f, 1f);
    [Tooltip("Cold haze. Winter reads through depth — near snow bright, far snow dissolving — and that needs more fog than summer.")]
    [Range(1f, 3f)] public float winterFogMultiplier = 1.5f;
    [Tooltip("Low snow blowing along the ground. Falling snow says it is snowing; snow DRIVEN across the surface says it is cold and open — and without something moving at ground level the landscape sits perfectly still however much falls from the sky.")]
    public bool winterGroundDrift = true;

    [Tooltip("Sky used in a winter region instead of daySkybox. Leave empty to keep the ordinary sky. FS003_Snowy / FS002_Snowy from Fantasy Skybox FREE are already in the project.")]
    public Material winterDaySkybox;
    [Tooltip("Night sky for a winter region. Leave empty to keep the ordinary night sky.")]
    public Material winterNightSkybox;
    [Tooltip("Storm sky for a winter region — a blizzard rather than a rainstorm. Leave empty to keep the ordinary storm sky.")]
    public Material winterStormSkybox;

    private bool IsWinter => winterLighting && currentBiome == 2;

    [Header("Volumetric fog")]
    [Tooltip("When a Pure Volumetric Fog is in the scene, switch Unity's built-in fog OFF so the two do not render on top of each other. The volumetric fog still takes its colour from the day/night cycle. Uncheck to go back to both.")]
    public bool suppressBuiltInFogWhenVolumetric = true;

    private bool _volumetricFogActive;

    // Found by name so this compiles whether or not the fog package is in the
    // project — it lives in its own assembly, and a hard reference would make
    // DayNightCycle fail to build for anyone who removes it.
    private static bool VolumetricFogPresent()
    {
        System.Type t = System.Type.GetType("BKPureNature.PureVolumetricFog, BKPureNature.PureVolumetricFog");
        if (t == null) return false;
        return Object.FindFirstObjectByType(t) != null;
    }

    [Header("Night readability")]
    [Tooltip("How much of the light a storm leaves at MIDDAY. 0.2 = a dark, heavy storm.")]
    [Range(0.05f, 1f)] public float stormDimAtDay = 0.2f;
    [Tooltip("How much it leaves at NIGHT. Night is already dark; taking the same 80% away again is what made stormy nights unplayable, so a storm barely dims it further.")]
    [Range(0.05f, 1f)] public float stormDimAtNight = 0.8f;
    [Tooltip("Floor on light at deep night, storm or not. Enough to read shapes and terrain by — night should feel like night, not like a fault.")]
    public float minNightIntensity = 0.16f;
    [Tooltip("Extra ambient added at night so silhouettes stay legible without washing the darkness out.")]
    public float nightAmbientBoost = 0.06f;
    [Tooltip("Volumetric fog density at deep night, as a share of the scene's own value. Moonlight is far too weak to light a full-strength fog, so at night it turned into a near-black haze that swallowed the road and the enemies at mid range. Full density returns with the sun.")]
    [Range(0.3f, 1f)] public float nightVolumetricFogScale = 0.6f;
    [Tooltip("Colour the stylised pink daytime ambient fades through as the sun goes down (multiplied by its brightness). Fading pink straight into night blue passed through purple every evening.")]
    public Color duskAmbientTint = new Color(1.06f, 0.95f, 0.84f);

    // The volumetric fog's density, reached by reflection for the same reason
    // VolumetricFogPresent looks the type up by name.
    private Component _volFog;
    private System.Reflection.FieldInfo _volFogDensity;
    private float _volFogBaseDensity = -1f;
    private float _volFogWritten = -1f;

    [Header("AAA Storm Effects")]
    public GameObject lightningVFXPrefab;

    // ==== THE SKY LIGHTING UP, WHICH IS NOT THE SAME AS A FLASH ====
    //
    // LocalLightningFlash lights the SURFACES near the strike and the ambient
    // pulse lifts everything a little, and between them the bolt reads as
    // something that happened to the ground. What is missing is the sky: a real
    // strike lights the cloud it comes out of, so there is a hot patch in ONE
    // PLACE with everything in front of it in silhouette.
    //
    // A light cannot do that — the sky is not a surface, and under weather the
    // volumetric fog scatters only the sun. So it is a camera-facing additive
    // card hung at the strike, which the atmosphere then attenuates with
    // distance by itself: a far bolt is a dim smudge, a near one fills the sky,
    // and nothing has to be told which is which.
    [Header("Sky flare")]
    [Tooltip("Light the sky at the strike, not just the ground under it.")]
    public bool skyFlare = true;
    public Color skyFlareColour = new Color(0.82f, 0.88f, 1f);
    [Tooltip("Diameter in metres. Big — it is a lit cloud, not a lamp.")]
    public float skyFlareSize = 140f;
    [Range(0f, 6f)] public float skyFlareStrength = 2.4f;
    public float skyFlareSeconds = 0.45f;
    [Tooltip("Metres above a GROUND strike the glow sits. Air bolts already spawn high, so they light the sky where they are.")]
    public float skyFlareHeight = 90f;
    public float lightningSpawnRadius = 60f;

    private float weatherBlend = 0f;
    private float weatherTimer = 0f;
    private int currentBiome = 0;
    private float _baseFogDensity = -1f;
    private Coroutine lightningCoroutine;

    private enum SkyboxType { None, Day, Night, Storm }
    private SkyboxType activeSkyboxType = SkyboxType.None;
    private Coroutine skyboxBlendCoroutine;

    private float initialRainRate = 0f;
    private float initialSnowRate = 0f;
    private float initialDustRate = 0f;

    private Camera mainCam;
    private ParticleSystem[] weatherVFXCache;

    private void OnDestroy()
    {
        // The scratch skies are HideAndDontSave, so nothing else will collect
        // them when the scene goes.
        if (_scratchOut != null) Destroy(_scratchOut);
        if (_scratchIn != null) Destroy(_scratchIn);
    }

    private void Start()
    {
        mainCam = Camera.main;

        // The godRaysObject field was wired to the P_Sunshaft PREFAB ASSET, not
        // a scene instance, so it never existed in the running world. When
        // instantiated + camera-followed it read as a strange cluster of
        // vertical beams, so it's OFF by default now (enableGodRays) until a
        // P_Sunshaft is hand-placed in the scene. If the reference is a prefab,
        // instantiate a live working copy only when enabled.
        if (enableGodRays && godRaysObject != null && !godRaysObject.scene.IsValid())
        {
            godRaysObject = Instantiate(godRaysObject);
            godRaysObject.name = "Sunshaft_Runtime";
        }
        if (godRaysObject != null) godRaysObject.SetActive(false);

        if (sunLight == null)
        {
            GameObject dirLightObj = GameObject.Find("Directional Light");
            if (dirLightObj != null) sunLight = dirLightObj.GetComponent<Light>();
        }

        currentBiome = PlayerPrefs.GetInt("RegionBiomeType", 0);

        if (winterLighting && winterGroundDrift && currentBiome == 2)
        {
            WinterGroundDrift.Create(null);
            Debug.Log("[DayNightCycle] Winter biome — ground drift enabled.");
        }
        string currentScene = SceneManager.GetActiveScene().name;

        if (currentScene != "Lvl_1" && PlayerPrefs.HasKey("SavedTimeOfDay"))
            timeOfDay = PlayerPrefs.GetFloat("SavedTimeOfDay") * 24f;

        // ==== TWO FOGS IN ONE SCENE ====
        //
        // The scene now carries Pure Volumetric Fog, which raymarches its own
        // ground fog and — with Follow Scene Fog Colour on — takes its base
        // colour from RenderSettings.fogColor. That is the right setup, and the
        // day/night tinting below drives it for free.
        //
        // What is NOT right is this line, which also switches Unity's built-in
        // linear fog ON. Both then render: a flat distance haze laid over the
        // volumetric pass, washing out exactly the depth and the shafts the
        // volumetric fog exists to produce, and thickening the far distance
        // twice over. (The winter fogDensity boost further down has been dead
        // this whole time for the same reason — FogMode.Linear ignores density.)
        //
        // The colour keeps being written either way; only the built-in RENDER
        // is stood down, and only when a volumetric fog is actually present.
        _volumetricFogActive = suppressBuiltInFogWhenVolumetric && VolumetricFogPresent();
        RenderSettings.fog = !_volumetricFogActive;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = fogStartDistance;
        RenderSettings.fogEndDistance = fogEndDistance;
        if (_volumetricFogActive)
            Debug.Log("[DayNightCycle] Pure Volumetric Fog found — the built-in linear fog is off so the two do " +
                      "not stack. Uncheck 'Suppress Built In Fog When Volumetric' to get the old behaviour back.");
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        CacheVolumetricFog();

        if (lightningLight != null) lightningLight.intensity = 0f;
        if (moonLight != null) moonLight.color = new Color(0.6f, 0.7f, 1f);

        if (snowVFXPrefab != null)
        {
            // ==== THE "PREFAB" IS AN OBJECT IN THE SCENE ====
            //
            // The field is named prefab and typed GameObject, and in GameScene
            // it points at the Snow Particles instance sitting in the scene.
            // Instantiate happily clones a scene object — and leaves the
            // ORIGINAL running. So the game got two snowfalls: the clone, which
            // every weather and season rule below operates on, and the source,
            // which nothing has a reference to and nothing can ever switch off.
            //
            // The line below this was meant to prevent exactly that, but it
            // switches off snowVFX, which is a different field and is empty in
            // both scenes. Silencing the source is the only thing that closes
            // it. A real prefab asset has no scene, so this touches nothing
            // when the field is used the way its name suggests.
            if (snowVFXPrefab.scene.IsValid()) snowVFXPrefab.SetActive(false);

            var spawned = Instantiate(snowVFXPrefab, transform);
            var ps = spawned.GetComponentInChildren<ParticleSystem>(true);
            if (ps != null)
            {
                if (snowVFX != null) snowVFX.gameObject.SetActive(false);
                snowVFX = ps;
                spawned.SetActive(true);
            }
            else
            {
                Debug.LogWarning("[DayNightCycle] snowVFXPrefab has no ParticleSystem — keeping the scene snow.", this);
                Destroy(spawned);
            }
        }

        if (rainVFX != null) initialRainRate = rainVFX.emission.rateOverTimeMultiplier;
        if (snowVFX != null) initialSnowRate = snowVFX.emission.rateOverTimeMultiplier;
        if (dustVFX != null) initialDustRate = dustVFX.emission.rateOverTimeMultiplier;

        weatherVFXCache = new ParticleSystem[] { rainVFX, snowVFX, dustVFX };

        // Make rain/snow behave like real weather instead of a narrow column that
        // vanishes when the camera turns. Two fixes:
        //  1) World simulation space — camera-local space made existing drops
        //     jump/streak on rotation and briefly disappear.
        //  2) A wide overhead box emitter — the drops used to fall in a thin row.
        ConfigureWeatherVolume(rainVFX);
        ConfigureWeatherVolume(snowVFX);

        CheckAndUpdateSkybox();
    }

    [Header("Weather Volume")]
    [Tooltip("Fallback horizontal size of the rain/snow emitter box, in metres. ONLY used when the particle system has no usable box shape of its own — an authored shape is left exactly as authored.")]
    public float weatherBoxSize = 75f;
    [Tooltip("Height above the player the weather emitter sits at.")]
    public float weatherBoxHeight = 28f;
    private Transform weatherFollowTarget;

    // Below this the footprint is too small to be a deliberate choice for
    // weather — it is a default nobody touched, and the fallback applies.
    private const float MinAuthoredFootprint = 10f;

    private void ConfigureWeatherVolume(ParticleSystem ps)
    {
        if (ps == null) return;

        // ==== THE EMITTER MUST NOT HANG OFF THE CAMERA ====
        //
        // Rain_VFX is parented to the Main Camera in GameScene, and this is the
        // whole reason the rain reads as a line.
        //
        // The emitter box is flat — a horizontal sheet the drops start from,
        // which is exactly right. As a child of the camera it inherits the
        // camera's rotation, so CameraFollow's pitch tips that sheet over with
        // the view. Tip a flat plane far enough and you are looking at it
        // edge-on: a strip of rain across the middle of the screen with nothing
        // either side of it. Every drop still spawns somewhere in the box, but
        // the box is now standing on its side.
        //
        // FollowWeatherToPlayer was written to prevent this and cannot: it
        // resets the rotation in Update, and CameraFollow rotates the camera in
        // LateUpdate, which is after. The correction was undone before every
        // single frame was drawn.
        //
        // Nothing is gained by the parenting — this script sets the world
        // position every frame anyway — so the link is cut. Detached, the
        // identity rotation stays identity and the order of Update and
        // LateUpdate stops mattering at all.
        if (ps.transform.parent != null) ps.transform.SetParent(null, true);
        ps.transform.rotation = Quaternion.identity;

        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World; // don't rotate with the camera
        main.loop = true;                                           // never one-shot → keeps falling

        // Size the particle budget to the emission so the system never hits the
        // Max Particles cap and "pulses" (falls a few seconds → stops → falls
        // again). Max Particles was 300 — far too low for the wide rain box, so
        // it capped out and paused until old drops died. Budget for the storm
        // rate (~2x) plus headroom so even the heaviest downpour stays steady.
        var em = ps.emission;
        float rate = em.rateOverTime.constant;
        float life = main.startLifetime.constant;
        int need = (rate > 0f && life > 0f) ? Mathf.CeilToInt(rate * life * 3f) : 1500;
        main.maxParticles = Mathf.Clamp(Mathf.Max(main.maxParticles, need), 1500, 6000);

        // ==== DO NOT REDESIGN A SHAPE SOMEBODY AUTHORED ====
        //
        // This used to run unconditionally:
        //
        //     shape.shapeType = Box;
        //     shape.scale = new Vector3(weatherBoxSize, 1f, weatherBoxSize);
        //
        // which threw away whatever was set on the emitter at startup, every
        // time. Author a tall box so the drops begin at a spread of heights and
        // you get back a one-metre sheet; author a wider or narrower footprint
        // and you get back seventy-five. The rest of the volume was not failing
        // to work — it stopped existing before the first frame.
        //
        // The intent behind it was real: with no shape set at all, the drops
        // fall in a narrow column that vanishes when the camera turns. So the
        // fallback stays, for the case it was actually written for.
        var shape = ps.shape;
        bool authored = shape.enabled
                     && shape.shapeType == ParticleSystemShapeType.Box
                     && shape.scale.x >= MinAuthoredFootprint
                     && shape.scale.z >= MinAuthoredFootprint;

        if (!authored)
        {
            // A flat sheet is the right default for falling weather, so height
            // stays at one — but an authored height is kept if there was one.
            float height = shape.shapeType == ParticleSystemShapeType.Box
                         ? Mathf.Max(shape.scale.y, 1f)
                         : 1f;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(weatherBoxSize, height, weatherBoxSize);

            Debug.Log($"[DayNightCycle] {ps.name} had no usable emitter box, so the fallback " +
                      $"{weatherBoxSize}x{height}x{weatherBoxSize} was applied. Set a Box shape on the " +
                      "particle system itself and it will be used as authored.", ps);
        }
        else
        {
            // Scaling Mode multiplies the shape by the transform, so the size in
            // the inspector is not the size in the world. Say the real one.
            Vector3 s = shape.scale;
            Vector3 t = ps.transform.lossyScale;
            Debug.Log($"[DayNightCycle] {ps.name} emitter box used as authored: {s.x:0.#}x{s.y:0.#}x{s.z:0.#} " +
                      $"-> {s.x * t.x:0.#}x{s.y * t.y:0.#}x{s.z * t.z:0.#} m in the world.", ps);
        }
    }

    // Keep the weather volume centred over the player each frame (position only —
    // never inherit rotation, so the downpour always falls vertically).
    private void FollowWeatherToPlayer()
    {
        if (rainVFX == null && snowVFX == null) return;
        if (weatherFollowTarget == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) weatherFollowTarget = p.transform;
            if (weatherFollowTarget == null) return;
        }
        // The box is placed a little ahead of where the player is going, so new
        // drops start falling over the ground they are about to reach. Rain
        // needs only a short lead (it falls in about a second); snow gets a
        // longer one, and WrapWeather below keeps it full at any speed.
        Vector3 hv = Vector3.zero;
        var pc = weatherFollowTarget.GetComponent<PlayerController>();
        if (pc != null) { hv = pc.HorizontalVelocity; hv.y = 0f; }
        Vector3 basePos = weatherFollowTarget.position + Vector3.up * weatherBoxHeight;
        if (rainVFX != null)
        {
            Vector2 h = WeatherWrap.HalfFootprint(rainVFX, weatherBoxSize * 0.5f);
            rainVFX.transform.SetPositionAndRotation(basePos + Vector3.ClampMagnitude(hv * 0.8f, Mathf.Min(h.x, h.y) * 0.5f), Quaternion.identity);
        }
        if (snowVFX != null)
        {
            Vector2 h = WeatherWrap.HalfFootprint(snowVFX, weatherBoxSize * 0.5f);
            snowVFX.transform.SetPositionAndRotation(basePos + Vector3.ClampMagnitude(hv * 3f, Mathf.Min(h.x, h.y) * 0.5f), Quaternion.identity);
        }
    }

    // Particles that the player has left more than half a box behind are moved
    // to the far side of the box (see WeatherWrap). Runs after everything has
    // moved this frame.
    private void LateUpdate()
    {
        if (weatherFollowTarget == null) return;
        Vector3 c = weatherFollowTarget.position;
        if (snowVFX != null)
        {
            Vector2 h = WeatherWrap.HalfFootprint(snowVFX, weatherBoxSize * 0.5f);
            WeatherWrap.Wrap(snowVFX, c, h.x, h.y);
        }
        if (rainVFX != null)
        {
            Vector2 h = WeatherWrap.HalfFootprint(rainVFX, weatherBoxSize * 0.5f);
            WeatherWrap.Wrap(rainVFX, c, h.x, h.y);
        }
    }

    // ==== HOW MUCH DAY IT IS — 0 from sunset to sunrise, 1 at noon ====
    //
    // The sun rises at 06:00 and sets at 18:00 here (sunAngle and the sun
    // intensity curve both say so). The storm dimming and the ambient light
    // used sin(t * 2pi) instead, which peaks at 06:00 and is zero from NOON
    // to midnight: every afternoon was lit with the night ambient, and a
    // storm at noon was treated as a night storm. Half of every day looked
    // like dusk. This is the same curve shifted onto the real day.
    private static float DaylightAt(float timePercent)
    {
        return Mathf.Clamp01(Mathf.Sin((timePercent - 0.25f) * Mathf.PI * 2f));
    }

    private Color DuskNeutral(Color c)
    {
        float l = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
        return new Color(l * duskAmbientTint.r, l * duskAmbientTint.g, l * duskAmbientTint.b);
    }

    private void CacheVolumetricFog()
    {
        System.Type t = System.Type.GetType("BKPureNature.PureVolumetricFog, BKPureNature.PureVolumetricFog");
        if (t == null) return;
        _volFog = Object.FindFirstObjectByType(t) as Component;
        if (_volFog == null) return;
        _volFogDensity = t.GetField("density", System.Reflection.BindingFlags.Instance |
                                               System.Reflection.BindingFlags.Public |
                                               System.Reflection.BindingFlags.NonPublic);
        if (_volFogDensity != null && _volFogDensity.FieldType == typeof(float))
            _volFogBaseDensity = (float)_volFogDensity.GetValue(_volFog);
        else
            _volFogDensity = null;
    }

    // Thins the volumetric fog toward night and restores it with the sun.
    // Written only when the value has moved a visible amount. If something else
    // has changed the density since the last write (a trailer shot driving the
    // fog itself), this stands down for good rather than fight it every frame.
    private void UpdateVolumetricFogDensity(float dayAmount)
    {
        if (_volFogDensity == null || _volFog == null || _volFogBaseDensity <= 0f) return;

        float target = _volFogBaseDensity * Mathf.Lerp(nightVolumetricFogScale, 1f, dayAmount);
        if (_volFogWritten >= 0f && Mathf.Abs(target - _volFogWritten) < _volFogBaseDensity * 0.004f) return;

        if (_volFogWritten >= 0f)
        {
            float current = (float)_volFogDensity.GetValue(_volFog);
            if (Mathf.Abs(current - _volFogWritten) > 1e-6f) { _volFogDensity = null; return; }
        }

        _volFogDensity.SetValue(_volFog, target);
        _volFogWritten = target;
    }

    private void Update()
    {
        FollowWeatherToPlayer();

        // Nights run faster than days (see nightTimeScale), easing in and out
        // around dusk and dawn so the sunset itself is not hurried.
        float nightness = 1f - Mathf.Clamp01(DaylightAt(timeOfDay / 24f) * 4f);
        timeOfDay += (Time.deltaTime / dayDurationInSeconds) * 24f * Mathf.Lerp(1f, nightTimeScale, nightness);
        if (timeOfDay >= 24f) timeOfDay = 0f;

        float timePercent = timeOfDay / 24f;
        float sunAngle = ((timeOfDay - 6f) / 12f) * 180f;

        if (sunLight != null)
        {
            // WINTER SUN: keep it low. Compressing the arc rather than clamping
            // it keeps the sunrise and sunset moving, so the day still reads as
            // passing — it simply never gets overhead.
            float shownAngle = sunAngle;
            if (IsWinter && sunAngle > 0f && sunAngle < 180f)
            {
                // The day arc runs 0 (sunrise) -> 90 (noon) -> 180 (sunset).
                // Reshape it so noon peaks at winterMaxSunElevation while sunrise
                // and sunset stay put: the day still passes, the sun simply never
                // climbs overhead. Night is left alone.
                float t = sunAngle / 180f;                      // 0..1 across the day
                float elev = Mathf.Sin(t * Mathf.PI) * winterMaxSunElevation;
                shownAngle = (t < 0.5f) ? elev : 180f - elev;
            }

            // ==== THE LIGHT NEVER SHINES UP FROM UNDER THE GROUND ====
            //
            // After sunset the sun kept turning below the horizon while a floor
            // on its intensity kept it lit (so night is not pitch black). A lit
            // directional light pointing upward casts shadows upward: the
            // player's shadow landed high in the tree canopies, which no light
            // in the sky could do. At night the same light now follows the
            // moon's arc across the sky, it never drops below a few degrees of
            // elevation, and its shadows fade out as it nears the horizon, so
            // the turn from sun to moon at dusk happens with no shadow to jump.
            float raw = Mathf.Repeat(shownAngle, 360f);
            bool night = raw > 180f;
            float arc = night ? raw - 180f : raw;                 // 0..180 across the sky
            float elevation = Mathf.Min(arc, 180f - arc);          // 0 at the horizon, 90 overhead
            float lightAngle = Mathf.Clamp(arc, minLightElevation, 180f - minLightElevation);
            sunLight.transform.localRotation = Quaternion.Euler(lightAngle, 170f, 0f);
            if (_authoredShadowStrength < 0f) _authoredShadowStrength = sunLight.shadowStrength;
            float shadowK = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 18f, elevation));
            sunLight.shadowStrength = _authoredShadowStrength * shadowK * (night ? 0.45f : 1f);

            Color sunCol = sunColor.Evaluate(timePercent);
            if (IsWinter) sunCol = Color.Lerp(sunCol, winterSunTint, winterSunTintBlend);
            sunLight.color = sunCol;
            float baseIntensity = sunIntensity.Evaluate(timePercent);

            // A storm should dim DAYLIGHT. Taking 80% away at night removes the
            // little moonlight there is and leaves the region genuinely
            // unplayable — which is why stormy nights were pitch black. The
            // attenuation is now scaled by how much light there is to take.
            float dayAmount = DaylightAt(timePercent);
            float stormFactor = Mathf.Lerp(stormDimAtNight, stormDimAtDay, dayAmount);
            float lit = Mathf.Lerp(baseIntensity, baseIntensity * stormFactor, weatherBlend);

            // And a floor, so night reads as night rather than as a black screen.
            sunLight.intensity = Mathf.Max(lit, minNightIntensity * (1f - dayAmount));
        }

        if (moonLight != null)
        {
            moonLight.transform.localRotation = Quaternion.Euler(sunAngle - 180f, 170f, 0f);
            moonLight.intensity = moonIntensity.Evaluate(timePercent) * (1f - weatherBlend);
        }

        ManageNightVFX(timePercent);

        weatherTimer += Time.deltaTime;
        if (weatherTimer >= weatherChangeInterval)
        {
            ChangeWeatherRandomly();
            weatherTimer = 0f;
        }

        CheckAndUpdateSkybox();

        float targetBlend = (currentWeather == WeatherState.Clear) ? 0f : (currentWeather == WeatherState.Storm ? 1f : 0.5f);
        // unscaledDeltaTime so the fog / weather blend keeps ticking
        // through cutscene pauses — needed for the region-clear
        // ForceWeather(Clear) to actually finish blending mid-cinematic.
        weatherBlend = Mathf.Lerp(weatherBlend, targetBlend, Time.unscaledDeltaTime * weatherTransitionSpeed);

        Color clearFog = fogColorClear.Evaluate(timePercent);
        Color stormFog = fogColorStorm.Evaluate(timePercent);
        RenderSettings.fogColor = Color.Lerp(clearFog, stormFog, weatherBlend);

        // Winter reads through DEPTH — near snow bright, far snow dissolving into
        // haze. Without the extra fog every distance looks the same and the
        // landscape flattens.
        if (IsWinter)
        {
            if (_baseFogDensity < 0f) _baseFogDensity = RenderSettings.fogDensity;
            RenderSettings.fogDensity = _baseFogDensity * winterFogMultiplier;
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, winterNightTint, 0.25f);
        }
        else if (_baseFogDensity >= 0f)
        {
            RenderSettings.fogDensity = _baseFogDensity;
        }

        UpdateVolumetricFogDensity(DaylightAt(timePercent));

        float dayMultiplier = DaylightAt(timePercent);

        // ==== DUSK IS WARM, NOT PURPLE ====
        //
        // The day ambient is a stylised pink and the night one a cold blue, and a
        // straight blend between the two is purple — the whole evening, and the
        // first half of every night with it, sat in a violet wash. The pink now
        // gives way to a warm neutral of the same brightness as the sun drops,
        // so the evening runs pink -> amber -> blue. Midday is untouched.
        float pinkKeep = Mathf.Sqrt(dayMultiplier);
        Color skyColorDay = Color.Lerp(DuskNeutral(new Color(0.88f, 0.68f, 0.81f)), new Color(0.88f, 0.68f, 0.81f), pinkKeep);
        Color equatorColorDay = Color.Lerp(DuskNeutral(new Color(0.53f, 0.45f, 0.61f)), new Color(0.53f, 0.45f, 0.61f), pinkKeep);
        Color groundColorDay = new Color(0.12f, 0.18f, 0.13f);
        Color skyColorNight = new Color(0.12f, 0.13f, 0.18f);
        Color equatorColorNight = new Color(0.08f, 0.09f, 0.14f);
        Color groundColorNight = new Color(0.04f, 0.05f, 0.06f);

        // A little ambient lift that only applies at night: the sun is what
        // carries the day, so this cannot wash out daylight, but it keeps
        // silhouettes and ground readable after dark.
        float nightLift = nightAmbientBoost * (1f - dayMultiplier);
        Color lift = new Color(nightLift, nightLift, nightLift * 1.25f);   // cooler, so it reads as moonlight

        // WINTER NIGHT: snow throws the moon back at the sky, so a winter night
        // is BRIGHTER and bluer than a summer one — which is the opposite of what
        // it was doing. This is the cheapest thing in the whole pass and it is
        // most of why the winter biome looked poor after dark.
        if (IsWinter)
        {
            float w = winterNightAmbientBonus * (1f - dayMultiplier);
            lift += winterNightTint * w;
        }

        // ==== AMBIENT IS A SPHERICAL-HARMONICS REBUILD, NOT A FIELD WRITE ====
        //
        // Each of these three setters makes Unity re-derive the ambient probe.
        // They were written every frame for colours that take a real-world
        // minute to change perceptibly, so the rebuild happened about three
        // thousand times for every visible step of the sunset.
        //
        // Written only when the colour has actually moved. The threshold is
        // well below what an eye can see across one frame and well above the
        // per-frame drift of a day cycle.
        Color sky = Color.Lerp(Color.Lerp(skyColorNight, skyColorDay, dayMultiplier), new Color(0.2f, 0.22f, 0.27f), weatherBlend) + lift;
        Color eq  = Color.Lerp(Color.Lerp(equatorColorNight, equatorColorDay, dayMultiplier), new Color(0.15f, 0.18f, 0.22f), weatherBlend) + lift;
        Color grd = Color.Lerp(Color.Lerp(groundColorNight, groundColorDay, dayMultiplier), new Color(0.08f, 0.1f, 0.12f), weatherBlend) + lift * 0.6f;

        if (Moved(sky, _lastAmbientSky) || Moved(eq, _lastAmbientEquator) || Moved(grd, _lastAmbientGround))
        {
            RenderSettings.ambientSkyColor = _lastAmbientSky = sky;
            RenderSettings.ambientEquatorColor = _lastAmbientEquator = eq;
            RenderSettings.ambientGroundColor = _lastAmbientGround = grd;
        }

        UpdateVFXPositions();

        SmoothVFX(rainVFX, initialRainRate, currentBiome == 0 ? weatherBlend : 0f);
        SmoothVFX(dustVFX, initialDustRate, currentBiome == 1 ? weatherBlend : 0f);
        // ==== SNOW BELONGS TO THE GROUND, NOT ONLY TO THE REGION ====
        //
        // Snow fell only when the WHOLE region was flagged winter (a PlayerPrefs
        // value set once on entry) AND the weather had turned. But the generated
        // map mixes biomes inside one region - there are snowfields in regions
        // that are not winter regions - so the player could walk out of a meadow
        // into ankle-deep snow under a clear sky with nothing falling, which
        // reads as the effect being broken.
        //
        // The ground under the player now has a say. Standing on snow gives a
        // steady light fall on its own; bad weather still drives it harder, and
        // a winter region still behaves exactly as before.
        UpdateGroundSnow();
        float snowAmount = currentBiome == 2 ? weatherBlend : 0f;
        if (snowFollowsGround) snowAmount = Mathf.Max(snowAmount, _snowGroundBlend);
        SmoothVFX(snowVFX, initialSnowRate, snowAmount);
        ShapeSnowToWeather();
    }

    // ==== A BLIZZARD IS NOT MORE OF THE SAME SNOW ====
    //
    // A storm only raised the emission rate, so light snow and a blizzard were
    // the same slow flakes in different numbers. Light snow drifts down and
    // wanders; a storm drives it sideways, faster, and in finer grains. Eased,
    // like the rest of the weather, so the change rolls in.
    private float _snowStorm;
    private bool _snowLookCached;
    private float _snowVelX, _snowVelY, _snowNoise, _snowSize;

    private void ShapeSnowToWeather()
    {
        if (snowVFX == null) return;
        _snowStorm = Mathf.MoveTowards(_snowStorm, currentWeather == WeatherState.Storm ? 1f : 0f, Time.deltaTime * 0.2f);

        var vel = snowVFX.velocityOverLifetime;
        var noise = snowVFX.noise;
        var main = snowVFX.main;
        if (!_snowLookCached)
        {
            _snowVelX = vel.xMultiplier;
            _snowVelY = vel.yMultiplier;
            _snowNoise = noise.strengthMultiplier;
            _snowSize = main.startSizeMultiplier;
            _snowLookCached = true;
        }
        vel.xMultiplier = _snowVelX * Mathf.Lerp(1f, 5f, _snowStorm);
        vel.yMultiplier = _snowVelY * Mathf.Lerp(1f, 1.8f, _snowStorm);
        noise.strengthMultiplier = _snowNoise * Mathf.Lerp(1f, 1.6f, _snowStorm);
        main.startSizeMultiplier = _snowSize * Mathf.Lerp(1f, 0.75f, _snowStorm);
    }

    // ---- snow that follows the ground -------------------------------------
    [Header("Snow follows the ground")]
    [Tooltip("Fall snow whenever the player is standing on snowy terrain, even in a region that is not flagged winter. The generated map mixes biomes, so a snowfield with a clear sky over it reads as a bug.")]
    public bool snowFollowsGround = true;
    [Tooltip("How heavily it falls on snowy ground when the weather is otherwise clear.")]
    [Range(0f, 1f)] public float groundSnowBaseBlend = 0.45f;
    [Tooltip("Seconds between ground samples. The answer only changes when the player crosses a biome edge.")]
    public float groundSnowSampleInterval = 0.5f;
    [Tooltip("Index of the snow terrain layer. WorldGenerator paints grass 0, sand 1, snow 2, rock 3, road 4.")]
    public int snowTerrainLayer = 2;

    private float _snowGroundBlend;     // smoothed 0..1
    private float _snowSampleTimer;
    private bool _onSnowGround;

    private void UpdateGroundSnow()
    {
        if (!snowFollowsGround) { _snowGroundBlend = 0f; return; }

        _snowSampleTimer -= Time.deltaTime;
        if (_snowSampleTimer <= 0f)
        {
            _snowSampleTimer = Mathf.Max(0.1f, groundSnowSampleInterval);
            _onSnowGround = StandingOnSnow();
        }

        // Eased rather than switched, so crossing the edge of a snowfield is a
        // fall that starts rather than one that appears.
        float target = _onSnowGround ? Mathf.Max(groundSnowBaseBlend, weatherBlend) : 0f;
        _snowGroundBlend = Mathf.MoveTowards(_snowGroundBlend, target, Time.deltaTime * 0.5f);
    }

    private bool StandingOnSnow()
    {
        Terrain t = Terrain.activeTerrain;
        if (t == null || t.terrainData == null) return false;
        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null) return false;

        TerrainData td = t.terrainData;
        if (snowTerrainLayer < 0 || snowTerrainLayer >= td.alphamapLayers) return false;

        Vector3 p = mainCam.transform.position;
        Vector3 origin = t.transform.position;
        int mx = Mathf.RoundToInt(((p.x - origin.x) / td.size.x) * td.alphamapWidth);
        int mz = Mathf.RoundToInt(((p.z - origin.z) / td.size.z) * td.alphamapHeight);
        if (mx < 0 || mz < 0 || mx >= td.alphamapWidth || mz >= td.alphamapHeight) return false;

        float[,,] maps = td.GetAlphamaps(mx, mz, 1, 1);
        // Snow has to be the DOMINANT surface, not merely present — a dusting
        // blended into a meadow is not a snowfield.
        float snow = maps[0, 0, snowTerrainLayer];
        for (int i = 0; i < td.alphamapLayers; i++)
            if (i != snowTerrainLayer && maps[0, 0, i] > snow) return false;
        return snow > 0.4f;
    }

    private void SmoothVFX(ParticleSystem ps, float baseRate, float blend)
    {
        if (ps == null) return;
        var em = ps.emission;
        em.rateOverTimeMultiplier = baseRate * blend * (currentWeather == WeatherState.Storm ? 1.5f : 1f);

        // Switched on when needed, but never off again: deactivating wipes every
        // particle, so the weather vanished at once instead of thinning out,
        // and came back as an empty sky filling from the top. With the rate at
        // zero the last flakes simply finish falling.
        if (blend > 0.05f && !ps.gameObject.activeSelf) ps.gameObject.SetActive(true);
    }

    private void CheckAndUpdateSkybox()
    {
        SkyboxType targetSkybox = SkyboxType.Day;

        if (currentWeather == WeatherState.Storm || currentWeather == WeatherState.Precipitation)
            targetSkybox = SkyboxType.Storm;
        else if (timeOfDay < 5.5f || timeOfDay > 18.5f)
            targetSkybox = SkyboxType.Night;

        if (targetSkybox != activeSkyboxType)
        {
            activeSkyboxType = targetSkybox;
            Material targetMat = daySkybox;
            if (targetSkybox == SkyboxType.Night) targetMat = nightSkybox;
            else if (targetSkybox == SkyboxType.Storm) targetMat = stormSkybox;

            // ==== THE SKY IS HALF THE SCREEN AND IT WAS THE WRONG SEASON ====
            //
            // Everything else about the winter region had been tuned — cold low
            // sun, brighter nights, more fog, drifting snow — while the largest
            // single surface in the frame stayed the same warm summer sky as the
            // forest region. No amount of work on the ground survives a horizon
            // that disagrees with it: the eye reads the sky first and colour-
            // matches everything below to it.
            //
            // Falls back to the ordinary sky when a winter one has not been
            // assigned, so leaving these empty is the previous behaviour rather
            // than a black horizon.
            if (IsWinter)
            {
                if (targetSkybox == SkyboxType.Day && winterDaySkybox != null) targetMat = winterDaySkybox;
                else if (targetSkybox == SkyboxType.Night && winterNightSkybox != null) targetMat = winterNightSkybox;
                else if (targetSkybox == SkyboxType.Storm && winterStormSkybox != null) targetMat = winterStormSkybox;
            }

            if (skyboxBlendCoroutine != null) StopCoroutine(skyboxBlendCoroutine);
            skyboxBlendCoroutine = StartCoroutine(TransitionSkyboxRoutine(targetMat));
        }
    }

    // ==== TWO SKYBOX MATERIALS PER WEATHER CHANGE, FOREVER ====
    //
    // This built `new Material(...)` twice per transition and dropped both when
    // the blend finished — RenderSettings.skybox is reassigned to the real
    // material at the end and the copies are simply forgotten. Materials are
    // engine-side; forgetting one leaks it.
    //
    // Weather flips every 15-30 seconds and the day/night boundary adds more, so
    // this leaked steadily for the whole session. Worse, the caller
    // StopCoroutine's an in-flight blend, which orphaned that run's copy
    // mid-fade — so a rapid weather change leaked without even finishing.
    //
    // Two persistent scratch materials instead, reused every transition. They
    // are rebuilt only when the shader they must imitate changes, since a
    // Material cannot swap shader families cleanly.
    private Material _scratchOut, _scratchIn;

    private static Material ScratchSky(ref Material scratch, Material source)
    {
        if (scratch == null || scratch.shader != source.shader)
        {
            if (scratch != null) Destroy(scratch);
            scratch = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
        }
        else
        {
            scratch.CopyPropertiesFromMaterial(source);
        }
        return scratch;
    }

    private IEnumerator TransitionSkyboxRoutine(Material newSkyboxMat)
    {
        if (newSkyboxMat == null) yield break;
        Material currentMat = RenderSettings.skybox;
        Color currentFogColor = RenderSettings.fogColor;

        // Use unscaledDeltaTime so the skybox crossfade still ticks during
        // cutscenes (Time.timeScale = 0/0.1). The region-clear cinematic
        // calls ForceWeather(Clear) while the world is paused — with the
        // old Time.deltaTime path the storm sky never finished blending
        // back to clear, so the player exited the cutscene under stormy
        // light.
        if (currentMat != null && currentMat.shader != null)
        {
            // Guard against null source — Material's source-copy ctor
            // throws ArgumentNullException for sources without a shader.
            Material tempOutMat = ScratchSky(ref _scratchOut, currentMat);
            RenderSettings.skybox = tempOutMat;
            Color startTint = tempOutMat.HasProperty("_Tint") ? tempOutMat.GetColor("_Tint") : Color.gray;

            float t = 0;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime * skyboxFadeSpeed;
                if (tempOutMat.HasProperty("_Tint")) tempOutMat.SetColor("_Tint", Color.Lerp(startTint, currentFogColor, t));
                yield return null;
            }
        }

        if (newSkyboxMat.shader == null) yield break;
        Material tempInMat = ScratchSky(ref _scratchIn, newSkyboxMat);
        RenderSettings.skybox = tempInMat;
        Color originalNewTint = newSkyboxMat.HasProperty("_Tint") ? newSkyboxMat.GetColor("_Tint") : Color.gray;
        if (tempInMat.HasProperty("_Tint")) tempInMat.SetColor("_Tint", currentFogColor);

        float fadeInTimer = 0;
        while (fadeInTimer < 1f)
        {
            fadeInTimer += Time.unscaledDeltaTime * skyboxFadeSpeed;
            if (tempInMat.HasProperty("_Tint")) tempInMat.SetColor("_Tint", Color.Lerp(currentFogColor, originalNewTint, fadeInTimer));
            yield return null;
        }
        RenderSettings.skybox = newSkyboxMat;
    }

    // Deliberately generous: an ambient step smaller than this is invisible,
    // and a day cycle crosses it several times a second anyway.
    private const float AmbientEpsilon = 0.004f;
    private Color _lastAmbientSky = Color.clear;
    private Color _lastAmbientEquator = Color.clear;
    private Color _lastAmbientGround = Color.clear;

    private static bool Moved(Color a, Color b) =>
        Mathf.Abs(a.r - b.r) > AmbientEpsilon ||
        Mathf.Abs(a.g - b.g) > AmbientEpsilon ||
        Mathf.Abs(a.b - b.b) > AmbientEpsilon;

    private void UpdateVFXPositions()
    {
        if (mainCam == null) return;

        Vector3 camPos = mainCam.transform.position;

        if (starsParticles != null)
        {
            starsParticles.transform.position = camPos;
            starsParticles.transform.rotation = Quaternion.identity;
        }

        // ==== THE WEATHER IS PLACED IN ONE PLACE ONLY ====
        //
        // This loop used to put every weather emitter 12 m in front of the
        // camera and turn it 90 degrees — written for an old cone emitter. It
        // ran after FollowWeatherToPlayer in the same Update, so it won every
        // frame: the flat snow and rain boxes stood on edge as a 1 m thick wall
        // across the view, which is the "snow falls in a line". The weather is
        // now positioned by FollowWeatherToPlayer alone.
    }

    private void ManageNightVFX(float timePercent)
    {
        bool isNight = timeOfDay < 5f || timeOfDay > 19f;
        if (starsParticles != null && mainCam != null)
        {
            var main = starsParticles.main;
            float starAlpha = isNight ? (1f - weatherBlend) : 0f;
            main.startColor = new Color(1f, 1f, 1f, starAlpha);
        }
        if (firefliesVFX != null) firefliesVFX.SetActive(isNight && currentBiome == 0 && currentWeather == WeatherState.Clear);

        ManageGodRays();
    }

    // Golden-hour god rays: fade in around dawn (~5-8h) and dusk (~17-20h),
    // hidden at midday and night, and orient along the sun so shafts read as
    // sunlight. Fades via scale so it never pops.
    private void ManageGodRays()
    {
        if (!enableGodRays || godRaysObject == null) return;

        // Triangular bumps peaking at 6.5 (dawn) and 18.5 (dusk), ~3.5h wide
        // (widened from 2.5h so the effect is on-screen long enough to notice).
        float dawn = 1f - Mathf.Clamp01(Mathf.Abs(timeOfDay - 6.5f) / 3.5f);
        float dusk = 1f - Mathf.Clamp01(Mathf.Abs(timeOfDay - 18.5f) / 3.5f);
        float factor = Mathf.Max(dawn, dusk) * (1f - weatherBlend);   // clear skies only

        bool on = factor > 0.03f;
        if (godRaysObject.activeSelf != on) godRaysObject.SetActive(on);
        if (!on) return;

        godRaysObject.transform.localScale = Vector3.one * (godRayMaxScale * factor);

        // Follow the camera toward the sun so the shafts are actually in view.
        // Without this the prefab sat at its authored spot far from the roaming
        // player and was never seen. Place the source between the camera and the
        // sun, slightly elevated.
        if (mainCam != null)
        {
            Vector3 sunDir = (sunLight != null) ? -sunLight.transform.forward : Vector3.up;
            godRaysObject.transform.position =
                mainCam.transform.position + sunDir * 25f + Vector3.up * 6f;
        }
        // Point the shafts along the sun's travel so they read as sunlight.
        if (sunLight != null)
            godRaysObject.transform.rotation = Quaternion.LookRotation(sunLight.transform.forward, Vector3.up);
    }

    private void ChangeWeatherRandomly()
    {
        if (isWeatherLocked) return;

        // ==== CLEAR SKIES ARE THE NORM, WEATHER IS THE EVENT ====
        //
        // The old odds left a clear sky 65% likely to turn at every change, so
        // over a session it was raining or storming about 63% of the time and
        // the game read as permanently grey. Now it is clear roughly two thirds
        // of the time; rain still comes, and storms are rarer but still linger
        // long enough for the lightning to land.
        float roll = Random.value;
        if (currentWeather == WeatherState.Clear)
        {
            if (roll < 0.22f) currentWeather = WeatherState.Precipitation;
            else if (roll < 0.30f) currentWeather = WeatherState.Storm;
            else currentWeather = WeatherState.Clear;
        }
        else if (currentWeather == WeatherState.Storm)
        {
            // Storms linger and can renew instead of always ending after one
            // interval — otherwise lightning never had time to strike.
            if (roll < 0.35f) currentWeather = WeatherState.Storm;
            else if (roll < 0.65f) currentWeather = WeatherState.Precipitation;
            else currentWeather = WeatherState.Clear;
        }
        else // Precipitation
        {
            if (roll < 0.6f) currentWeather = WeatherState.Clear;
            else if (roll < 0.9f) currentWeather = WeatherState.Precipitation;
            else currentWeather = WeatherState.Storm;
        }

        // Lightning in ANY biome now (was gated to biome 0, so deserts/winter
        // never got storms with lightning).
        if (currentWeather == WeatherState.Storm)
        {
            if (lightningCoroutine == null) lightningCoroutine = StartCoroutine(LightningRoutine());
        }
        else { if (lightningCoroutine != null) { StopCoroutine(lightningCoroutine); lightningCoroutine = null; } }

        ApplyRainAmbience();
    }

    // Start/stop the looping rain bed to match the current weather. Rain only
    // exists in the forest biome (biome 0), same as the rain VFX above.
    private void ApplyRainAmbience()
    {
        if (AudioManager.Instance == null) return;
        bool wet = currentBiome == 0 &&
                   (currentWeather == WeatherState.Precipitation || currentWeather == WeatherState.Storm);
        if (wet) AudioManager.Instance.PlaySFX(AudioID.Ambient_Rain);
        else AudioManager.Instance.StopLoopedBed(AudioID.Ambient_Rain);
    }

    public void ForceWeather(WeatherState state)
    {
        currentWeather = state;
        CheckAndUpdateSkybox();

        if (currentWeather == WeatherState.Storm)
        {
            if (lightningCoroutine == null) lightningCoroutine = StartCoroutine(LightningRoutine());
        }
        else { if (lightningCoroutine != null) { StopCoroutine(lightningCoroutine); lightningCoroutine = null; } }

        ApplyRainAmbience();
    }

    private IEnumerator LightningRoutine()
    {
        while (currentWeather == WeatherState.Storm)
        {
            // Shorter gap so a strike actually lands within a storm's lifetime
            // (was 5–15s, which usually outlived the storm → no visible bolts).
            yield return new WaitForSeconds(Random.Range(2f, 6f));

            // Decide strike position first so the local flash light can be
            // co-located with the VFX. Old code pumped the GLOBAL directional
            // light, which lit the whole world like a daylight blink. The new
            // version drops a point light at the strike so only the sky near
            // the bolt brightens, matching how storms look on screen in AAA
            // titles.
            Vector3 spawnPos;
            Quaternion spawnRot = Quaternion.identity;
            bool strikeGround = Random.value > 0.4f;
            float flashRange = strikeGround ? 35f : 60f;

            if (mainCam != null)
            {
                // Sample from an annulus instead of a disk so a strike can
                // never land near the player. Old `insideUnitCircle * 60`
                // had no inner radius. Use the player's transform when we
                // have it (camera can sit a few metres behind/above the
                // player) so the inner ring is measured from the actual
                // target, not the orbit camera.
                const float minDistance = 35f;
                Transform reference = mainCam.transform;
                var playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null) reference = playerObj.transform;

                Vector2 dir = Random.insideUnitCircle.normalized;
                if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
                float dist = Random.Range(minDistance, lightningSpawnRadius);
                Vector2 offset = dir * dist;
                spawnPos = reference.position + new Vector3(offset.x, 0, offset.y);
                if (strikeGround && Terrain.activeTerrain != null)
                    spawnPos.y = Terrain.activeTerrain.SampleHeight(spawnPos) + Terrain.activeTerrain.transform.position.y;
                else
                {
                    spawnPos.y = reference.position.y + Random.Range(80f, 150f);
                    // Air bolts: keep nearly vertical, vary only on Y for
                    // rotational presentation. ±70° tilt made them lie
                    // sideways like billboards.
                    spawnRot = Quaternion.Euler(
                        Random.Range(-12f, 12f),
                        Random.Range(0f, 360f),
                        Random.Range(-12f, 12f));
                }
            }
            else spawnPos = transform.position;

            StartCoroutine(LocalLightningFlash(spawnPos, flashRange));

            // The sky, as well as the ground. A ground bolt's glow belongs in the
            // cloud it came out of, not at the point it hit; an air bolt already
            // spawns eighty to a hundred and fifty metres up, so it lights the
            // sky where it is.
            if (skyFlare)
            {
                Vector3 glowAt = strikeGround ? spawnPos + Vector3.up * skyFlareHeight : spawnPos;
                SkyFlashFlare.Flash(glowAt, skyFlareColour, skyFlareSize, skyFlareStrength, skyFlareSeconds);
            }
            // Just a hint of global atmosphere scatter, not a daylight pulse.
            // Keep this subtle so the lightning reads as "in the sky near the
            // bolt" rather than "the world briefly turned to noon."
            if (lightningLight != null)
            {
                StartCoroutine(GlobalAmbientPulse(0.5f, 1.1f, 0.08f));
            }

            if (lightningVFXPrefab != null)
            {
                GameObject lightning;
                if (ObjectPoolManager.Instance != null)
                {
                    lightning = ObjectPoolManager.Instance.SpawnFromPool(lightningVFXPrefab, spawnPos, spawnRot);
                    ScaleLightningStrike(lightning, strikeGround);
                    StartCoroutine(ReturnToPoolAfterDelay(lightning, 2f));
                }
                else
                {
                    lightning = Instantiate(lightningVFXPrefab, spawnPos, spawnRot);
                    ScaleLightningStrike(lightning, strikeGround);
                    Destroy(lightning, 2f);
                }
            }

            // Fire the thunder clap after a realistic gap so light + sound
            // separation reads "distant strike"; ~0.3 s for a close ground
            // bolt, longer for far air bolts. Env_Thunder was defined in
            // the FMOD bank but no code triggered it before.
            float thunderGap = strikeGround ? Random.Range(0.2f, 0.6f) : Random.Range(0.8f, 2.5f);
            StartCoroutine(ThunderClapDelayed(thunderGap));
        }
        lightningCoroutine = null;
    }

    private IEnumerator ThunderClapDelayed(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(AudioID.Env_Thunder);
    }

    // Scale + child-disable pass for every strike.
    //   * Air bolts get scaled 1.5×–3× for sky visibility (original behaviour).
    //   * Ground bolts stay at 0.5× scale so the "Zap Add Floor" decal
    //     doesn't paint a camp-sized scorch on the terrain.
    //   * The pooled prefab survives between strikes, so we ALWAYS reset
    //     the scale before applying the new multiplier — otherwise the
    //     scale stacked turn after turn (after a few storms a "ground"
    //     bolt rendered as a 50-metre cylinder).
    private void ScaleLightningStrike(GameObject lightning, bool strikeGround)
    {
        if (lightning == null) return;
        lightning.transform.localScale = Vector3.one; // reset before scaling
        if (strikeGround)
        {
            lightning.transform.localScale *= 0.5f;
            // Disable the ground-decal child entirely — even at 0.5× scale
            // it reads as a giant black splotch. Bolt itself is plenty of
            // ground-impact feedback.
            Transform decal = lightning.transform.Find("Zap Add Floor");
            if (decal != null) decal.gameObject.SetActive(false);
        }
        else
        {
            lightning.transform.localScale *= Random.Range(1.5f, 3.0f);
            // Re-enable the floor decal in case a previous ground strike
            // disabled it on the pooled instance.
            Transform decal = lightning.transform.Find("Zap Add Floor");
            if (decal != null) decal.gameObject.SetActive(true);
        }
    }

    // Pooled GameObject + Light combos so strikes don't allocate a fresh
    // GO every 5-15 seconds during storms.
    private readonly System.Collections.Generic.Stack<GameObject> lightningFlashPool = new System.Collections.Generic.Stack<GameObject>(4);

    private GameObject AcquireLightningFlash()
    {
        while (lightningFlashPool.Count > 0)
        {
            GameObject g = lightningFlashPool.Pop();
            if (g != null) return g;
        }
        GameObject go = new GameObject("LightningFlash");
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.shadows = LightShadows.None;
        l.renderMode = LightRenderMode.ForcePixel;
        l.color = new Color(0.85f, 0.92f, 1f);
        return go;
    }

    private void ReleaseLightningFlash(GameObject go)
    {
        if (go == null) return;
        Light l = go.GetComponent<Light>();
        if (l != null) l.intensity = 0f;
        go.SetActive(false);
        lightningFlashPool.Push(go);
    }

    // Spawn a transient point light at the bolt position so only the local
    // sky / nearby terrain brightens. Two quick pulses approximate the
    // characteristic double-flash of a real strike.
    private IEnumerator LocalLightningFlash(Vector3 position, float range)
    {
        GameObject go = AcquireLightningFlash();
        go.transform.position = position;
        go.SetActive(true);
        Light l = go.GetComponent<Light>();
        l.range = range;
        l.intensity = 0f;

        float peak1 = Random.Range(80f, 120f);
        l.intensity = peak1;
        yield return new WaitForSeconds(0.05f);
        l.intensity = 0f;
        yield return new WaitForSeconds(0.07f);
        l.intensity = peak1 * Random.Range(0.4f, 0.7f);
        yield return new WaitForSeconds(0.05f);
        ReleaseLightningFlash(go);
    }

    // Very small global intensity wobble — sells "the air just lit up" without
    // making the screen white. The old code used 3-6 intensity which is what
    // washed everything out.
    private IEnumerator GlobalAmbientPulse(float minPeak, float maxPeak, float holdTime)
    {
        if (lightningLight == null) yield break;
        float baseI = lightningLight.intensity;
        lightningLight.intensity = baseI + Random.Range(minPeak, maxPeak);
        yield return new WaitForSeconds(holdTime);
        lightningLight.intensity = baseI;
    }

    private IEnumerator ReturnToPoolAfterDelay(GameObject obj, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (obj != null && ObjectPoolManager.Instance != null)
            ObjectPoolManager.Instance.ReturnToPool(obj);
    }
}