using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

// Runs the tutorial cards: the catalogue of steps, the queue, and watching
// for the player to do what a step asks. See Tutor for the why.
public sealed class TutorDirector : MonoBehaviour
{
    private enum Kind { Action, Info }

    private sealed class Step
    {
        public Kind kind;
        public Tutor.Key[] keys;
        public string text;             // localisation key; null = use the call site's text
        public Func<Probe, bool> done;  // action steps only
        public float timeout = 25f;
        public string next;             // a step to run straight after this one
    }

    // What the player has done since the current step went up.
    public sealed class Probe
    {
        public Vector3 startPos;
        public float moved;
        public int lmbPresses, rmbPresses;
        public bool dashed, aimed, thrown, shift, keyE, keyF, keyQ, totemStarted;
        public float elapsed;
    }

    private static readonly Dictionary<string, Step> s_steps = new Dictionary<string, Step>
    {
        // ---- controls: done when done ----
        ["Move"]            = Act("TUT_MOVE", p => p.moved >= 4f, 30f, "Dash", Tutor.Key.W, Tutor.Key.A, Tutor.Key.S, Tutor.Key.D),
        ["Dash"]            = Act("TUT_DASH", p => p.dashed, 25f, null, Tutor.Key.Shift),
        ["Attack"]          = Act("TUT_ATTACK", p => p.lmbPresses >= 3, 25f, null, Tutor.Key.LMB),
        ["Grenade"]         = Act("TUT_GRENADE", p => p.thrown, 30f, null, Tutor.Key.RMB),
        ["Block"]           = Act("TUT_BLOCK", p => p.keyQ, 12f, null, Tutor.Key.Q),
        ["PerfectDodge"]    = Act("TUT_PERFECT_DODGE", p => p.shift, 7f, null, Tutor.Key.Shift),
        ["CombatTelegraph"] = Act("TUT_TELEGRAPH", p => p.shift, 7f, null, Tutor.Key.Shift),
        ["Totem"]           = Act("TUT_TOTEM", p => p.totemStarted || p.keyF, 30f, null, Tutor.Key.F),
        ["GloryKill"]       = Act("TUT_GLORY_KILL", p => p.keyF, 9f, null, Tutor.Key.F),
        ["REGION_TREASURE"] = Act("TUT_TREASURE", p => p.keyE && p.elapsed > 1f, 14f, null, Tutor.Key.E),

        // The first level teaches the same things in its own words.
        ["LVL1_MOVE"]       = Act("TUT_MOVE", p => p.moved >= 4f, 30f, null, Tutor.Key.W, Tutor.Key.A, Tutor.Key.S, Tutor.Key.D),
        ["LVL1_GATHER"]     = Act("TUT_GATHER", p => p.lmbPresses >= 2, 30f, null, Tutor.Key.LMB),
        ["LVL1_COMBAT"]     = Act("TUT_FIGHT_BACK", p => p.lmbPresses >= 2, 15f, null, Tutor.Key.LMB),
        ["LVL1_FLEE"]       = Act("TUT_FLEE", p => p.dashed, 15f, null, Tutor.Key.Shift),

        // ---- one line, then gone ----
        ["CampOverview"]         = Info("TUT_CAMP", Tutor.Key.F),
        ["BarracksHire"]         = Info("TUT_BARRACKS", Tutor.Key.F),
        ["BarracksUnlocked"]     = Info("TUT_BARRACKS", Tutor.Key.F),
        ["Map"]                  = Info("TUT_MAP", Tutor.Key.Drag, Tutor.Key.Wheel),
        ["LevelUp"]              = Info("TUT_LEVELUP", Tutor.Key.LMB),
        ["Shop"]                 = Info("TUT_SHOP"),
        ["PreBattlePanel"]       = Info("TUT_PREBATTLE"),
        ["XpPickup"]             = Info("TUT_XP"),
        ["DiamondPickup"]        = Info("TUT_DIAMONDS"),
        ["Stack"]                = Info("TUT_STACK"),
        ["PurifyWave"]           = Info("TUT_PURIFY_WAVE"),
        ["CorruptionAnchors"]    = Info("TUT_ANCHORS"),
        ["RoadsideAltar"]        = Info("TUT_ALTAR"),
        ["EncounterCleared"]     = Info("TUT_ENCOUNTER"),
        ["RegionAlarm"]          = Info("TUT_ALARM"),
        ["FirstRegionConquered"] = Info("TUT_FIRST_REGION"),
        ["StorageVaultInspect"]  = Info("TUT_VAULT"),
        ["HunterCabinInspect"]   = Info("TUT_HUNTER"),
        ["LumberjackInspect"]    = Info("TUT_LUMBER"),
        ["ForgeInspect"]         = Info("TUT_FORGE"),
        ["REGION_NIGHT_HUNT"]    = Info("TUT_NIGHT_HUNT"),
        ["REGION_MERCHANT"]      = Info("TUT_MERCHANT"),
        // The call site picks won or lost.
        ["MercCampaignReturned"] = Info(null),
    };

    private static Step Act(string text, Func<Probe, bool> done, float timeout, string next, params Tutor.Key[] keys)
        => new Step { kind = Kind.Action, text = text, done = done, timeout = timeout, next = next, keys = keys };

    private static Step Info(string text, params Tutor.Key[] keys)
        => new Step { kind = Kind.Info, text = text, keys = keys, timeout = 6f };

    public static bool Handles(string key) => !string.IsNullOrEmpty(key) && s_steps.ContainsKey(key);

    private static TutorDirector s_inst;

    public static TutorDirector Ensure()
    {
        if (s_inst != null) return s_inst;
        var go = new GameObject("[Tutor]");
        DontDestroyOnLoad(go);
        s_inst = go.AddComponent<TutorDirector>();
        return s_inst;
    }

    private readonly Queue<(string key, string fallback)> _queue = new Queue<(string, string)>();
    private Step _step;
    private float _until;
    private readonly Probe _p = new Probe();
    private bool _wasAiming;
    private float _gapUntil;

    public void Enqueue(string key, string fallback)
    {
        foreach (var q in _queue) if (q.key == key) return;
        _queue.Enqueue((key, fallback));
    }

    private void Update()
    {
        if (_step != null) { Track(); return; }
        if (_queue.Count == 0 || Time.unscaledTime < _gapUntil) return;
        var (key, fallback) = _queue.Dequeue();
        Begin(key, fallback);
    }

    private void Begin(string key, string fallback)
    {
        var card = TutorCardUI.Get();
        if (card == null || !s_steps.TryGetValue(key, out var step)) return;

        string text = !string.IsNullOrEmpty(step.text)
            ? LocalizationManager.Tr(step.text)
            : LocalizationManager.Tr(fallback ?? "");
        card.Show(SpritesFor(card, step.keys), text, ClipFor(key), step.kind == Kind.Action);

        _step = step;
        ResetProbe();
        float life = step.kind == Kind.Info
            ? Mathf.Clamp(4.5f + text.Length * 0.03f, 4.5f, 8f)
            : step.timeout;
        _until = Time.unscaledTime + life;
        _currentKey = key;
    }

    private string _currentKey;

    private void Track()
    {
        var card = TutorCardUI.Get();
        Sample();
        bool finished = _step.kind == Kind.Action && _step.done != null && _step.done(_p);
        // Above the map, which sits at 9998, so also above the death screen:
        // a step does not outlive the player.
        var who = RegionEventSites.Player;
        bool expired = Time.unscaledTime >= _until || (who != null && who.IsDead);
        if (!finished && !expired) return;

        string next = finished ? _step.next : null;
        if (card != null)
        {
            if (finished) card.Complete();
            else card.Hide();
        }
        _step = null;
        _gapUntil = Time.unscaledTime + (finished ? 1.6f : 0.6f);
        // A chained step is part of the same lesson and was never shown on
        // its own, so it does not go through the once-only gate again.
        if (!string.IsNullOrEmpty(next)) _queue.Enqueue((next, null));
    }

    private void ResetProbe()
    {
        var pc = RegionEventSites.Player;
        _p.startPos = pc != null ? pc.transform.position : Vector3.zero;
        _p.moved = 0f; _p.lmbPresses = 0; _p.rmbPresses = 0; _p.elapsed = 0f;
        _p.dashed = _p.aimed = _p.thrown = _p.shift = _p.keyE = _p.keyF = _p.keyQ = _p.totemStarted = false;
        _wasAiming = pc != null && pc.IsAimingGrenade;
    }

    private void Sample()
    {
        _p.elapsed += Time.unscaledDeltaTime;
        var pc = RegionEventSites.Player;
        if (pc != null)
        {
            Vector3 d = pc.transform.position - _p.startPos; d.y = 0f;
            _p.moved = Mathf.Max(_p.moved, d.magnitude);
            if (pc.IsDashing) _p.dashed = true;
            bool aiming = pc.IsAimingGrenade;
            if (aiming) _p.aimed = true;
            if (_wasAiming && !aiming && _p.aimed) _p.thrown = true;
            _wasAiming = aiming;
        }
        if (Input.GetMouseButtonDown(0)) _p.lmbPresses++;
        if (Input.GetMouseButtonDown(1)) _p.rmbPresses++;
        if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift)) _p.shift = true;
        if (Input.GetKeyDown(KeyCode.E)) _p.keyE = true;
        if (Input.GetKeyDown(KeyCode.F)) _p.keyF = true;
        if (Input.GetKeyDown(KeyCode.Q)) _p.keyQ = true;
        if (!_p.totemStarted && _currentKey == "Totem")
            foreach (var t in UnityEngine.Object.FindObjectsByType<RegionTotem>(FindObjectsSortMode.None))
                if (t != null && !t.isStandalone && t.isActivated) { _p.totemStarted = true; break; }
    }

    private static Sprite[] SpritesFor(TutorCardUI card, Tutor.Key[] keys)
    {
        if (keys == null || keys.Length == 0) return null;
        var list = new List<Sprite>(keys.Length);
        foreach (var k in keys)
        {
            var s = card.SpriteFor(k);
            if (s != null) list.Add(s);
        }
        return list.ToArray();
    }

    private static VideoClip ClipFor(string key)
    {
        var lib = TutorialHints.Instance != null ? TutorialHints.Instance.library : null;
        var data = lib != null ? lib.FindByKey(key) : null;
        return data != null ? data.videoClip : null;
    }
}
