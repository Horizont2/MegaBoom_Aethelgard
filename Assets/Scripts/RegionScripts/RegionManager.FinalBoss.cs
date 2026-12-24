using System.Collections;
using UnityEngine;

// ==== THE PALE KING ====
//
// The lore has been promising him since the first scroll — "Some lord still
// stands in some keep beyond the mist and orders them up... Find the keep.
// Find the lord. End the order." — and the game never produced him: the
// Throne Room was won by purifying its last totem, against the same warrior
// skeleton as regions 18 and 21, and the ending then said "the Overlord falls",
// a name the bosses of the first five regions wear.
//
// Now, in the region marked isFinalRegion, purifying the last totem is not the
// end of it. After a breath, a title card, and the King steps out near the
// player: the warrior skeleton (a knight, as the lore has him), half as large
// again, drained to a cold pale, with every move a boss can make and more
// health than anything before him. The region falls when he does, and only
// then does the ordinary victory run — rewards, the screen, home, and in the
// camp the ending.
//
// Everything about him is data on the RegionData (finalBossPrefab, name key,
// scale, health, damage), so nothing here knows which region is last.
public partial class RegionManager
{
    private bool _finalBossStarted;

    // Cold, drained of colour: a multiply towards pale blue-white.
    private static readonly Color PaleTint = new Color(0.80f, 0.87f, 1f);

    private bool TryStartFinalBoss(Vector3 lastTotemPos)
    {
        if (currentRegion == null || !currentRegion.isFinalRegion || currentRegion.finalBossPrefab == null) return false;
        if (_finalBossStarted) return true;   // already on his way; the region is not won yet
        _finalBossStarted = true;
        StartCoroutine(FinalBossRoutine(lastTotemPos));
        return true;
    }

    // Same softening the totems apply to their bosses (RegionTotem.SoftenForBoss):
    // only the part of the region multiplier above neutral, at 55%.
    private static float SoftenForFinalBoss(float mult) => mult >= 1f ? 1f + (mult - 1f) * 0.55f : mult;

    private IEnumerator FinalBossRoutine(Vector3 lastTotemPos)
    {
        // A breath after the last purification, so it reads as won — and then not.
        // His entrance swells for three seconds before the gong. Started here, the
        // gong lands as he steps out: 1.26 s to the end of the breath, 1.8 s of title.
        float t = 0f;
        bool sounded = false;
        while (t < 2.5f)
        {
            if (!sounded && t >= 1.24f)
            {
                sounded = true;
                if (AudioManager.Instance != null && AudioManager.Instance.HasEvent(AudioID.FinalBoss_Entrance))
                    AudioManager.Instance.PlaySFX(AudioID.FinalBoss_Entrance);
            }
            t += Time.deltaTime;
            yield return null;
        }

        // The throne room is his: no stray patrols wandering into the duel.
        // The adds he raises himself still come.
        EnemySpawner.IsSpawningBlocked = true;

        string kingName = LocalizationManager.Tr(currentRegion.finalBossNameKey);
        if (CinematicTitleUI.Instance != null)
            CinematicTitleUI.Instance.ShowTitle(kingName.ToUpper(), LocalizationManager.Tr("FINAL_BOSS_OBJECTIVE"), false);

        t = 0f;
        while (t < 1.8f) { t += Time.deltaTime; yield return null; }

        Vector3 spawnPos = FinalBossSpawnPoint(lastTotemPos);
        Vector3 toPlayer = (playerController != null ? playerController.transform.position : lastTotemPos) - spawnPos;
        toPlayer.y = 0f;
        Quaternion facing = toPlayer.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toPlayer.normalized) : Quaternion.identity;

        GameObject king = Instantiate(currentRegion.finalBossPrefab, spawnPos, facing);
        king.name = "PaleKing";
        king.transform.localScale *= Mathf.Max(0.5f, currentRegion.finalBossScale);

        TutorialBossAI boss = king.GetComponent<TutorialBossAI>();
        if (boss != null)
        {
            boss.bossName = currentRegion.finalBossNameKey;
            boss.maxHealth = currentRegion.finalBossHealth;
            boss.damage = currentRegion.finalBossDamage;
            // Everything a boss can do, whatever the prefab had switched off.
            boss.useSlamAttack = true;
            boss.useCharge = true;
            boss.useCleave = true;
            boss.useSummon = true;
            boss.useEnrage = true;
            boss.ApplyBaseTint(PaleTint, 0.85f);
            boss.InitializeBoss(SoftenForFinalBoss(currentRegion.enemyHpMultiplier),
                                SoftenForFinalBoss(currentRegion.enemyDamageMultiplier));
            boss.musicId = AudioID.Music_FinalBoss;
            boss.ActivateBoss();
        }
        else
        {
            Debug.LogWarning($"[RegionManager] Final boss prefab '{currentRegion.finalBossPrefab.name}' has no TutorialBossAI — " +
                             "the region is won when the object is gone.");
        }
        CameraShakeUtil.TryShake(0.35f, 0.22f);

        // Until he falls. A player who dies here leaves through the ordinary
        // death flow, and this scene — and this routine — go with it.
        while (king != null && (boss == null || !boss.IsDead)) yield return null;

        // Let the glory kill or the dissolve play out: the victory routine
        // destroys every boss still in the scene, and cutting the execution
        // short would leave its camera and time scale mid-flight.
        float wait = 0f;
        while (king != null && wait < 12f) { wait += Time.unscaledDeltaTime; yield return null; }
        t = 0f;
        while (t < 0.6f) { t += Time.unscaledDeltaTime; yield return null; }

        if (_finalPurificationStarted) yield break;
        _finalPurificationStarted = true;
        RegionExitWatchdog.Arm(30f);
        StartCoroutine(FinalRegionPurificationRoutine(spawnPos));
    }

    // Somewhere open, close enough to the player to be seen arriving: a ring
    // round the last totem, the first clear spot in front of the camera first.
    private Vector3 FinalBossSpawnPoint(Vector3 around)
    {
        Vector3 forward = Camera.main != null ? Camera.main.transform.forward : Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        forward.Normalize();
        Vector3 origin = playerController != null ? playerController.transform.position : around;

        // Ignore triggers, the player and enemies; anything else solid is in the way.
        int blockers = ~((1 << 9) | LayerMask.GetMask("Player"));
        for (int ring = 0; ring < 3; ring++)
        {
            float radius = 13f + ring * 5f;
            for (int k = 0; k < 12; k++)
            {
                // 0, +30, -30, +60, -60 ... degrees from straight ahead.
                float deg = ((k + 1) / 2) * 30f * (k % 2 == 0 ? 1f : -1f);
                Vector3 dir = Quaternion.Euler(0f, deg, 0f) * forward;
                Vector3 p = origin + dir * radius;
                p.y = GroundHeightAt(p);
                if (Physics.CheckCapsule(p + Vector3.up * 1.2f, p + Vector3.up * 3.5f, 1.4f, blockers, QueryTriggerInteraction.Ignore))
                    continue;
                return p;
            }
        }
        Vector3 fallback = around + forward * 10f;
        fallback.y = GroundHeightAt(fallback);
        return fallback;
    }
}
