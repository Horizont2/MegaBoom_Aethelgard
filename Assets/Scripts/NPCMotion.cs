using UnityEngine;
using UnityEngine.AI;

// Makes a NavMeshAgent-driven camp NPC move like a person instead of a cursor.
//
// ==== WHAT MADE THEM LOOK LIKE BOTS ====
//
// NPCGait.Configure gave every camp agent 20 m/s² of acceleration and 540°/s
// of turning. With a walking speed under 2 m/s that is full speed in a tenth
// of a second and a half-turn in a third of one: the NPC pivots on the spot,
// then slides off at constant speed, and stops dead. Every path corner is a
// snap. Nobody walks like that, and with only an idle and a walk clip to work
// with there is no animation that can hide it.
//
// ==== WHAT THIS DOES INSTEAD ====
//
//   * Eases into and out of a walk (a few m/s² instead of twenty).
//   * Turns the body itself, along an arc, at a rate that depends on how far
//     it has to turn, and holds the walking speed back while the body still
//     faces away from where it is going — so a turn is a curve, not a pivot
//     followed by a glide, and nobody walks sideways or backwards.
//   * Puts the feet on the real ground. The navmesh is a voxel approximation
//     of the terrain and can sit a hand's width under it on a slope, which is
//     the NPC "sinking into the ground". Only the model is moved, never the
//     agent's own transform, so it cannot fight the navigation.
//   * Optionally turns to face the player who stops nearby while it is idle
//     (Elias, the patrollers), which is most of what makes someone feel
//     present rather than placed.
//
// Added from code by the AIs that use it; nothing to wire.
[DisallowMultipleComponent]
public class NPCMotion : MonoBehaviour
{
    [Tooltip("m/s² — how quickly the NPC reaches walking speed and comes to a stop.")]
    public float acceleration = 3.5f;
    [Tooltip("Degrees per second when the turn is large.")]
    public float turnSpeed = 260f;
    [Tooltip("Degrees per second for the last few degrees of a turn — it eases in.")]
    public float minTurnSpeed = 70f;

    [Header("Idle")]
    public bool noticePlayer;
    public float noticeRadius = 4.5f;
    public float noticeTurnSpeed = 75f;

    [Header("Feet on the ground")]
    [Tooltip("The animated model. Found automatically: the Animator's transform when it is a child of this object.")]
    public Transform visualRoot;
    public float maxGroundCorrection = 0.6f;

    private NavMeshAgent _agent;
    private float _baseSpeed;
    private float _lastWrittenSpeed = -1f;
    private Transform _player;
    private float _playerLookup;
    private Vector3 _visualBaseLocal;
    private float _visualOffset;
    private bool _hasVisual;
    private Animator _anim;
    private bool _hasSitParam;

    // Sound: footsteps by distance walked, a greeting when the player walks up.
    // Both stay silent until the AudioManager has a sound in the slot.
    [Header("Sound")]
    [Tooltip("Metres per footstep at walking speed.")]
    public float strideLength = 0.75f;
    [Tooltip("Footsteps further than this from the camera are not played at all.")]
    public float footstepHearingRange = 18f;
    private float _strideAccum;
    private Vector3 _lastPos;
    private bool _playerWasNear;
    private float _greetCooldownUntil;

    private static readonly RaycastHit[] s_hits = new RaycastHit[8];

    public static NPCMotion Attach(NavMeshAgent agent, bool noticePlayer = false)
    {
        if (agent == null) return null;
        var m = agent.GetComponent<NPCMotion>();
        if (m == null) m = agent.gameObject.AddComponent<NPCMotion>();
        m.noticePlayer |= noticePlayer;
        return m;
    }

    private void Start()
    {
        _agent = GetComponent<NavMeshAgent>();
        if (_agent != null)
        {
            _baseSpeed = _agent.speed;
            _agent.updateRotation = false;   // the body turns here, along an arc
        }

        _anim = GetComponentInChildren<Animator>();
        _hasSitParam = _anim != null && AnimatorSafeExtensions.HasParameter(_anim, "IsSitting");
        if (visualRoot == null && _anim != null && _anim.transform != transform) visualRoot = _anim.transform;
        if (visualRoot != null && visualRoot != transform && visualRoot.IsChildOf(transform))
        {
            _visualBaseLocal = visualRoot.localPosition;
            _hasVisual = true;
        }
        _lastPos = transform.position;
    }

    private void Footsteps()
    {
        Vector3 p = transform.position;
        Vector3 d = p - _lastPos; d.y = 0f;
        _lastPos = p;
        float moved = d.magnitude;
        if (moved > 2f || moved < 0.0005f) return;   // teleport or standing
        _strideAccum += moved;
        if (_strideAccum < strideLength) return;
        _strideAccum = 0f;

        var am = AudioManager.Instance;
        if (am == null || !am.HasEvent(AudioID.NPC_Footstep)) return;
        Camera cam = Camera.main;
        if (cam != null && (cam.transform.position - p).sqrMagnitude > footstepHearingRange * footstepHearingRange) return;
        am.PlaySFX3D(AudioID.NPC_Footstep, p);
    }

    private void Update()
    {
        if (_agent == null || !_agent.isActiveAndEnabled || !_agent.isOnNavMesh) return;
        float dt = Time.deltaTime;
        Footsteps();

        // Other code configures the agent too (and some of it re-runs later).
        // Keep the gentle acceleration and our own rotation, and treat any
        // speed change we did not make as the new walking speed.
        if (_agent.acceleration > acceleration + 0.01f) _agent.acceleration = acceleration;
        if (_agent.updateRotation) _agent.updateRotation = false;
        if (!Mathf.Approximately(_agent.speed, _lastWrittenSpeed)) _baseSpeed = _agent.speed;

        Vector3 want = _agent.desiredVelocity;
        want.y = 0f;
        if (want.sqrMagnitude > 0.0025f && !_agent.isStopped)
        {
            Quaternion target = Quaternion.LookRotation(want.normalized, Vector3.up);
            float angle = Quaternion.Angle(transform.rotation, target);
            float rate = Mathf.Lerp(minTurnSpeed, turnSpeed, Mathf.Clamp01(angle / 90f));
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, rate * dt);

            // Hold back while still facing away: 1 when facing the way, ~0.2
            // when turned well past it. Squared so small misalignments barely
            // slow the walk while a real turn clearly does.
            float align = Vector3.Dot(transform.forward, want.normalized);
            float k = Mathf.Clamp01((align + 0.15f) / 1.15f);
            WriteSpeed(_baseSpeed * Mathf.Lerp(0.2f, 1f, k * k));
        }
        else
        {
            WriteSpeed(_baseSpeed);
            if (noticePlayer) FacePlayerIfNear(dt);
        }
    }

    private void WriteSpeed(float s)
    {
        if (Mathf.Abs(_agent.speed - s) > 0.001f) _agent.speed = s;
        _lastWrittenSpeed = _agent.speed;
    }

    private void FacePlayerIfNear(float dt)
    {
        if (_player == null)
        {
            _playerLookup -= dt;
            if (_playerLookup > 0f) return;
            _playerLookup = 2f;
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            _player = p.transform;
        }
        Vector3 d = _player.position - transform.position;
        d.y = 0f;
        bool near = d.sqrMagnitude <= noticeRadius * noticeRadius;
        if (near && !_playerWasNear && Time.time >= _greetCooldownUntil)
        {
            // The player has just walked up: a nod, a "hm?" — once, then not
            // again for a while, so standing next to someone is not a loop.
            _greetCooldownUntil = Time.time + 25f;
            var am = AudioManager.Instance;
            if (am != null && am.HasEvent(AudioID.NPC_Greet)) am.PlaySFX3D(AudioID.NPC_Greet, transform.position + Vector3.up * 1.6f);
        }
        _playerWasNear = near;
        if (!near || d.sqrMagnitude < 0.04f) return;
        Quaternion target = Quaternion.LookRotation(d.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, noticeTurnSpeed * dt);
    }

    private void LateUpdate()
    {
        if (!_hasVisual || visualRoot == null) return;

        float want = 0f;
        Vector3 origin = transform.position + Vector3.up * 1.2f;
        int n = Physics.RaycastNonAlloc(origin, Vector3.down, s_hits, 2.6f, NPCGait.GROUND_MASK, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        for (int i = 0; i < n; i++)
        {
            var h = s_hits[i];
            if (h.collider == null || h.collider.transform.IsChildOf(transform)) continue;
            if (h.collider is CharacterController || h.collider.attachedRigidbody != null) continue;
            if (h.collider.GetComponentInParent<NavMeshAgent>() != null) continue;
            if (h.point.y > best) best = h.point.y;
        }
        if (!float.IsNegativeInfinity(best))
            want = Mathf.Clamp(best - transform.position.y, -maxGroundCorrection, maxGroundCorrection);
        // A seated pose is authored relative to where the NPC was sent to sit;
        // lifting it onto whatever the ray found (a log, a step) would float it.
        if (_hasSitParam && _anim.GetBool("IsSitting")) want = 0f;

        _visualOffset = Mathf.Lerp(_visualOffset, want, 1f - Mathf.Exp(-10f * Time.deltaTime));
        // In the parent's space, assuming the NPC root stands upright — which
        // every camp NPC does, since the agent keeps it level.
        Transform space = visualRoot.parent != null ? visualRoot.parent : transform;
        visualRoot.localPosition = _visualBaseLocal + space.InverseTransformVector(Vector3.up * _visualOffset);
    }
}
