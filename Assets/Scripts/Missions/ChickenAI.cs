using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class ChickenAI : AnimalAI
{
    [Header("Chicken Settings")]
    public float walkSpeed = 1f;
    public float panicSpeed = 3.5f;
    public float panicDistance = 4f;

    [Header("Effects")]
    public ParticleSystem featherParticles;

    private bool isPanicking = false;
    private float panicTimer = 0f;
    private float nextIdleCluckTime = 0f;

    // ==== AT NIGHT THE HENS GO TO ROOST ====
    // By day each hen wanders around where it was placed. After dark
    // (CampSchedule.IsNight) the flock draws in to one spot — the middle of
    // where they all started — and huddles there: short shuffles, long rests,
    // no clucking. A player running past still scatters them.
    private static readonly List<ChickenAI> s_flock = new List<ChickenAI>();
    [Tooltip("How tightly the flock huddles at night (m).")]
    public float roostRadius = 1.4f;

    protected override void Awake()
    {
        base.Awake();
        agent.speed = walkSpeed;
        if (!s_flock.Contains(this)) s_flock.Add(this);
    }

    protected override void OnDestroy()
    {
        s_flock.Remove(this);
        base.OnDestroy();   // still saves where the hen was
    }

    private Vector3 RoostPoint()
    {
        Vector3 sum = Vector3.zero;
        int n = 0;
        foreach (var hen in s_flock)
        {
            if (hen == null) continue;
            sum += hen.startPosition;
            n++;
        }
        return n > 0 ? sum / n : startPosition;
    }

    protected override void UpdateIdle()
    {
        agent.speed = 0f;
        stateTimer += Time.deltaTime;
        bool night = CampSchedule.IsNight();

        // Quiet idle cluck every 8–16s per bird so a camp full of hens
        // has a bit of ambient life instead of eerie silence. Roosting hens
        // are silent.
        if (!night && Time.time >= nextIdleCluckTime)
        {
            nextIdleCluckTime = Time.time + Random.Range(8f, 16f);
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlaySFX3DAttached(AudioID.Animal_Chicken, transform);
        }

        float rest = Random.Range(minStateTime, maxStateTime) * (night ? 3f : 1f);
        if (stateTimer >= rest)
        {
            Vector3 dest = night ? GetRandomNavMeshPoint(RoostPoint(), roostRadius)
                                 : GetRandomNavMeshPoint(startPosition, wanderRadius);
            agent.SetDestination(dest);
            agent.speed = walkSpeed;
            ChangeState(AnimalState.Wander);
        }
    }

    protected override void UpdateWander()
    {
        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance)
        {
            ChangeState(AnimalState.Idle);
        }
    }

    protected override void UpdateFlee()
    {
        if (!isPanicking)
        {
            isPanicking = true;
            agent.speed = panicSpeed;
            if (featherParticles != null) featherParticles.Play();
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX3DAttached(AudioID.Animal_Chicken, transform);
        }

        panicTimer += Time.deltaTime;

        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance)
        {
            if (panicTimer > 4f)
            {
                isPanicking = false;
                panicTimer = 0f;

                if (featherParticles != null) featherParticles.Stop();
                ChangeState(AnimalState.Idle);
            }
            else
            {
                Vector3 dest = GetRandomNavMeshPoint(transform.position, 5f);
                agent.SetDestination(dest);
            }
        }
    }

    protected override void UpdateMoveToPOI() { }
    protected override void UpdateInteractPOI() { }

    protected override void CheckPlayerPresence()
    {
        if (player == null || currentState == AnimalState.Jumping || currentState == AnimalState.Flee) return;

        float dist = Vector3.Distance(transform.position, player.position);

        if (dist < panicDistance)
        {
            // Բ�� ����̲��ֲ�: ������������� ��������� playerCC
            if (playerCC != null && playerCC.velocity.magnitude > 2f)
            {
                Vector3 runDirection = (transform.position - player.position).normalized;
                Vector3 runTarget = transform.position + runDirection * 6f;

                NavMeshHit hit;
                if (NavMesh.SamplePosition(runTarget, out hit, 6f, NavMesh.AllAreas))
                {
                    agent.SetDestination(hit.position);
                    ChangeState(AnimalState.Flee);
                }
            }
        }
    }
}