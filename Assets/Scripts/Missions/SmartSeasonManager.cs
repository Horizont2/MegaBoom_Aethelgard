using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public enum Season { Summer, EarlyAutumn, Autumn, LateAutumn, Winter, Spring }

public class SmartSeasonManager : MonoBehaviour
{
    public static SmartSeasonManager Instance;

    [Header("Time & Save System")]
    public float minutesPerSeason = 20f;
    private float totalSecondsPerSeason;
    public float currentSeasonTimer = 0f;

    [Header("Current State")]
    public Season currentSeason = Season.Summer;
    public Material globalMaterial;
    public bool isRaining = false;

    [Header("Day & Night Cycle (NEW)")]
    public bool enableDayNight = true;
    public float nightSpeedMultiplier = 2.5f;
    public float dayDurationMinutes = 15f;
    [Range(0f, 1f)] public float timeOfDay = 0.4f;
    [Tooltip("Light colour at night. Kept a cold moonlit blue: equal red and green under a strong blue reads as violet, which is what the camp nights used to be.")]
    public Color nightAmbientColor = new Color(0.10f, 0.13f, 0.22f);
    [Tooltip("Fog colour at night. A muted blue, not a saturated indigo, so the distance fades into night rather than into a purple wash.")]
    public Color nightFogColor = new Color(0.07f, 0.09f, 0.15f);
    private float defaultSunIntensity;

    private Color currentSeasonSunColor;
    private Color currentSeasonFogColor;

    [Header("Realism Settings")]
    public float propsDelay = 15f;

    [Header("Generated Textures")]
    public Texture2D summerTexture;
    public Texture2D earlyAutumnTexture;
    public Texture2D autumnTexture;
    public Texture2D lateAutumnTexture;
    public Texture2D winterTexture;
    public Texture2D springTexture;

    [Header("Foliage Materials (AAA Swapping)")]
    [Tooltip("Перетягни сюди папки (контейнери) з усіма деревами та кущами табору")]
    public Transform[] natureRoots;
    public Material foliageSummerMat;
    public Material foliageAutumnMat;
    public Material foliageWinterMat;

    [Header("Lighting - Sun (Base Colors)")]
    public Light directionalLight;
    public Color sunSummer = new Color(1f, 0.95f, 0.8f);
    public Color sunEarlyAutumn = new Color(1f, 0.9f, 0.7f);
    public Color sunAutumn = new Color(1f, 0.7f, 0.4f);
    public Color sunLateAutumn = new Color(0.8f, 0.75f, 0.7f);
    public Color sunWinter = new Color(0.7f, 0.8f, 1f);
    public Color sunSpring = new Color(0.9f, 0.95f, 0.9f);

    [Header("Lighting - Fog (Base Colors)")]
    public Color fogSummer = new Color(0.4f, 0.5f, 0.4f);
    public Color fogEarlyAutumn = new Color(0.5f, 0.5f, 0.35f);
    public Color fogAutumn = new Color(0.6f, 0.4f, 0.3f);
    public Color fogLateAutumn = new Color(0.45f, 0.4f, 0.4f);
    public Color fogWinter = new Color(0.6f, 0.7f, 0.8f);
    public Color fogSpring = new Color(0.5f, 0.6f, 0.5f);
    public Color fogRain = new Color(0.3f, 0.35f, 0.4f);

    [Header("VFX & Particles")]
    public GameObject snowParticles;
    // Same substitution the region's DayNightCycle takes, so one snow effect can
    // be named once and used by both. If set, this prefab is spawned at startup
    // in place of the scene's snowParticles object; everything downstream works
    // on whatever snowParticles points at, so nothing else has to change.
    [Tooltip("Optional. If set, this prefab is spawned at startup and used INSTEAD of the snowParticles object above.")]
    public GameObject snowParticlesPrefab;
    public GameObject leavesParticles;
    public GameObject firefliesParticles;
    public GameObject dustParticles;
    public GameObject rainParticles;
    public GameObject playerFootprints;

    [Header("Props (Physical Objects)")]
    public GameObject winterProps;
    public GameObject autumnProps;

    private Coroutine activePropsCoroutine;
    private bool isMissionMode = false;
    // True while this manager is actually running the camp's day and night,
    // so the camp clock (CampSchedule) can follow the sky the player sees.
    public bool DayNightRunning => enableDayNight && !isMissionMode;

    [Header("AAA Transitions")]
    public float transitionDuration = 12f;
    private Coroutine transitionCoroutine;

    // ОПТИМІЗАЦІЯ: Кешовані масиви для уникнення Garbage Collection
    private ParticleSystem[] cachedWeatherVFX;
    private List<Renderer> cachedFoliageRenderers = new List<Renderer>();

    // ==== THE SEASON TURN WAS A STRING FESTIVAL ====
    //
    // UpdateFoliageMaterials ran over 3,236 renderers and, for each material
    // slot, asked for BOTH the GameObject's name and the Material's name to
    // decide whether that slot was bark or leaf. Object.name is a native call
    // that allocates a fresh managed string every time, so one season change
    // meant thousands of throwaway strings and a visible hitch - repeated
    // every three minutes, forever, always reaching the same answer.
    //
    // The answer cannot change, so it is worked out once, when the renderer is
    // first cached: which slots are foliage. The turn itself is then a plain
    // material assignment. The set is only there so RegisterDynamicFoliage
    // stops doing a linear List.Contains over three thousand entries per
    // renderer it adds.
    private List<int[]> cachedFoliageSlots = new List<int[]>();
    private HashSet<Renderer> cachedFoliageSeen = new HashSet<Renderer>();

    private int[] FoliageSlots(Renderer rend)
    {
        if (rend == null) return null;
        Material[] mats = rend.sharedMaterials;
        if (mats == null || mats.Length == 0) return null;
        if (IsWoodOrTrunk(rend.gameObject.name)) return null;

        List<int> slots = null;
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] == null) continue;
            if (IsWoodOrTrunk(mats[i].name)) continue;
            if (slots == null) slots = new List<int>(mats.Length);
            slots.Add(i);
        }
        return slots == null ? null : slots.ToArray();
    }

    // True only when this renderer was new AND has something to re-skin.
    private bool AddFoliage(Renderer rend)
    {
        if (rend == null) return false;
        if (!cachedFoliageSeen.Add(rend)) return false;

        int[] slots = FoliageSlots(rend);
        if (slots == null) return false;

        cachedFoliageRenderers.Add(rend);
        cachedFoliageSlots.Add(slots);
        return true;
    }
    private List<Terrain> cachedTerrains = new List<Terrain>();
    private Camera mainCam;

    private void Awake()
    {
        // У методі Start додайте пошук терейнів (навіть вимкнених)
        Terrain[] foundTerrains = FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        cachedTerrains.AddRange(foundTerrains);
        Instance = this;
    }
    private void Start()
    {
        mainCam = Camera.main;
        totalSecondsPerSeason = minutesPerSeason * 60f;
        if (directionalLight != null) defaultSunIntensity = directionalLight.intensity;

        // Кешуємо VFX один раз
        if (snowParticlesPrefab != null)
        {
            // ==== THE "PREFAB" IS AN OBJECT IN THE SCENE ====
            //
            // The field is named prefab and typed GameObject, and in CampScene
            // it points at the child of Snow_VFX - an object sitting in the
            // scene, switched on. Instantiate clones a scene object perfectly
            // well and leaves the ORIGINAL running, so the camp had two
            // snowfalls: the clone, which ApplySeason turns on in winter and
            // off the rest of the year, and the source, which nothing holds a
            // reference to and nothing can switch off. That is the snow that
            // falls in the camp in every season.
            //
            // The line below was meant to stop it, but it switches off
            // snowParticles - a different field, and empty in this scene.
            // Silencing the source is what actually closes it, and a real
            // prefab asset has no scene, so nothing happens when the field is
            // used the way its name suggests.
            if (snowParticlesPrefab.scene.IsValid()) snowParticlesPrefab.SetActive(false);

            var spawnedSnow = Instantiate(snowParticlesPrefab, transform);
            if (spawnedSnow.GetComponentInChildren<ParticleSystem>(true) != null)
            {
                if (snowParticles != null) snowParticles.SetActive(false);
                snowParticles = spawnedSnow;
            }
            else
            {
                Debug.LogWarning("[SmartSeason] snowParticlesPrefab has no ParticleSystem - keeping the scene snow.", this);
                Destroy(spawnedSnow);
            }
        }

        cachedWeatherVFX = new ParticleSystem[] {
            rainParticles != null ? rainParticles.GetComponent<ParticleSystem>() : null,
            snowParticles != null ? snowParticles.GetComponentInChildren<ParticleSystem>(true) : null,
            dustParticles != null ? dustParticles.GetComponent<ParticleSystem>() : null
        };

        LoadProgress();
        CacheFoliageRenderers();
        InvokeRepeating("UpdateDynamicWeather", 10f, 180f);
        ApplySeason(currentSeason);
    }

    private void CacheFoliageRenderers()
    {
        if (natureRoots == null || natureRoots.Length == 0) return;

        foreach (Transform root in natureRoots)
        {
            if (root == null) continue;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer rend in renderers)
            {
                if (rend is ParticleSystemRenderer) continue;
                if (IsVFX(rend.gameObject.name)) continue;
                AddFoliage(rend);
            }
        }
    }

    private bool IsWoodOrTrunk(string name)
    {
        return name.IndexOf("trunk", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("wood", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("bark", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("branch", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private bool IsVFX(string name)
    {
        return name.IndexOf("vfx", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("smoke", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("effect", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void UpdateFoliageMaterials(Season season)
    {
        Material targetMat = foliageSummerMat;
        if (season == Season.Autumn || season == Season.EarlyAutumn || season == Season.LateAutumn) targetMat = foliageAutumnMat;
        else if (season == Season.Winter) targetMat = foliageWinterMat;
        else targetMat = foliageSummerMat;

        if (targetMat == null || cachedFoliageRenderers.Count == 0) return;

        for (int r = 0; r < cachedFoliageRenderers.Count; r++)
        {
            Renderer rend = cachedFoliageRenderers[r];
            if (rend == null) continue;

            int[] slots = cachedFoliageSlots[r];
            Material[] mats = rend.sharedMaterials;
            bool changed = false;

            for (int s = 0; s < slots.Length; s++)
            {
                int i = slots[s];
                if (i >= mats.Length) continue;
                if (mats[i] == targetMat) continue;

                mats[i] = targetMat;
                changed = true;
            }
            if (changed) rend.sharedMaterials = mats;
        }
    }

    private void Update()
    {
        if (isMissionMode) return;

        currentSeasonTimer += Time.deltaTime;
        if (currentSeasonTimer >= totalSecondsPerSeason)
        {
            AdvanceToNextSeason();
        }

        if (enableDayNight)
        {
            float speed = 1f;
            if (timeOfDay < 0.2f || timeOfDay > 0.8f) speed = nightSpeedMultiplier;

            timeOfDay += (Time.deltaTime * speed) / (dayDurationMinutes * 60f);
            if (timeOfDay >= 1f) timeOfDay -= 1f;
            UpdateDayNightVisuals();
        }
    }

    private float _authoredShadowStrength = -1f;

    private void UpdateDayNightVisuals()
    {
        if (directionalLight == null) return;

        float sunAngle = (timeOfDay * 360f) - 90f;
        // The light never points up from below the horizon (it is still lit in
        // the small hours, and a light from below throws the player's shadow up
        // into the trees). Below the horizon it takes the moon's path instead,
        // never lower than 8 degrees, and its shadows fade near the horizon.
        float raw = Mathf.Repeat(sunAngle, 360f);
        bool night = raw > 180f;
        float arc = night ? raw - 180f : raw;
        float elevation = Mathf.Min(arc, 180f - arc);
        directionalLight.transform.localRotation = Quaternion.Euler(Mathf.Clamp(arc, 8f, 172f), 170f, 0f);
        if (_authoredShadowStrength < 0f) _authoredShadowStrength = directionalLight.shadowStrength;
        directionalLight.shadowStrength = _authoredShadowStrength
            * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 18f, elevation)) * (night ? 0.45f : 1f);

        float intensityMultiplier = Mathf.Clamp01(Mathf.Sin(timeOfDay * Mathf.PI));
        directionalLight.intensity = defaultSunIntensity * intensityMultiplier;

        directionalLight.color = Color.Lerp(nightAmbientColor, currentSeasonSunColor, intensityMultiplier);
        RenderSettings.fogColor = Color.Lerp(nightFogColor, currentSeasonFogColor, intensityMultiplier);

        if (currentSeason == Season.Summer && !isRaining && firefliesParticles)
        {
            firefliesParticles.SetActive(intensityMultiplier < 0.2f);
        }
    }

    private void AdvanceToNextSeason()
    {
        currentSeasonTimer = 0f;
        currentSeason = (Season)(((int)currentSeason + 1) % 6);
        UpdateDynamicWeather();
        ApplySeason(currentSeason);
        SaveProgress();
    }

    private void ForceSeason(Season newSeason)
    {
        currentSeason = newSeason;
        currentSeasonTimer = 0f;
        ApplySeason(currentSeason);
        if (!isMissionMode) SaveProgress();
    }

    private void UpdateDynamicWeather()
    {
        if (isMissionMode) return;
        isRaining = false;
        if (currentSeason == Season.Autumn || currentSeason == Season.LateAutumn || currentSeason == Season.Spring)
        {
            if (Random.Range(0, 100) < 40) isRaining = true;
        }
        ApplySeason(currentSeason);
    }

    public void ApplySeason(Season targetSeason)
    {
        if (activePropsCoroutine != null) StopCoroutine(activePropsCoroutine);

        SetParticlesActive(snowParticles, targetSeason == Season.Winter);
        SetParticlesActive(leavesParticles, targetSeason == Season.Autumn || targetSeason == Season.LateAutumn);
        SetParticlesActive(firefliesParticles, targetSeason == Season.Summer && !isRaining);
        SetParticlesActive(dustParticles, targetSeason == Season.EarlyAutumn && !isRaining);
        SetParticlesActive(rainParticles, isRaining);

        if (winterProps) winterProps.SetActive(false);
        if (autumnProps) autumnProps.SetActive(false);
        if (playerFootprints) playerFootprints.SetActive(targetSeason == Season.Winter);

        // ЗМІНА МАТЕРІАЛІВ ДЕРЕВ
        UpdateFoliageMaterials(targetSeason);
        UpdateTerrainTrees(targetSeason);

        Color targetSun = Color.white;
        Color targetFog = Color.white;
        Texture2D targetTex = null;

        switch (targetSeason)
        {
            case Season.Summer: targetSun = sunSummer; targetFog = fogSummer; targetTex = summerTexture; break;
            case Season.EarlyAutumn: targetSun = sunEarlyAutumn; targetFog = fogEarlyAutumn; targetTex = earlyAutumnTexture; break;
            case Season.Autumn:
                targetSun = sunAutumn; targetFog = fogAutumn; targetTex = autumnTexture;
                if (autumnProps) activePropsCoroutine = StartCoroutine(ShowPropsDelayed(autumnProps, propsDelay)); break;
            case Season.LateAutumn: targetSun = sunLateAutumn; targetFog = fogLateAutumn; targetTex = lateAutumnTexture; break;
            case Season.Winter:
                targetSun = sunWinter; targetFog = fogWinter; targetTex = winterTexture;
                if (winterProps) activePropsCoroutine = StartCoroutine(ShowPropsDelayed(winterProps, propsDelay)); break;
            case Season.Spring: targetSun = sunSpring; targetFog = fogSpring; targetTex = springTexture; break;
        }

        if (isRaining)
        {
            targetFog = fogRain;
            targetSun = Color.Lerp(targetSun, new Color(0.3f, 0.35f, 0.45f), 0.75f);
        }

        if (transitionCoroutine != null) StopCoroutine(transitionCoroutine);
        transitionCoroutine = StartCoroutine(EnvironmentTransitionRoutine(targetSun, targetFog, targetTex));
    }

    private void SetParticlesActive(GameObject vfx, bool active)
    {
        if (vfx == null) return;
        // GetComponentInChildren, not GetComponent: a snow prefab dropped in
        // through snowParticlesPrefab usually keeps its system on a child.
        ParticleSystem ps = vfx.GetComponentInChildren<ParticleSystem>(true);

        if (ps != null)
        {
            if (active)
            {
                vfx.SetActive(true);
                if (!ps.isPlaying) ps.Play();
            }
            else
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
        else vfx.SetActive(active);
    }

    private IEnumerator EnvironmentTransitionRoutine(Color targetSun, Color targetFog, Texture2D tex)
    {
        Color startSun = currentSeasonSunColor;
        Color startFog = currentSeasonFogColor;

        if (globalMaterial != null && tex != null) globalMaterial.SetTexture("_BaseMap", tex);
        // Kept so scenery registered LATER - the pause location, which only
        // wakes up when somebody pauses - can be given the season that is
        // already running instead of whatever it shipped with.
        if (tex != null) currentSeasonTexture = tex;

        float elapsed = 0f;
        float actualDuration = (startSun == new Color(0, 0, 0, 0)) ? 0.1f : transitionDuration;

        while (elapsed < actualDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / actualDuration;

            t = t * t * (3f - 2f * t);

            currentSeasonSunColor = Color.Lerp(startSun, targetSun, t);
            currentSeasonFogColor = Color.Lerp(startFog, targetFog, t);

            if (!enableDayNight || isMissionMode)
            {
                if (directionalLight) directionalLight.color = currentSeasonSunColor;
                RenderSettings.fogColor = currentSeasonFogColor;
            }

            yield return null;
        }

        currentSeasonSunColor = targetSun;
        currentSeasonFogColor = targetFog;

        if (!enableDayNight || isMissionMode)
        {
            if (directionalLight) directionalLight.color = currentSeasonSunColor;
            RenderSettings.fogColor = currentSeasonFogColor;
        }
    }

    private IEnumerator ShowPropsDelayed(GameObject propsObject, float delayTime)
    {
        yield return new WaitForSeconds(delayTime);
        if (propsObject != null) propsObject.SetActive(true);
    }

    private void SaveProgress()
    {
        PlayerPrefs.SetInt("SavedSeason", (int)currentSeason);
        PlayerPrefs.SetFloat("SavedTimer", currentSeasonTimer);
        PlayerPrefs.SetFloat("SavedTimeOfDay", timeOfDay);
        PlayerPrefs.Save();
    }

    private void LoadProgress()
    {
        if (PlayerPrefs.HasKey("SavedSeason"))
        {
            currentSeason = (Season)PlayerPrefs.GetInt("SavedSeason");
            currentSeasonTimer = PlayerPrefs.GetFloat("SavedTimer");
            timeOfDay = PlayerPrefs.GetFloat("SavedTimeOfDay", 0.4f);
        }
    }

    private void OnApplicationQuit()
    {
        SaveProgress();
        if (globalMaterial != null && summerTexture != null) globalMaterial.SetTexture("_BaseMap", summerTexture);
    }

    private void OnDestroy()
    {
        SaveProgress();
        if (globalMaterial != null && summerTexture != null) globalMaterial.SetTexture("_BaseMap", summerTexture);
    }

    public void LockSeasonForMission(int biomeIndex)
    {
        isMissionMode = true;
        enableDayNight = false;
        isRaining = false;

        if (biomeIndex == 0) ForceSeason(Season.Summer);
        else if (biomeIndex == 1) ForceSeason(Season.EarlyAutumn);
        else if (biomeIndex == 2) ForceSeason(Season.Winter);

        if (directionalLight != null)
        {
            directionalLight.intensity = defaultSunIntensity;
            directionalLight.transform.localRotation = Quaternion.Euler(50f, 170f, 0f);
        }
    }

    // The texture the current season painted, remembered for latecomers.
    private Texture2D currentSeasonTexture;

    // ==== SCENERY THAT IS NOT PART OF THE CAMP STILL LIVES IN THE YEAR ====
    //
    // The pause location is a self-contained little vista with its own terrain
    // and its own trees, and it was outside the season system entirely: high
    // summer in the middle of a snowbound camp. Its foliage goes through
    // RegisterDynamicFoliage like any other late arrival; its terrain needs
    // this, because the seasonal ground texture is pushed into one shared
    // material and a terrain with a material of its own never hears about it.
    //
    // Safe to call repeatedly - a terrain already known is skipped, and the
    // material write is idempotent.
    public void RegisterDynamicTerrain(Terrain terrain)
    {
        if (terrain == null) return;
        if (!cachedTerrains.Contains(terrain)) cachedTerrains.Add(terrain);

        if (currentSeasonTexture != null)
        {
            Material m = terrain.materialTemplate;
            if (m != null && m != globalMaterial && m.HasProperty("_BaseMap"))
                m.SetTexture("_BaseMap", currentSeasonTexture);
        }

        UpdateTerrainTrees(currentSeason);
    }

    public void RegisterDynamicFoliage(Transform root)
    {
        if (root == null) return;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        bool needsUpdate = false;

        foreach (Renderer rend in renderers)
        {
            if (rend is ParticleSystemRenderer) continue;
            if (IsVFX(rend.gameObject.name)) continue;

            if (AddFoliage(rend)) needsUpdate = true;
        }

        // Якщо додали нові дерева, одразу перефарбовуємо їх під поточний сезон
        if (needsUpdate)
        {
            UpdateFoliageMaterials(currentSeason);
        }
    }

    private void UpdateTerrainTrees(Season season)
    {
        // Визначаємо номер сезону або індекс матеріалу для передачі в шейдер
        // 0 = Summer, 1 = Autumn, 2 = Winter
        int seasonIndex = 0;
        if (season == Season.Autumn || season == Season.EarlyAutumn || season == Season.LateAutumn) seasonIndex = 1;
        else if (season == Season.Winter) seasonIndex = 2;

        // Передаємо значення в шейдери (всі матеріали дерев на терейні побачать це значення)
        Shader.SetGlobalFloat("_SeasonIndex", seasonIndex);

        // Якщо ви хочете передавати конкретний колір для маскування
        Color seasonColor = Color.white;
        if (seasonIndex == 1) seasonColor = new Color(0.8f, 0.4f, 0.1f); // Осінь
        if (seasonIndex == 2) seasonColor = new Color(0.9f, 0.9f, 1.0f); // Зима
        Shader.SetGlobalColor("_SeasonColor", seasonColor);
    }
}