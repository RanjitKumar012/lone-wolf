using UnityEngine;

namespace LoneWolf
{
    /// <summary>
    /// Plays all sounds by listening to gameplay events. Enemy gunshots are played in 3D
    /// from a small pool of AudioSources, so you can hear where the shooting comes from.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        [Header("Sources")]
        [SerializeField] private AudioSource ambienceSource;
        [SerializeField] private AudioSource uiSource;
        [SerializeField] private AudioSource[] worldSources;

        [Header("Clips")]
        [SerializeField] private AudioClip ambience;
        [SerializeField] private AudioClip rifleShot;
        [SerializeField] private AudioClip enemyShot;
        [SerializeField] private AudioClip reload;
        [SerializeField] private AudioClip emptyClick;
        [SerializeField] private AudioClip hitMarker;
        [SerializeField] private AudioClip killConfirm;
        [SerializeField] private AudioClip enemyDeath;
        [SerializeField] private AudioClip playerHurt;
        [SerializeField] private AudioClip pickup;
        [SerializeField] private AudioClip waveStart;
        [SerializeField] private AudioClip victory;
        [SerializeField] private AudioClip defeat;

        [Header("References")]
        [SerializeField] private PlayerController player;
        [SerializeField] private WaveManager waves;

        private int nextWorldSource;

        private void Start()
        {
            AudioListener.pause = false; // in case the scene was restarted from the pause menu
            if (ambienceSource != null && ambience != null)
            {
                ambienceSource.clip = ambience;
                ambienceSource.loop = true;
                ambienceSource.Play();
            }

            GameManager.Instance.StateChanged += OnStateChanged;
            player.Shooter.Fired += OnPlayerFired;
            player.Shooter.ReloadStarted += OnReload;
            player.Shooter.DryFired += OnDryFire;
            player.Shooter.HitEnemy += OnHitEnemy;
            player.Health.Damaged += OnPlayerDamaged;
            waves.WaveStarted += OnWaveStarted;
            EnemyAI.AnyFired += OnEnemyFired;
            EnemyAI.AnyDied += OnEnemyDied;
            Pickup.AnyCollected += OnPickup;
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.StateChanged -= OnStateChanged;
            EnemyAI.AnyFired -= OnEnemyFired;
            EnemyAI.AnyDied -= OnEnemyDied;
            Pickup.AnyCollected -= OnPickup;
        }

        private void OnStateChanged(GameState state)
        {
            if (state == GameState.Paused) AudioListener.pause = true;
            else AudioListener.pause = false;

            if (state == GameState.Victory) Play2D(victory, 0.9f);
            else if (state == GameState.GameOver) Play2D(defeat, 0.9f);
        }

        private void OnPlayerFired() => Play2D(rifleShot, 0.55f, Random.Range(0.95f, 1.05f));
        private void OnReload() => Play2D(reload, 0.8f);
        private void OnDryFire() => Play2D(emptyClick, 0.8f);
        private void OnHitEnemy(HitResult r) => Play2D(r.Killed ? killConfirm : hitMarker, r.Killed ? 0.9f : 0.5f);
        private void OnPlayerDamaged(float amount, Vector3 point, GameObject attacker) => Play2D(playerHurt, 0.7f, Random.Range(0.9f, 1.1f));
        private void OnWaveStarted(int wave, int total) => Play2D(waveStart, 0.8f);
        private void OnPickup(Pickup p) => Play2D(pickup, 0.8f);
        private void OnEnemyFired(Vector3 position) => Play3D(enemyShot, position, 0.9f);
        private void OnEnemyDied(Vector3 position) => Play3D(enemyDeath, position, 1f);

        private void Play2D(AudioClip clip, float volume, float pitch = 1f)
        {
            if (uiSource == null || clip == null) return;
            uiSource.pitch = pitch;
            uiSource.PlayOneShot(clip, volume);
        }

        private void Play3D(AudioClip clip, Vector3 position, float volume)
        {
            if (worldSources == null || worldSources.Length == 0 || clip == null) return;
            AudioSource source = worldSources[nextWorldSource];
            nextWorldSource = (nextWorldSource + 1) % worldSources.Length;
            source.transform.position = position;
            source.pitch = Random.Range(0.92f, 1.08f);
            source.PlayOneShot(clip, volume);
        }
    }
}
