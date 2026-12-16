#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// ==== THE STORE-SHOT DIRECTOR ====
//
// Tools > Hollow Siege > Store Shots. The menu walks a queue of sessions
// (StoreShotPlan): for each one it writes the save state that scene needs,
// opens the scene and enters Play Mode. This object is created on the first
// frame of that Play Mode, waits for the world, stages each shot of the
// session (StoreShotDirector.Shots.cs) and captures it, then leaves Play Mode
// so the menu can start the next session.
//
// Every still is written with the interface (NAME.png) and without
// (NAME_clean.png) at 1920x1080; every clip is an H.264 loop at 1170x658,
// 30 fps, for the store's About section.
//
// This file is the machinery: boot, the world, the lens, the sky, the hero
// and the enemies. Nothing here runs unless a store-shot session is pending,
// and none of it exists in a build.
public partial class StoreShotDirector : MonoBehaviour
{
    private StoreShotPlan.Session _session;
    private int _mode;                      // 0 everything, 1 stills only, 2 clips only
    private Camera _cam;
    private string _logPath;

    private bool WantStills => _mode != 2;
    private bool WantClips => _mode != 1;

    // ================================================================ boot

    // Set from the generator's own completion event, which is subscribed to in
    // Boot — before the generator has run a line, so the finish cannot be
    // missed whatever order the scene's Start calls happen in.
    private static bool s_worldReady;

    // ==== THE REGION HAS TO BE PICKED HERE ====
    //
    // WorldGenerator.Start reads the pending region and starts generating at
    // once. This callback runs after every Awake and before the first Start,
    // which is the last moment the choice can still be read.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        string id = UnityEditor.SessionState.GetString(StoreShotPlan.SessionKey, string.Empty);
        if (string.IsNullOrEmpty(id)) return;
        // Consumed on read: a later Play press is an ordinary playtest.
        UnityEditor.SessionState.EraseString(StoreShotPlan.SessionKey);

        var session = StoreShotPlan.Find(id);
        if (session == null) return;
        if (SceneManager.GetActiveScene().name != session.scene)
        {
            Debug.LogWarning($"[StoreShots] Session '{id}' wants {session.scene}, but {SceneManager.GetActiveScene().name} is open. Skipped.");
            UnityEditor.EditorApplication.isPlaying = false;
            return;
        }

        s_worldReady = false;
        WorldGenerator.OnWorldGenerationComplete -= MarkWorldReady;
        WorldGenerator.OnWorldGenerationComplete += MarkWorldReady;

        if (session.region > 0)
        {
            // A fixed seed: the same run gives the same map, so a shot that
            // came out well comes out well again.
            UnityEngine.Random.InitState(session.seed);
            ForceRegion(session.region);
        }

        var go = new GameObject("[StoreShotDirector]");
        go.hideFlags = HideFlags.DontSave;
        var d = go.AddComponent<StoreShotDirector>();
        d._session = session;
        d._mode = UnityEditor.SessionState.GetInt(StoreShotPlan.ModeKey, 0);
    }

    private static void MarkWorldReady() { s_worldReady = true; }

    private static void ForceRegion(int number)
    {
        RegionData region = StoreShotPlan.LoadRegion(number);
        if (region == null) { Debug.LogWarning($"[StoreShots] Region_{number} was not found."); return; }

        MissionInitializer.PendingMissionRegion = region;
        PlayerPrefs.SetInt("RegionBiomeType", (int)region.regionBiome);
        PlayerPrefs.SetInt("IsRegionMission", 1);
        // The generator asks GameManager first, so one left over from an
        // earlier scene would quietly win.
        if (GameManager.Instance != null) GameManager.Instance.currentRegion = region;
    }

    private void Start() { StartCoroutine(Run()); }

    private IEnumerator Run()
    {
        TrailerLogGuard.Arm();

        string root = UnityEditor.SessionState.GetString(StoreShotPlan.OutKey, string.Empty);
        if (string.IsNullOrEmpty(root))
            root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "StoreShots", "single"));
        Directory.CreateDirectory(root);
        StoreShotCapture.OutputFolder = root;
        _logPath = Path.Combine(root, "_log.txt");
        Log($"--- {_session.id}: {_session.title}");

        yield return WaitForWorld();
        // Locations settle onto their colliders and the hero lands over the
        // next frames; the camp's own Start chain needs a moment too.
        yield return Seconds(2.5f);

        // Nobody else gets to start anything over the pictures.
        if (_session.region > 0) EnemySpawner.IsSpawningBlocked = true;
        LocalizationManager.CurrentLanguage = PlayerPrefs.GetInt("Settings_Language", 0);
        SettingsApplier.ApplyUIScale();
        if (FPSDisplay.Instance != null) FPSDisplay.Instance.UpdateVisibility();

        _cam = Camera.main != null ? Camera.main : PosterFrame.Shooting();
        if (_cam == null) { Log("FAILED  no camera in the scene"); Finish(); yield break; }

        foreach (var shot in ShotsFor(_session.id))
        {
            IEnumerator body = null;
            try { body = shot.Value(); }
            catch (Exception e) { Fail(shot.Key, e); continue; }
            yield return Guarded(shot.Key, body);
            Tidy();
        }

        Finish();
    }

    private void Finish()
    {
        Log($"--- {_session.id} done");
        UnityEditor.SessionState.SetString(StoreShotPlan.DoneKey, _session.id);
        Time.timeScale = 1f;
        UnityEditor.EditorApplication.isPlaying = false;
    }

    private IEnumerator WaitForWorld()
    {
        // One frame first, so the generator's Start has cleared the flag a
        // previous Play left set.
        yield return null;
        if (Object.FindFirstObjectByType<WorldGenerator>() == null) yield break;

        float waited = 0f;
        while (!s_worldReady && !WorldGenerator.IsGenerationDone && waited < 300f)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        Log(s_worldReady || WorldGenerator.IsGenerationDone
            ? $"world ready after {waited:0}s"
            : "the world was still building after 300s — shooting anyway");

        // A region's opening title card and its forced storm come a second
        // after the world; let the card play out before anything is staged.
        yield return Seconds(1.5f);
        float t = 0f;
        while (RegionManager.CinematicActive && t < 20f) { t += Time.unscaledDeltaTime; yield return null; }
    }

    // ================================================================ running shots safely

    // One broken shot must not stop the rest: its steps are run by hand so an
    // exception anywhere is caught, logged, and the next shot starts.
    private IEnumerator Guarded(string title, IEnumerator body)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(body);
        float started = Time.realtimeSinceStartup;
        while (stack.Count > 0)
        {
            if (Time.realtimeSinceStartup - started > 240f) { Fail(title, new TimeoutException("took over 4 minutes")); yield break; }
            IEnumerator top = stack.Peek();
            bool moved;
            object current;
            try { moved = top.MoveNext(); current = moved ? top.Current : null; }
            catch (Exception e) { Fail(title, e); yield break; }
            if (!moved) { stack.Pop(); continue; }
            if (current is IEnumerator nested) stack.Push(nested);
            else yield return current;
        }
        Log("ok      " + title);
    }

    private void Fail(string title, Exception e)
    {
        Log("FAILED  " + title + " — " + e.Message);
        Debug.LogError("[StoreShots] " + title + " failed: " + e);
        StoreShotCapture.ShowInterface();
        Time.timeScale = 1f;
        Time.captureFramerate = 0;
    }

    private void Log(string line)
    {
        Debug.Log("[StoreShots] " + line);
        try { File.AppendAllText(_logPath, DateTime.Now.ToString("HH:mm:ss ") + line + Environment.NewLine); }
        catch (Exception) { }
    }

    /// <summary>Gives a shot that cannot be taken a readable reason in the log instead of a stack trace.</summary>
    private static Exception Skip(string why) => new InvalidOperationException(why);

    // Whatever a shot left behind that the next one should not inherit.
    private void Tidy()
    {
        StoreShotCapture.ShowInterface();
        Time.timeScale = 1f;
        Time.captureFramerate = 0;
        EnemyAI.GlobalFreeze = false;
        ShowHero(true);
        if (DialogueChoices.IsOpen) DialogueChoices.Close();
    }

    // ================================================================ waiting

    private static IEnumerator Seconds(float s)
    {
        float end = Time.realtimeSinceStartup + s;
        while (Time.realtimeSinceStartup < end) yield return null;
    }

    private static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

    private static IEnumerator Until(Func<bool> done, float timeout)
    {
        float end = Time.realtimeSinceStartup + timeout;
        while (!done() && Time.realtimeSinceStartup < end) yield return null;
    }

    // ================================================================ capture shorthands

    private IEnumerator Still(string name, bool withInterface = true, bool clean = true)
    {
        if (!WantStills) yield break;
        // Streaming, LODs, grass and the shader variants this view needs all
        // resolve over the frames after the lens moves.
        yield return Frames(20);
        yield return StoreShotCapture.Still(name, _cam, withInterface, clean);
    }

    private IEnumerator Clip(string name, float seconds, bool withInterface, Action<float> perFrame)
    {
        if (!WantClips) yield break;
        yield return StoreShotCapture.Clip(name, _cam, seconds, withInterface, perFrame);
    }

    // ================================================================ the lens

    // ==== NOTHING ELSE MAY MOVE THIS CAMERA ====
    //
    // CameraFollow rewrites the camera every LateUpdate from the hero's
    // shoulder, so a pose set from a coroutine was thrown away before it was
    // drawn. isCinematicMode is the project's own way of saying the camera is
    // not the game's right now; the pose is also put back from
    // Application.onBeforeRender, which fires after every LateUpdate and right
    // before anything is drawn, so whatever else moves the camera, the shot wins.
    private bool _pinned;
    private Vector3 _pinPos;
    private Quaternion _pinRot;
    private Transform _distanceProxy;

    private void TakeCamera()
    {
        if (_cam == null) return;
        var follow = _cam.GetComponent<CameraFollow>();
        if (follow != null) follow.isCinematicMode = true;
        var collision = _cam.GetComponent<CameraCollision>();
        if (collision != null) collision.isCinematicMode = true;
        // Occlusion fades whatever stands between the lens and the hero; with
        // the lens somewhere else that is an arbitrary set of buildings.
        var occlusion = _cam.GetComponent<CameraOcclusion>();
        if (occlusion != null) occlusion.enabled = false;
        var bob = _cam.GetComponent<CameraBobbing>();
        if (bob != null) bob.enabled = false;

        int minimap = LayerMask.NameToLayer("MinimapOnly");
        if (minimap >= 0) _cam.cullingMask &= ~(1 << minimap);

        // DistanceOptimizer switches the world off around the HERO. Hand it a
        // stand-in that sits at the lens, so a far-off castle is not shot bare.
        if (DistanceOptimizer.Instance != null)
        {
            if (_distanceProxy == null)
            {
                _distanceProxy = new GameObject("[StoreShotDistanceProxy]").transform;
                _distanceProxy.gameObject.hideFlags = HideFlags.DontSave;
            }
            _distanceProxy.position = _cam.transform.position;
            DistanceOptimizer.Instance.player = _distanceProxy;
            // A normal sweep is a few hundred objects a frame; the lens jumps
            // across the region in one step and the list has to catch up now.
            DistanceOptimizer.Instance.checksPerFrame = int.MaxValue;
        }

        Application.onBeforeRender -= Pin;
        Application.onBeforeRender += Pin;
    }

    /// <summary>Hands the camera back to the game (panels and conversations frame themselves).</summary>
    private void ReleaseCamera()
    {
        _pinned = false;
        Application.onBeforeRender -= Pin;
        if (_cam == null) return;
        var follow = _cam.GetComponent<CameraFollow>();
        if (follow != null) { follow.isCinematicMode = false; follow.SnapToTarget(); }
        var collision = _cam.GetComponent<CameraCollision>();
        if (collision != null) collision.isCinematicMode = false;
        // The world switches itself on around the hero again.
        if (DistanceOptimizer.Instance != null && Hero != null) DistanceOptimizer.Instance.player = Hero.transform;
    }

    private void Place(Vector3 pos, Vector3 lookAt, float fov)
    {
        Vector3 dir = lookAt - pos;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
        Place(pos, Quaternion.LookRotation(dir.normalized, Vector3.up), fov);
    }

    private void Place(Vector3 pos, Quaternion rot, float fov)
    {
        if (_cam == null) return;
        _cam.transform.SetPositionAndRotation(pos, rot);
        _cam.fieldOfView = fov;
        _pinPos = pos;
        _pinRot = rot;
        _pinned = true;
        if (_distanceProxy != null) _distanceProxy.position = pos;
    }

    private void Pin()
    {
        if (!_pinned || _cam == null) return;
        _cam.transform.SetPositionAndRotation(_pinPos, _pinRot);
    }

    private void OnDestroy()
    {
        Application.onBeforeRender -= Pin;
        WorldGenerator.OnWorldGenerationComplete -= MarkWorldReady;
        if (_distanceProxy != null) Destroy(_distanceProxy.gameObject);
    }

    // ==== FRAMING ====
    //
    // To make a subject of height h fill a fraction f of the frame at vertical
    // fov t, the lens has to sit h / (2f * tan(t/2)) away. Guessing a distance
    // instead is what puts a camera inside a castle.
    private void FrameBounds(Bounds b, float fill, float fov, float pitch, float yawOffset, float distanceScale = 1f)
    {
        Vector3 pos = FramePosition(b, fill, fov, pitch, yawOffset, distanceScale);
        Place(pos, b.center, fov);
    }

    private static Vector3 FramePosition(Bounds b, float fill, float fov, float pitch, float yawOffset, float distanceScale)
    {
        float height = Mathf.Max(b.size.y, 2f);
        float distance = height / (2f * Mathf.Max(0.05f, fill) * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad));
        distance = Mathf.Max(distance, new Vector2(b.extents.x, b.extents.z).magnitude + 6f) * distanceScale;
        Vector3 back = Quaternion.Euler(0f, yawOffset, 0f) * OpenSide(b);
        Vector3 at = b.center - back * distance + Vector3.up * (distance * Mathf.Tan(pitch * Mathf.Deg2Rad));
        float ground = GroundY(at);
        if (at.y < ground + 2f) at.y = ground + 2f;
        return at;
    }

    // The generator raises a hill under a location and turns it any way it
    // likes, so there is no reliable front. The side the land falls away from
    // furthest is the open valley side and the longest clear sightline.
    private static Vector3 OpenSide(Bounds b)
    {
        if (Terrain.activeTerrain == null) return Vector3.forward;
        float radius = Mathf.Max(8f, new Vector2(b.extents.x, b.extents.z).magnitude);
        float bestDrop = float.NegativeInfinity;
        Vector3 best = Vector3.forward;
        const int Samples = 24;
        for (int i = 0; i < Samples; i++)
        {
            float a = i / (float)Samples * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            float drop = 0f;
            for (int r = 1; r <= 3; r++) drop += b.center.y - TerrainY(b.center + dir * (radius * (1f + r * 0.9f)));
            if (drop > bestDrop) { bestDrop = drop; best = dir; }
        }
        return best;
    }

    /// <summary>
    /// A camera position `dist` away from `target` and `height` above it, at
    /// the first yaw (from `preferredYaw`, swinging both ways) with a clear
    /// line to the target: no tree trunk or wall filling the foreground.
    /// </summary>
    private static Vector3 ClearView(Vector3 target, float dist, float height, float preferredYaw)
    {
        Vector3 best = Orbit(target, dist, height, preferredYaw);
        for (int step = 0; step <= 12; step++)
        {
            float yaw = preferredYaw + (step % 2 == 0 ? 1f : -1f) * ((step + 1) / 2) * 15f;
            Vector3 p = Orbit(target, dist, height, yaw);
            float g = GroundY(p);
            if (p.y < g + 1.2f) p.y = g + 1.2f;
            Vector3 d = p - target;
            if (!Physics.SphereCast(target, 0.35f, d.normalized, out _, d.magnitude - 0.4f, ~0, QueryTriggerInteraction.Ignore))
                return p;
            if (step == 0) best = p;
        }
        return best;
    }

    /// <summary>A point on a circle around `centre`, `height` up, at `deg` degrees (0 = +z).</summary>
    private static Vector3 Orbit(Vector3 centre, float radius, float height, float deg)
    {
        float r = deg * Mathf.Deg2Rad;
        return centre + new Vector3(Mathf.Sin(r) * radius, height, Mathf.Cos(r) * radius);
    }

    private static float YawOf(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

    private static Bounds RendererBounds(Transform t)
    {
        // Inactive renderers count: what is culled right now says nothing
        // about how big the thing is.
        Bounds b = default;
        bool any = false;
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any ? b : new Bounds(t.position, Vector3.one * 6f);
    }

    // ================================================================ ground

    private static float TerrainY(Vector3 p)
    {
        Terrain t = Terrain.activeTerrain;
        return t != null ? t.SampleHeight(p) + t.transform.position.y : GroundY(p);
    }

    private static float GroundY(Vector3 p)
    {
        // Static ground only: not the hero, an enemy or a trigger volume.
        int mask = ~(LayerMask.GetMask("Player", "Enemy", "UI", "Ignore Raycast", "MinimapOnly"));
        if (Physics.Raycast(new Vector3(p.x, p.y + 300f, p.z), Vector3.down, out RaycastHit hit, 800f, mask, QueryTriggerInteraction.Ignore))
            return hit.point.y;
        Terrain t = Terrain.activeTerrain;
        return t != null ? t.SampleHeight(p) + t.transform.position.y : p.y;
    }

    /// <summary>The nearest point the game itself could walk to, or `p` on the ground.</summary>
    private static Vector3 Walkable(Vector3 p, float search = 8f)
    {
        if (NavMesh.SamplePosition(p, out NavMeshHit hit, search, NavMesh.AllAreas)) return hit.position;
        p.y = GroundY(p);
        return p;
    }

    // ================================================================ the sky

    private DayNightCycle Cycle() => Object.FindFirstObjectByType<DayNightCycle>(FindObjectsInactive.Include);

    // ==== THE CLOCK IS HELD, NOT STOPPED ====
    //
    // DayNightCycle.Update is the only code that moves the sun and sets the
    // ambient light, sky and fog for the hour, so switching the component off
    // (which an earlier version of this tool did) left the light of whatever
    // hour the region opened at. It stays on; the day is made a billion
    // seconds long instead.
    private void SetSky(float hour, WeatherState weather)
    {
        var c = Cycle();
        if (c == null) return;
        c.enabled = true;
        c.dayDurationInSeconds = 1e9f;
        c.weatherChangeInterval = 1e9f;
        c.timeOfDay = hour;
        c.weatherTransitionSpeed = 10f;
        c.isWeatherLocked = false;
        c.ForceWeather(weather);
        // Locked, so neither the random roll nor RegionManager's storm on an
        // unconquered region changes it again during the session.
        c.isWeatherLocked = true;
    }

    private void SetHour(float hour)
    {
        var c = Cycle();
        if (c != null) c.timeOfDay = hour;
    }

    // The camp's sky is SmartSeasonManager's: 0..1 with noon at 0.5.
    private void SetCampHour(float hour)
    {
        var s = SmartSeasonManager.Instance;
        if (s == null) return;
        s.enableDayNight = true;
        s.dayDurationMinutes = 1e7f;     // held, but its Update still applies the light every frame
        s.CancelInvoke("UpdateDynamicWeather");
        if (s.isRaining) { s.isRaining = false; s.ApplySeason(s.currentSeason); }
        s.timeOfDay = Mathf.Repeat(hour / 24f, 1f);
    }

    // ================================================================ the hero

    private static PlayerController Hero => PlayerController.LocalInstance;

    private static void Teleport(PlayerController pc, Vector3 pos, Vector3 faceTowards)
    {
        if (pc == null) return;
        var cc = pc.GetComponent<CharacterController>();
        bool was = cc != null && cc.enabled;
        if (cc != null) cc.enabled = false;
        Vector3 face = faceTowards - pos; face.y = 0f;
        pc.transform.SetPositionAndRotation(pos, face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face) : pc.transform.rotation);
        if (cc != null) cc.enabled = was;
        pc.CancelFallVelocity();
    }

    private static void Face(PlayerController pc, Vector3 towards)
    {
        if (pc == null) return;
        Vector3 d = towards - pc.transform.position; d.y = 0f;
        if (d.sqrMagnitude > 0.01f) pc.transform.rotation = Quaternion.LookRotation(d);
    }

    private static void Swing(PlayerController pc, int index)
    {
        if (pc == null) return;
        var anim = pc.GetComponentInChildren<Animator>();
        if (anim == null) return;
        anim.SetInteger("AttackIndex", ((index % 3) + 3) % 3);
        anim.SetTrigger("Attack");
    }

    private bool _heroHidden;
    private readonly List<Renderer> _heroRenderers = new List<Renderer>();

    // A figure standing wherever the generator dropped him is not part of a
    // landscape. His renderers are hidden; his state is left alone.
    private void ShowHero(bool visible)
    {
        if (visible == !_heroHidden) return;
        var pc = Hero;
        if (!visible)
        {
            _heroRenderers.Clear();
            if (pc == null) return;
            foreach (var r in pc.GetComponentsInChildren<Renderer>(true))
                if (r != null && r.enabled) { r.enabled = false; _heroRenderers.Add(r); }
            _heroHidden = true;
        }
        else
        {
            foreach (var r in _heroRenderers) if (r != null) r.enabled = true;
            _heroRenderers.Clear();
            _heroHidden = false;
        }
    }

    // ================================================================ enemies

    private static List<GameObject> EnemyPrefabs()
    {
        var list = new List<GameObject>();
        var spawner = Object.FindFirstObjectByType<EnemySpawner>(FindObjectsInactive.Include);
        if (spawner != null && spawner.enemyPool != null)
            foreach (var e in spawner.enemyPool)
                if (e != null && e.enemyPrefab != null) list.Add(e.enemyPrefab);
        return list;
    }

    private static void ClearEnemies()
    {
        foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
            if (e != null) Destroy(e.gameObject);
        foreach (var b in Object.FindObjectsByType<TutorialBossAI>(FindObjectsSortMode.None))
            if (b != null) Destroy(b.gameObject);
    }

    private static EnemyAI Spawn(GameObject prefab, Vector3 pos, Vector3 lookAt, bool elite, bool rise)
    {
        var ai = RegionEventSites.SpawnEnemy(prefab, Walkable(pos, 4f), lookAt, 1f, elite);
        if (ai == null) return null;
        ai.aggroRange = 40f;
        ai.leashRange = 90f;
        if (rise) ai.PlayRiseFromGround();
        return ai;
    }

    private static int CountAlive()
    {
        int n = 0;
        foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
            if (e != null && !e.IsDead) n++;
        return n;
    }

    // ================================================================ reflection

    // A few things the shots need are private in the game — the merchant's
    // trade, the level-up close, the event director's spawns. Reaching them
    // by name keeps the game code untouched; if a name ever changes, the shot
    // that needs it fails with this message and the others carry on.
    private static object CallPrivate(object target, string method, params object[] args)
    {
        if (target == null) throw Skip("nothing to call " + method + " on");
        var m = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (m == null) throw Skip(target.GetType().Name + "." + method + " no longer exists");
        return m.Invoke(target, args);
    }

    private static T GetPrivate<T>(object target, string field) where T : class
    {
        if (target == null) return null;
        var f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        return f != null ? f.GetValue(target) as T : null;
    }
}
#endif
