using System.Collections.Generic;
using UnityEngine;

// Which piece of music the game wants right now.
//
// ==== WHY ====
//
// Every region played the battle score from the first step to the last, so the
// score could never say anything: a walk, a skirmish, an overlord and the Pale
// King all sounded alike. Now a region has a calm track of its own, fighting
// brings the battle score in (NotifyCombat, as in the camp and Level 1), and
// anything bigger CLAIMS the music for as long as it lasts:
//
//     AudioManager.Instance.ClaimMusic(this, AudioID.Music_Boss, AudioManager.MusicBoss, () => !isDead);
//
// The highest claim plays. A claim ends when it is released, when its owner is
// destroyed or when its condition turns false, whichever comes first, so a boss
// that is cleaned up by a victory routine cannot leave its music running. When
// the last claim goes, the music returns to what it interrupted.
public partial class AudioManager
{
    public const int MusicEvent = 10, MusicBoss = 20, MusicFinalBoss = 30, MusicEnding = 40;

    private class MusicClaim
    {
        public Object owner;
        public string id;
        public int priority;
        public System.Func<bool> stillGoing;
        public bool Over => owner == null || (stillGoing != null && !stillGoing());
    }

    private readonly List<MusicClaim> _musicClaims = new List<MusicClaim>();
    private bool _claimed;
    private string _claimReturnTo;

    // In a region fights come and go every few seconds; without a tail the two
    // tracks would trade places all the way across the map.
    private float CombatTail => _regionScore ? 8f : 0f;
    private bool _regionScore;

    public void ClaimMusic(Object owner, string id, int priority, System.Func<bool> stillGoing = null)
    {
        if (owner == null) return;
        if (!HasEvent(id)) id = AudioID.Music_Battle;
        _musicClaims.RemoveAll(c => c.owner == owner);
        _musicClaims.Add(new MusicClaim { owner = owner, id = id, priority = priority, stillGoing = stillGoing });
        if (!_claimed)
        {
            _claimed = true;
            _claimReturnTo = !_inCombatMusic ? currentMusicName
                           : string.IsNullOrEmpty(_combatBaseTrack) ? AudioID.Music_Battle : _combatBaseTrack;
            _inCombatMusic = false;
            _combatBaseTrack = null;
        }
        SettleScore();
    }

    public void ReleaseMusic(Object owner)
    {
        if (_musicClaims.RemoveAll(c => c.owner == owner) > 0) SettleScore();
    }

    private void TickScore()
    {
        if (!_claimed) return;
        bool changed = false;
        for (int i = _musicClaims.Count - 1; i >= 0; i--)
            if (_musicClaims[i].Over) { _musicClaims.RemoveAt(i); changed = true; }
        if (changed) SettleScore();
    }

    private void SettleScore()
    {
        MusicClaim top = null;
        foreach (var c in _musicClaims)
            if (top == null || c.priority > top.priority) top = c;
        if (top != null) { PlayMusic(top.id); return; }

        _claimed = false;
        string back = _claimReturnTo;
        _claimReturnTo = null;
        if (string.IsNullOrEmpty(back)) { StopMusic(1.5f); return; }
        if (back != AudioID.Music_Battle && Time.unscaledTime < _combatUntil)
        {
            // The rest of them are still fighting.
            _inCombatMusic = true;
            _combatBaseTrack = back;
            PlayMusic(AudioID.Music_Battle);
            return;
        }
        PlayMusic(back);
    }

    // A new scene owes nothing to the last one. Combat used to survive the load:
    // walk home out of a fight and the camp was handed the region's track.
    private void ResetScore()
    {
        _musicClaims.Clear();
        _claimed = false;
        _claimReturnTo = null;
        _inCombatMusic = false;
        _combatBaseTrack = null;
        _combatUntil = -1f;
        _regionScore = false;
        _musicPlace.Clear();
    }

    // The calm track for the region being entered. Read the way WorldGenerator
    // reads it, because the generator has not started when the scene loads. A
    // map that is not a region mission keeps the battle score throughout.
    private string RegionTrack()
    {
        RegionData region = GameManager.Instance != null ? GameManager.Instance.currentRegion : null;
        if (region == null) region = MissionInitializer.PendingMissionRegion;
        if (region == null && PlayerPrefs.GetInt("IsRegionMission", 0) != 1) return AudioID.Music_Battle;
        _regionScore = true;
        int biome = region != null ? (int)region.regionBiome : PlayerPrefs.GetInt("RegionBiomeType", 0);
        if (biome == 2 && HasEvent(AudioID.Music_Winter)) return AudioID.Music_Winter;
        return AudioID.Music_Explore;
    }
}
