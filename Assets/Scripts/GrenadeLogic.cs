using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class GrenadeLogic : MonoBehaviour
{
    [Header("Explosion Settings")]
    public float fallbackDelay = 3f;
    public float explosionRadius = 6f;
    public float damage = 200f;

    [Header("Effects & Loot")]
    public GameObject explosionEffect;
    public GameObject crystalPrefab;

    [Header("Game Feel (Juice)")]
    public float baseHitStopDuration = 0.05f;
    public float maxHitStopDuration = 0.15f;
    public float baseShakeMagnitude = 0.2f;
    public float shakeMultiplier = 0.05f;

    private float countdown;
    private bool hasExploded = false;
    private CameraFollow mainCameraScript;
    private MeshRenderer meshRenderer;

    // Large on purpose. Sixty-four filled up in a crowd or in a thicket — every
    // bush carries trigger colliders and a summoner's minions stand round it —
    // and anything past the sixty-fourth collider took nothing. See the second
    // pass in Explode.
    private static readonly Collider[] s_explosionBuffer = new Collider[512];
    // Dedupe set so an enemy with several child colliders only takes one hit
    // per explosion.
    private static readonly HashSet<IDamageable> s_hitThisBlast = new HashSet<IDamageable>();

    private void Start()
    {
        countdown = fallbackDelay;
        if (Camera.main != null) mainCameraScript = Camera.main.GetComponent<CameraFollow>();
        meshRenderer = GetComponent<MeshRenderer>();

        // Clear any TrailRenderer segments left over from the previous
        // pooled use — the pool re-uses grenade instances and the trail
        // keeps positions from the last throw. Without this the player
        // sees a long streak from wherever the last grenade landed to
        // the new spawn point (especially obvious when aiming at a boss).
        var trails = GetComponentsInChildren<TrailRenderer>(true);
        for (int i = 0; i < trails.Length; i++)
        {
            if (trails[i] == null) continue;
            trails[i].Clear();
            trails[i].emitting = true;
        }
    }

    private void OnEnable()
    {
        // Second-clear on pool reactivation — Start() only fires once, but
        // OnEnable fires every time the pool re-uses this instance.
        var trails = GetComponentsInChildren<TrailRenderer>(true);
        for (int i = 0; i < trails.Length; i++)
        {
            if (trails[i] == null) continue;
            trails[i].Clear();
        }
    }

    private void Update()
    {
        if (hasExploded) return;

        countdown -= Time.deltaTime;
        if (countdown <= 0f) Explode();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (hasExploded) return;
        // CompareTag on the contacted object alone missed the player's untagged
        // children (weapon, armour, hand colliders), so brushing one of those on
        // the way out detonated the grenade at the thrower's feet rather than at
        // the aimed marker. Walk the hierarchy instead.
        if (IsPlayerHierarchy(collision.transform)) return;
        Explode();
    }

    private static bool IsPlayerHierarchy(Transform t)
    {
        while (t != null)
        {
            if (t.CompareTag("Player")) return true;
            if (t.GetComponent<PlayerController>() != null) return true;
            t = t.parent;
        }
        return false;
    }

    private void Explode()
    {
        hasExploded = true;

        if (AudioManager.Instance != null)
        {
            // The dedicated event:/Player/Explosion resolves but is SILENT in the
            // FMOD project (repeated "no grenade sound" reports), and it isn't
            // null so the fallback never kicks in. Route the blast to the region
            // shockwave boom instead — a signature event that IS audible — with
            // the Explosion event kept as an extra layer in case it's fixed later.
            AudioManager.Instance.PlaySFX(AudioID.Region_Shockwave);
            AudioManager.Instance.PlaySFX(AudioID.Explosion);
        }

        if (explosionEffect != null) ObjectPoolManager.Instance.SpawnFromPool(explosionEffect, transform.position, Quaternion.identity);

        int colliderCount = Physics.OverlapSphereNonAlloc(transform.position, explosionRadius, s_explosionBuffer);
        int enemyCount = 0;

        for (int i = 0; i < colliderCount; i++)
        {
            if (s_explosionBuffer[i].CompareTag("Enemy")) enemyCount++;
        }

        int multiplier = 1;
        if (enemyCount >= 20) multiplier = 4;
        else if (enemyCount >= 10) multiplier = 2;

        if (enemyCount > 0)
        {
            float currentHitStop = Mathf.Clamp(baseHitStopDuration + (enemyCount * 0.005f), baseHitStopDuration, maxHitStopDuration);
            float currentShake = baseShakeMagnitude + (enemyCount * shakeMultiplier);

            if (mainCameraScript != null) mainCameraScript.TriggerShake(0.3f, currentShake);
            StartCoroutine(HitStopRoutine(currentHitStop));
        }

        s_hitThisBlast.Clear();
        for (int i = 0; i < colliderCount; i++)
        {
            Collider nearbyObject = s_explosionBuffer[i];
            if (nearbyObject == null) continue;

            // Resolve the damageable on the collider OR its parent. Archers and
            // bosses keep their EnemyAI on the parent with CHILD colliders, so the
            // old TryGetComponent (collider's own object only) never found them —
            // that's why grenades did no damage to archers.
            IDamageable damageable = nearbyObject.GetComponentInParent<IDamageable>();
            if (damageable == null) continue;

            // Classify by COMPONENT TYPE, not tag. Archers/bosses put their AI on
            // the parent and their child colliders are often untagged, so the old
            // tag gate skipped them entirely (that's why grenades did no damage to
            // archers — melee works because it has no tag gate). Any EnemyAI /
            // boss is an enemy; the PlayerController is the player.
            Component dmgComp = damageable as Component;
            bool isPlayer = dmgComp is PlayerController;
            bool isEnemy = !isPlayer && (dmgComp is EnemyAI || dmgComp is TutorialBossAI);
            if (!isEnemy && !isPlayer) continue;

            // One enemy with several child colliders must only take one hit.
            if (!s_hitThisBlast.Add(damageable)) continue;

            {
                Vector3 pushDir = (nearbyObject.transform.position - transform.position).normalized;
                pushDir.y = 0;

                float finalDamage = isPlayer ? 20f : damage;

                DamageInfo info = new DamageInfo
                {
                    Amount = finalDamage,
                    IsCritical = false,
                    PushDirection = pushDir,
                    KnockbackForce = isPlayer ? 5f : 15f,
                    StunDuration = isPlayer ? 0.2f : 1.5f,
                    HitPoint = nearbyObject.ClosestPoint(transform.position),
                    // Your own grenade blast can't be shrugged off by dashing in
                    // place — it lands through dash i-frames.
                    IgnoresIFrames = isPlayer
                };

                damageable.TakeDamage(info);

                if (!isPlayer && crystalPrefab != null && ObjectPoolManager.Instance != null)
                {
                    for (int m = 0; m < multiplier - 1; m++)
                    {
                        Vector3 offset = new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f));
                        ObjectPoolManager.Instance.SpawnFromPool(crystalPrefab, nearbyObject.transform.position + offset, Quaternion.identity);
                    }
                }
            }
        }

        // ==== NOBODY STANDING IN THE BLAST IS MISSED ====
        //
        // Mages reported taking no grenade damage. The collider pass above only
        // sees what the overlap query returns, and that depends on colliders:
        // the buffer filling up among bushes and summoned minions, or a body
        // collider that is off or offset mid-cast. So every living enemy whose
        // body is inside the radius is checked directly as well, by distance,
        // and hit once if the first pass missed it.
        foreach (var ai in FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
        {
            if (ai == null || ai.IsDead || !ai.isActiveAndEnabled) continue;
            if (s_hitThisBlast.Contains(ai)) continue;
            Vector3 d = ai.transform.position - transform.position;
            if (Mathf.Abs(d.y) > 3.5f) continue;
            d.y = 0f;
            if (d.sqrMagnitude > (explosionRadius + 0.5f) * (explosionRadius + 0.5f)) continue;
            s_hitThisBlast.Add(ai);
            Vector3 push = d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
            ai.TakeDamage(new DamageInfo
            {
                Amount = damage,
                IsCritical = false,
                PushDirection = push,
                KnockbackForce = 15f,
                StunDuration = 1.5f,
                HitPoint = ai.transform.position + Vector3.up
            });
        }

        if (meshRenderer != null) meshRenderer.enabled = false;
        // Every collider, not just the root one — the prefab has a child box
        // collider too, and leaving it live let the spent grenade go on shoving
        // things around during its destroy delay.
        var cols = GetComponentsInChildren<Collider>(true);
        for (int c = 0; c < cols.Length; c++)
            if (cols[c] != null) cols[c].enabled = false;
        Destroy(gameObject, maxHitStopDuration + 0.1f);
    }

    private IEnumerator HitStopRoutine(float duration)
    {
        // Don't hit-stop over a slow-mo that a higher-priority system owns
        // (grenade-aim 0.25x, perfect-dodge bullet-time, a level-up menu at 0,
        // or the pause menu) — forcing 0.05 then snapping back to 1 broke those.
        if (LevelUpManager.IsMenuOpen || Time.timeScale < 0.9f) yield break;
        if (!GameplaySettings.HitStop) yield break;

        Time.timeScale = 0.05f;
        // Failsafe: a scene change / object destroy during the realtime wait
        // must not strand the game in slow-mo.
        CinematicTimeGuard.Arm(duration + 0.5f);
        yield return new WaitForSecondsRealtime(duration);
        // Only restore if we're still the one holding time (nothing else took
        // over during the wait).
        if (Time.timeScale <= 0.06f) Time.timeScale = 1f;
    }
}