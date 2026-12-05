using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace LoneWolf
{
    /// <summary>
    /// Runs the match: spawns 5 waves of enemies at spawn points away from the player,
    /// makes each wave tougher, and declares victory when the last wave is cleared.
    /// Enemies may drop ammo when they die.
    /// </summary>
    public class WaveManager : MonoBehaviour
    {
        [SerializeField] private EnemyAI enemyPrefab;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private PlayerController player;

        [Header("Waves")]
        [SerializeField] private int[] enemiesPerWave = { 3, 4, 6, 8, 10 };
        [SerializeField] private float delayBeforeFirstWave = 2f;
        [SerializeField] private float timeBetweenWaves = 6f;
        [SerializeField] private float spawnInterval = 1.5f;
        [Tooltip("Maximum enemies alive at the same time.")]
        [SerializeField] private int maxAlive = 6;
        [SerializeField] private float minSpawnDistanceFromPlayer = 18f;

        [Header("Difficulty per wave")]
        [SerializeField] private float healthIncreasePerWave = 0.15f;
        [SerializeField] private float accuracyIncreasePerWave = 0.04f;

        [Header("Drops")]
        [SerializeField] private Pickup ammoDropPrefab;
        [Range(0f, 1f)] [SerializeField] private float ammoDropChance = 0.4f;

        public event Action<int, int> WaveStarted;          // wave number (1-based), total waves
        public event Action<int> WaveCleared;
        public event Action<int> EnemiesRemainingChanged;

        public int CurrentWave { get; private set; }
        public int TotalWaves => enemiesPerWave.Length;
        public int EnemiesRemaining { get; private set; }

        private int alive;
        private bool started;

        private void Start()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.StateChanged += OnStateChanged;
                OnStateChanged(GameManager.Instance.State);
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.StateChanged -= OnStateChanged;
        }

        private void OnStateChanged(GameState state)
        {
            if (state == GameState.Playing && !started)
            {
                started = true;
                StartCoroutine(RunWaves());
            }
        }

        private IEnumerator RunWaves()
        {
            yield return new WaitForSeconds(delayBeforeFirstWave);

            for (int w = 0; w < enemiesPerWave.Length; w++)
            {
                CurrentWave = w + 1;
                int count = enemiesPerWave[w];
                EnemiesRemaining = count;
                WaveStarted?.Invoke(CurrentWave, TotalWaves);
                EnemiesRemainingChanged?.Invoke(EnemiesRemaining);

                yield return new WaitForSeconds(1.5f); // let the "WAVE X" banner show

                for (int i = 0; i < count; i++)
                {
                    while (alive >= maxAlive || !IsPlaying()) yield return null;
                    SpawnEnemy(w);
                    yield return new WaitForSeconds(spawnInterval);
                }

                while (EnemiesRemaining > 0) yield return null;

                WaveCleared?.Invoke(CurrentWave);
                if (w == enemiesPerWave.Length - 1) break;
                yield return new WaitForSeconds(timeBetweenWaves);
            }

            if (GameManager.Instance != null) GameManager.Instance.AllWavesCleared();
        }

        private void SpawnEnemy(int waveIndex)
        {
            Transform point = PickSpawnPoint();
            Vector3 position = point.position;
            if (NavMesh.SamplePosition(position, out NavMeshHit hit, 4f, NavMesh.AllAreas)) position = hit.position;

            Quaternion facing = Quaternion.LookRotation(Flat(player.transform.position - position));
            EnemyAI enemy = Instantiate(enemyPrefab, position, facing, transform);
            enemy.Init(player, 1f + healthIncreasePerWave * waveIndex, accuracyIncreasePerWave * waveIndex);
            enemy.Died += OnEnemyDied;
            alive++;
        }

        private Transform PickSpawnPoint()
        {
            // Try a few random points and keep the first one far enough from the player.
            Transform best = spawnPoints[0];
            float bestDistance = -1f;
            for (int i = 0; i < 6; i++)
            {
                Transform p = spawnPoints[UnityEngine.Random.Range(0, spawnPoints.Length)];
                float d = Vector3.Distance(p.position, player.transform.position);
                if (d >= minSpawnDistanceFromPlayer) return p;
                if (d > bestDistance)
                {
                    bestDistance = d;
                    best = p;
                }
            }
            return best;
        }

        private void OnEnemyDied(EnemyAI enemy)
        {
            enemy.Died -= OnEnemyDied;
            alive--;
            EnemiesRemaining = Mathf.Max(0, EnemiesRemaining - 1);
            EnemiesRemainingChanged?.Invoke(EnemiesRemaining);

            if (ammoDropPrefab != null && UnityEngine.Random.value < ammoDropChance)
                Instantiate(ammoDropPrefab, enemy.transform.position + Vector3.up * 0.3f, Quaternion.identity);
        }

        private static bool IsPlaying() => GameManager.Instance == null || GameManager.Instance.IsPlaying;

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude < 0.001f ? Vector3.forward : v;
        }
    }
}
