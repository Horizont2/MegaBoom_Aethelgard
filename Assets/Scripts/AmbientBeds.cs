using UnityEngine;
using UnityEngine.SceneManagement;

// A continuous bed of sound under the camp and the wild regions, day and night.
//
// ==== WHY ====
//
// Between music cues and the occasional one-shot (a crow, a gust) the world was
// silent. A place sounds alive because of what is ALWAYS there — birds and
// distant work in the camp by day, crickets by night, the forest in the
// regions. This plays that bed as a loop and crossfades day into night with the
// game's own clock, so dusk is heard as well as seen.
//
// Four slots in the AudioManager (Ambient Camp Day / Night, Ambient Region Day
// / Night). Put a looping sound in any of them (tick Loop for plain files) and
// it plays; empty slots are simply skipped. Volume follows the Ambient slider.
//
// Installs itself in the camp, the regions and Level 1; nothing to wire.
public class AmbientBeds : MonoBehaviour
{
    [Tooltip("Seconds for the bed to fade in on arrival.")]
    public float fadeInSeconds = 3f;
    [Tooltip("How fast day and night beds trade places as the light changes.")]
    public float crossfadeSpeed = 0.5f;

    private string _dayId, _nightId;
    private int _day = -1, _night = -1;
    private float _dayVol, _nightVol, _arrival;
    private DayNightCycle _regionClock;
    private SmartSeasonManager _campClock;
    private Transform _ear;
    private bool _waitForWorld;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Hook()
    {
        SceneManager.sceneLoaded += (s, _) => Install(s.name);
        Install(SceneManager.GetActiveScene().name);
    }

    private static void Install(string scene)
    {
        if (FindFirstObjectByType<AmbientBeds>() != null) return;
        string day, night;
        switch (scene)
        {
            case "CampScene": day = AudioID.Ambient_CampDay; night = AudioID.Ambient_CampNight; break;
            case "GameScene":
            case "Lvl_1": day = AudioID.Ambient_RegionDay; night = AudioID.Ambient_RegionNight; break;
            default: return;
        }
        var beds = new GameObject("[AmbientBeds]").AddComponent<AmbientBeds>();
        beds._dayId = day;
        beds._nightId = night;
        beds._waitForWorld = scene == "GameScene";
    }

    private void Start()
    {
        _regionClock = FindFirstObjectByType<DayNightCycle>();
        _campClock = SmartSeasonManager.Instance != null ? SmartSeasonManager.Instance : FindFirstObjectByType<SmartSeasonManager>();
        _arrival = Time.time;
    }

    // 0 = night, 1 = full day; sunrise 06:00, sunset 18:00 on both clocks.
    private float Daylight()
    {
        float t;
        if (_regionClock != null) t = _regionClock.timeOfDay / 24f;
        else if (_campClock != null) t = _campClock.timeOfDay;
        else return 1f;
        float s = Mathf.Sin((t - 0.25f) * Mathf.PI * 2f);
        return Mathf.Clamp01(s * 2.5f + 0.5f);
    }

    private void Update()
    {
        var am = AudioManager.Instance;
        if (am == null) return;

        if (_ear == null)
        {
            var cam = Camera.main;
            if (cam == null) return;
            _ear = cam.transform;
        }

        // A region decides between birds and snow once the generator has said
        // which kind it is; until then it is behind the loading screen anyway.
        if (_waitForWorld)
        {
            if (!WorldGenerator.IsGenerationDone) return;
            _waitForWorld = false;
            _arrival = Time.time;
            if (WorldGenerator.RegionIsWinter && am.HasEvent(AudioID.Ambient_RegionWinter))
            {
                _dayId = AudioID.Ambient_RegionWinter;   // one bed round the clock
                _nightId = null;
            }
        }

        // Start each bed once its slot has a sound; an empty slot is skipped.
        if (_day < 0 && am.HasEvent(_dayId)) _day = am.PlayLoopingBed(_dayId, _ear);
        if (_night < 0 && am.HasEvent(_nightId)) _night = am.PlayLoopingBed(_nightId, _ear);
        if (_day < 0 && _night < 0) return;

        float arrive = Mathf.Clamp01((Time.time - _arrival) / Mathf.Max(0.1f, fadeInSeconds));
        float d = Daylight();
        float k = 1f - Mathf.Exp(-crossfadeSpeed * Time.deltaTime * 4f);
        // With only one of the two filled, that one plays around the clock.
        float dayTarget = _night < 0 ? 1f : d;
        float nightTarget = _day < 0 ? 1f : 1f - d;
        _dayVol = Mathf.Lerp(_dayVol, dayTarget * arrive, k);
        _nightVol = Mathf.Lerp(_nightVol, nightTarget * arrive, k);
        am.SetLoopVolume(_day, _dayVol);
        am.SetLoopVolume(_night, _nightVol);
    }

    private void OnDestroy()
    {
        var am = AudioManager.Instance;
        if (am == null) return;
        am.StopLoopingSFX(_day, 1f);
        am.StopLoopingSFX(_night, 1f);
    }
}
