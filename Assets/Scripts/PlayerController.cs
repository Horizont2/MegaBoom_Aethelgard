using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour, IDamageable
{
    [Header("Scene Mode")]
    public bool isCampMode = false;
    [HideInInspector] public bool isControlBlocked = false;
    // Set during victory / defeat cinematics: the player can't act, so lingering
    // enemies must not be able to kill them while they watch the flythrough.
    [HideInInspector] public bool isCinematicInvincible = false;
    private Coroutine activeFlashRoutine;
    private float actionLockEndTime = 0f;

    [Header("Attack Commitment")]
    [Tooltip("Movement speed while mid-swing, as a fraction of normal. Low enough that attacking is still a commitment, high enough that it is never a full stop.")]
    [Range(0.1f, 1f)] public float attackMoveSpeedMult = 0.45f;
    [Tooltip("How long a swing keeps the player slowed. The swing itself is gated separately by attackCooldown.")]
    public float attackCommitTime = 0.45f;
    private float attackWalkEndTime = 0f;
    private bool IsAttackWalking => Time.unscaledTime < attackWalkEndTime;

    [Header("Hit Reaction")]
    [Tooltip("How long a hit interrupts the player. Deliberately tiny — see TakeDamage. Set to 0 to remove the flinch entirely.")]
    public float hitFlinchDuration = 0.08f;
    [Tooltip("Minimum gap between two flinches. Stops a crowd from chain-locking the player out of their own escape.")]
    public float hitFlinchCooldown = 0.7f;
    private float nextHitFlinchTime = 0f;

    [Header("Weapon Spawning")]
    public GameObject[] weaponPrefabs;
    [Tooltip("Optional per-weapon local rotation (Euler °) for the weapon in the hand, indexed the same as Weapon Prefabs. Fixes prefabs that sit crooked at identity. Empty/short → identity (the default sword, index 0, is corrected in code).")]
    public Vector3[] weaponHandRotations;
    private GameObject currentWeapon;

    [Header("Debug")]
    public float noclipSpeed = 30f;
    private bool isNoclip = false;

    [Header("Movement Settings")]
    public float moveSpeed = 8f;
    public float rotationSpeed = 15f;

    [Header("MegaBoom Inertia")]
    public float normalAcceleration = 15f;
    public float dragAcceleration = 3f;
    private Vector3 currentVelocityMove;

    [Header("Jump & Gravity")]
    public bool canJump = true;
    public float jumpHeight = 2f;
    public float gravity = -25f;

    [Header("Player Stats")]
    public float maxHealth = 100f;
    public float currentHealth;
    public float healthRegenRate = 0f;
    public float pickupRadius = 4f;

    [Header("RPG Stats")]
    public int currentLevel = 1;
    public float currentXP = 0f;
    public float xpToNextLevel = 50f;
    public int crystalsCollected = 0;

    [Header("Melee Combat")]
    public float meleeDamage = 25f;
    public float meleeRadius = 2.5f;
    public Transform meleePoint;
    public float attackCooldown = 0.6f;
    private float lastAttackTime = -100f;
    private int lastAttackIndex = -1;

    [Header("Grenade Settings")]
    public GameObject grenadePrefab;
    public Transform throwPoint;
    public LineRenderer trajectoryLine;
    public int linePoints = 30;
    public float maxThrowDistance = 18f;
    [Tooltip("Fallback only. The real radius is read from the grenade prefab's GrenadeLogic at Start so the ring can never disagree with the blast.")]
    public float grenadeExplosionRadius = 6f;
    public float grenadeThrowSpeed = 20f;
    public float grenadeCooldown = 5f;
    [HideInInspector] public float lastGrenadeTime = -100f;

    // The radius the AoE ring is drawn at and the blast preview tests against.
    //
    // This used to be grenadeExplosionRadius (6 on the Player prefab) while the
    // grenade that actually spawns carries GrenadeLogic.explosionRadius = 5.
    // The ring therefore promised a metre of coverage that did not exist all the
    // way round, and enemies sitting just inside the drawn circle took nothing --
    // "the grenade doesn't hit where the reticle points". Reading the number off
    // the prefab means the two cannot drift apart again.
    private float resolvedBlastRadius = 6f;
    // Collider radius of the grenade that will actually be thrown, so the
    // trajectory sphere-cast sweeps the same volume the live grenade does.
    private float resolvedGrenadeRadius = 0.15f;

    private bool isAimingGrenade = false;
    private Vector3 currentGrenadeTarget;
    private LineRenderer aoeMarkerLine;
    private LineRenderer innerMarkerLine;

    [Header("Grenade AAA Feel")]
    public float aimSlowMotion = 0.25f;
    public float aimAssistRadius = 3.5f;

    [Header("Dark Fantasy VFX")]
    public ParticleSystem runDustParticles;
    public ParticleSystem hardLandingVFX;
    public float hardLandingVelocityThreshold = -12f;
    public GameObject hitSparkVFXPrefab;
    [Tooltip("Impact burst for a critical hit. A crit already hits harder, shakes harder and freezes longer; the burst at the blade is where the eye actually is, so it changes colour too. Empty = the normal spark, scaled up.")]
    public GameObject critSparkVFXPrefab;
    public Image damageFlashImage;
    private TrailRenderer weaponTrail;

    [Header("HUD UI References")]
    public Image hpFill;
    public Image xpFill;
    public Image dashStaminaFill;
    public TextMeshProUGUI levelText;
    public TextMeshProUGUI crystalText;
    public TextMeshProUGUI hpText;
    [Tooltip("Label just above the HP bar where gained XP adds up into one '+N XP' line and fades.")]
    public TextMeshProUGUI xpGainText;
    public Image hpCatchupFill;
    public float uiLerpSpeed = 5f;
    private float visualXP = 0f;

    // Cached HUD fill values so the per-frame Update() can skip the
    // fillAmount setter when nothing changed. Writing the setter every
    // frame triggers a CanvasRenderer rebuild even with identical
    // values, which shows up in the Profiler as Canvas.SendWillRenderCanvases.
    private float lastHpFill = -1f;
    private float lastHpCatchupFill = -1f;
    private float lastXpFill = -1f;
    private float lastDashStaminaFill = -1f;
    // The authored colour, captured once so the low-stamina tinting can put it
    // back rather than guessing what the designer chose.
    private Color staminaBarBase = new Color(0.35f, 0.8f, 0.95f);
    private bool staminaBarBaseCaptured;

    [Header("Dash Juice")]
    public ParticleSystem dashParticles;
    public float dashSpeed = 25f;
    public float dashDuration = 0.2f;
    public float dashCooldown = 1.5f;

    // ==== STAMINA IS A POOL NOW, NOT A COOLDOWN ====
    //
    // The bar labelled STAMINA was never a resource: it drew
    // (now - lastDashTime) / dashCooldown, a timer wearing a resource's
    // clothes. It could not be spent on anything but dashing, could not run
    // out, and told the player nothing they could act on beyond "wait".
    //
    // A real pool is the precondition for blocking, but it is worth having on
    // its own, because it is what makes dash and guard COMPETE. Spending on a
    // dodge means not having it for the next swing, which is a decision; two
    // independent cooldowns are two reminders to wait.
    //
    // The dash cooldown stays alongside it as a rate limit — a pool alone lets
    // a player chain four dashes in half a second, which reads as a glitch
    // rather than as skill.
    [Header("Stamina")]
    public float maxStamina = 100f;
    [Tooltip("Points per second once regeneration starts.")]
    public float staminaRegen = 22f;
    [Tooltip("Seconds after the last spend before regeneration resumes. Without a pause, chip spending is free and the pool stops meaning anything.")]
    public float staminaRegenDelay = 0.8f;
    public float dashStaminaCost = 25f;
    [Tooltip("Bonus pool from equipment — heavy shields carry their own reserve. Set by the loadout, not by hand.")]
    [HideInInspector] public float bonusStamina = 0f;

    private float stamina = -1f;
    private float lastStaminaSpend = -100f;
    private bool staminaLocked;          // true while a broken guard recovers
    private float staminaLockUntil;

    public float MaxStaminaTotal => maxStamina + bonusStamina;
    public float Stamina => stamina < 0f ? MaxStaminaTotal : stamina;
    public float Stamina01 => Mathf.Clamp01(Stamina / Mathf.Max(1f, MaxStaminaTotal));
    public bool HasStamina(float amount) => !staminaLocked && Stamina >= amount;

    // Returns false and spends NOTHING when the pool is short. Partial spends
    // are how a player ends up paying for a dash they did not get.
    public bool TrySpendStamina(float amount)
    {
        if (staminaLocked) return false;
        if (stamina < 0f) stamina = MaxStaminaTotal;
        if (stamina < amount) { NoteStaminaRefused(); return false; }
        stamina -= amount;
        lastStaminaSpend = Time.time;
        return true;
    }

    // "You tried, and you could not." Throttled, because the refusal happens on
    // a key the player is probably mashing, and an error tone per frame is
    // worse feedback than none.
    //
    // No fallback is registered for this one: nothing played here before, so
    // until the event is authored it stays silent rather than borrowing a sound
    // that means something else.
    private float _nextStaminaRefusalSfx;

    private void NoteStaminaRefused()
    {
        if (Time.unscaledTime < _nextStaminaRefusalSfx) return;
        _nextStaminaRefusalSfx = Time.unscaledTime + 0.6f;
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(AudioID.Stamina_Empty);
    }

    // Drains without refusing — used by continuous costs like holding a guard,
    // where running dry is a STATE the caller wants to react to rather than an
    // action to deny. Reports whether the pool emptied on this call.
    public bool DrainStamina(float amount)
    {
        if (stamina < 0f) stamina = MaxStaminaTotal;
        stamina = Mathf.Max(0f, stamina - amount);
        lastStaminaSpend = Time.time;
        return stamina <= 0.001f;
    }

    public void RefundStamina(float amount)
    {
        if (stamina < 0f) stamina = MaxStaminaTotal;
        stamina = Mathf.Min(MaxStaminaTotal, stamina + amount);
    }

    // A broken guard cannot be re-raised instantly, or guard-breaking achieves
    // nothing: the player would simply block again on the next frame.
    public void LockStamina(float seconds)
    {
        staminaLocked = true;
        staminaLockUntil = Time.time + seconds;
        lastStaminaSpend = Time.time;
    }

    private void TickStamina()
    {
        if (stamina < 0f) stamina = MaxStaminaTotal;
        if (staminaLocked && Time.time >= staminaLockUntil) staminaLocked = false;
        if (staminaLocked) return;
        if (Time.time - lastStaminaSpend < staminaRegenDelay) return;
        stamina = Mathf.Min(MaxStaminaTotal, stamina + staminaRegen * Time.deltaTime);
    }
    private bool isDashing = false;
    private float lastDashTime = -100f;

    [Header("Meta Upgrades")]
    [HideInInspector] public float globalDamageMultiplier = 1f;
    [HideInInspector] public float globalCritChance = 0.05f;
    [HideInInspector] public float damageReduction = 0f;

    // === Gear-stat wiring tunables ===
    // Armor's HP bonus + damage reduction and the weapon's crit + attack speed
    // used to be written by the shop but never applied — gear only moved the
    // Power number. These scale the now-live effects so a full set is strong
    // but not invincible. Tune here after playtesting.
    private const float ARMOR_HP_SCALE = 0.5f;       // fraction of raw armor HP applied
    private const float ARMOR_DR_SCALE = 0.4f;       // fraction of raw armor reduction applied
    private const float MAX_TOTAL_DR = 0.65f;        // hard cap on damage reduction from gear
    private const float ATTACK_SPEED_SCALE = 0.5f;   // dampening on the weapon attack-speed bonus
    private const float MIN_ATTACK_COOLDOWN = 0.28f; // floor so attacks can't get trivially fast
    // ==== THE CAP WAS DECLARED IN ONE PLACE AND APPLIED IN ONE PLACE ====
    //
    // This says out loud that maxed crit must stay below certainty, and the
    // gear load at startup obeys it. The level-up card did not: it clamped to
    // 1f, its own number, so Keen Eye kept adding five points a pick straight
    // past the cap. A run that took it a few times on a good sword ended up
    // critting on essentially every swing, which reads as a bug rather than as
    // a build - the yellow numbers stop meaning anything when they are all the
    // numbers.
    //
    // Public and const so there is exactly one cap in the project and anything
    // that raises crit has to go through it.
    public const float MAX_CRIT_CHANCE = 0.85f;      // clamp so maxed crit stays below certainty
    private float baseAttackCooldown = 0f;           // captured inspector cooldown before gear scaling

    // === LvlUp-driven RPG stats (extended in this polish pass) ===
    [HideInInspector] public float critDamageMultiplier = 2.5f;   // base crit mult; LvlUp adds on top
    [HideInInspector] public float lifeStealFraction = 0f;        // 0..1, % of finalDmg returned as HP
    [HideInInspector] public float dodgeChance = 0f;              // 0..1, roll on TakeDamage
    [HideInInspector] public float thornDamageFraction = 0f;      // 0..1, % of incoming dmg reflected
    [HideInInspector] public float killHealAmount = 0f;           // flat HP gained on enemy kill
    [HideInInspector] public float xpGainMultiplier = 1f;         // multiplier on GainXP
    [HideInInspector] public float diamondBonusMultiplier = 1f;   // multiplier on GainDiamond

    // Static so EnemyAI.Die() can broadcast without a per-frame find — single-player only.
    public static System.Action OnEnemyKilled;
    public static PlayerController LocalInstance { get; private set; }

    [Header("MegaBoom Settings")]
    public float stackRadius = 7f;
    public TextMeshProUGUI stackText;
    public float criticalDamagePerSec = 5f;
    [HideInInspector] public int currentStack = 0;
    [HideInInspector] public int currentMultiplier = 1;

    [Header("Perfect Dodge Settings (AAA Feel)")]
    public float perfectDodgeSlowMoScale = 0.4f;
    public float perfectDodgeDuration = 1.5f;
    public GameObject perfectDodgeVFX;

    [Header("Game-Feel VFX (Hovl pack — assigned on the Player prefab)")]
    [Tooltip("Golden star aura burst on level-up.")]
    public GameObject levelUpVFX;
    [Tooltip("Aura pulse when the STACK first hits 15 (damage starts multiplying).")]
    public GameObject stack15VFX;
    [Tooltip("Lightning aura when the STACK first hits 30 (typhoon tier).")]
    public GameObject stack30VFX;
    [Tooltip("Green heal aura when HP is restored.")]
    public GameObject healVFX;
    [Tooltip("Red spark burst when the player takes a hit.")]
    public GameObject hitVFX;
    // Stack-milestone edge tracking so the aura fires once on crossing, not every frame.
    private int _lastStackMultiplier = 1;
    private bool stack15Fired = false;
    private bool stack30Fired = false;

    private float dodgeWindowTimer = 0f;
    [HideInInspector] public bool isNextAttackGuaranteedCrit = false;

    // Set by PlayerWaterState once the body is submerged past the waist. Drives
    // the arms-out airborne pose and blocks attacking while in the water.
    [HideInInspector] public bool isSwimming = false;

    // Vertical speed PlayerWaterState wants while swimming, in m/s. Replaces
    // gravity for the duration, so the body rides the surface instead of sinking
    // to the bottom and walking there.
    [HideInInspector] public float swimVerticalVelocity = 0f;

    // Drop whatever downward speed gravity has built up. Called the moment the
    // player enters water: without it he arrives carrying a fall, sinks to the
    // bottom, and only then floats back up.
    public void CancelFallVelocity()
    {
        if (velocity.y < 0f) velocity.y = 0f;
    }

    // Optional: if the animator declares an "InWater" bool, drive it too, so a
    // dedicated swim state can be authored later without another code change.
    // ==== Animator.parameters ALLOCATES, EVERY CALL ====
    //
    // It is a native getter that builds a fresh AnimatorControllerParameter[]
    // and one managed object per element. This helper walked it, and Update
    // called the helper unconditionally every frame — so the player alone fed a
    // few hundred bytes into gen-0 every single frame of gameplay, forever. That
    // is not a spike, it is a steady drip, and a steady drip into gen-0 is what
    // players feel as periodic stutter.
    //
    // Resolved once and remembered. Same pattern PlayerBlock already uses.
    private readonly System.Collections.Generic.Dictionary<string, bool> _boolParamCache
        = new System.Collections.Generic.Dictionary<string, bool>(8);

    private void SetAnimBoolIfPresent(string param, bool value)
    {
        if (anim == null) return;

        if (!_boolParamCache.TryGetValue(param, out bool present))
        {
            present = false;
            foreach (var p in anim.parameters)
                if (p.type == AnimatorControllerParameterType.Bool && p.name == param) { present = true; break; }
            _boolParamCache[param] = present;
        }
        if (present) anim.SetBool(param, value);
    }
    private bool isBulletTime = false;

    private CameraFollow cameraFollow;
    private Camera mainCameraCached;
    private Transform mainCameraTransformCached;
    private HealthVisuals healthVisuals;
    private CharacterController characterController;
    private Vector3 velocity;
    private Animator anim;

    // Horizontal world-space velocity (m/s). Used by ranged enemies to LEAD
    // their shots at where the player is going, not where they are.
    public Vector3 HorizontalVelocity =>
        characterController != null ? new Vector3(characterController.velocity.x, 0f, characterController.velocity.z) : Vector3.zero;

    private bool isDead = false;
    public bool IsDead => isDead;
    // Read by the tutorial cards to tick a step off when it has been done.
    public bool IsDashing => isDashing;
    public bool IsAimingGrenade => isAimingGrenade;

    private Transform visualModel;
    private bool wasGroundedLastFrame = true;

    private static readonly Collider[] s_overlapBuffer = new Collider[64];
    private static readonly System.Collections.Generic.HashSet<IDamageable> s_swingHits = new System.Collections.Generic.HashSet<IDamageable>();

    // Բ��� ����̲��ֲ�
    private float stackCheckTimer = 0f;
    private float ikCheckTimer = 0f;
    private float focusCheckTimer = 0f;
    private Transform ikTargetItem = null;
    private Transform currentFocusEnemy = null;

    private void OnEnable()
    {
        // Always register, even in camp mode. The low-health vignette
        // already gates itself on isCampMode internally; GlobalHUD's
        // hide-on-map-open path needs to find the camp player to walk
        // its hpFill / dashStaminaFill up to the right canvas root,
        // and that lookup was returning null when this gate excluded
        // camp instances — leaving the stamina bar visible behind the
        // region map.
        LocalInstance = this;
        OnEnemyKilled += HandleEnemyKilled;
    }

    private void OnDisable()
    {
        OnEnemyKilled -= HandleEnemyKilled;
        if (LocalInstance == this) LocalInstance = null;
    }

    private void HandleEnemyKilled()
    {
        if (isDead || isCampMode) return;
        if (killHealAmount > 0f && currentHealth > 0f && currentHealth < maxHealth)
        {
            Heal(killHealAmount);
        }
    }

    private float lastGroundedRealTime = -1f;
    // Window during which we still treat the player as grounded even if the
    // CharacterController briefly reports false. This kills the "stumbles on
    // a 5cm rock" bug where the animator flickered into Fall/T-pose for a
    // single frame each time the CC pushed over a small bump.
    private const float COYOTE_GROUND_WINDOW = 0.2f;

    private void Awake()
    {
        gameObject.layer = 8;
        Physics.IgnoreLayerCollision(8, 9, true);

        // Self-wiring. These two belong on every player and carry no per-scene
        // configuration, so attaching them here means they can never be missing
        // from a prefab variant, a test scene or a level someone builds later.
        if (GetComponent<PlayerWaterState>() == null) gameObject.AddComponent<PlayerWaterState>();

        characterController = GetComponent<CharacterController>();
        if (characterController != null)
        {
            // Default prefab value is 0.3, which is too short for the terrain
            // detail in the levels — the CC tripped over roots and small
            // boulders instead of auto-stepping over them. 0.45 covers typical
            // knee-height bumps without letting the player walk up cliffs.
            if (characterController.stepOffset < 0.45f) characterController.stepOffset = 0.45f;
        }
        anim = GetComponentInChildren<Animator>();
        if (anim != null)
        {
            anim.applyRootMotion = false;
            visualModel = anim.transform;
        }

        // Cache Camera.main + its transform — each Camera.main call iterates all
        // tagged cameras in the scene, and PlayerController reads it ~16 times.
        mainCameraCached = Camera.main;
        if (mainCameraCached != null)
        {
            mainCameraTransformCached = mainCameraCached.transform;
            cameraFollow = mainCameraCached.GetComponent<CameraFollow>();
        }
        healthVisuals = FindFirstObjectByType<HealthVisuals>();

        if (trajectoryLine != null) trajectoryLine.positionCount = 0;

        ResolveGrenadeMetrics();
        InitAoEMarker();
    }

    // Take the blast radius and the collider size from the grenade prefab that
    // will actually be thrown, so the preview describes that grenade rather than
    // a second set of numbers kept on the player.
    private void ResolveGrenadeMetrics()
    {
        resolvedBlastRadius = grenadeExplosionRadius;
        resolvedGrenadeRadius = 0.15f;
        if (grenadePrefab == null) return;

        var logic = grenadePrefab.GetComponent<GrenadeLogic>();
        if (logic != null && logic.explosionRadius > 0.01f)
            resolvedBlastRadius = logic.explosionRadius;

        // Widest collider on the prefab, in world units. The trajectory sweep
        // uses this so it stops on the same geometry the live grenade does; a
        // sweep that is too thin flies through gaps the real grenade clips.
        float widest = 0f;
        foreach (var col in grenadePrefab.GetComponentsInChildren<Collider>(true))
        {
            if (col == null || col.isTrigger) continue;
            Vector3 s = col.transform.lossyScale;
            float axis = Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
            if (col is SphereCollider sph) widest = Mathf.Max(widest, sph.radius * axis);
            else if (col is CapsuleCollider cap) widest = Mathf.Max(widest, cap.radius * axis);
            else if (col is BoxCollider box) widest = Mathf.Max(widest, Mathf.Max(box.size.x * Mathf.Abs(s.x), box.size.z * Mathf.Abs(s.z)) * 0.5f);
        }
        if (widest > 0.01f) resolvedGrenadeRadius = Mathf.Clamp(widest, 0.05f, 0.6f);
    }

    private void Start()
    {
        // A scene starts with him dropped onto his spawn point; that first
        // touch-down is not a landing.
        _quietLandingUntil = Time.unscaledTime + 2f;

        if (runDustParticles != null)
        {
            var em = runDustParticles.emission;
            em.rateOverTime = 0f;
            em.rateOverDistance = 0f;
            runDustParticles.Stop();
        }
        if (hardLandingVFX != null) hardLandingVFX.Stop();

        isDead = false;
        ReconnectUI();
        SpawnEquippedWeapon();

        if (!isCampMode) ApplyMetaUpgrades();
        currentHealth = maxHealth;
        visualXP = currentXP;
        UpdateHUD();

        UIIconGlimmer glimmer = FindFirstObjectByType<UIIconGlimmer>();
        if (glimmer != null) glimmer.StartEffect();
        if (weaponTrail != null) weaponTrail.emitting = false;

        StartCoroutine(SpawnSafely());

        if (!isCampMode) StartCoroutine(FireOnboardingHints());
        else StartCoroutine(FireCampHints());
    }

    // ==== WALKING DOWNHILL IS NOT BEING IN THE AIR ====
    //
    // Both footstep paths asked CharacterController.isGrounded and took a false
    // at face value. Descending a slope, the controller loses contact several
    // times a SECOND - it steps off each micro-ledge and falls the couple of
    // centimetres to the next one - so on any downhill the animation-event
    // footsteps were dropped and the distance fallback had its accumulator
    // wiped before it could ever reach a stride. The player walked down a hill
    // in silence.
    //
    // Movement already keeps lastGroundedRealTime for exactly this reason (the
    // coyote window the animator uses). Footsteps get a slightly longer grace,
    // because a step off a ledge is not a jump and a real fall is far longer
    // than a third of a second.
    private const float FOOTSTEP_GROUND_GRACE = 0.35f;

    private bool FootstepGrounded =>
        characterController != null &&
        (characterController.isGrounded || Time.unscaledTime - lastGroundedRealTime < FOOTSTEP_GROUND_GRACE);

    public void TriggerFootstepDust()
    {
        if (characterController == null) return;
        Vector3 horizontalVel = new Vector3(characterController.velocity.x, 0, characterController.velocity.z);
        if (!FootstepGrounded || horizontalVel.sqrMagnitude <= 0.1f) return;

        if (runDustParticles != null) runDustParticles.Emit(1);

        // ФІКС: Прибрано !isCampMode, щоб звук відтворювався всюди
        if (AudioManager.Instance != null && !isDead)
        {
            // Використовуємо 3D версію і передаємо позицію ніг гравця
            AudioManager.Instance.PlaySFX3D(SurfaceAudio.FootstepFor(transform.position), transform.position);
            lastAnimFootstepTime = Time.unscaledTime;
        }
    }

    // Fallback footstep trigger for movement not driven by an animator
    // event. Fires at a travel-distance interval that scales with speed
    // so walk and sprint stay rhythmically believable. Suppressed if
    // the animation events have been firing recently — no double taps.
    private float lastAnimFootstepTime = -10f;
    private float footstepDistanceAccum;
    private Vector3 footstepLastPos;
    private void UpdateFootstepFallback(bool grounded)
    {
        // ФІКС: Прибрано isCampMode з умови переривання
        if (isDead) { footstepDistanceAccum = 0f; footstepLastPos = transform.position; return; }
        // Only a REAL departure from the ground resets the stride. See
        // FootstepGrounded: a slope descent is not one.
        if (!grounded && !FootstepGrounded) { footstepDistanceAccum = 0f; footstepLastPos = transform.position; return; }
        if (Time.timeScale <= 0.01f) return;

        if (Time.unscaledTime - lastAnimFootstepTime < 1.0f) { footstepLastPos = transform.position; return; }

        Vector3 delta = transform.position - footstepLastPos;
        delta.y = 0f;
        footstepLastPos = transform.position;

        float dist = delta.magnitude;
        if (dist < 0.001f) return;
        footstepDistanceAccum += dist;

        float stride = currentVelocityMove.magnitude > moveSpeed * 0.8f ? 2.4f : 1.9f;
        if (footstepDistanceAccum >= stride)
        {
            footstepDistanceAccum = 0f;
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlaySFX3D(SurfaceAudio.FootstepFor(transform.position), transform.position);
        }
    }

    private void InitAoEMarker()
    {
        GameObject markerObj = new GameObject("GrenadeAoEMarker");
        aoeMarkerLine = markerObj.AddComponent<LineRenderer>();
        aoeMarkerLine.material = new Material(Shader.Find("Sprites/Default"));
        aoeMarkerLine.startColor = new Color(0f, 0.8f, 1f, 0.8f);
        aoeMarkerLine.endColor = new Color(0f, 0.8f, 1f, 0.8f);
        aoeMarkerLine.startWidth = 0.25f;
        aoeMarkerLine.endWidth = 0.25f;
        aoeMarkerLine.useWorldSpace = true;
        aoeMarkerLine.loop = true;
        aoeMarkerLine.positionCount = 40;
        aoeMarkerLine.enabled = false;

        GameObject innerObj = new GameObject("GrenadeInnerMarker");
        innerMarkerLine = innerObj.AddComponent<LineRenderer>();
        innerMarkerLine.material = new Material(Shader.Find("Sprites/Default"));
        innerMarkerLine.startColor = new Color(0f, 0.8f, 1f, 0.8f);
        innerMarkerLine.endColor = new Color(0f, 0.8f, 1f, 0.8f);
        innerMarkerLine.startWidth = 0.15f;
        innerMarkerLine.endWidth = 0.15f;
        innerMarkerLine.useWorldSpace = true;
        innerMarkerLine.loop = true;
        innerMarkerLine.positionCount = 20;
        innerMarkerLine.enabled = false;
    }

    private void SpawnEquippedWeapon()
    {
        Transform socket = FindDeepChild(transform, "WeaponSocket") ?? FindDeepChild(transform, "handslot.r") ?? FindDeepChild(transform, "hand_r") ?? FindDeepChild(transform, "hand_R") ?? FindDeepChild(transform, "RightHand");
        int selectedWeaponID = PlayerPrefs.GetInt("SelectedWeaponID", 0);

        if (socket != null && weaponPrefabs != null && weaponPrefabs.Length > selectedWeaponID && weaponPrefabs[selectedWeaponID] != null)
        {
            currentWeapon = Instantiate(weaponPrefabs[selectedWeaponID], socket);
            currentWeapon.transform.localPosition = Vector3.zero;
            // Per-weapon hand rotation. Most prefabs are upright at identity; the
            // default sword (index 0) sits crooked in the hand, so correct it.
            Vector3 handRot = Vector3.zero;
            if (weaponHandRotations != null && weaponHandRotations.Length > selectedWeaponID)
                handRot = weaponHandRotations[selectedWeaponID];
            else if (selectedWeaponID == 0)
                handRot = new Vector3(90f, -540f, -535f);
            currentWeapon.transform.localRotation = Quaternion.Euler(handRot);
            // Disable any trail the prefab ships — several read as huge/curled.
            // We always build our own consistent one so EVERY weapon matches the
            // clean look of the default sword.
            foreach (var shipped in currentWeapon.GetComponentsInChildren<TrailRenderer>())
                if (shipped != null) { shipped.emitting = false; shipped.enabled = false; }
            weaponTrail = CreateWeaponTrail(currentWeapon);
            if (weaponTrail != null) weaponTrail.emitting = false;
        }
    }

    // Builds a short, tapered blade trail near the weapon tip. Additive + soft
    // so it glows subtly under bloom without smearing the screen. Emitting is
    // driven per-swing by TriggerWeaponTrail (and the StartSwing/EndSwing anim
    // events if the clip has them).
    private TrailRenderer CreateWeaponTrail(GameObject weapon)
    {
        if (weapon == null) return null;
        // Anchor at the ACTUAL blade tip. The old code hardcoded 1m up +Y, which
        // only fit the starter sword — longer/shorter bought weapons put the
        // trail point off the blade, so their trail read as crooked. Measure the
        // weapon's combined mesh bounds and anchor at the top-centre, converted
        // to weapon-local so it tracks the blade.
        var tip = new GameObject("BladeTrailPoint");
        // Straight onto the effects layer the minimap camera does not draw: the
        // trail faces the camera that renders it, so from the map's camera above
        // a swing was a wide ribbon across the map - most of all while chopping
        // trees and rocks, swing after swing.
        int fx = LayerMask.NameToLayer("TransparentFX");
        if (fx >= 0) tip.layer = fx;
        tip.transform.SetParent(weapon.transform, false);
        // Anchor at a FIXED ~0.85m up the blade in WORLD units, divided by the
        // weapon's world scale so a large / long / scaled weapon can't blow the
        // trail arc out. Measuring mesh bounds (previous attempts) ballooned the
        // trail on bigger/scaled weapons; a fixed world offset gives every weapon
        // the same tight, clean trail the default sword has.
        float sy = Mathf.Max(0.01f, weapon.transform.lossyScale.y);
        tip.transform.localPosition = new Vector3(0f, 0.85f / sy, 0f);

        var tr = tip.AddComponent<TrailRenderer>();
        tr.time = 0.11f;                       // tighter ribbon, no lingering curl
        tr.minVertexDistance = 0.03f;
        tr.numCornerVertices = 2;
        tr.numCapVertices = 2;
        tr.autodestruct = false;
        tr.emitting = false;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;
        tr.alignment = LineAlignment.View;

        // Taper the width to a point — thinner so it reads as a blade edge.
        tr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.09f), new Keyframe(1f, 0f));

        // Soft cool-white ribbon fading out.
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(0.8f, 0.9f, 1f), 0f), new GradientColorKey(new Color(0.5f, 0.7f, 1f), 1f) },
            new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = grad;

        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
        var mat = new Material(sh);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 1f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        tr.material = mat;

        // Keep it off the minimap like the other effects.
        VFXAutoFade.HideFromMinimap(tip);
        return tr;
    }

    private Coroutine weaponTrailRoutine;

    private void TriggerWeaponTrail(bool crit)
    {
        if (weaponTrail == null) return;
        // Warmer + slightly stronger on a crit.
        var grad = new Gradient();
        if (crit)
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.85f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.5f, 0.15f), 1f) },
                new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
        else
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.8f, 0.9f, 1f), 0f), new GradientColorKey(new Color(0.5f, 0.7f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0f, 1f) });
        weaponTrail.colorGradient = grad;

        weaponTrail.Clear();
        weaponTrail.emitting = true;
        if (weaponTrailRoutine != null) StopCoroutine(weaponTrailRoutine);
        weaponTrailRoutine = StartCoroutine(StopWeaponTrailRoutine());
    }

    private System.Collections.IEnumerator StopWeaponTrailRoutine()
    {
        // Emit only for the swing window, then stop so idle poses draw nothing.
        yield return new WaitForSeconds(0.22f);
        if (weaponTrail != null) weaponTrail.emitting = false;
        weaponTrailRoutine = null;
    }

    private void ReconnectUI()
    {
        if (hpFill != null) return;
        Image[] images = FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Image img in images)
        {
            string n = img.name.ToLower();
            string p = img.transform.parent != null ? img.transform.parent.name.ToLower() : "";
            bool isHP = n.Contains("hp") || p.Contains("hp");
            bool isXP = n.Contains("xp") || p.Contains("xp");
            bool isStamina = n.Contains("stamina") || n.Contains("dash") || p.Contains("stamina") || p.Contains("dash");

            if (isHP && n.Contains("fill") && !n.Contains("catchup")) hpFill = img;
            else if (isHP && n.Contains("catchup")) hpCatchupFill = img;
            else if (isXP && n.Contains("fill")) xpFill = img;
            else if (isStamina && n.Contains("fill"))
            {
                dashStaminaFill = img;
                // Remember what the designer picked BEFORE the low-stamina
                // tinting ever touches it, or the "back to normal" colour is
                // whatever the bar happened to be showing when it was found.
                if (!staminaBarBaseCaptured) { staminaBarBase = img.color; staminaBarBaseCaptured = true; }
            }
        }

        TextMeshProUGUI[] texts = FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (TextMeshProUGUI txt in texts)
        {
            string n = txt.name.ToLower();
            string p = txt.transform.parent != null ? txt.transform.parent.name.ToLower() : "";
            bool isHP = n.Contains("hp") || p.Contains("hp");

            if (isHP && (n.Contains("text") || n.Contains("val"))) hpText = txt;
            else if (IsHudLevelText(txt, n)) levelText = txt;
            else if (IsHudCrystalText(txt, n)) crystalText = txt;
        }
    }

    // ==== A NAME ALONE IS NOT THE HUD ====
    //
    // Any text in the scene whose name held "diamond" or "level" used to be
    // taken: the diamond amount on a notice-board card was rewritten to the
    // player's own balance as "Diamonds: 305", and the level-up panel's title
    // or a barracks level line could become the level badge. Only the HUD's
    // own shapes count now: the crystal count sits beside its Icon_Diamond,
    // and the level number is the player's, never a level-up or building one.
    private static bool IsHudCrystalText(TextMeshProUGUI txt, string n)
    {
        if (!(n.Contains("crystal") || n.Contains("diamond"))) return false;
        if (txt.GetComponentInParent<MissionPaperUI>(true) != null) return false;
        Transform parent = txt.transform.parent;
        return n.Contains("crystal") || (parent != null && parent.Find("Icon_Diamond") != null);
    }

    private static bool IsHudLevelText(TextMeshProUGUI txt, string n)
    {
        if (!(n.Contains("lvl") || n.Contains("level"))) return false;
        if (n.Contains("up") || n.Contains("current") || n.Contains("next")) return false;
        if (txt.GetComponentInParent<MissionPaperUI>(true) != null) return false;
        if (txt.GetComponentInParent<LevelUpManager>(true) != null) return false;
        return true;
    }

    private IEnumerator SpawnSafely()
    {
        if (characterController != null) characterController.enabled = false;
        yield return null;
        yield return null;

        GameObject spawnPoint = GameObject.Find("PlayerSpawnPoint");

        if (isCampMode)
        {
            bool loadedSave = false;
            if (PlayerPrefs.GetInt("HasCampSave", 0) == 1)
            {
                float cx = PlayerPrefs.GetFloat("CampPosX");
                float cy = PlayerPrefs.GetFloat("CampPosY");
                float cz = PlayerPrefs.GetFloat("CampPosZ");
                if (cy > -10f) { transform.position = new Vector3(cx, cy, cz); loadedSave = true; }
            }

            if (!loadedSave && spawnPoint != null) { transform.position = spawnPoint.transform.position; transform.rotation = spawnPoint.transform.rotation; }
            if (characterController != null) characterController.enabled = true;
            yield break;
        }

        if (PlayerPrefs.GetInt("IsContinuing", 0) == 1)
        {
            float savedX = PlayerPrefs.GetFloat("PlayerPosX", transform.position.x);
            float savedY = PlayerPrefs.GetFloat("PlayerPosY", transform.position.y);
            float savedZ = PlayerPrefs.GetFloat("PlayerPosZ", transform.position.z);
            transform.position = new Vector3(savedX, savedY, savedZ);
        }
        else
        {
            if (spawnPoint != null) { transform.position = spawnPoint.transform.position; transform.rotation = spawnPoint.transform.rotation; }
            else
            {
                float spawnX = 0f; float spawnZ = 0f; float spawnY = 20f;
                Vector3 skyPos = new Vector3(spawnX, 1000f, spawnZ);
                if (Physics.Raycast(skyPos, Vector3.down, out RaycastHit hit, 2000f)) spawnY = hit.point.y + 2f;
                else if (Terrain.activeTerrain != null) spawnY = Terrain.activeTerrain.SampleHeight(new Vector3(spawnX, 0, spawnZ)) + Terrain.activeTerrain.transform.position.y + 2f;
                transform.position = new Vector3(spawnX, spawnY, spawnZ);
            }
        }
        if (characterController != null) characterController.enabled = true;
    }

    private IEnumerator FireCampHints()
    {
        yield return new WaitForSecondsRealtime(2.5f);
        AchievementSystem.Unlock("HOMESTEAD");
        if (TutorialHints.Instance == null) yield break;
        TutorialHints.Instance.ShowIfNew("CampOverview",
            "Welcome to camp — your safe hub. Walk up to a building slot and press <b>F</b> to inspect or build. Pick missions at the Notice Board.");
    }

    private IEnumerator FireOnboardingHints()
    {
        // Give the world a beat to settle so the very first prompt doesn't fight
        // the title cinematic / region name reveal.
        yield return new WaitForSecondsRealtime(2.5f);
        if (TutorialHints.Instance == null) yield break;

        TutorialHints.Instance.ShowIfNew("Move",
            "WASD to move, mouse to look. Hold <b>SHIFT</b> to dash and slip past attacks.");

        // Teach the PRIMARY weapon upfront. The old flow only surfaced this the
        // first time the player happened to press LMB, so a new player was told
        // to dash and throw grenades but never that LMB is their main attack.
        // Same "Attack" key AND identical string as the on-swing hint, so that
        // one dedupes away and this reuses the existing localized entry.
        yield return new WaitForSecondsRealtime(4f);
        TutorialHints.Instance.ShowIfNew("Attack",
            "Hold <b>LMB</b> to chain melee swings. Killing enemies grows the STACK — every 15 stacks adds a damage multiplier.", 6f);

        if (grenadePrefab != null)
        {
            yield return new WaitForSecondsRealtime(8f);
            TutorialHints.Instance.ShowIfNew("Grenade",
                "Hold <b>RMB</b> to aim a grenade. Time slows while aiming. Release to throw.");
        }
    }

    private void ApplyMetaUpgrades()
    {
        // The "Meta" perk levels (MetaHealth/Speed/Magnet/Armor/Damage) had no
        // purchase UI anywhere — SetUpgradeLevel was never called, so they were
        // always 0 and only inflated the Power score with phantom levels. The
        // dead system was removed; progression comes from gear + the forge.
        // Base combat multiplier starts neutral (was 1 + MetaDamage*0.1).
        globalDamageMultiplier = 1f;

        float weaponDmgBonus = PlayerPrefs.GetFloat("EquippedWeaponDamage", 0f);
        meleeDamage += weaponDmgBonus;

        // Weapon crit — now sourced from the equipped weapon (the shop finally
        // writes EquippedWeaponCrit; before, this key was never set so crit was
        // permanently the 5% default and weapon critChance/perLevel were dead).
        globalCritChance = Mathf.Clamp(PlayerPrefs.GetFloat("EquippedWeaponCrit", 0.05f), 0f, MAX_CRIT_CHANCE);

        // Weapon attack speed → attack cooldown. Normalised against the starter
        // weapon's 1.0 so only the bonus ABOVE baseline speeds you up, dampened
        // and floored so the best weapon can't trivialise the attack loop.
        if (baseAttackCooldown <= 0f) baseAttackCooldown = attackCooldown;
        float atkSpd = PlayerPrefs.GetFloat("EquippedWeaponAttackSpeed", 1f);
        float atkSpdBonus = Mathf.Max(0f, atkSpd - 1f) * ATTACK_SPEED_SCALE;
        attackCooldown = Mathf.Max(MIN_ATTACK_COOLDOWN, baseAttackCooldown / (1f + atkSpdBonus));

        // Armor defences — HP bonus + damage reduction were written by the shop
        // but never applied (armor was only a Power number). Now armor actually
        // protects: HP scaled by ARMOR_HP_SCALE, reduction by ARMOR_DR_SCALE and
        // capped so a full set is tanky, not invincible.
        float armorHP = PlayerPrefs.GetFloat("EquippedArmorHealth", 0f);
        maxHealth += armorHP * ARMOR_HP_SCALE;
        float armorDR = PlayerPrefs.GetFloat("EquippedArmorReduction", 0f);
        damageReduction = Mathf.Clamp(damageReduction + armorDR * ARMOR_DR_SCALE, 0f, MAX_TOTAL_DR);

        // ==== THIS READ THE WRONG KEY, SO IT WAS ALWAYS ZERO ====
        //
        // It asked for "SaveBld_Forge". The Forge's buildingID is "Forge_01", so
        // CampBuilding saves to "SaveBld_Forge_01", and nothing in the project
        // has ever written the shorter name. The level came back 0 every time
        // and the bonus was never applied — while the building's panel, its
        // first-open hint and seven localisations all promised up to +15%.
        //
        // The key and the curve now live in one place, next to the building that
        // owns them, so the two cannot drift apart again.
        globalDamageMultiplier += CampBuilding.ForgeDamageBonus;
    }

    // Բ�� ����̲��ֲ�: ������ ��� �������� �������
    private void CheckStack()
    {
        if (isCampMode) return;

        stackCheckTimer -= Time.deltaTime;
        if (stackCheckTimer > 0f) return;
        stackCheckTimer = 0.25f;

        int count = Physics.OverlapSphereNonAlloc(transform.position, stackRadius, s_overlapBuffer, 1 << 9, QueryTriggerInteraction.Ignore);
        currentStack = 0;
        for (int i = 0; i < count; i++) { if (s_overlapBuffer[i].CompareTag("Enemy")) currentStack++; }

        if (currentStack >= 30) currentMultiplier = 5;
        else if (currentStack >= 20) currentMultiplier = 4;
        else if (currentStack >= 15) currentMultiplier = 2;
        else currentMultiplier = 1;

        // Milestone auras — fire ONCE on crossing each threshold, reset when the
        // stack drops back below so re-stacking re-triggers them.
        if (currentStack >= 15 && !stack15Fired) { stack15Fired = true; SpawnFeelFX(stack15VFX, attach: true, life: 2f); }
        else if (currentStack < 15) stack15Fired = false;
        if (currentStack >= 30 && !stack30Fired) { stack30Fired = true; SpawnFeelFX(stack30VFX, attach: true, life: 3f); }
        else if (currentStack < 30) stack30Fired = false;

        // ==== A TIER CHANGE WAS ENTIRELY SILENT ====
        //
        // Two of the three tiers had an aura and none of them had a sound, and
        // the 20-enemy step to x4 — the single biggest jump in damage the game
        // hands out — had nothing at all. The reward for standing in the middle
        // of a crowd arrived as a particle system the player is far too busy to
        // look at.
        //
        // A rising tier is worth hearing; a falling one is not, because losing
        // the multiplier is already announced by everything around you dying.
        if (currentMultiplier > _lastStackMultiplier)
        {
            if (currentStack >= 20 && currentStack < 30)
                SpawnFeelFX(stack15VFX, attach: true, life: 2f);   // the tier nothing marked

            if (AudioManager.Instance != null)
                AudioManager.Instance.PlaySFX(currentMultiplier >= 5 ? AudioID.Boss_Enrage : AudioID.Player_Crit);

            CameraShakeUtil.TryShake(currentMultiplier >= 5 ? 0.35f : 0.2f, 0.18f);
        }
        _lastStackMultiplier = currentMultiplier;

        if (currentMultiplier > 1)
        {
            if (TutorialHints.Instance != null)
                TutorialHints.Instance.ShowIfNew("Stack",
                    "STACK = enemies near you. At 15+ you start dealing multiplied damage. At 30+ you become a typhoon — but you also lose acceleration.", 6f);
            AchievementSystem.Unlock("STACK_15");
        }

        if (stackText != null)
        {
            stackText.text = LocalizationManager.Tr("STACK: {0}  |  x{1}", currentStack, currentMultiplier);
            if (currentStack >= 30) stackText.color = Color.red;
            else if (currentStack >= 15) stackText.color = Color.yellow;
            else stackText.color = Color.white;
        }
    }

    // Swinging SLOWS the player instead of nailing them down.
    //
    // It used to be LockAction("Attack", 0.6f): a hard lock that zeroed momentum
    // and blocked input — and since attackCooldown is also 0.6, a player who kept
    // attacking was frozen essentially the whole time. That was survivable while
    // enemies also had to stop to swing. They no longer do: they now bring the
    // weapon up while closing. Leaving the player rooted against that would have
    // made the fight one-sided in a way the enemy change never intended.
    //
    // The answer is NOT "attack freely at full speed" — that removes commitment
    // from combat entirely and every fight collapses into holding forward and
    // mashing. It is the same deal the enemies got: keep moving through the
    // swing, at a speed that makes the choice cost something, and plant nothing.
    //
    // Dash stays available mid-swing on purpose. It is the escape valve for
    // exactly the situation being complained about — caught mid-animation with
    // three skeletons converging — and it already costs a cooldown, so it is a
    // decision rather than a free out.
    //
    // The pattern is the project's own: aiming a grenade has always slowed the
    // player to 40% rather than rooting them.
    private void SwingAttack()
    {
        _swingCancelled = false;
        attackWalkEndTime = Time.unscaledTime + attackCommitTime;
        if (anim != null)
        {
            anim.ResetTrigger("Attack");
            anim.SetTrigger("Attack");
        }
    }

    // ==== A CANCELLED SWING STAYS CANCELLED ====
    //
    // The first attempt at this checked IsBlocking inside ExecuteAttack, which
    // runs at the swing's contact frame. That is not the same question. The
    // player can raise the guard and drop it again before the blow lands — the
    // guard is down by the time the check runs, the check passes, and the hit
    // connects. Tap-block became a way to swing for free rather than a way to
    // cancel.
    //
    // So the DECISION is recorded when the guard goes up, and the contact frame
    // only reads it. The flag clears when the next swing starts.
    private bool _swingCancelled;
    // At most one PUNISH per this many seconds — see the note in the melee hit.
    private const float PunishCooldown = 1.25f;
    private float _nextPunishAllowed;

    public void CancelSwing()
    {
        // Called on every guard raise, including ones with no swing in flight.
        // That is harmless: SwingAttack clears the flag at the start of each
        // swing, so a stale true can never block a later, legitimate one.
        _swingCancelled = true;
        attackWalkEndTime = 0f;          // the swing's movement penalty goes with it

        if (anim == null) return;

        // ==== THE CLIP HAS TO BE LEFT, NOT JUST UNTRIGGERED ====
        //
        // ResetTrigger does nothing once the state has already been entered, and
        // that is the whole of what this used to do. The swing kept playing on
        // the ActionLayer while the Block layer simply drew over the top of it —
        // so raising the guard HID the attack rather than stopping it, and
        // lowering the guard again revealed a swing still in progress, which
        // then reached its contact frame and asked to deal damage.
        //
        // The attack states live on ActionLayer, whose rest state is Empty.
        // Crossfading that layer back to Empty is what actually ends the swing:
        // the clip stops, so its animation event never arrives, and there is
        // nothing left underneath to reappear when the shield drops.
        anim.ResetTrigger("Attack");

        int action = anim.GetLayerIndex(ActionLayerName);
        if (action >= 0) anim.CrossFade(ActionRestState, 0.08f, action);
    }

    // Named rather than indexed: a layer added or reordered in the controller
    // would silently make a hardcoded index cancel the wrong thing.
    private const string ActionLayerName = "ActionLayer";
    private const string ActionRestState = "Empty";

    private void LockAction(string trigger, float duration, bool keepMomentum = false)
    {
        actionLockEndTime = Time.unscaledTime + duration;
        // A hit should not delete the run the player was already doing. Zeroing
        // momentum is right for a deliberate action (a swing roots you); it is
        // wrong for being grazed, because it means every touch reverses the
        // escape you were mid-way through.
        if (!keepMomentum) currentVelocityMove = Vector3.zero;

        if (anim != null)
        {
            if (!keepMomentum) anim.SetFloat("Speed", 0f);
            anim.ResetTrigger(trigger);
            anim.SetTrigger(trigger);
        }
    }

    private void CancelGrenadeAim()
    {
        isAimingGrenade = false;

        if (!isBulletTime)
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
        }

        if (trajectoryLine != null) trajectoryLine.positionCount = 0;
        if (aoeMarkerLine != null) aoeMarkerLine.enabled = false;
        if (innerMarkerLine != null) innerMarkerLine.enabled = false;
    }

    private Transform GetClosestEnemyForFocus(float maxDist, float maxAngle)
    {
        // ==== THIS WAS UNMASKED, AND THAT IS A TARGETING BUG ====
        //
        // No layer mask means ~0 — every layer — and with the project's
        // m_QueriesHitTriggers on, every trigger volume too. The loop then
        // filtered by tag, so the work was thrown away; but s_overlapBuffer is
        // 64 entries, and standing in a wood there are easily 64 tree, bush,
        // prop and trigger colliders inside the search radius. Once the buffer
        // is full the enemy the player is trying to face is simply not in it, so
        // the soft-lock quietly stops finding targets in exactly the terrain
        // where it matters most.
        //
        // Damageable (layer 9) is the same mask CheckStack already uses.
        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, maxDist, s_overlapBuffer,
                                                     1 << 9, QueryTriggerInteraction.Ignore);
        Transform bestTarget = null;
        float minDist = float.MaxValue;

        Vector3 playerForward = transform.forward;
        playerForward.y = 0;

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = s_overlapBuffer[i];
            if (hit.CompareTag("Enemy"))
            {
                Vector3 dir = hit.transform.position - transform.position;
                dir.y = 0;
                float dist = dir.magnitude;
                float angle = Vector3.Angle(playerForward, dir.normalized);

                if (dist < maxDist && angle < maxAngle)
                {
                    if (dist < minDist) { minDist = dist; bestTarget = hit.transform; }
                }
            }
        }
        return bestTarget;
    }

    private void Update()
    {
        if (isDead) return;

        ControllerWatchdog();

        SaveCampHeartbeat();

        TickStamina();

        if (dashStaminaFill != null)
        {
            // The pool itself, not a cooldown. Lerped so a spend reads as the
            // bar draining rather than snapping, which is the difference
            // between a resource and a light switch.
            float dashTarget = Mathf.Lerp(dashStaminaFill.fillAmount, Stamina01, Time.unscaledDeltaTime * 15f);
            if (Mathf.Abs(dashTarget - lastDashStaminaFill) > 0.001f)
            {
                dashStaminaFill.fillAmount = dashTarget;
                lastDashStaminaFill = dashTarget;
            }

            BindStaminaCharges();
            if (_staminaReady != null)
            {
                // ==== CHARGES, NOT A FUEL GAUGE ====
                //
                // A dash costs a fixed slice of the pool and cannot be taken
                // with less, so a bar stopped at 5-24% looked like stamina in
                // hand while the dash was refused. The pool now reads as
                // charges: the dashes the player can take right now are bright,
                // the one still filling is the dim part behind them, and the
                // dividers fall where each dash's cost does.
                float cost = Mathf.Max(1f, dashStaminaCost);
                float max = Mathf.Max(1f, MaxStaminaTotal);
                int ready = Mathf.FloorToInt(Stamina / cost + 0.0001f);
                _staminaReady.fillAmount = Mathf.Lerp(_staminaReady.fillAmount, Mathf.Clamp01(ready * cost / max), Time.unscaledDeltaTime * 15f);
                _staminaReady.color = staminaLocked ? new Color(0.55f, 0.18f, 0.18f) : _staminaReadyBase;
                dashStaminaFill.color = staminaLocked ? new Color(0.32f, 0.11f, 0.11f)
                                                      : new Color(staminaBarBase.r * 0.55f, staminaBarBase.g * 0.55f, staminaBarBase.b * 0.55f, 1f);
                if (_staminaCharges != null) LayOutStaminaCharges(Mathf.Max(1, Mathf.RoundToInt(max / cost)));
            }
            else
            {
                // A bar without the charge parts (an older scene): colour is the
                // warning. A player watching a crowd has no attention spare for
                // reading a bar's length, but they will catch it going red in
                // their peripheral vision.
                Color bar = staminaLocked ? new Color(0.55f, 0.18f, 0.18f)
                          : Stamina01 < 0.15f ? Color.Lerp(new Color(0.9f, 0.2f, 0.2f), Color.white,
                                                           Mathf.PingPong(Time.unscaledTime * 4f, 1f) * 0.4f)
                          : Stamina01 < 0.35f ? new Color(0.95f, 0.65f, 0.2f)
                          : staminaBarBase;
                dashStaminaFill.color = bar;
            }
        }

        float targetHpFill = currentHealth / maxHealth;
        if (hpFill != null && Mathf.Abs(targetHpFill - lastHpFill) > 0.0005f)
        {
            hpFill.fillAmount = targetHpFill;
            lastHpFill = targetHpFill;
        }

        // Smoothly drain the white catch-up bar down to the current HP. The old
        // code had a write-gate (|Δ| > 0.0005) COARSER than its snap threshold,
        // so the bar could park a hair above the red fill and never get written
        // to target — leaving a permanent white sliver (very visible under an
        // archer's steady chip damage). Now it always writes while converging and
        // snaps the final sliver clean.
        if (hpCatchupFill != null)
        {
            float cur = hpCatchupFill.fillAmount;
            if (cur > targetHpFill + 0.0002f)
            {
                float catchup = Mathf.Lerp(cur, targetHpFill, Time.unscaledDeltaTime * uiLerpSpeed);
                if (catchup - targetHpFill < 0.004f) catchup = targetHpFill; // snap last sliver
                hpCatchupFill.fillAmount = catchup;
                lastHpCatchupFill = catchup;
            }
            else if (cur < targetHpFill)
            {
                hpCatchupFill.fillAmount = targetHpFill; // healing → white catches up instantly
                lastHpCatchupFill = targetHpFill;
            }
        }

        TickXpGain();

        float targetXpFill = currentXP / xpToNextLevel;
        if (xpFill != null && visualXP < currentXP)
        {
            visualXP = Mathf.Lerp(visualXP, currentXP, Time.unscaledDeltaTime * uiLerpSpeed);
            float xpAmt = visualXP / xpToNextLevel;
            if (Mathf.Abs(xpAmt - lastXpFill) > 0.0005f)
            {
                xpFill.fillAmount = xpAmt;
                lastXpFill = xpAmt;
            }
        }

        CheckStack();

        if (dodgeWindowTimer > 0) dodgeWindowTimer -= Time.unscaledDeltaTime;

        // Not in a shipped build. This was live for every player: one stray F10
        // and they are walking through the world with no idea why, and no way
        // back except guessing the same key again.
        if (DevCheats.Enabled && Input.GetKeyDown(KeyCode.F10))
        {
            isNoclip = !isNoclip;
            if (characterController != null) characterController.enabled = !isNoclip;
        }
        else if (!DevCheats.Enabled && isNoclip)
        {
            // Belt: a saved or inherited state can never leave a release build
            // flying.
            isNoclip = false;
            if (characterController != null) characterController.enabled = true;
        }

        if (isNoclip)
        {
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            float up = 0f;
            if (Input.GetKey(KeyCode.Space)) up = 1f;
            if (Input.GetKey(KeyCode.LeftControl)) up = -1f;

            Vector3 ncForward = mainCameraTransformCached.forward;
            Vector3 ncRight = mainCameraTransformCached.right;

            Vector3 dir = (ncForward * v + ncRight * h + Vector3.up * up).normalized;
            transform.position += dir * noclipSpeed * Time.unscaledDeltaTime;
            return;
        }

        // Block WASD when paused (Time.timeScale == 0 covers both the
        // regular pause menu and any cinematic that freezes the game)
        // and while a tutorial hint is on screen — without this the
        // player could still pivot through the air while reading the
        // pause menu or hovering a hint.
        // LoadingManager.isLoading is OR'd in so loading transitions
        // freeze input WITHOUT writing to `isControlBlocked` — otherwise
        // the loader clobbers the tutorial's intended block state on
        // scene-in (Level1_QuestManager.Start races the loader's post-
        // load unblock).
        bool loaderLocking = LoadingManager.Instance != null && LoadingManager.Instance.isLoading;
        bool isCurrentlyLocked = isControlBlocked || loaderLocking || Time.unscaledTime < actionLockEndTime || TutorialPanelUI.IsTutorialActive || Time.timeScale == 0f || TutorialHints.IsAnyHintShowing;
        Vector3 inputDir = Vector3.zero;

        if (!isCurrentlyLocked)
        {
            inputDir = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical")).normalized;

            if (Input.GetKeyDown(KeyCode.LeftShift) && Time.unscaledTime >= lastDashTime + dashCooldown
                && TrySpendStamina(dashStaminaCost))
            {
                if (!isAimingGrenade)
                {
                    // PerfectDodge needs a live threat window which never opens
                    // in camp, so skip it there and go straight to a normal dash.
                    if (!isCampMode && dodgeWindowTimer > 0f) StartCoroutine(PerfectDodgeSequence(inputDir));
                    else StartCoroutine(DashRoutine(inputDir, false));
                }
            }
        }

        if (isDashing || mainCameraTransformCached == null) return;

        Vector3 camForward = mainCameraTransformCached.forward;
        Vector3 camRight = mainCameraTransformCached.right;
        camForward.y = 0f; camRight.y = 0f;
        camForward.Normalize(); camRight.Normalize();

        Vector3 targetMoveDirection = Vector3.zero;

        if (inputDir.magnitude >= 0.1f)
        {
            targetMoveDirection = (camForward * inputDir.z + camRight * inputDir.x).normalized;
            Quaternion targetRotation = Quaternion.LookRotation(targetMoveDirection);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.unscaledDeltaTime);
        }
        else if (!isCurrentlyLocked && !isCampMode)
        {
            // Բ�� ����̲��ֲ�: ������ ������ ��� ������ �� ����� ����
            focusCheckTimer -= Time.unscaledDeltaTime;
            if (focusCheckTimer <= 0f)
            {
                focusCheckTimer = 0.2f;
                currentFocusEnemy = GetClosestEnemyForFocus(4f, 60f);
            }

            if (currentFocusEnemy != null)
            {
                Vector3 dirToEnemy = (currentFocusEnemy.position - transform.position).normalized;
                dirToEnemy.y = 0;
                if (dirToEnemy.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(dirToEnemy);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, (rotationSpeed / 2f) * Time.unscaledDeltaTime);
                }
            }
        }

        float currentAccel = (!isCampMode && currentStack >= 30) ? dragAcceleration : normalAcceleration;
        // A raised shield is heavy. Slowing to a walk is what makes holding it
        // a commitment rather than a free permanent state — the player has to
        // choose between covering themselves and getting anywhere.
        bool guarding = PlayerBlock.Instance != null && PlayerBlock.Instance.IsBlocking;
        float actualSpeed = isAimingGrenade ? moveSpeed * 0.4f
                          : guarding ? moveSpeed * PlayerBlock.Instance.blockMoveMultiplier
                          : IsAttackWalking ? moveSpeed * attackMoveSpeedMult
                          : moveSpeed;
        float dt = isBulletTime || isAimingGrenade ? Time.unscaledDeltaTime : Time.deltaTime;

        if (inputDir.magnitude >= 0.1f) currentVelocityMove = Vector3.Lerp(currentVelocityMove, targetMoveDirection * actualSpeed, currentAccel * dt);
        else currentVelocityMove = Vector3.Lerp(currentVelocityMove, Vector3.zero, currentAccel * dt);

        float safeDeltaTime = Mathf.Min(dt, 0.05f);

        if (!isCurrentlyLocked && canJump && Input.GetButtonDown("Jump") && characterController.isGrounded)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        float yVelocityBeforeMove = velocity.y;
        if (isSwimming)
        {
            // Buoyancy instead of gravity: ease toward the rise/sink speed the
            // water state asks for, so he settles at the surface rather than
            // accelerating downward forever.
            velocity.y = Mathf.Lerp(velocity.y, swimVerticalVelocity, 1f - Mathf.Exp(-8f * safeDeltaTime));
        }
        else if (characterController.enabled) velocity.y += gravity * safeDeltaTime;
        else
        {
            // Nothing moves him while the controller is off, so nothing should
            // build up either: falling speed piled up here for as long as he
            // was held, and the first frame back on he hit the ground at it.
            // A controller that was off means he was just put somewhere, and
            // settling there is not a landing worth a sound.
            velocity.y = 0f;
            _quietLandingUntil = Mathf.Max(_quietLandingUntil, Time.unscaledTime + 1f);
        }

        if (characterController.enabled)
        {
            characterController.Move((currentVelocityMove + velocity) * safeDeltaTime);
        }

        bool ccGroundedThisFrame = characterController.isGrounded;
        if (ccGroundedThisFrame) lastGroundedRealTime = Time.unscaledTime;

        // Coyote-grounded: keep the player "grounded" for ~120ms after the CC
        // last touched ground, as long as they're not actively rising (i.e.
        // genuine jumps still register as airborne). This matches what
        // animation typically wants and stops the IsGrounded param from
        // flickering when the CC steps up over micro-bumps.
        bool isGroundedNow = ccGroundedThisFrame
            || (Time.unscaledTime - lastGroundedRealTime < COYOTE_GROUND_WINDOW && velocity.y <= 0.5f);

        if (!wasGroundedLastFrame && isGroundedNow && Time.unscaledTime >= _quietLandingUntil)
        {
            // Landing sound fires on a REAL landing from a height (fall/jump),
            // scaled by how hard the drop was — not at the end of a dash on flat
            // ground. Anything softer than a jump (-8) is just a step and stays
            // silent.
            if (yVelocityBeforeMove < -8f && AudioManager.Instance != null)
                AudioManager.Instance.PlaySFX(AudioID.Player_Land);

            if (yVelocityBeforeMove <= hardLandingVelocityThreshold)
            {
                if (hardLandingVFX != null) hardLandingVFX.Play();
                if (cameraFollow != null) cameraFollow.TriggerShake(0.2f, 0.25f);
                InputCompat.Rumble(0.6f, 0.2f, 0.16f);
            }
            else if (yVelocityBeforeMove < -5f)
            {
                if (runDustParticles != null) runDustParticles.Emit(2);
            }
        }

        if (isGroundedNow && velocity.y < 0) velocity.y = -2f;

        // Ground-snap: if we're descending slowly and ground is right below
        // (within ~0.5m), pin the vertical velocity. This prevents the player
        // from "floating" off the top of small bumps for a few frames after a
        // step-up, which is what usually triggered the fall/T-pose animation.
        if (!ccGroundedThisFrame && velocity.y < 0f && velocity.y > -8f)
        {
            if (Physics.SphereCast(transform.position + Vector3.up * 0.4f, 0.2f, Vector3.down, out RaycastHit groundHit, 0.7f, GetGrenadeBlockerMask(), QueryTriggerInteraction.Ignore))
            {
                if (!groundHit.collider.CompareTag("Player")) velocity.y = -2f;
            }
        }

        wasGroundedLastFrame = isGroundedNow;

        UpdateFootstepFallback(isGroundedNow);

        if (visualModel != null && visualModel != transform && !isCampMode)
        {
            Vector3 localVel = transform.InverseTransformDirection(currentVelocityMove);
            float leanX = (localVel.z / moveSpeed) * 8f;
            float leanZ = -(localVel.x / moveSpeed) * 10f;

            Quaternion targetLean = Quaternion.Euler(leanX, 0, leanZ);
            visualModel.localRotation = Quaternion.Slerp(visualModel.localRotation, targetLean, Time.deltaTime * 18f);
        }

        bool isVisuallyGrounded = isGroundedNow;
        if (!isVisuallyGrounded && velocity.y <= 1f)
        {
            // Was: LayerMask.GetMask("Default", "Terrain", "Ground") — but this
            // project has no Terrain / Ground layers (see TagManager.asset).
            // The mask silently resolved to "Default only", so the raycast
            // missed the actual terrain (which sits on the Nature layer) and
            // the animator's IsGrounded param flipped to false every time
            // the player walked DOWN a slope. The visible result was the
            // hovering T-pose during descents because the fall transition
            // played in mid-air.
            // GetGrenadeBlockerMask already includes Default + Nature +
            // Obstacles, which is exactly what "is there ground under me"
            // wants here too. Widened the cast (sphere not raycast, 0.9m
            // vs 0.4m) so even fast descents catch the terrain reliably.
            if (Physics.SphereCast(transform.position + Vector3.up * 0.3f, 0.25f, Vector3.down, out RaycastHit groundHit, 0.9f, GetGrenadeBlockerMask(), QueryTriggerInteraction.Ignore))
            {
                if (!groundHit.collider.CompareTag("Player")) isVisuallyGrounded = true;
            }
        }

        if (anim != null)
        {
            anim.SetFloat("Speed", currentVelocityMove.magnitude);
            // Submerged past the waist, the airborne pose (arms out to the
            // sides) reads as treading water — so report "not grounded" to the
            // animator while swimming, without touching the real ground state
            // the movement code uses.
            anim.SetBool("IsGrounded", isVisuallyGrounded && !isSwimming);
            if (isSwimming) SetAnimBoolIfPresent("InWater", true);
            else SetAnimBoolIfPresent("InWater", false);

            Vector3 localVelocity = transform.InverseTransformDirection(currentVelocityMove);
            anim.SetFloat("MoveX", Mathf.Clamp(localVelocity.x / moveSpeed, -1f, 1f));
            anim.SetFloat("MoveZ", Mathf.Clamp(localVelocity.z / moveSpeed, -1f, 1f));

            if (isGroundedNow && !isCurrentlyLocked)
            {
                if (!isCampMode)
                {
                    // No swinging a weapon while treading water.
                    if (Input.GetMouseButtonDown(0) && !isSwimming)
                    {
                        // NOT WHILE THE GUARD IS UP.
                        //
                        // The swing was never blocked before, and the Block
                        // override layer simply hid it: the player attacked from
                        // behind their shield, dealing damage while immune, and
                        // the moment they lowered the guard the animation became
                        // visible and read as an instant free attack. Both halves
                        // of that are wrong. Guarding and swinging are opposite
                        // choices, and the whole block-and-counter loop only
                        // exists because you have to drop one to do the other.
                        bool guardUp = PlayerBlock.Instance != null && PlayerBlock.Instance.IsBlocking;
                        if (!guardUp && !isAimingGrenade && Time.unscaledTime >= lastAttackTime + attackCooldown)
                        {
                            lastAttackTime = Time.unscaledTime;

                            Transform combatTarget = GetClosestEnemyForFocus(7f, 90f);
                            if (combatTarget != null)
                            {
                                Vector3 attackDir = (combatTarget.position - transform.position).normalized;
                                attackDir.y = 0;
                                transform.rotation = Quaternion.LookRotation(attackDir);
                            }
                            else if (camForward.sqrMagnitude > 0.01f)
                            {
                                transform.rotation = Quaternion.LookRotation(camForward);
                            }

                            int randAnim = Random.Range(0, 3);
                            if (randAnim == lastAttackIndex) randAnim = (randAnim + 1) % 3;
                            lastAttackIndex = randAnim;

                            if (anim != null) anim.SetInteger("AttackIndex", randAnim);
                            SwingAttack();
                        }
                        else if (isAimingGrenade) CancelGrenadeAim();
                    }

                    // Aim-mode: HOLD (default) aims while RMB is held and
                    // throws on release; TOGGLE starts aiming on the first
                    // RMB click and throws on the second. Controlled by
                    // the Settings_HoldToggleSprint key (there is no sprint
                    // — the key was repurposed; relabel its toggle text to
                    // "Hold to Aim" in the settings prefab).
                    bool aimHold = GameplaySettings.GrenadeAimHold;
                    // No grenades while swimming — both hands are busy.
                    if (isSwimming && isAimingGrenade) CancelGrenadeAim();

                    if (Input.GetMouseButtonDown(1) && !isSwimming && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Lvl_1")
                    {
                        if (!isAimingGrenade)
                        {
                            if (Time.unscaledTime >= lastGrenadeTime + grenadeCooldown)
                            {
                                isAimingGrenade = true;

                                if (!isBulletTime)
                                {
                                    Time.timeScale = aimSlowMotion;
                                    Time.fixedDeltaTime = 0.02f * Time.timeScale;
                                }

                                if (trajectoryLine != null)
                                {
                                    trajectoryLine.positionCount = linePoints;
                                    ResetTrajectoryGradient();
                                    trajectoryLine.textureMode = LineTextureMode.Stretch;
                                }
                                if (aoeMarkerLine != null) aoeMarkerLine.enabled = true;
                                if (innerMarkerLine != null) innerMarkerLine.enabled = true;
                            }
                        }
                        else if (!aimHold)
                        {
                            // Toggle mode: a second RMB click throws.
                            CancelGrenadeAim();
                            if (isGroundedNow) LockAction("Throw", 0.4f);
                            else ExecuteThrow();
                        }
                    }
                }
            }

            // Update the aim while aiming — hold mode requires RMB held,
            // toggle mode aims continuously until the throw click.
            bool aimHoldMode = GameplaySettings.GrenadeAimHold;
            if (!isCampMode && !isCurrentlyLocked && isAimingGrenade
                && (!aimHoldMode || Input.GetMouseButton(1)))
                UpdateGrenadeAiming();

            // Hold mode: release throws. (Toggle mode throws via the
            // second click above.) The locked-state fallback still throws
            // so a hit/action mid-aim doesn't strand a live aim.
            if (!isCampMode && aimHoldMode
                && (!isCurrentlyLocked && Input.GetMouseButtonUp(1) || (isCurrentlyLocked && isAimingGrenade)))
            {
                if (isAimingGrenade)
                {
                    CancelGrenadeAim();
                    if (isGroundedNow) LockAction("Throw", 0.4f);
                    else ExecuteThrow();
                }
            }
            else if (!isCampMode && !aimHoldMode && isCurrentlyLocked && isAimingGrenade)
            {
                // Toggle mode safety: if the player gets locked (hit /
                // action) mid-aim, throw rather than stranding the aim.
                CancelGrenadeAim();
                ExecuteThrow();
            }
        }

        if (!isCampMode && currentHealth < maxHealth && healthRegenRate > 0)
        {
            // Regen on SCALED time, not `dt`. While aiming a grenade / in
            // perfect-dodge bullet-time `dt` is unscaled, so the player healed
            // at real-world rate while the world crawled at 0.25-0.4x — up to
            // ~4x effective regen, i.e. an infinite-heal exploit from holding aim.
            currentHealth += healthRegenRate * Time.deltaTime;
            currentHealth = Mathf.Min(currentHealth, maxHealth);
            UpdateHUD();
        }

        // Low-health heartbeat warning: on below 25% HP (alive, in combat), off
        // once healed back above the threshold. AudioManager de-dupes the loop.
        if (AudioManager.Instance != null)
        {
            bool danger = !isCampMode && currentHealth > 0f && currentHealth <= maxHealth * 0.25f;
            AudioManager.Instance.SetLowHealthWarning(danger);
        }
    }

    // Layer mask used to detect both aim-raycast and trajectory collisions.
    // Cached so we don't rebuild it every frame while aiming.
    private static int s_grenadeAimMask = -1;
    private static int s_grenadeBlockerMask = -1;

    // This project's layer setup (see ProjectSettings/TagManager.asset)
    // doesn't include literal "Terrain" / "Ground" / "Foliage" names.
    // Terrain in GameScene sits on the "Nature" layer (15), so the prior
    // masks resolved to "Default only" — the sphere cast had nothing to
    // terminate against, the simulation ran out the entire 64-step loop,
    // and the marker landed wherever flight time happened to dump it
    // (often off-map). Build the masks from layers we actually know to
    // exist, with safe fallbacks so projects that DO use the canonical
    // names still work.
    private static int BuildGrenadeMask()
    {
        int mask = 0;
        string[] candidates = { "Default", "Nature", "Obstacles", "InvisibleWall", "Terrain", "Ground", "Foliage" };
        for (int i = 0; i < candidates.Length; i++)
        {
            int layer = LayerMask.NameToLayer(candidates[i]);
            if (layer >= 0) mask |= 1 << layer;
        }
        if (mask == 0) mask = ~0; // last-resort: hit everything; better than hitting nothing
        return mask;
    }

    private static int GetGrenadeAimMask()
    {
        if (s_grenadeAimMask == -1) s_grenadeAimMask = BuildGrenadeMask();
        return s_grenadeAimMask;
    }

    private static int GetGrenadeBlockerMask()
    {
        if (s_grenadeBlockerMask == -1) s_grenadeBlockerMask = BuildGrenadeMask();
        return s_grenadeBlockerMask;
    }

    private void UpdateGrenadeAiming()
    {
        Ray ray = mainCameraCached.ScreenPointToRay(Input.mousePosition);
        Vector3 hitPoint = transform.position + transform.forward * 5f;
        int aimMask = GetGrenadeAimMask();

        if (Physics.Raycast(ray, out RaycastHit hit, 100f, aimMask))
        {
            hitPoint = hit.point;
        }
        else
        {
            Plane groundPlane = new Plane(Vector3.up, new Vector3(0, transform.position.y, 0));
            if (groundPlane.Raycast(ray, out float enter)) hitPoint = ray.GetPoint(enter);
        }

        // Aim at the GROUND under the cursor, always.
        //
        // Enemies sit on the Default layer, so the cursor ray stops on the first
        // body in the way and the aim point ended up at chest height -- or up a
        // tree, when the ray clipped a canopy. The throw then solved for an
        // airborne point while the ring was drawn on the ground below it, and the
        // two disagreed. Dropping the aim to the ground first makes the target a
        // place on the map, which is what a ground AoE is aimed at anyway.
        hitPoint = ProjectAimToGround(hitPoint);

        // Soft aim-magnet to nearby enemy — but keep the magnet purely horizontal
        // so the predicted landing stays grounded. The old code carried the
        // enemy's elevated Y into the target, which is half the reason the
        // marker drifted away from the real explosion.
        // Enemy layer only. Unmasked, this swept every tree, rock and bush in a
        // 3.5m ball and then threw them all away on a tag check — and in dense
        // woods it could OVERFLOW the 64-slot buffer, silently truncating the
        // list so the aim assist missed enemies that were actually there.
        int magnetCount = Physics.OverlapSphereNonAlloc(hitPoint, aimAssistRadius, s_overlapBuffer, 1 << 9);
        Transform bestTarget = null;
        float minDist = float.MaxValue;
        for (int mi = 0; mi < magnetCount; mi++)
        {
            Collider mHit = s_overlapBuffer[mi];
            if (mHit != null && mHit.CompareTag("Enemy"))
            {
                float d = Vector3.Distance(hitPoint, mHit.transform.position);
                if (d < minDist) { minDist = d; bestTarget = mHit.transform; }
            }
        }
        // Aim-assist magnet strength now comes from the Aim Assist
        // setting (0 = off, 1 = strong). Was a hardcoded 0.4 that the
        // slider didn't affect. A small floor (0.15) keeps a touch of
        // the original feel even at low settings so the throw still lands
        // near enemies; at 0 the magnet is fully off.
        float assist = GameplaySettings.AimAssist;
        if (bestTarget != null && assist > 0.001f)
        {
            Vector3 magneticTarget = new Vector3(bestTarget.position.x, hitPoint.y, bestTarget.position.z);
            hitPoint = Vector3.Lerp(hitPoint, magneticTarget, Mathf.Lerp(0.15f, 0.7f, assist));
            // The magnet slid the point sideways while keeping the height it had
            // at the old spot. On a slope that leaves the target hanging above or
            // buried under the ground it is supposed to be on, so re-ground it.
            hitPoint = ProjectAimToGround(hitPoint);
        }

        // Clamp to throw range in XZ.
        Vector3 offset = hitPoint - transform.position;
        offset.y = 0;
        if (offset.magnitude > maxThrowDistance)
        {
            hitPoint = transform.position + offset.normalized * maxThrowDistance;
            // Re-ground the clamped point (sky aim) since we just moved it
            // horizontally and the previous raycast hit no longer applies.
            hitPoint = ProjectAimToGround(hitPoint);
        }

        // currentGrenadeTarget stays at the player's actual aim — this is what
        // the throw will use for its initial velocity, and what the marker
        // shows the player is committing to. If the trajectory then clips a
        // wall, the AoE preview moves to the clip point (markerPosition) but
        // the throw still resolves identically because the same velocity is
        // simulated above and applied below.
        currentGrenadeTarget = hitPoint;

        // Simulate the throw with that target and find the real landing point.
        // The line writes points along the simulated arc; markerPosition is
        // where the grenade actually stops.
        Vector3 markerPosition;
        int simulatedCount = SimulateTrajectoryToLanding(currentGrenadeTarget, out markerPosition);

        // Same, and worse at 6m: an unmasked sweep in a forest overflowed the
        // buffer and made the blast preview lie about who it would hit.
        int blastCount = Physics.OverlapSphereNonAlloc(markerPosition, resolvedBlastRadius, s_overlapBuffer, 1 << 9);
        bool enemyInBlast = false;
        for (int bi = 0; bi < blastCount; bi++)
        {
            var col = s_overlapBuffer[bi];
            if (col == null) continue;
            // Detect enemies by COMPONENT, not just tag. Archers/bosses keep their
            // EnemyAI on the parent with untagged child colliders, so the old
            // CompareTag("Enemy") never saw them and the aim ring stayed blue when
            // aiming right at an archer. Match the grenade's own damage logic.
            if (col.CompareTag("Enemy") || col.GetComponentInParent<EnemyAI>() != null) { enemyInBlast = true; break; }
        }

        Color currentAimColor = enemyInBlast ? new Color(1f, 0.1f, 0.1f, 0.8f) : new Color(0f, 0.8f, 1f, 0.8f);

        if (trajectoryLine != null)
        {
            trajectoryLine.positionCount = simulatedCount;
            ApplySolidTrajectoryGradient(currentAimColor);
            if (trajectoryLine.widthMultiplier < 0.18f) trajectoryLine.widthMultiplier = 0.22f;
            if (trajectoryLine.material != null) trajectoryLine.material.mainTextureOffset -= new Vector2(Time.unscaledDeltaTime * 2.5f, 0);
        }

        if (aoeMarkerLine != null) { aoeMarkerLine.startColor = currentAimColor; aoeMarkerLine.endColor = currentAimColor; }
        if (innerMarkerLine != null) { innerMarkerLine.startColor = currentAimColor; innerMarkerLine.endColor = currentAimColor; }

        // AoE ring sits on the *real* landing — i.e. where the grenade will
        // actually explode after physics, not the player's raw aim point.
        DrawAoEMarker(markerPosition);

        Vector3 aimDir = (currentGrenadeTarget - transform.position).normalized;
        aimDir.y = 0;
        if (aimDir.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(aimDir), rotationSpeed * Time.unscaledDeltaTime * 3f);
        }
    }

    // Snaps an XZ aim point to the ground below it, skipping bodies and canopies
    // the same way the ring's ground probe does.
    //
    // The reference height is the terrain, NOT the point being projected. The
    // cursor ray is exactly what puts the point up a tree or on a skeleton's
    // chest in the first place, so taking its height as the baseline would let
    // the probe accept the very surface we are trying to get off. The terrain is
    // an honest floor to measure from, and the 3m tolerance in SampleGroundY
    // still lets the aim sit on rocks and raised ground standing on it.
    private Vector3 ProjectAimToGround(Vector3 worldPoint)
    {
        Terrain t = GetTerrainAt(worldPoint);
        float refY = t != null
            ? t.SampleHeight(worldPoint) + t.transform.position.y
            : transform.position.y;

        return new Vector3(worldPoint.x, SampleGroundY(worldPoint, refY), worldPoint.z);
    }

    // The fixed step the grenade will actually be integrated at. ExecuteThrow
    // restores Time.fixedDeltaTime to this before spawning, so it is a constant
    // here rather than a read of the live value (which is still scaled down by
    // the aim slow-motion at the moment the preview runs).
    private const float PHYSICS_STEP = 0.02f;

    private Vector3 CalculateThrowVelocity(Vector3 target)
    {
        Vector3 displacement = target - throwPoint.position;
        Vector3 displacementXZ = new Vector3(displacement.x, 0, displacement.z);
        float distanceXZ = displacementXZ.magnitude;

        float dynamicFlightTime = Mathf.Clamp(distanceXZ / grenadeThrowSpeed, 0.25f, 1.2f);

        // Solve against how the PHYSICS ENGINE moves the grenade, not against the
        // textbook parabola.
        //
        // Rigidbodies integrate semi-implicit Euler -- gravity is applied to the
        // velocity before the step, not averaged across it -- so after time t the
        // body sits 0.5*g*dt*t BELOW the analytic p0 + v*t + 0.5*g*t^2. Aiming
        // with the textbook equation therefore always undershoots, consistently
        // and in the same direction, which is exactly the "lands short of where
        // the reticle points" complaint. Adding the term back makes the throw
        // arrive on the marker.
        float g = Physics.gravity.y;
        float velY = (displacement.y / dynamicFlightTime)
                     - (0.5f * g * dynamicFlightTime)
                     - (0.5f * g * PHYSICS_STEP);
        Vector3 velXZ = displacementXZ / dynamicFlightTime;

        return velXZ + Vector3.up * velY;
    }

    // Physics-accurate trajectory simulation that mirrors what the live grenade
    // will do: it ballisticly steps with gravity, sphere-casts each segment
    // against terrain/world geometry, and writes the actual flight path into
    // trajectoryLine. Returns the final point count.
    //
    // Returning the simulated landing instead of just drawing it lets callers
    // realign the AoE marker (and the throw itself) so visuals can never lie
    // about where the grenade lands.
    private static Material s_solidTrajectoryMaterial;
    private bool trajectoryMaterialReplaced = false;

    // Replace the prefab's "magic trail" material with a flat URP unlit
    // material. The original material was a Hovl trail effect with a
    // texture whose alpha falls off along its length — perfect for a
    // VFX trail, terrible for a precise aiming line, because the far
    // tail of the arc rendered invisible no matter what colour we set.
    private void EnsureSolidTrajectoryMaterial()
    {
        if (trajectoryMaterialReplaced || trajectoryLine == null) return;
        if (s_solidTrajectoryMaterial == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            s_solidTrajectoryMaterial = new Material(sh);
            // Transparent so the trajectory line can lay over geometry softly.
            if (s_solidTrajectoryMaterial.HasProperty("_Surface"))
            {
                s_solidTrajectoryMaterial.SetFloat("_Surface", 1f);
                s_solidTrajectoryMaterial.SetFloat("_Blend", 0f);
                s_solidTrajectoryMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                s_solidTrajectoryMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                s_solidTrajectoryMaterial.SetInt("_ZWrite", 0);
                s_solidTrajectoryMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                s_solidTrajectoryMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            s_solidTrajectoryMaterial.color = Color.white; // gradient drives the look
        }
        trajectoryLine.material = s_solidTrajectoryMaterial;
        // Stretch the (non-existent) texture across the whole line so any
        // residual tiling doesn't carve gaps mid-arc.
        trajectoryLine.textureMode = LineTextureMode.Stretch;
        trajectoryMaterialReplaced = true;
    }

    private static readonly RaycastHit[] s_grenadeSimHitBuffer = new RaycastHit[8];
    private bool trajectoryGradientReset = false;

    // Reusable gradient + keyframe arrays so we can rebuild the line's
    // colour gradient every aim frame without allocating per-call.
    private static readonly Gradient s_trajectoryGradient = new Gradient();
    private static readonly GradientColorKey[] s_trajectoryColorKeys = new GradientColorKey[2]
    {
        new GradientColorKey(Color.white, 0f),
        new GradientColorKey(Color.white, 1f),
    };
    private static readonly GradientAlphaKey[] s_trajectoryAlphaKeys = new GradientAlphaKey[2]
    {
        new GradientAlphaKey(1f, 0f),
        new GradientAlphaKey(1f, 1f),
    };

    private void ApplySolidTrajectoryGradient(Color color)
    {
        if (trajectoryLine == null) return;
        s_trajectoryColorKeys[0].color = color;
        s_trajectoryColorKeys[1].color = color;
        s_trajectoryAlphaKeys[0].alpha = color.a;
        s_trajectoryAlphaKeys[1].alpha = color.a;
        s_trajectoryGradient.SetKeys(s_trajectoryColorKeys, s_trajectoryAlphaKeys);
        trajectoryLine.colorGradient = s_trajectoryGradient;
    }

    // The trajectoryLine prefab ships with an alpha gradient that tapers to
    // zero, intended for a stylish "magic trail" head. While useful when the
    // line is a fixed-length flair, it makes the arc look chopped off in the
    // middle when the line traces a real ballistic path — the player sees a
    // bright stub near their hand and an apparently disconnected AoE ring at
    // the landing. Force a flat solid gradient once the first time we aim so
    // the whole arc stays visible.
    private void ResetTrajectoryGradient()
    {
        if (trajectoryGradientReset || trajectoryLine == null) return;
        Gradient flat = new Gradient();
        flat.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f),
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(1f, 1f),
            });
        trajectoryLine.colorGradient = flat;
        trajectoryGradientReset = true;
    }

    // Walks up the parent chain to see if the collider belongs to the player.
    // CompareTag("Player") alone misses children (weapon, armor pieces, etc.)
    // that are typically untagged but still inside the player hierarchy.
    private bool IsColliderPartOfPlayer(Collider c)
    {
        if (c == null) return false;
        Transform t = c.transform;
        while (t != null)
        {
            if (t == this.transform) return true;
            t = t.parent;
        }
        return c.CompareTag("Player");
    }

    private int SimulateTrajectoryToLanding(Vector3 requestedTarget, out Vector3 landing)
    {
        Vector3 start = throwPoint != null ? throwPoint.position : transform.position + Vector3.up;
        Vector3 vel = CalculateThrowVelocity(requestedTarget);

        const int MAX_STEPS = 64;
        const float STEP_TIME = 0.04f;
        float collisionRadius = resolvedGrenadeRadius;

        int blockerMask = GetGrenadeBlockerMask();
        Vector3 prev = start;

        // Pre-size the line buffer so SetPosition() calls don't fail; caller
        // will trim positionCount down to the actual writtenPoints below.
        if (trajectoryLine != null && trajectoryLine.positionCount < MAX_STEPS)
            trajectoryLine.positionCount = MAX_STEPS;

        // First point is the throw origin.
        if (trajectoryLine != null) trajectoryLine.SetPosition(0, prev);

        int writtenPoints = 1;
        for (int i = 1; i < MAX_STEPS; i++)
        {
            float t = i * STEP_TIME;
            // Same semi-implicit Euler drop the engine will apply, so the drawn
            // arc traces the path the grenade actually flies.
            Vector3 next = start + vel * t
                         + Physics.gravity * 0.5f * t * t
                         + Physics.gravity * 0.5f * PHYSICS_STEP * t;

            Vector3 segDir = next - prev;
            float segDist = segDir.magnitude;
            if (segDist > 0.0001f)
            {
                Vector3 segDirN = segDir / segDist;
                int hitCount = Physics.SphereCastNonAlloc(prev, collisionRadius, segDirN, s_grenadeSimHitBuffer, segDist, blockerMask, QueryTriggerInteraction.Ignore);
                if (hitCount > 0)
                {
                    // Scan for the closest hit that isn't part of the player.
                    // The old code only checked CompareTag("Player"), which
                    // missed untagged child colliders (weapon, armor, hand
                    // bone box collider, etc.), so the trajectory used to
                    // terminate on the first step against the player's own
                    // weapon and the marker fell behind the visible arc.
                    float bestDist = float.MaxValue;
                    int bestIdx = -1;
                    for (int h = 0; h < hitCount; h++)
                    {
                        RaycastHit hh = s_grenadeSimHitBuffer[h];
                        if (hh.collider == null) continue;
                        if (IsColliderPartOfPlayer(hh.collider)) continue;
                        // SphereCast returns 0 distance / zero point when the
                        // cast started overlapping the collider — treat as a
                        // glancing self-overlap and skip too.
                        if (hh.distance <= 0.0001f) continue;
                        if (hh.distance < bestDist) { bestDist = hh.distance; bestIdx = h; }
                    }

                    if (bestIdx >= 0)
                    {
                        RaycastHit hit = s_grenadeSimHitBuffer[bestIdx];
                        Vector3 hitPoint = hit.point;
                        if (trajectoryLine != null) trajectoryLine.SetPosition(writtenPoints, hitPoint);
                        writtenPoints++;

                        // Visual drop marker: append a short vertical segment
                        // from the hit point down to the ground so the line
                        // unmistakably meets the AoE ring (which always sits
                        // at ground level). Without this, hits on slopes/wall
                        // sides looked detached from the marker.
                        float groundY = GetGroundHeight(hitPoint);
                        if (hitPoint.y - groundY > 0.05f && trajectoryLine != null)
                        {
                            trajectoryLine.SetPosition(writtenPoints, new Vector3(hitPoint.x, groundY + 0.1f, hitPoint.z));
                            writtenPoints++;
                        }

                        // Marker sits on the ground directly under the impact
                        // so it always reads as "where the AoE goes off."
                        landing = new Vector3(hitPoint.x, groundY, hitPoint.z);
                        return writtenPoints;
                    }
                }
            }

            if (trajectoryLine != null) trajectoryLine.SetPosition(writtenPoints, next);
            writtenPoints++;
            prev = next;

            // Hard safety: if we somehow drop way below the throw origin (deep
            // pit or off-map), stop here so we don't trace into the void.
            if (next.y < start.y - 50f)
            {
                float groundY = GetGroundHeight(next);
                landing = new Vector3(next.x, groundY, next.z);
                return writtenPoints;
            }
        }

        // Sim exhausted without a collision (very long, very flat arc). Drop
        // the marker straight down from the last simulated point.
        float exitGroundY = GetGroundHeight(prev);
        landing = new Vector3(prev.x, exitGroundY, prev.z);
        return writtenPoints;
    }

    private void DrawAoEMarker(Vector3 center)
    {
        DrawGroundRing(aoeMarkerLine, center, resolvedBlastRadius);
        DrawGroundRing(innerMarkerLine, center, 0.8f);
    }

    // Lays a ring on the ground around the blast centre.
    //
    // Each point is dropped onto the ground independently so the circle follows
    // slopes, but its height is then clamped to a band around the centre. The
    // clamp matters at cliff edges: without it a couple of points fall tens of
    // metres and the ring renders as a torn sheet hanging off the ledge, which
    // reads as the reticle breaking rather than as terrain.
    private void DrawGroundRing(LineRenderer line, Vector3 center, float radius)
    {
        if (line == null) return;

        int segments = line.positionCount;
        if (segments <= 0) return;

        const float DROP_LIMIT = 4f;   // how far below the centre a point may sit
        const float RISE_LIMIT = 2.5f; // and how far above

        float step = 360f / segments;
        float angle = 0f;
        for (int i = 0; i < segments; i++)
        {
            float x = Mathf.Sin(Mathf.Deg2Rad * angle) * radius;
            float z = Mathf.Cos(Mathf.Deg2Rad * angle) * radius;

            Vector3 point = new Vector3(center.x + x, 0f, center.z + z);
            float groundY = SampleGroundY(point, center.y);
            point.y = Mathf.Clamp(groundY, center.y - DROP_LIMIT, center.y + RISE_LIMIT) + 0.15f;

            line.SetPosition(i, point);
            angle += step;
        }
    }

    private static readonly RaycastHit[] s_groundProbeBuffer = new RaycastHit[12];

    // Ground height under an XZ position, for placing the AoE ring and the
    // landing marker.
    //
    // The old version cast 1m up / 5m down and fell back to Terrain.activeTerrain.
    // Three separate things went wrong with that, and together they are the
    // reticle "glitching and sitting badly on the ground":
    //
    //   - 5m is not enough reach. Anywhere the ground inside the blast radius
    //     drops away -- a slope, a step, a ledge -- the probe found nothing and
    //     the caller fell back to the centre's height, so part of the ring hung
    //     in the air while the rest lay on the ground.
    //   - the probe accepted ANY collider on the blocker mask, and enemies sit
    //     on Default just like the terrain does. A ring point passing over a
    //     skeleton snapped up onto its head, so the circle jumped and rippled
    //     as enemies walked underneath it.
    //   - Terrain.activeTerrain is whichever terrain happens to be first. The
    //     region levels have several, so the fallback answered with a height
    //     sampled from the wrong one.
    //
    // refY is the height the answer is expected near (the blast centre). Hits
    // more than a little above it are rejected, which is what stops the ring
    // climbing onto bodies, canopies and roofs without needing a short probe.
    private float SampleGroundY(Vector3 pos, float refY)
    {
        const float RISE = 3f;      // how far above refY a valid surface may sit
        const float REACH = 40f;    // long enough to follow a slope or a ledge down

        Vector3 origin = new Vector3(pos.x, refY + RISE, pos.z);
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, s_groundProbeBuffer, REACH,
                                            GetGrenadeBlockerMask(), QueryTriggerInteraction.Ignore);

        float best = float.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = s_groundProbeBuffer[i];
            if (h.collider == null) continue;

            // Terrain is the common case and is always valid ground — take it
            // without paying for the component walks below. This runs for every
            // point of both rings on every aim frame.
            if (!(h.collider is TerrainCollider))
            {
                if (IsColliderPartOfPlayer(h.collider)) continue;
                // Enemies share the player's layer setup, so filter them by
                // component the way the blast itself does.
                if (h.collider.GetComponentInParent<EnemyAI>() != null) continue;
                if (h.collider.GetComponentInParent<IDamageable>() != null) continue;
            }

            // Highest surface at or just above the blast plane: stairs and
            // rubble read correctly, a canopy overhead does not.
            if (h.point.y > best) best = h.point.y;
        }
        if (best > float.NegativeInfinity) return best;

        Terrain t = GetTerrainAt(pos);
        if (t != null) return t.SampleHeight(pos) + t.transform.position.y;

        return refY;
    }

    // Kept for callers that have no better reference height than the point itself.
    private float GetGroundHeight(Vector3 pos) => SampleGroundY(pos, pos.y);

    // The terrain whose footprint actually contains this position. Region levels
    // are built from several terrains and Terrain.activeTerrain is simply the
    // first one registered, so sampling it answers for the wrong tile.
    private static Terrain GetTerrainAt(Vector3 worldPos)
    {
        Terrain[] all = Terrain.activeTerrains;
        if (all == null || all.Length == 0) return null;
        for (int i = 0; i < all.Length; i++)
        {
            Terrain t = all[i];
            if (t == null || t.terrainData == null) continue;
            Vector3 origin = t.transform.position;
            Vector3 size = t.terrainData.size;
            if (worldPos.x >= origin.x && worldPos.x <= origin.x + size.x &&
                worldPos.z >= origin.z && worldPos.z <= origin.z + size.z)
                return t;
        }
        return null;
    }

    public void OpenPerfectDodgeWindow(Transform attacker, float duration)
    {
        dodgeWindowTimer = duration;

        if (TutorialHints.Instance != null)
            TutorialHints.Instance.ShowIfNew("PerfectDodge",
                "ELITE windup detected. Dash (<b>SHIFT</b>) right as their flash peaks to trigger Perfect Dodge — guaranteed crit + slow-mo.", 6f);
    }

    private IEnumerator PerfectDodgeSequence(Vector3 fallbackDirection)
    {
        dodgeWindowTimer = 0f;
        isNextAttackGuaranteedCrit = true;
        isBulletTime = true;
        AchievementSystem.Unlock("PERFECT_DODGE");
        RunSession.AddPerfectDodge();
        // Sharp, short rumble to reward the perfect-dodge timing.
        InputCompat.Rumble(0.2f, 0.8f, 0.12f);

        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(AudioID.Player_PerfectDodge);

        Time.timeScale = perfectDodgeSlowMoScale;

        if (anim != null) anim.updateMode = AnimatorUpdateMode.UnscaledTime;

        lastAttackTime = -100f;
        actionLockEndTime = 0f;
        // A perfect dodge cancels the swing outright, so the slow goes with it —
        // otherwise the reward for a frame-perfect read would be dodging into a
        // walk speed the player never chose.
        attackWalkEndTime = 0f;

        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(AudioID.Player_Dash);
        if (perfectDodgeVFX != null) ActivateSceneVFX(perfectDodgeVFX);

        // isBulletTime is a hard early-out in TakeDamage and the timeScale is
        // global, so if this routine dies part-way the player is invulnerable
        // and the whole game stays in slow motion — for the rest of the run.
        // Neither of those may depend on the routine reaching its last line.
        try
        {
            yield return StartCoroutine(BlinkBehindRoutine(fallbackDirection));
            yield return new WaitForSecondsRealtime(perfectDodgeDuration);
        }
        finally
        {
            if (!isAimingGrenade) Time.timeScale = 1f;
            isBulletTime = false;
            if (anim != null) anim.updateMode = AnimatorUpdateMode.Normal;
            if (perfectDodgeVFX != null && isActiveAndEnabled) StartCoroutine(FadeOutSceneVFX(perfectDodgeVFX));
        }
    }

    // ==== NOTHING IS ALLOWED TO LEAVE THE PLAYER ROOTED ====
    //
    // The finally blocks above close the paths we know about. This closes the
    // ones we do not: being unable to move, with no reason on record, is the
    // single worst state this script can end up in, and it has now reached a
    // player twice. The controller is legitimately off while spawning, while
    // noclipping and while dead; anything else that keeps it off for more than
    // a moment is a bug, and the recovery costs one comparison per frame.
    private float _rootedSince = -1f;
    private float _quietLandingUntil;

    // ==== HELD OFF THE GROUND WHILE THE WORLD IS BUILT ====
    //
    // The world generator parks the player 1000 m up with the controller off
    // for the whole generation. The watchdog took that for a dead coroutine
    // after 1.5 s and switched the controller back on, so the player fell onto
    // half-built terrain mid-load (one landing sound), and then was put down at
    // the spawn point when generation finished (another). The generator now
    // says it is holding him; the hold lapses on its own after two minutes so
    // a generation that throws still cannot leave him hanging forever.
    private float _spawnHoldUntil = -1f;
    private bool SpawnHeld => _spawnHoldUntil > 0f && Time.unscaledTime < _spawnHoldUntil;

    public void HoldForSpawn()
    {
        _spawnHoldUntil = Time.unscaledTime + 120f;
        velocity.y = 0f;
    }

    public void ReleaseAtSpawn()
    {
        _spawnHoldUntil = -1f;
        velocity.y = -2f;
        _quietLandingUntil = Time.unscaledTime + 1.5f;
    }

    private void ControllerWatchdog()
    {
        if (characterController == null) return;

        bool allowed = isDead || isNoclip || isDashing || SpawnHeld;
        if (characterController.enabled || allowed) { _rootedSince = -1f; return; }

        if (_rootedSince < 0f) { _rootedSince = Time.unscaledTime; return; }
        if (Time.unscaledTime - _rootedSince < 1.5f) return;

        _rootedSince = -1f;
        characterController.enabled = true;
        isBulletTime = false;
        if (!isAimingGrenade && Time.timeScale != 0f && Time.timeScale < 1f) Time.timeScale = 1f;
        if (anim != null) anim.updateMode = AnimatorUpdateMode.Normal;

        Debug.LogWarning("[Player] The CharacterController was left disabled with nothing holding it off — " +
                         "a movement coroutine died part-way. Recovered; check the console above for the throw.");
    }

    private IEnumerator BlinkBehindRoutine(Vector3 fallbackDirection)
    {
        isDashing = true;
        lastDashTime = Time.unscaledTime;

        Transform threat = ThreatUI.Instance != null ? ThreatUI.Instance.GetCurrentThreat() : null;
        if (threat == null)
        {
            yield return StartCoroutine(DashRoutine(fallbackDirection, true));
            yield break;
        }

        Vector3 targetPos = threat.position - threat.forward * 2.5f;
        targetPos.y = GetGroundHeight(targetPos);

        float originalFOV = mainCameraCached != null ? mainCameraCached.fieldOfView : 60f;
        float elapsed = 0f;

        // ==== THE CONTROLLER MUST COME BACK ON, WHATEVER HAPPENS IN HERE ====
        //
        // The teleport needs the CharacterController off, and it used to be
        // switched back on at the bottom of the routine. Anything that killed
        // the coroutine in between left the player with no controller AND
        // isDashing stuck true — rooted to the spot and permanently immune,
        // because dashing grants i-frames. That is the "frozen after a perfect
        // dodge and nothing can hurt me" bug.
        //
        // The threat dying, despawning or being pooled during the blink was the
        // path that actually bit: reading a destroyed Transform throws, and the
        // throw took the re-enable with it. Both problems are closed here — the
        // threat is re-checked every frame, and the restore is in a finally,
        // which runs on an exception and on StopCoroutine alike.
        try
        {
            if (mainCameraCached != null) mainCameraCached.fieldOfView = originalFOV + 20f;
            if (dashParticles != null) dashParticles.Play();
            if (cameraFollow != null) cameraFollow.TriggerShake(0.15f, 0.2f);

            characterController.enabled = false;

            const float blinkDuration = 0.15f;
            Vector3 startPos = transform.position;

            while (elapsed < blinkDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = elapsed / blinkDuration;

                transform.position = Vector3.Lerp(startPos, targetPos, t);

                if (threat != null)
                {
                    Vector3 lookDir = threat.position - transform.position;
                    lookDir.y = 0f;
                    if (lookDir.sqrMagnitude > 0.0001f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), t * 15f);
                }

                yield return null;
            }

            transform.position = targetPos;
        }
        finally
        {
            if (characterController != null) characterController.enabled = true;
            isDashing = false;
        }

        // Same treatment for the camera: a punched-out FOV that never eases
        // back is a smaller failure, but it is the same shape of failure.
        elapsed = 0f;
        try
        {
            while (elapsed < 0.3f)
            {
                elapsed += Time.unscaledDeltaTime;
                if (mainCameraCached != null)
                    mainCameraCached.fieldOfView = Mathf.Lerp(originalFOV + 20f, originalFOV, elapsed / 0.3f);
                yield return null;
            }
        }
        finally
        {
            if (mainCameraCached != null) mainCameraCached.fieldOfView = originalFOV;
        }
    }

    private IEnumerator DashRoutine(Vector3 direction, bool isPerfectDodge = false)
    {
        isDashing = true;
        lastDashTime = Time.unscaledTime;
        float startTime = Time.realtimeSinceStartup;

        if (AudioManager.Instance != null && !isPerfectDodge) AudioManager.Instance.PlaySFX(AudioID.Player_Dash);

        float originalFOV = mainCameraCached.fieldOfView;
        float targetFOV = originalFOV + (isPerfectDodge ? 20f : 12f);

        if (dashParticles != null) dashParticles.Play();
        if (cameraFollow != null) cameraFollow.TriggerShake(0.15f, 0.2f);
        // A push in the low motor, not a tick: a dash is a shove, not an impact.
        if (!isPerfectDodge) InputCompat.Rumble(0.4f, 0.1f, 0.1f);

        if (direction == Vector3.zero) direction = transform.forward;
        else
        {
            Vector3 camForward = mainCameraTransformCached.forward; Vector3 camRight = mainCameraTransformCached.right;
            camForward.y = 0f; camRight.y = 0f;
            direction = (camForward * direction.z + camRight * direction.x).normalized;
        }

        float currentDashSpeed = isPerfectDodge ? dashSpeed * 1.5f : dashSpeed;

        while (Time.realtimeSinceStartup < startTime + dashDuration)
        {
            float normalizedTime = (Time.realtimeSinceStartup - startTime) / dashDuration;
            float curve = Mathf.Sin(normalizedTime * Mathf.PI);

            // Only the LAST ~25% of the dash eases into a gentle descent, so it
            // stays flat for almost the whole flight and just settles softly at
            // the end (no immediate drop at the start, small arc).
            float fall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, normalizedTime)) * 7f;
            Vector3 dashMove = direction * currentDashSpeed * curve + Vector3.down * fall;
            characterController.Move(dashMove * Time.unscaledDeltaTime);
            mainCameraCached.fieldOfView = Mathf.Lerp(mainCameraCached.fieldOfView, targetFOV, normalizedTime);

            yield return null;
        }

        isDashing = false;
        // (Landing sound moved to the real hard-landing detection — a dash on
        // flat ground is not a landing.)

        float elapsed = 0f;
        while (elapsed < 0.3f)
        {
            elapsed += Time.unscaledDeltaTime;
            mainCameraCached.fieldOfView = Mathf.Lerp(targetFOV, originalFOV, elapsed / 0.3f);
            yield return null;
        }
        mainCameraCached.fieldOfView = originalFOV;
    }

    public void ExecuteAttack()
    {
        if (meleePoint == null || isCampMode) return;

        // ==== RAISING THE SHIELD CANCELS THE SWING ====
        //
        // The damage does not happen when the player presses attack. It happens
        // at the contact frame of the swing clip, through an animation event
        // landing here — and between those two moments the player can raise the
        // guard. The blow still landed, so press-attack-then-block dealt full
        // damage AND blocked the answer to it.
        //
        // That is not a timing window the player earned, it is a free hit with
        // no downside, and it undoes the entire reason the block economy exists:
        // guarding and swinging are supposed to be opposite choices, and the
        // block-and-counter loop only works because you have to drop one to do
        // the other. The input check at the top of the swing already refuses to
        // START one with the guard up; this closes the same door on the way out.
        //
        // The swing is only ever started with the guard DOWN, so a guard that
        // went up during it can only mean the player changed their mind. That
        // decision is recorded by CancelSwing at the moment the guard rises —
        // reading IsBlocking here instead would let a tap-block through, because
        // the guard can already be down again by the contact frame.
        //
        // It costs the cooldown it has already spent, so cancelling is a
        // decision rather than a freebie.
        if (_swingCancelled) return;

        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(AudioID.Player_Swing);

        if (TutorialHints.Instance != null)
            TutorialHints.Instance.ShowIfNew("Attack",
                "Hold <b>LMB</b> to chain melee swings. Killing enemies grows the STACK — every 15 stacks adds a damage multiplier.", 6f);

        if (cameraFollow != null) cameraFollow.SetCombatState();

        int hitCount = Physics.OverlapSphereNonAlloc(meleePoint.position, meleeRadius, s_overlapBuffer);
        bool hitEnemy = false; bool hitResource = false; bool killedEnemy = false;
        bool isCriticalHit = isNextAttackGuaranteedCrit || Random.value <= globalCritChance;

        // AAA blade trail — a short, tapered ribbon along the swing arc. Warmer/
        // brighter on a crit. Kept subtle and brief so it never clutters play.
        TriggerWeaponTrail(isCriticalHit);

        float finalDmg = meleeDamage * globalDamageMultiplier;
        // critDamageMultiplier is the LvlUp-scaled normal crit. Guaranteed crit
        // (e.g. perfect dodge) gets a fixed 1.4x bonus on top, so investing in
        // CritDamage always feels like an upgrade.
        if (isCriticalHit) finalDmg *= (isNextAttackGuaranteedCrit ? critDamageMultiplier * 1.4f : critDamageMultiplier);

        float totalLifestealDealt = 0f;
        // One swing hits each thing once, however many of its colliders the
        // blade touches (a rock's solid body is a second collider; some
        // enemies carry one on a child as well).
        s_swingHits.Clear();

        for (int idx = 0; idx < hitCount; idx++)
        {
            Collider col = s_overlapBuffer[idx];
            // Search PARENTS, not just the collider's own object — an archer (or
            // any enemy) whose collider sits on a child would otherwise take no
            // damage at all.
            IDamageable damageable = col.GetComponentInParent<IDamageable>();
            if (damageable != null && !s_swingHits.Add(damageable)) continue;
            if (damageable != null)
            {
                GameObject dmgGO = ((MonoBehaviour)damageable).gameObject;
                if (dmgGO == this.gameObject) continue;

                Vector3 pushDir = (col.transform.position - transform.position).normalized; pushDir.y = 0;
                float kForce = isCriticalHit ? (isNextAttackGuaranteedCrit ? 20f : 12f) : 8f;

                bool isEnemy = damageable is EnemyAI || dmgGO.CompareTag("Enemy") || col.CompareTag("Enemy");
                // STACK payoff: the x2/x4/x5 multiplier the HUD shows for standing
                // in a crowd now actually multiplies damage — but ONLY vs enemies,
                // never resource nodes (chopping a tree shouldn't scale with the
                // swarm). This is the game's signature mechanic; it was computed
                // and displayed but never applied to any damage.
                float dmgForThis = isEnemy ? finalDmg * currentMultiplier : finalDmg;

                // ==== PAY FOR MOVING ====
                //
                // Backing away was strictly the best answer to everything, and
                // that is what made fights feel like a grind rather than a
                // fight: there was no reason to ever be anywhere except further
                // back, so the player's only input was retreat, and the crowd
                // was weather to be outlasted.
                //
                // Two openings change the shape of it. Hitting something that is
                // WINDING UP punishes the tell the enemy just showed — reading
                // the crowd now buys something concrete. And hitting something
                // in the BACK rewards going around a fight rather than standing
                // off it. Both are things retreating cannot get you, so circling
                // and picking targets becomes the strong play instead of a
                // stylish way to lose.
                bool punished = false, backstab = false;
                var foe = damageable as EnemyAI;
                if (foe != null && !foe.IsDead)
                {
                    // Only a real read counts (EnemyAI.IsPunishable), and only
                    // one per beat: a sweep through three winding-up enemies is
                    // one punish, not three, and the next needs a fresh read.
                    punished = foe.IsPunishable && Time.time >= _nextPunishAllowed;
                    if (punished) _nextPunishAllowed = Time.time + PunishCooldown;

                    Vector3 toMe = transform.position - foe.transform.position; toMe.y = 0f;
                    Vector3 fwd = foe.transform.forward; fwd.y = 0f;
                    if (toMe.sqrMagnitude > 0.01f && fwd.sqrMagnitude > 0.01f)
                        backstab = Vector3.Dot(fwd.normalized, toMe.normalized) < -0.35f;

                    // They stack, but not multiplicatively — catching a heavy
                    // attacker from behind mid-swing should be a great moment,
                    // not a one-shot that removes the fight it just rewarded.
                    float bonus = 1f + (punished ? 0.5f : 0f) + (backstab ? 0.35f : 0f);
                    dmgForThis *= bonus;
                }

                // A punish outranks a backstab when both land: the interrupt is
                // the bigger thing that happened, and two words over one enemy
                // read as neither.
                string bonusLabel = punished  ? LocalizationManager.Tr("PUNISH")
                                  : backstab  ? LocalizationManager.Tr("BACKSTAB")
                                  : null;
                if (punished && AudioManager.Instance != null)
                    AudioManager.Instance.PlaySFX(AudioID.Player_Crit);

                DamageInfo hitInfo = new DamageInfo
                {
                    Amount = dmgForThis,
                    IsCritical = isCriticalHit,
                    PushDirection = pushDir,
                    KnockbackForce = punished ? kForce * 1.8f : kForce,
                    // A punished wind-up STAGGERS. That is the real reward — the
                    // swing that was about to land does not, so reading the tell
                    // and answering it removes damage from the fight as well as
                    // adding it. Without the interrupt the bonus is just a
                    // number and the player never learns the window exists.
                    StunDuration = punished ? 1.1f : (isCriticalHit ? 1.0f : 0.4f),
                    HitPoint = col.ClosestPoint(meleePoint.position),
                    BonusLabel = bonusLabel
                };

                damageable.TakeDamage(hitInfo);
                if (isEnemy)
                {
                    hitEnemy = true; totalLifestealDealt += dmgForThis;
                    if (damageable is EnemyAI struck && struck.IsDead) killedEnemy = true;
                    if (AudioManager.Instance != null) AudioManager.Instance.NotifyCombat();
                }
                else
                {
                    hitResource = true;
                    // Impact SFX (Player_HitResource_Stone / Wood) fires
                    // from inside ResourceNode.TakeDamage, which runs
                    // synchronously as part of the loop above. That IS
                    // the frame the axe visually connects with the rock
                    // or tree, so the sound lands with the hit instead
                    // of leading it or trailing behind a late animation
                    // event. This block is left only for camera-shake.
                }

                GameObject sparkPrefab = (isCriticalHit && critSparkVFXPrefab != null) ? critSparkVFXPrefab : hitSparkVFXPrefab;
                if (sparkPrefab != null && ObjectPoolManager.Instance != null)
                {
                    Quaternion hitRot = pushDir != Vector3.zero ? Quaternion.LookRotation(pushDir) : Quaternion.identity;
                    GameObject vfx = ObjectPoolManager.Instance.SpawnFromPool(sparkPrefab, hitInfo.HitPoint, hitRot);
                    if (vfx != null) vfx.transform.localScale = isNextAttackGuaranteedCrit ? Vector3.one * 3f : (isCriticalHit ? Vector3.one * 1.5f : Vector3.one);
                }
            }
        }

        isNextAttackGuaranteedCrit = false;

        if (lifeStealFraction > 0f && totalLifestealDealt > 0f && currentHealth < maxHealth)
        {
            Heal(totalLifestealDealt * lifeStealFraction);
        }

        if (hitEnemy)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(GetEquippedHitSfx());
            // Extra crunch layer on a critical hit so crits read audibly.
            if (isCriticalHit && AudioManager.Instance != null) AudioManager.Instance.PlaySFX(AudioID.Player_Crit);
            Vector3 recoilDir = -transform.forward;
            // A KILLING BLOW lands heavier than a normal one even when it is not
            // a crit: the last hit is the one the player remembers, and a 40 ms
            // tick on it read exactly like the nine before it. Crits keep their
            // own, longer freeze.
            if (isCriticalHit) { if (cameraFollow != null) cameraFollow.TriggerDirectionalShake(recoilDir, 1.5f, 0.3f, 0.2f); StartCoroutine(HitStopRoutine(0.12f)); }
            else if (killedEnemy) { if (cameraFollow != null) cameraFollow.TriggerDirectionalShake(recoilDir, 0.85f, 0.16f, 0.09f); StartCoroutine(HitStopRoutine(0.075f)); }
            else { if (cameraFollow != null) cameraFollow.TriggerDirectionalShake(recoilDir, 0.5f, 0.1f, 0.05f); StartCoroutine(HitStopRoutine(0.04f)); }
            // ==== ON A PAD THE SWORD NEVER HIT ANYTHING ====
            //
            // Rumble is a finished API that already honours the accessibility
            // toggle, and it was called in three places in the entire project:
            // perfect dodge, taking a hit, and the boss slam. Landing a blow —
            // the thing the player does most — moved the camera and made a noise
            // and did nothing in the hands. A short tick on a swing and a fatter
            // one on a crit is the single biggest thing melee was missing on a
            // controller.
            if (isCriticalHit) InputCompat.Rumble(0.5f, 0.75f, 0.14f);
            else               InputCompat.Rumble(0.18f, 0.35f, 0.06f);
        }
        else if (hitResource)
        {
            // SFX now fires in-loop at contact detection above; only the
            // camera-shake feedback remains here.
            if (cameraFollow != null) cameraFollow.TriggerDirectionalShake(-transform.forward, 0.3f, 0.1f, 0.05f);
        }
    }

    public void ExecuteThrow()
    {
        if (!isBulletTime)
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
        }

        if (grenadePrefab != null && throwPoint != null && !isCampMode)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(AudioID.Player_Throw);
            GameObject grenade = Instantiate(grenadePrefab, throwPoint.position, throwPoint.rotation);

            // Ignore EVERY collider pair between the grenade and the player, not
            // just the two root ones.
            //
            // The grenade prefab carries a child box collider besides its root
            // sphere, and the player has child colliders of its own (weapon,
            // armour). Those pairs were still live, and GrenadeLogic explodes on
            // contact with anything not tagged Player -- a child collider is
            // untagged -- so the throw sometimes detonated in the player's hand
            // instead of flying to the marker. The trajectory preview never
            // showed this because it skips the player's hierarchy explicitly.
            var grenadeCols = grenade.GetComponentsInChildren<Collider>(true);
            var playerCols = GetComponentsInChildren<Collider>(true);
            for (int gi = 0; gi < grenadeCols.Length; gi++)
            {
                if (grenadeCols[gi] == null) continue;
                for (int pi = 0; pi < playerCols.Length; pi++)
                {
                    if (playerCols[pi] == null) continue;
                    Physics.IgnoreCollision(grenadeCols[gi], playerCols[pi], true);
                }
            }

            Rigidbody rb = grenade.GetComponent<Rigidbody>();
            if (rb != null)
            {
                // === ФІКС ФІЗИКИ 2: Вимикаємо опір повітря (Drag), бо він гальмує політ і ламає математичну траєкторію ===
                rb.linearDamping = 0f;

                rb.linearVelocity = CalculateThrowVelocity(currentGrenadeTarget);
                rb.AddTorque(Random.insideUnitSphere * 50f, ForceMode.Impulse);
            }
            lastGrenadeTime = Time.unscaledTime;
        }
    }

    public void TakeDamage(DamageInfo info)
    {
        if (isDead || currentHealth <= 0) return;
        if (isCinematicInvincible) return; // untouchable during the victory flythrough
        // Switched off (e.g. mounted for the Level 1 escape, a rider stand-in
        // taking his place): nothing in the world can reach him, so no damage,
        // no hurt sound and no HUD reaction.
        if (!gameObject.activeInHierarchy) return;
        if (isCampMode || isBulletTime) return;
        // Dash grants i-frames vs normal hits, but NOT vs hits flagged
        // IgnoresIFrames (the player's own grenade), so you can't dash to
        // negate your own blast for free.
        if (isDashing && !info.IgnoresIFrames) return;
        if (AudioManager.Instance != null) AudioManager.Instance.NotifyCombat(); // getting hit = combat

        // THE GUARD RESOLVES BEFORE ANYTHING ELSE TOUCHES THE HIT.
        //
        // Ahead of the dodge roll, the armour reduction and the health maths,
        // because a blocked hit is not a hit that was reduced — it is a hit
        // that did not land. Running it later would have a block still consume
        // the dodge chance, still play the hurt reaction, and still count as
        // damage taken for anything watching. See PlayerBlock for the three
        // outcomes; it zeroes the amount itself on a block or a parry, so a
        // guard break falls through here untouched and lands in full.
        if (PlayerBlock.Instance != null)
        {
            Vector3 from = info.HitPoint != Vector3.zero
                ? info.HitPoint
                : transform.position - (info.PushDirection == Vector3.zero ? transform.forward : info.PushDirection);
            var result = PlayerBlock.Instance.Resolve(ref info, from, info.Attacker);
            if (result == PlayerBlock.Result.Blocked || result == PlayerBlock.Result.Parried) return;
        }

        // Feed the death recap's "Slain by ___" line. Overwrites on
        // every hit — whatever landed the LAST blow before Die() wins.
        RunSession.NoteDamageSource(info.SourceName);

        if (dodgeChance > 0f && UnityEngine.Random.value < dodgeChance)
        {
            // Treat dodge identically to a perfect dodge — visuals/SFX already
            // exist for that path, so the player feels the upgrade firing.
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(AudioID.Player_PerfectDodge);
            isNextAttackGuaranteedCrit = true;
            return;
        }

        float finalDamage = info.Amount * (1f - damageReduction);
        currentHealth -= finalDamage;
        SpawnFeelFX(hitVFX, attach: false, life: 1.2f);

        if (thornDamageFraction > 0f)
        {
            float reflected = finalDamage * thornDamageFraction;
            // Attacker not exposed on DamageInfo, so apply as AoE thorn around player.
            int n = Physics.OverlapSphereNonAlloc(transform.position, 2.5f, s_overlapBuffer);
            for (int i = 0; i < n; i++)
            {
                Collider col = s_overlapBuffer[i];
                if (col == null || col.gameObject == this.gameObject) continue;
                if (!col.CompareTag("Enemy")) continue;
                if (col.TryGetComponent(out IDamageable d))
                {
                    d.TakeDamage(new DamageInfo { Amount = reflected, IsCritical = false, KnockbackForce = 0f, StunDuration = 0f, PushDirection = Vector3.zero, HitPoint = col.transform.position });
                }
            }
        }

        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(AudioID.Player_Hurt);

        if (cameraFollow != null)
        {
            // --- ��� Բ�� ������ ������ ---
            // ���������: 0.15� (���� �������). 
            // ��������� ���: 0.08f (������ ����� �� ����, � ������ ���� ��������).
            // ��������: ���� ����� �� ������� ��������, �������� ������ ������ ����� (-transform.forward).
            Vector3 shakeDir = info.PushDirection != Vector3.zero ? info.PushDirection : -transform.forward;
            cameraFollow.TriggerDirectionalShake(shakeDir, 1.2f, 0.15f, 0.08f);
        }

        if (finalDamage >= maxHealth * 0.15f && hpFill != null)
            StartCoroutine(ShakeUIRoutine(hpFill.transform.parent.GetComponent<RectTransform>()));

        // Gamepad rumble on taking a hit (gated by the vibration toggle).
        InputCompat.Rumble(0.35f, 0.5f, 0.18f);

        if (healthVisuals != null) healthVisuals.TriggerHitFlash();
        if (damageFlashImage != null)
        {
            // Only stop the previous flash — the old code called
            // StopAllCoroutines() here, which killed every player
            // coroutine (Dash, PerfectDodge, HitStop, ShakeUI) on every
            // hit. A grazed player would have their dash cancelled mid-
            // roll.
            if (activeFlashRoutine != null) StopCoroutine(activeFlashRoutine);
            activeFlashRoutine = StartCoroutine(FlashRoutine());
        }

        UpdateHUD();

        if (currentHealth <= 0) { if (hpCatchupFill != null) hpCatchupFill.fillAmount = 0; Die(); }
        else
        {
            // A FLINCH, NOT A STUN.
            //
            // This used to lock the player out for 0.35s and wipe their momentum
            // on every single hit. Against one enemy that reads as impact; in a
            // swarm it is a loop — hit, frozen, hit again before the freeze ends,
            // frozen again — and the player cannot leave a fight they are losing.
            // Being unable to disengage is not difficulty, it is the game taking
            // the controller away.
            //
            // So: a twelfth of a second instead of a third, momentum kept, and a
            // cooldown so a crowd cannot chain-lock even that. The hit still
            // reads — the flash, the shake, the rumble and the sound all fire
            // regardless of this and always did most of the communicating.
            if (Time.unscaledTime >= nextHitFlinchTime)
            {
                nextHitFlinchTime = Time.unscaledTime + hitFlinchCooldown;
                LockAction("Hit", hitFlinchDuration, keepMomentum: true);
            }
        }
    }

    private IEnumerator ShakeUIRoutine(RectTransform uiElement)
    {
        if (uiElement == null) yield break;
        Vector2 originalPos = uiElement.anchoredPosition;
        float elapsed = 0f;
        while (elapsed < 0.25f)
        {
            elapsed += Time.unscaledDeltaTime;
            uiElement.anchoredPosition = originalPos + new Vector2(Random.Range(-15f, 15f), Random.Range(-10f, 10f));
            yield return null;
        }
        uiElement.anchoredPosition = originalPos;
    }

    private IEnumerator FlashRoutine()
    {
        float t = 0.3f;
        // Photosensitivity: dim the damage flash (still visible so the
        // player knows they were hit, just not a hard full-screen pulse).
        float peak = GameplaySettings.Photosensitive ? 0.22f : 0.6f;
        Color c = damageFlashImage.color; c.a = peak; damageFlashImage.color = c;
        while (c.a > 0) { c.a -= Time.unscaledDeltaTime / t; damageFlashImage.color = c; yield return null; }
    }

    private IEnumerator HitStopRoutine(float duration)
    {
        if (isBulletTime || !GameplaySettings.HitStop) yield break;
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(duration);
        // Only hand time back if it is still ours: a pause or the level-up
        // menu opened during the freeze set it to 0, and snapping it to 1 here
        // un-paused the game underneath them.
        if (Time.timeScale <= 0.06f && Time.timeScale > 0f) Time.timeScale = 1f;
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        // Silence the low-health heartbeat the instant the player dies.
        if (AudioManager.Instance != null) AudioManager.Instance.SetLowHealthWarning(false);

        // Fold this run's tallies into the persistent career stats before
        // the run ends, then record the death. CommitToCareer no-ops if
        // the run was never Begin()'d, so this is safe on any scene.
        RunSession.CommitToCareer();
        RunStats.Add(RunStats.Stat.DeathsCount);
        RunSession.End();

        isControlBlocked = true;
        if (characterController != null) characterController.enabled = false;

        if (anim != null)
        {
            anim.ResetTrigger("Hit");
            anim.SetTrigger("Die");
        }

        if (DeathCinematicManager.Instance != null)
        {
            DeathCinematicManager.Instance.TriggerDeathCinematic();
        }
        else
        {
            string currentSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            GameManager gm = FindFirstObjectByType<GameManager>();

            if (Level1_QuestManager.Instance != null) Level1_QuestManager.Instance.TriggerGameOver();
            else if (gm != null) gm.TriggerGameOver();
            else if (GlobalHUD.Instance != null)
            {
                if (currentSceneName == "Lvl_1") GlobalHUD.Instance.FadeAndLoadScene(currentSceneName);
                else GlobalHUD.Instance.FadeAndLoadScene("CampScene");
            }
        }
    }

    public void GainXP(float amount)
    {
        if (isCampMode) return;
        // Dead players don't level up: an XP crystal still flying in when the
        // player dies could cross a level threshold, pop the upgrade menu
        // (timeScale=0) over the death flow and hard-freeze the game.
        if (isDead || currentHealth <= 0) return;
        float scaled = amount * xpGainMultiplier;
        currentXP += scaled;

        // ==== A CHEST SCATTERS CRYSTALS, NOT ONE CRYSTAL ====
        //
        // This used the one-shot popup, so a reliquary paying out eight or ten
        // crystals spawned eight or ten separate lines within a second. The feed
        // caps at eight and destroys the oldest to make room, so most of them
        // were evicted before they could be read — which is why xp from a good
        // chest looked like it had not been logged at all.
        //
        // ShowResourceGain coalesces by label, exactly as wood and diamonds
        // already do: a burst becomes one "+N XP" line that grows.
        // With the bar cluster's own label in the scene it lands right above the
        // XP bar it is filling; otherwise in the pickup feed as before.
        if (xpGainText != null && scaled > 0f)
            ShowXpGain(Mathf.CeilToInt(scaled));
        else if (GlobalHUD.Instance != null && scaled > 0f)
            GlobalHUD.Instance.ShowResourceGain(Mathf.CeilToInt(scaled), "XP", new Color(0.4f, 0.85f, 1f));

        // Loop in case a single huge gain crosses multiple thresholds.
        while (currentXP >= xpToNextLevel) LevelUp();
    }

    public void GainDiamond(int amount = 1)
    {
        int finalAmount = Mathf.Max(amount, Mathf.RoundToInt(amount * diamondBonusMultiplier));
        crystalsCollected += finalAmount;
        if (ResourceManager.Instance != null) { ResourceManager.Instance.diamonds += finalAmount; ResourceManager.Instance.SaveStash(); ResourceManager.Instance.UpdateUI(); }
        else { int currentDiamonds = PlayerPrefs.GetInt("PlayerDiamonds", 0); PlayerPrefs.SetInt("PlayerDiamonds", currentDiamonds + finalAmount); PlayerPrefs.Save(); }
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(AudioID.Camp_CollectGem);

        if (GlobalHUD.Instance != null)
            // ==== A PILE OF DIAMONDS IS ONE LINE, NOT TWELVE ====
            //
            // The one-shot popup spawns a fresh line per call and stacks them
            // upward, and diamonds arrive in handfuls — an elite drops two to
            // four, a chest scatters more. Twelve lines climbing the corner in
            // one second is the log "flying up", and the feed caps at eight and
            // evicts the oldest, so most of them were never read anyway.
            //
            // ShowResourceGain coalesces by label into a single growing line,
            // which is what wood and stone have always done. The label matches
            // ResourceManager.AddDiamonds, so a chest's purse and the diamonds
            // the player walks over add into the SAME line.
            GlobalHUD.Instance.ShowResourceGain(finalAmount, LocalizationManager.Tr("Diamonds"), new Color(0.85f, 0.55f, 1f), "Diamonds");

        UpdateHUD();
        if (MissionManager.Instance != null) MissionManager.Instance.AddProgress(MissionType.CollectCrystals, finalAmount);
        RunSession.AddDiamonds(finalAmount);
    }

    // Smooth quadratic XP curve. Replaces the prior 1.5x multiplier — at level 15
    // that curve cost ~9.7k xp, which made any post-mid-game run dead. New curve:
    //   L1->2: 50  L5: ~140  L10: ~340  L15: ~640  L20: ~1040  L25: ~1540
    public static float ComputeXpToNextLevel(int level)
    {
        // level is the level you ARE on (i.e. need this much to reach level+1).
        return 40f + level * level * 4f + level * 6f;
    }

    // Spawns a Hovl game-feel effect. Auras (attach=true) parent to the player
    // so they follow; impacts spawn free at the player's chest. Everything
    // auto-destroys since the pack's particle systems loop.
    private void SpawnFeelFX(GameObject prefab, bool attach, float life, float scale = 1f)
    {
        if (prefab == null) return;
        Vector3 pos = transform.position + Vector3.up * 1f;
        GameObject fx = Instantiate(prefab, pos, Quaternion.identity);
        if (attach && fx != null) fx.transform.SetParent(transform, true);
        if (fx != null && !Mathf.Approximately(scale, 1f)) fx.transform.localScale *= scale;
        // Fade out gracefully + World simulation so turning the player doesn't
        // drag the aura around (see VFXAutoFade).
        if (fx != null) fx.AddComponent<VFXAutoFade>().Configure(life, world: true);
    }

    // Enable a PERSISTENT (scene-child) VFX object: switch its systems to World
    // sim so it doesn't smear when the player turns, then (re)play them.
    private void ActivateSceneVFX(GameObject go)
    {
        if (go == null) return;
        go.SetActive(true);
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (ps == null) continue;
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ps.Clear(true);
            ps.Play(true);
        }
    }

    // Turn a persistent VFX object off GRACEFULLY: stop emitting, let living
    // particles fade over their lifetime, THEN deactivate (no hard cut).
    private IEnumerator FadeOutSceneVFX(GameObject go)
    {
        if (go == null) yield break;
        float maxLife = 0.5f;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (ps == null) continue;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            float l = Mathf.Max(ps.main.startLifetime.constant, ps.main.startLifetime.constantMax);
            if (l > maxLife) maxLife = l;
        }
        yield return new WaitForSeconds(maxLife + 0.3f);
        if (go != null) go.SetActive(false);
    }

    private void LevelUp()
    {
        currentXP -= xpToNextLevel;
        currentLevel++;
        xpToNextLevel = ComputeXpToNextLevel(currentLevel);
        visualXP = 0f;

        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_LevelUp);

        // ==== THE LEVEL-UP ALREADY HAD AN EFFECT ====
        //
        // An earlier pass added a burst here off PlayerController.levelUpVFX, on
        // the grounds that the field was assigned on the prefab and read by
        // nothing. The field WAS dead — but the beat was not: LevelUpManager
        // spawns playerUpgradeVFXPrefab when the menu opens, and has all along.
        // So the fix added a second aura to a moment that already had one.
        //
        // The manager's effect is the one that ships. levelUpVFX stays unread,
        // which is what it was, and the heal's own aura is still suppressed
        // below so the moment is exactly one effect.
        RunSession.AddLevelUp(currentLevel);

        // Level-up rewards beyond the upgrade choice itself:
        // - heal a chunk of HP so the player isn't punished for leveling mid-fight
        // - drip-feed diamonds so progression always tangibly rewards XP
        // - milestone gifts at L5/L10/L15/... — bigger heal + diamond cache
        _suppressHealVFX = true;
        Heal(maxHealth * 0.4f);
        _suppressHealVFX = false;
        int diamondReward = 3 + currentLevel;
        bool milestone = currentLevel % 5 == 0;
        if (milestone)
        {
            diamondReward += 25;
            maxHealth += 10f;
            currentHealth = maxHealth;
            if (GlobalHUD.Instance != null)
                GlobalHUD.Instance.ShowPickupPopup(LocalizationManager.Tr("MILESTONE_LEVEL_HP", currentLevel), new Color(1f, 0.85f, 0.3f));
        }
        GainDiamond(diamondReward);

        LevelUpManager lum = FindFirstObjectByType<LevelUpManager>();
        if (lum != null) lum.ShowMenu();
        UpdateHUD();
    }

    private static bool InBadge(Component c, string parentName) =>
        c.transform.parent != null && c.transform.parent.name == parentName;

    // ---- XP gained, above the bars ----
    private int _xpGainTotal;
    private float _xpGainUntil;
    private const float XP_GAIN_HOLD = 1.6f;

    private void ShowXpGain(int amount)
    {
        _xpGainTotal += amount;
        _xpGainUntil = Time.unscaledTime + XP_GAIN_HOLD;
        xpGainText.text = "+" + _xpGainTotal + " " + LocalizationManager.Tr("XP");
        Color c = xpGainText.color; c.a = 1f; xpGainText.color = c;
    }

    private void TickXpGain()
    {
        if (xpGainText == null || _xpGainTotal == 0) return;
        float remain = _xpGainUntil - Time.unscaledTime;
        Color c = xpGainText.color;
        if (remain <= 0f) { _xpGainTotal = 0; xpGainText.text = ""; c.a = 1f; }
        else c.a = remain < 0.4f ? remain / 0.4f : 1f;
        xpGainText.color = c;
    }

    // The charge parts of the stamina bar: "Ready" (the dashes in hand) and
    // "Charges" (a tiled divider), authored next to the bar's Fill.
    private Image _staminaReady, _staminaCharges;
    private Color _staminaReadyBase = new Color(0.5f, 0.88f, 1f);
    private Image _staminaChargesFor;
    private int _staminaChargeCount = -1;

    private void BindStaminaCharges()
    {
        if (_staminaChargesFor == dashStaminaFill) return;
        _staminaChargesFor = dashStaminaFill;
        _staminaReady = _staminaCharges = null;
        _staminaChargeCount = -1;
        Transform bar = dashStaminaFill != null ? dashStaminaFill.transform.parent : null;
        if (bar == null) return;
        Transform r = bar.Find("Ready"), c = bar.Find("Charges");
        if (r != null) _staminaReady = r.GetComponent<Image>();
        if (c != null) _staminaCharges = c.GetComponent<Image>();
        if (_staminaReady != null) _staminaReadyBase = _staminaReady.color;
    }

    // One tile of the divider sprite per dash, so a bonus to stamina adds a
    // charge rather than stretching the four there were.
    private void LayOutStaminaCharges(int charges)
    {
        if (charges == _staminaChargeCount) return;
        Sprite sp = _staminaCharges.sprite;
        float width = ((RectTransform)_staminaCharges.transform).rect.width;
        if (sp == null || width <= 0f) return;
        _staminaChargeCount = charges;
        float refPpu = _staminaCharges.canvas != null ? _staminaCharges.canvas.referencePixelsPerUnit : 100f;
        // A tiled Image draws each tile sprite.rect.width / (sprite.pixelsPerUnit / refPpu * multiplier) wide.
        _staminaCharges.pixelsPerUnitMultiplier = sp.rect.width * refPpu / (sp.pixelsPerUnit * (width / charges));
    }

    public void UpdateHUD()
    {
        float hpRatio = currentHealth / maxHealth;
        if (hpFill != null) hpFill.fillAmount = hpRatio;
        if (hpCatchupFill != null && hpCatchupFill.fillAmount < hpRatio) hpCatchupFill.fillAmount = hpRatio;
        if (hpText != null) hpText.text = Mathf.CeilToInt(currentHealth) + " / " + Mathf.CeilToInt(maxHealth);
        if (xpFill != null) xpFill.fillAmount = currentXP / xpToNextLevel;
        // In the level badge the number stands alone (the badge carries the
        // "LVL" caption); a bare label elsewhere still says what it is.
        if (levelText != null)
            levelText.text = InBadge(levelText, "LevelBadge") ? currentLevel.ToString() : LocalizationManager.Tr("LVL: {0}", currentLevel);
        if (crystalText != null)
        {
            int displayDiamonds = ResourceManager.Instance != null ? ResourceManager.Instance.diamonds : crystalsCollected;
            crystalText.text = crystalText.transform.parent != null && crystalText.transform.parent.Find("Icon_Diamond") != null
                ? displayDiamonds.ToString()
                : LocalizationManager.Tr("Diamonds: {0}", displayDiamonds);
        }
    }

    // Level-up "Attack Speed" pick. The orbit weapon it used to modify was
    // removed, so the card did nothing; route it to the real melee cadence.
    // Each pick shortens the swing cooldown ~9%, floored so it can't trivialize.
    public void ApplyLevelUpAttackSpeed()
    {
        if (baseAttackCooldown <= 0f) baseAttackCooldown = attackCooldown;
        attackCooldown = Mathf.Max(MIN_ATTACK_COOLDOWN, attackCooldown * 0.91f);
    }

    // ==== THREE AURAS ON ONE BEAT IS NOT THREE TIMES THE BEAT ====
    //
    // A level-up spawns the level-up burst, then heals 40% of max HP, and Heal
    // spawns its own green aura for anything over five points — and a milestone
    // level tops the bar up a second time on top of that. So the one moment
    // that should read as a single clean flash was stacking two or three
    // overlapping auras on the player, which is why it looked like a mess
    // rather than like a reward.
    //
    // The level-up owns its own visual. The heal still happens, still pops its
    // number and still plays its sound — it just does not bring a second aura
    // to a party that already has one.
    private bool _suppressHealVFX;

    public void Heal(float amount)
    {
        if (amount <= 0f || isDead) return;
        float before = currentHealth;
        currentHealth += amount;
        if (currentHealth > maxHealth) currentHealth = maxHealth;
        float actuallyHealed = currentHealth - before;
        // Suppress popup spam from per-hit lifesteal/kill-heal; only show for
        // meaningful chunks (level-up reward, big consumable, milestone).
        if (actuallyHealed >= 5f && !isCampMode)
        {
            if (GlobalHUD.Instance != null)
                // Heals arrive in bursts too — lifesteal, a kill-heal and a
                // level-up top-up can land in the same second. One growing line.
                GlobalHUD.Instance.ShowResourceGain(Mathf.CeilToInt(actuallyHealed), "HP", new Color(0.55f, 1f, 0.55f));
            // Same threshold as the popup — trickle heals stay quiet so
            // lifesteal doesn't turn into a heal spam channel.
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlaySFX(AudioID.Player_Heal);
            if (!_suppressHealVFX) SpawnFeelFX(healVFX, attach: true, life: 1.6f);
        }
        UpdateHUD();
    }

    private Transform FindDeepChild(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            string childName = child.name.ToLower();
            if (childName == name.ToLower()) return child;
            Transform result = FindDeepChild(child, name);
            if (result != null) return result;
        }
        return null;
    }

    // Map the shop's ItemCategory enum (0=Sword, 1=Axe, 2=Bow) to the
    // matching FMOD hit event so bow/axe swings sound different from
    // sword swings. Axe falls back to the hammer event (closest heavy
    // weapon in the current bank). Missing pref → sword default.
    private string GetEquippedHitSfx()
    {
        int cat = PlayerPrefs.GetInt("EquippedWeaponCategory", 0);
        switch (cat)
        {
            case 2: return AudioID.Player_HitEnemy_Bow;
            case 1: return AudioID.Player_HitEnemy_Hammer;
            default: return AudioID.Player_HitEnemy_Sword;
        }
    }

    private void OnDrawGizmosSelected() { if (meleePoint != null) { Gizmos.color = Color.red; Gizmos.DrawWireSphere(meleePoint.position, meleeRadius); } }
    public void StartSwing() { if (weaponTrail != null) weaponTrail.emitting = true; }
    public void EndSwing() { if (weaponTrail != null) weaponTrail.emitting = false; }

    private void OnDestroy()
    {
        SaveCampPosition();
    }

    // Save on app-pause + app-quit too — OnDestroy runs on scene unload
    // but doesn't fire on a force-kill or power loss. Also autosaves at
    // a 30s heartbeat via SaveCampHeartbeat.
    private void OnApplicationPause(bool paused)
    {
        if (paused) SaveCampPosition();
    }

    private void OnApplicationQuit()
    {
        SaveCampPosition();
    }

    private float campSaveTimer = 0f;
    private void SaveCampHeartbeat()
    {
        if (!isCampMode) return;
        // AutoSave OFF skips the periodic 30s heartbeat. The on-quit /
        // on-pause save still runs regardless — that's a safety net, not
        // "autosave", so turning autosave off doesn't risk a hard loss.
        if (!GameplaySettings.AutoSave) return;
        campSaveTimer += Time.unscaledDeltaTime;
        if (campSaveTimer < 30f) return;
        campSaveTimer = 0f;
        SaveCampPosition();
    }

    private void SaveCampPosition()
    {
        if (!isCampMode) return;
        PlayerPrefs.SetFloat("CampPosX", transform.position.x);
        PlayerPrefs.SetFloat("CampPosY", transform.position.y);
        PlayerPrefs.SetFloat("CampPosZ", transform.position.z);
        PlayerPrefs.SetInt("HasCampSave", 1);
        PlayerPrefs.Save();
    }

    public void TriggerUIPop() { if (xpFill != null) StartCoroutine(PopUIRoutine(xpFill.transform.parent.GetComponent<RectTransform>())); }

    private IEnumerator PopUIRoutine(RectTransform uiElement)
    {
        if (uiElement == null) yield break;
        Vector3 origScale = Vector3.one;
        float elapsed = 0f;
        while (elapsed < 0.15f) { elapsed += Time.unscaledDeltaTime; float curve = Mathf.Sin((elapsed / 0.15f) * Mathf.PI); uiElement.localScale = origScale + new Vector3(0.15f, 0.15f, 0f) * curve; yield return null; }
        uiElement.localScale = origScale;
    }

    private float handIKWeight = 0f;
    private Vector3 handIKTarget;

    private void OnAnimatorIK(int layerIndex)
    {
        if (anim == null || isCampMode) return;

        // Բ�� ����̲��ֲ�: ������ ��� IK ������
        ikCheckTimer -= Time.deltaTime;
        if (ikCheckTimer <= 0f)
        {
            ikCheckTimer = 0.2f;
            ikTargetItem = null;
            int nearbyCount = Physics.OverlapSphereNonAlloc(transform.position, 5f, s_overlapBuffer);
            float minDist = float.MaxValue;

            for (int ni = 0; ni < nearbyCount; ni++)
            {
                Collider item = s_overlapBuffer[ni];
                bool isValidTarget = false;

                XpCrystal crystal = item.GetComponent<XpCrystal>();
                if (crystal != null && crystal.IsMagnetized) isValidTarget = true;

                DiamondPickup diamond = item.GetComponent<DiamondPickup>();
                if (diamond != null && diamond.IsMagnetized) isValidTarget = true;

                if (isValidTarget)
                {
                    float d = Vector3.Distance(transform.position, item.transform.position);
                    if (d < minDist)
                    {
                        minDist = d;
                        ikTargetItem = item.transform;
                    }
                }
            }
        }

        if (ikTargetItem != null)
        {
            handIKWeight = Mathf.Lerp(handIKWeight, 0.8f, Time.deltaTime * 8f);
            handIKTarget = Vector3.Lerp(handIKTarget, ikTargetItem.position + Vector3.down * 0.2f, Time.deltaTime * 15f);
        }
        else
        {
            handIKWeight = Mathf.Lerp(handIKWeight, 0f, Time.deltaTime * 6f);
        }

        anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, handIKWeight);
        anim.SetIKPosition(AvatarIKGoal.LeftHand, handIKTarget);
    }
}