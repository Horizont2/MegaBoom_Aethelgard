using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Plain audio files in any sound slot — no FMOD Studio round trip needed.
//
// ==== WHY ====
//
// Every slot in the AudioManager took only an FMOD event. Adding one sound
// meant opening FMOD Studio, making an event, routing it, building the banks,
// importing them and only then picking it in the inspector — so most slots
// stayed empty and most of the game stayed silent.
//
// Now each slot also has a Clips list. Drop .wav / .ogg / .mp3 files on it and
// that is the sound: several files = a random one each time, with a little
// pitch variation so repeats do not sound copied. FMOD still wins when a slot
// has both, so nothing that works today changes.
//
// Clips follow the same volume sliders as FMOD (Master and the slot's own
// group: Music, Sound FX, UI, Ambient, Voice — picked from the sound's id),
// the same focus-loss fade, and the same rules: loops stop on scene change,
// music crossfades, one-shots in the world are positioned in 3D.
public partial class AudioManager
{
    private const int ClipPoolSize = 24;

    private readonly List<AudioSource> _clipPool = new List<AudioSource>();
    private readonly Dictionary<AudioSource, string> _clipKey = new Dictionary<AudioSource, string>();
    private readonly Dictionary<AudioSource, float> _clipBaseVol = new Dictionary<AudioSource, float>();
    private readonly Dictionary<AudioSource, Transform> _clipFollow = new Dictionary<AudioSource, Transform>();
    private readonly Dictionary<int, AudioSource> _clipLoops = new Dictionary<int, AudioSource>();
    private readonly Dictionary<string, AudioSource> _clipBeds = new Dictionary<string, AudioSource>();
    private readonly Dictionary<AudioSource, Coroutine> _clipFades = new Dictionary<AudioSource, Coroutine>();

    private bool _clipVolumesLoaded;
    private float _sfxUserVol = 0.9f, _uiUserVol = 0.7f, _ambientUserVol = 0.75f, _voiceUserVol = 1f;

    private void EnsureClipVolumes()
    {
        if (_clipVolumesLoaded) return;
        _clipVolumesLoaded = true;
        masterUserVol = PlayerPrefs.GetFloat("Settings_MasterVol", 80f) / 100f;
        musicUserVol = PlayerPrefs.GetFloat("Settings_MusicVol", 65f) / 100f;
        _sfxUserVol = PlayerPrefs.GetFloat("Settings_SFXVol", 90f) / 100f;
        _uiUserVol = PlayerPrefs.GetFloat("Settings_UIVol", 70f) / 100f;
        _ambientUserVol = PlayerPrefs.GetFloat("Settings_AmbientVol", 75f) / 100f;
        _voiceUserVol = PlayerPrefs.GetFloat("Settings_VoiceVol", 100f) / 100f;
    }

    // Which slider a sound answers to, read from its id ("UI/Click" is UI).
    private float CategoryVolume(string key)
    {
        EnsureClipVolumes();
        if (string.IsNullOrEmpty(key)) return _sfxUserVol;
        if (key.StartsWith("UI/")) return _uiUserVol;
        if (key.StartsWith("Music/")) return musicUserVol * musicDuckMultiplier;
        if (key.StartsWith("AMB/") || key.StartsWith("Ambient/")) return _ambientUserVol;
        if (key.StartsWith("Voice/") || key.StartsWith("Dialogue/")) return _voiceUserVol;
        return _sfxUserVol;
    }

    private float ClipVolume(string key, SoundGroup g)
    {
        return Mathf.Clamp01(masterUserVol * masterFadeMultiplier) * CategoryVolume(key) * (g != null ? g.EffectiveVolume : 1f);
    }

    private AudioSource NewSource(string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.dopplerLevel = 0f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.minDistance = 3f;
        src.maxDistance = 60f;
        return src;
    }

    private AudioSource FreeSource()
    {
        foreach (var s in _clipPool)
            if (s != null && !s.isPlaying && !_clipLoops.ContainsValue(s) && !_clipBeds.ContainsValue(s)) return s;
        if (_clipPool.Count < ClipPoolSize)
        {
            var s = NewSource("ClipVoice" + _clipPool.Count);
            _clipPool.Add(s);
            return s;
        }
        // Every voice busy: steal the one closest to finishing.
        AudioSource best = null; float left = float.MaxValue;
        foreach (var s in _clipPool)
        {
            if (s == null || s.loop || s.clip == null) continue;
            float r = s.clip.length - s.time;
            if (r < left) { left = r; best = s; }
        }
        return best;
    }

    // Plays one clip from the group. position null = 2D (UI, music-like beds).
    private AudioSource PlayClip(string key, SoundGroup g, Vector3? position, Transform follow, bool loop, float level = 1f)
    {
        if (g == null) return null;
        AudioClip clip = g.PickClip();
        if (clip == null) return null;
        AudioSource src = FreeSource();
        if (src == null) return null;

        bool spatial = position.HasValue || follow != null;
        src.transform.position = follow != null ? follow.position : (position ?? transform.position);
        src.spatialBlend = spatial ? 1f : 0f;
        src.clip = clip;
        src.loop = loop;
        // A bed is one recording that must meet its own beginning: no pitch roll.
        src.pitch = loop && !spatial ? 1f : g.RandomPitch();
        CancelFade(src);
        _clipKey[src] = key;
        _clipBaseVol[src] = level;
        if (follow != null) _clipFollow[src] = follow; else _clipFollow.Remove(src);
        src.volume = ClipVolume(key, g) * level;
        src.Play();
        return src;
    }

    private int StartClipLoop(string key, SoundGroup g, Vector3 position, Transform follow)
    {
        var src = PlayClip(key, g, position, follow, loop: true);
        if (src == null) return -1;
        int id = nextLoopId++;
        _clipLoops[id] = src;
        return id;
    }

    // An ambience bed heard from everywhere, starting silent so the caller can
    // fade it in. PlayLoopingSFX3D pinned to the camera was the way to do this
    // with FMOD, where the event decides its own width; a plain stereo file
    // played in 3D at zero distance collapses to the middle, so files go out 2D.
    public int PlayLoopingBed(string soundName, Transform ear)
    {
        if (sfxDictionary != null && sfxDictionary.TryGetValue(soundName, out SoundGroup g) && g != null && !g.HasFmod && g.HasClips)
        {
            var src = PlayClip(soundName, g, null, null, loop: true, level: 0f);
            if (src == null) return -1;
            int id = nextLoopId++;
            _clipLoops[id] = src;
            return id;
        }
        return PlayLoopingSFX3D(soundName, ear);
    }

    private void StartClipBed(string key, SoundGroup g)
    {
        if (_clipBeds.TryGetValue(key, out var existing) && existing != null && existing.isPlaying) return;
        var src = PlayClip(key, g, null, null, loop: true);
        if (src != null) _clipBeds[key] = src;
    }

    private bool StopClipLoop(int handle, float fade)
    {
        if (!_clipLoops.TryGetValue(handle, out var src)) return false;
        _clipLoops.Remove(handle);
        FadeOutSource(src, fade);
        return true;
    }

    private bool StopClipBed(string key, float fade)
    {
        if (!_clipBeds.TryGetValue(key, out var src)) return false;
        _clipBeds.Remove(key);
        FadeOutSource(src, fade);
        return true;
    }

    private void StopAllClipLoops()
    {
        foreach (var kv in _clipLoops) if (kv.Value != null) kv.Value.Stop();
        foreach (var kv in _clipBeds) if (kv.Value != null) kv.Value.Stop();
        _clipLoops.Clear();
        _clipBeds.Clear();
        foreach (var s in _clipPool) if (s != null && s.loop) { CancelFade(s); s.Stop(); s.loop = false; }
    }

    // ==== A FADE BELONGS TO THE SOUND IT WAS STARTED FOR ====
    //
    // Leaving a scene starts a one-second fade on its beds and then stops every
    // loop outright. The sources go back to the pool at once, but the fades were
    // left running: the next scene's bed took one of those sources, was faded
    // out by the old scene's fade and stopped a second into the camp. Whoever
    // stops or reuses a source ends its fade first.
    private void CancelFade(AudioSource src)
    {
        if (src == null || !_clipFades.TryGetValue(src, out var c)) return;
        if (c != null) StopCoroutine(c);
        _clipFades.Remove(src);
    }

    private void FadeOutSource(AudioSource src, float fade)
    {
        if (src == null) return;
        CancelFade(src);
        if (fade <= 0f || !isActiveAndEnabled) { src.Stop(); return; }
        _clipFades[src] = StartCoroutine(FadeSourceRoutine(src, fade));
    }

    private IEnumerator FadeSourceRoutine(AudioSource src, float fade)
    {
        float start = _clipBaseVol.TryGetValue(src, out float b) ? b : 1f;
        for (float t = 0f; t < fade && src != null; t += Time.unscaledDeltaTime)
        {
            float k = 1f - t / fade;
            _clipBaseVol[src] = start * k * k;
            yield return null;
        }
        if (src != null) { src.Stop(); src.loop = false; _clipBaseVol[src] = 1f; _clipFades.Remove(src); }
    }

    // Volume of a running loop, 0..1 on top of the sliders — for crossfading
    // ambience beds. Works for FMOD loops and clip loops alike.
    public void SetLoopVolume(int handle, float volume01)
    {
        if (handle < 0) return;
        if (_clipLoops.TryGetValue(handle, out var src) && src != null) { _clipBaseVol[src] = Mathf.Clamp01(volume01); return; }   // applied by TickClips
        if (loopedInstances.TryGetValue(handle, out var inst) && inst.isValid()) inst.setVolume(Mathf.Clamp01(volume01));
    }

    // Keeps clip volumes on the sliders (and the focus fade) and moving sources
    // on what they are attached to.
    private void TickClips()
    {
        TickClipMusic();
        foreach (var src in _clipPool)
        {
            if (src == null || !src.isPlaying) continue;
            if (_clipFollow.TryGetValue(src, out var f))
            {
                if (f != null) src.transform.position = f.position;
            }
            string key = _clipKey.TryGetValue(src, out var k) ? k : null;
            SoundGroup g = key != null && sfxDictionary != null && sfxDictionary.TryGetValue(key, out var sg) ? sg : null;
            float b = _clipBaseVol.TryGetValue(src, out float bv) ? bv : 1f;
            src.volume = ClipVolume(key, g) * b;
        }
    }

    // ---- music from clips ----
    //
    // Three voices, each always moving towards its own target level. The first
    // version crossfaded in a coroutine that was stopped whenever the track
    // changed again, and a track caught halfway down stayed there, playing under
    // everything that followed. Now that regions change track with every fight
    // that would happen in the first minute. Nothing here can be interrupted:
    // a voice nobody wants any more simply finishes going down.
    private class MusicVoice
    {
        public AudioSource src;
        public string key;
        public SoundGroup group;
        public float level, target, rate = 1f;
    }

    private readonly List<MusicVoice> _musicVoices = new List<MusicVoice>();
    private MusicVoice _musicNow;

    // Where a region's calm track had got to when the fighting broke in, so it
    // picks up there instead of starting its first bar again after every skirmish.
    private readonly Dictionary<string, float> _musicPlace = new Dictionary<string, float>();
    private static bool KeepsPlace(string key) => key == AudioID.Music_Explore || key == AudioID.Music_Winter;

    private bool ClipMusicPlaying => _musicNow != null && _musicNow.src != null && _musicNow.src.isPlaying;

    private void PlayClipMusic(string key, SoundGroup g, float fade = 1.5f)
    {
        AudioClip clip = g.PickClip();
        if (clip == null) return;
        while (_musicVoices.Count < 3) _musicVoices.Add(new MusicVoice { src = NewSource("ClipMusic" + _musicVoices.Count) });

        MusicVoice v = null;
        foreach (var c in _musicVoices)
            if (c != _musicNow && (v == null || c.level < v.level)) v = c;
        if (_musicNow != null) { _musicNow.target = 0f; _musicNow.rate = 1f / Mathf.Max(0.05f, fade); }
        LeaveVoice(v);

        v.key = key; v.group = g; v.level = 0f; v.target = 1f; v.rate = 1f / Mathf.Max(0.05f, fade);
        v.src.spatialBlend = 0f;
        v.src.loop = key != AudioID.Music_Ending;
        v.src.clip = clip;
        v.src.pitch = 1f;
        v.src.volume = 0f;
        v.src.Play();
        if (KeepsPlace(key) && _musicPlace.TryGetValue(key, out float at) && at < clip.length - 1f) v.src.time = at;
        _musicNow = v;
    }

    private void LeaveVoice(MusicVoice v)
    {
        if (v == null || v.src == null || !v.src.isPlaying) return;
        if (KeepsPlace(v.key)) _musicPlace[v.key] = v.src.time;
        v.src.Stop();
        v.level = 0f;
    }

    private void StopClipMusic(float fade)
    {
        if (_musicNow == null) return;
        _musicNow.target = 0f;
        _musicNow.rate = 1f / Mathf.Max(0.05f, fade);
        _musicNow = null;
    }

    private void TickClipMusic()
    {
        if (_musicVoices.Count == 0) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);   // a loading hitch must not swallow a fade
        float vol = MusicClipVolume();
        foreach (var v in _musicVoices)
        {
            if (v.src == null || !v.src.isPlaying) continue;
            v.level = Mathf.MoveTowards(v.level, v.target, v.rate * dt);
            if (v.level <= 0f && v.target <= 0f) { LeaveVoice(v); continue; }
            v.src.volume = vol * (v.group != null ? v.group.EffectiveVolume : 1f) * Mathf.Sin(v.level * Mathf.PI * 0.5f);
        }
    }

    private float MusicClipVolume()
    {
        EnsureClipVolumes();
        return Mathf.Clamp01(masterUserVol * masterFadeMultiplier) * musicUserVol * musicDuckMultiplier * Mathf.Clamp01(_musicInstanceDuck);
    }
}
