using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LoneWolf
{
    public enum GameState
    {
        Menu,
        Playing,
        Paused,
        GameOver,
        Victory
    }

    /// <summary>
    /// Owns the game state (Menu → Playing ⇄ Paused → GameOver / Victory), the match
    /// statistics (kills, accuracy, time) and the mouse cursor. Other systems listen to
    /// <see cref="StateChanged"/> instead of calling each other directly.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        private const string BestKillsKey = "LoneWolf.BestKills";
        private static bool skipMenuOnNextLoad;

        public event Action<GameState> StateChanged;
        public event Action<int> KillsChanged;

        public GameState State { get; private set; } = GameState.Menu;
        public bool IsPlaying => State == GameState.Playing;

        public int Kills { get; private set; }
        public int ShotsFired { get; private set; }
        public int ShotsHit { get; private set; }
        public float TimeSurvived { get; private set; }
        public int BestKills { get; private set; }
        public bool IsNewBest { get; private set; }

        /// <summary>Hit percentage of the player's shots (0–100).</summary>
        public float Accuracy => ShotsFired == 0 ? 0f : 100f * ShotsHit / ShotsFired;

        private float playingSince;
        private bool hadCursorLock;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            skipMenuOnNextLoad = false;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            Time.timeScale = 1f;
            BestKills = PlayerPrefs.GetInt(BestKillsKey, 0);
        }

        private void Start()
        {
            if (skipMenuOnNextLoad)
            {
                skipMenuOnNextLoad = false;
                StartGame();
            }
            else
            {
                SetState(GameState.Menu);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (State != GameState.Playing) return;

            TimeSurvived += Time.deltaTime;

            // In a browser, pressing Esc releases the mouse lock before Unity sees the key.
            // If the lock is lost while playing, pause so the player can click back in.
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                hadCursorLock = true;
            }
            else if (hadCursorLock && Time.unscaledTime - playingSince > 0.5f && Application.isFocused)
            {
                PauseGame();
            }
        }

        // ---------- Public API ----------

        public void StartGame()
        {
            if (State == GameState.Playing) return;
            Kills = 0;
            ShotsFired = 0;
            ShotsHit = 0;
            TimeSurvived = 0f;
            IsNewBest = false;
            Time.timeScale = 1f;
            SetState(GameState.Playing);
            KillsChanged?.Invoke(Kills);
        }

        public void TogglePause()
        {
            if (State == GameState.Playing) PauseGame();
            else if (State == GameState.Paused) ResumeGame();
        }

        public void PauseGame()
        {
            if (State != GameState.Playing) return;
            Time.timeScale = 0f;
            SetState(GameState.Paused);
        }

        public void ResumeGame()
        {
            if (State != GameState.Paused) return;
            Time.timeScale = 1f;
            SetState(GameState.Playing);
        }

        public void RegisterShot(bool hitEnemy)
        {
            ShotsFired++;
            if (hitEnemy) ShotsHit++;
        }

        public void RegisterKill()
        {
            if (State != GameState.Playing) return;
            Kills++;
            KillsChanged?.Invoke(Kills);
        }

        public void PlayerDied() => EndMatch(GameState.GameOver);

        public void AllWavesCleared() => EndMatch(GameState.Victory);

        public void RestartGame()
        {
            Time.timeScale = 1f;
            skipMenuOnNextLoad = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        // ---------- Helpers ----------

        private void EndMatch(GameState result)
        {
            if (State != GameState.Playing) return;

            if (Kills > BestKills)
            {
                BestKills = Kills;
                IsNewBest = true;
                PlayerPrefs.SetInt(BestKillsKey, BestKills);
                PlayerPrefs.Save();
            }

            SetState(result);
        }

        private void SetState(GameState newState)
        {
            State = newState;

            // Lock and hide the mouse only while playing (mouse controls the camera).
            bool playing = newState == GameState.Playing;
            Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !playing;
            if (playing)
            {
                playingSince = Time.unscaledTime;
                hadCursorLock = false;
            }

            StateChanged?.Invoke(newState);
        }
    }
}
