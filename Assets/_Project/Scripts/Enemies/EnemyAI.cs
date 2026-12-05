using System;
using UnityEngine;
using UnityEngine.AI;

namespace LoneWolf
{
    /// <summary>
    /// Enemy soldier "brain": a finite state machine on top of a NavMeshAgent.
    ///
    ///   Patrol ──(sees / hears player, or gets shot)──► Chase ──(in range + line of sight)──► Attack
    ///      ▲                                              │  ▲                                  │
    ///      └──────────(lost the player for a while)───────┘  └────────(lost line of sight)─────┘
    ///
    /// Vision = distance check + field-of-view angle + a raycast for line of sight, so
    /// enemies cannot see through walls. Shots are hitscan with a hit chance that depends
    /// on distance and on whether the player is moving.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(Health))]
    public class EnemyAI : MonoBehaviour
    {
        private enum State
        {
            Patrol,
            Chase,
            Attack,
            Dead
        }

        [Header("References")]
        [SerializeField] private Transform eyes;
        [SerializeField] private Transform muzzle;
        [SerializeField] private MuzzleFlash muzzleFlash;

        [Header("Senses")]
        [SerializeField] private float viewDistance = 35f;
        [SerializeField] private float viewAngle = 120f;
        [Tooltip("The enemy notices the player this close even from behind.")]
        [SerializeField] private float hearingDistance = 6f;
        [SerializeField] private float loseSightTime = 5f;

        [Header("Movement")]
        [SerializeField] private float patrolSpeed = 2f;
        [SerializeField] private float chaseSpeed = 4.2f;
        [SerializeField] private float patrolRadius = 14f;
        [SerializeField] private float turnSpeed = 360f;

        [Header("Combat")]
        [SerializeField] private float attackRange = 18f;
        [SerializeField] private float damage = 5f;
        [SerializeField] private float timeBetweenShots = 0.35f;
        [SerializeField] private int burstSize = 3;
        [SerializeField] private float timeBetweenBursts = 1.8f;
        [Tooltip("Chance to hit a standing player at 10 m.")]
        [Range(0f, 1f)]
        [SerializeField] private float accuracy = 0.3f;

        /// <summary>Raised when any enemy fires (used for 3D gunshot sounds).</summary>
        public static event Action<Vector3> AnyFired;
        /// <summary>Raised when any enemy dies.</summary>
        public static event Action<Vector3> AnyDied;

        /// <summary>Raised when this enemy dies (the WaveManager listens).</summary>
        public event Action<EnemyAI> Died;

        private NavMeshAgent agent;
        private Health health;
        private PlayerController player;
        private State state = State.Patrol;
        private Vector3 home;
        private Vector3 lastKnownPlayerPosition;
        private float lastSeenTime = -999f;
        private float nextShotTime;
        private int shotsLeftInBurst;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AnyFired = null;
            AnyDied = null;
        }

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        private void OnDestroy()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        /// <summary>Called by the WaveManager right after spawning.</summary>
        public void Init(PlayerController target, float healthMultiplier, float accuracyBonus)
        {
            player = target;
            home = transform.position;
            health.SetMaxHealth(health.Max * healthMultiplier);
            accuracy = Mathf.Clamp01(accuracy + accuracyBonus);
            shotsLeftInBurst = burstSize;
            PickPatrolPoint();
        }

        private void Update()
        {
            if (state == State.Dead || player == null || !agent.isOnNavMesh) return;

            GameManager gm = GameManager.Instance;
            bool playing = gm == null || gm.IsPlaying;
            agent.isStopped = !playing || state == State.Attack;
            if (!playing) return;

            if (player.Health.IsDead)
            {
                if (state != State.Patrol) SetState(State.Patrol);
            }
            else if (CanSeePlayer())
            {
                lastSeenTime = Time.time;
                lastKnownPlayerPosition = player.transform.position;
            }

            bool seesPlayerNow = Time.time - lastSeenTime < 0.2f;
            float distance = Vector3.Distance(transform.position, player.transform.position);

            switch (state)
            {
                case State.Patrol:
                    agent.speed = patrolSpeed;
                    if (seesPlayerNow) SetState(State.Chase);
                    else if (!agent.pathPending && agent.remainingDistance < 0.6f) PickPatrolPoint();
                    break;

                case State.Chase:
                    agent.speed = chaseSpeed;
                    agent.SetDestination(lastKnownPlayerPosition);
                    if (seesPlayerNow && distance <= attackRange) SetState(State.Attack);
                    else if (Time.time - lastSeenTime > loseSightTime) SetState(State.Patrol);
                    break;

                case State.Attack:
                    FaceTowards(player.transform.position);
                    if (!seesPlayerNow || distance > attackRange * 1.25f) SetState(State.Chase);
                    else TryShoot(distance);
                    break;
            }
        }

        // ---------- Senses ----------

        private bool CanSeePlayer()
        {
            Vector3 eyePos = eyes != null ? eyes.position : transform.position + Vector3.up * 1.6f;
            Vector3 toPlayer = player.AimPoint - eyePos;
            float distance = toPlayer.magnitude;
            if (distance > viewDistance) return false;

            bool inFront = Vector3.Angle(transform.forward, toPlayer) <= viewAngle * 0.5f;
            if (!inFront && distance > hearingDistance) return false;

            // Line of sight: the first thing the ray hits must be the player, not a wall.
            // (~0 = all layers, so it also hits the player on the "Ignore Raycast" layer.)
            if (CombatUtils.Raycast(new Ray(eyePos, toPlayer / distance), distance + 0.5f, ~0, transform, out RaycastHit hit))
                return hit.collider.transform.IsChildOf(player.transform);
            return false;
        }

        private void OnDamaged(float amount, Vector3 point, GameObject attacker)
        {
            // Getting shot always reveals the player's position.
            if (player == null || state == State.Dead) return;
            lastSeenTime = Time.time;
            lastKnownPlayerPosition = player.transform.position;
            if (state == State.Patrol) SetState(State.Chase);
        }

        // ---------- Combat ----------

        private void TryShoot(float distance)
        {
            if (Time.time < nextShotTime) return;

            // Hit chance falls off with distance and is lower against a moving target.
            float chance = accuracy * Mathf.Clamp(10f / Mathf.Max(distance, 1f), 0.35f, 1.25f);
            if (player.Movement != null && player.Movement.Speed > 3f) chance *= 0.6f;
            bool hit = UnityEngine.Random.value < chance;

            Vector3 from = muzzle != null ? muzzle.position : transform.position + Vector3.up * 1.4f;
            Vector3 target = player.AimPoint;
            if (!hit) target += UnityEngine.Random.insideUnitSphere * 1.5f + Vector3.up * 0.3f;

            Vector3 end = target;
            var ray = new Ray(from, (target - from).normalized);
            if (CombatUtils.Raycast(ray, 100f, ~0, transform, out RaycastHit rayHit))
            {
                end = rayHit.point;
                bool reachedPlayer = rayHit.collider.transform.IsChildOf(player.transform);
                if (hit && reachedPlayer) player.Health.TakeDamage(damage, rayHit.point, gameObject);
                else if (EffectsManager.Instance != null) EffectsManager.Instance.SpawnImpact(rayHit.point, rayHit.normal, false);
            }

            if (EffectsManager.Instance != null) EffectsManager.Instance.SpawnTracer(from, end, false);
            if (muzzleFlash != null) muzzleFlash.Flash();
            AnyFired?.Invoke(from);

            shotsLeftInBurst--;
            if (shotsLeftInBurst > 0)
            {
                nextShotTime = Time.time + timeBetweenShots;
            }
            else
            {
                shotsLeftInBurst = burstSize;
                nextShotTime = Time.time + timeBetweenBursts * UnityEngine.Random.Range(0.8f, 1.3f);
            }
        }

        // ---------- Helpers ----------

        private void SetState(State newState)
        {
            state = newState;
            if (newState == State.Attack)
            {
                agent.ResetPath();
                nextShotTime = Mathf.Max(nextShotTime, Time.time + 0.8f); // reaction time before the first shot
            }
            else if (newState == State.Patrol)
            {
                PickPatrolPoint();
            }
        }

        private void PickPatrolPoint()
        {
            if (!agent.isOnNavMesh) return;

            // The patrol area slowly drifts toward the player, so enemies always come
            // looking for them and a wave can never stall with bots wandering far away.
            if (player != null && !player.Health.IsDead)
                home = Vector3.MoveTowards(home, player.transform.position, 10f);

            for (int i = 0; i < 8; i++)
            {
                Vector3 random = home + UnityEngine.Random.insideUnitSphere * patrolRadius;
                if (NavMesh.SamplePosition(random, out NavMeshHit navHit, 3f, NavMesh.AllAreas))
                {
                    agent.SetDestination(navHit.position);
                    return;
                }
            }
        }

        private void FaceTowards(Vector3 position)
        {
            Vector3 direction = position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction),
                turnSpeed * Time.deltaTime);
        }

        private void OnDied()
        {
            state = State.Dead;
            if (agent.isOnNavMesh) agent.isStopped = true;
            agent.enabled = false;
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

            if (GameManager.Instance != null) GameManager.Instance.RegisterKill();
            AnyDied?.Invoke(transform.position);
            Died?.Invoke(this);
            Destroy(gameObject, 4f);
        }
    }
}
