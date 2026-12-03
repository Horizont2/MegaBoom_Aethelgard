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
    private AudioSource _clipMusicA, _clipMusicB, _clipMusicCurrent;
    private Coroutine _clipMusicFade;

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
    private AudioSource PlayClip(string key, SoundGroup g, Vector3? position, Transform follow, bool loop)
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
        src.pitch = g.RandomPitch();
        _clipKey[src] = key;
        _clipBaseVol[src] = 1f;
        if (follow != null) _clipFollow[src] = follow; else _clipFollow.Remove(src);
        src.volume = ClipVolume(key, g);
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
        foreach (var s in _clipPool) if (s != null && s.loop) s.Stop();
    }

    private void FadeOutSource(AudioSource src, float fade)
    {
        if (src == null) return;
        if (fade <= 0f || !isActiveAndEnabled) { src.Stop(); return; }
        StartCoroutine(FadeSourceRoutine(src, fade));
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
        if (src != null) { src.Stop(); src.loop = false; _clipBaseVol[src] = 1f; }
    }

    // Volume of a running loop, 0..1 on top of the sliders — for crossfading
    // ambience beds. Works for FMOD loops and clip loops alike.
    public void SetLoopVolume(int handle, float volume01)
    {
        if (handle < 0) return;
        if (_clipLoops.TryGetValue(handle, out var src) && src != null) { _clipBaseVol[src] = Mathf.Clamp01(volume01); return; }
        if (loopedInstances.TryGetValue(handle, out var inst) && inst.isValid()) inst.setVolume(Mathf.Clamp01(volume01));
    }

    // Keeps clip volumes on the sliders (and the focus fade) and moving sources
    // on what they are attached to.
    private void TickClips()
    {
        if (_clipPool.Count == 0 && _clipMusicA == null) return;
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
        ApplyClipMusicVolume();
    }

    // ---- music from clips: two sources, crossfaded ----

    private bool ClipMusicPlaying => _clipMusicCurrent != null && _clipMusicCurrent.isPlaying;

    private void PlayClipMusic(string key, SoundGroup g)
    {
        AudioClip clip = g.PickClip();
        if (clip == null) return;
        if (_clipMusicA == null) { _clipMusicA = NewSource("ClipMusicA"); _clipMusicB = NewSource("ClipMusicB"); }
        AudioSource incoming = _clipMusicCurrent == _clipMusicA ? _clipMusicB : _clipMusicA;
        AudioSource outgoing = _clipMusicCurrent;
        incoming.spatialBlend = 0f;
        incoming.loop = true;
        incoming.clip = clip;
        incoming.pitch = 1f;
        incoming.volume = 0f;
        incoming.Play();
        _clipMusicCurrent = incoming;
        if (_clipMusicFade != null) StopCoroutine(_clipMusicFade);
        _clipMusicFade = StartCoroutine(ClipMusicCrossfade(outgoing, 1.5f));
    }

    private float _clipMusicIn = 1f, _clipMusicOut;

    private IEnumerator ClipMusicCrossfade(AudioSource outgoing, float duration)
    {
        _clipMusicIn = 0f; _clipMusicOut = 1f;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            _clipMusicIn = t / duration;
            _clipMusicOut = 1f - _clipMusicIn;
            if (outgoing != null) outgoing.volume = MusicClipVolume() * _clipMusicOut;
            yield return null;
        }
        _clipMusicIn = 1f;
        if (outgoing != null && outgoing != _clipMusicCurrent) outgoing.Stop();
        _clipMusicFade = null;
    }

    private void StopClipMusic(float fade)
    {
        if (_clipMusicCurrent == null) return;
        var src = _clipMusicCurrent;
        _clipMusicCurrent = null;
        if (_clipMusicFade != null) StopCoroutine(_clipMusicFade);
        _clipMusicFade = StartCoroutine(ClipMusicCrossfade(src, Mathf.Max(0.01f, fade)));
    }

    private float MusicClipVolume()
    {
        EnsureClipVolumes();
        return Mathf.Clamp01(masterUserVol * masterFadeMultiplier) * musicUserVol * musicDuckMultiplier * Mathf.Clamp01(_musicInstanceDuck);
    }

    private void ApplyClipMusicVolume()
    {
        if (_clipMusicCurrent != null) _clipMusicCurrent.volume = MusicClipVolume() * _clipMusicIn;
    }
}
