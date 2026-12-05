using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LoneWolf
{
    /// <summary>
    /// All screens and the HUD: start screen, health bar, ammo, wave and kill counters,
    /// hit markers, damage flash, centre messages, pause menu and the result screen.
    /// It only listens to events from the gameplay scripts.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        [Header("Screens")]
        [SerializeField] private GameObject startPanel;
        [SerializeField] private GameObject hudPanel;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject resultPanel;

        [Header("HUD")]
        [SerializeField] private Image healthFill;
        [SerializeField] private TMP_Text healthText;
        [SerializeField] private TMP_Text ammoText;
        [SerializeField] private TMP_Text reserveText;
        [SerializeField] private TMP_Text waveText;
        [SerializeField] private TMP_Text enemiesText;
        [SerializeField] private TMP_Text killsText;
        [SerializeField] private TMP_Text centerMessage;
        [SerializeField] private TMP_Text reloadText;
        [SerializeField] private RectTransform hitMarker;
        [SerializeField] private Image[] hitMarkerLines;
        [SerializeField] private Image damageFlash;

        [Header("Start / Result")]
        [SerializeField] private TMP_Text bestText;
        [SerializeField] private TMP_Text resultTitle;
        [SerializeField] private TMP_Text resultStats;
        [SerializeField] private GameObject newBestLabel;

        [Header("Sources")]
        [SerializeField] private PlayerController player;
        [SerializeField] private WaveManager waves;

        [Header("Colours")]
        [SerializeField] private Color hitColor = Color.white;
        [SerializeField] private Color killColor = new Color(1f, 0.25f, 0.2f);

        private GameManager gm;
        private float hitMarkerUntil;
        private float damageAlpha;
        private Coroutine messageRoutine;

        private void Start()
        {
            gm = GameManager.Instance;
            gm.StateChanged += OnStateChanged;
            gm.KillsChanged += OnKillsChanged;

            player.Health.Changed += OnHealthChanged;
            player.Health.Damaged += OnPlayerDamaged;
            player.Shooter.AmmoChanged += OnAmmoChanged;
            player.Shooter.HitEnemy += OnHitEnemy;
            player.Shooter.ReloadStarted += OnReloadStarted;
            player.Shooter.ReloadFinished += OnReloadFinished;

            waves.WaveStarted += OnWaveStarted;
            waves.WaveCleared += OnWaveCleared;
            waves.EnemiesRemainingChanged += OnEnemiesChanged;
            Pickup.AnyCollected += OnPickupCollected;

            OnHealthChanged(player.Health.Normalized);
            OnAmmoChanged(player.Shooter.Ammo, player.Shooter.Reserve);
            OnKillsChanged(gm.Kills);
            waveText.text = "WAVE -";
            enemiesText.text = "";
            reloadText.gameObject.SetActive(false);
            centerMessage.gameObject.SetActive(false);
            hitMarker.gameObject.SetActive(false);
            OnStateChanged(gm.State);
        }

        private void OnDestroy()
        {
            if (gm != null)
            {
                gm.StateChanged -= OnStateChanged;
                gm.KillsChanged -= OnKillsChanged;
            }
            Pickup.AnyCollected -= OnPickupCollected;
        }

        private void Update()
        {
            if (InputHelper.PausePressed()) gm.TogglePause();

            if (InputHelper.ConfirmPressed())
            {
                if (gm.State == GameState.Menu) OnPlayButton();
                else if (gm.State == GameState.GameOver || gm.State == GameState.Victory) OnRestartButton();
            }

            // Hit marker and red damage flash fade out on their own.
            if (hitMarker.gameObject.activeSelf && Time.unscaledTime > hitMarkerUntil)
                hitMarker.gameObject.SetActive(false);

            damageAlpha = Mathf.MoveTowards(damageAlpha, 0f, Time.unscaledDeltaTime * 1.5f);
            Color c = damageFlash.color;
            c.a = damageAlpha;
            damageFlash.color = c;
        }

        // ---------- Buttons (assigned in the Inspector) ----------

        public void OnPlayButton()
        {
            Deselect();
            gm.StartGame();
        }

        public void OnResumeButton()
        {
            Deselect();
            gm.ResumeGame();
        }

        public void OnRestartButton()
        {
            Deselect();
            gm.RestartGame();
        }

        // ---------- Event handlers ----------

        private void OnStateChanged(GameState state)
        {
            startPanel.SetActive(state == GameState.Menu);
            hudPanel.SetActive(state == GameState.Playing || state == GameState.Paused);
            pausePanel.SetActive(state == GameState.Paused);

            if (state == GameState.Menu)
                bestText.text = gm.BestKills > 0 ? $"BEST: {gm.BestKills} KILLS" : "";

            if (state == GameState.GameOver || state == GameState.Victory)
                StartCoroutine(ShowResultAfterDelay(state == GameState.Victory));
            else
                resultPanel.SetActive(false);
        }

        private IEnumerator ShowResultAfterDelay(bool victory)
        {
            yield return new WaitForSecondsRealtime(victory ? 0.5f : 1.5f);
            hudPanel.SetActive(false);
            resultTitle.text = victory ? "VICTORY" : "YOU DIED";
            resultTitle.color = victory ? new Color(1f, 0.82f, 0.3f) : new Color(1f, 0.3f, 0.25f);

            int minutes = Mathf.FloorToInt(gm.TimeSurvived / 60f);
            int seconds = Mathf.FloorToInt(gm.TimeSurvived % 60f);
            resultStats.text =
                $"WAVE REACHED   {Mathf.Max(1, waves.CurrentWave)} / {waves.TotalWaves}\n" +
                $"KILLS   {gm.Kills}\n" +
                $"ACCURACY   {gm.Accuracy:0}%\n" +
                $"TIME   {minutes}:{seconds:00}";
            newBestLabel.SetActive(gm.IsNewBest);
            resultPanel.SetActive(true);
        }

        private void OnHealthChanged(float normalized)
        {
            healthFill.fillAmount = normalized;
            healthFill.color = Color.Lerp(new Color(0.9f, 0.2f, 0.2f), new Color(0.35f, 0.9f, 0.4f), normalized);
            healthText.text = Mathf.CeilToInt(player.Health.Current).ToString();
        }

        private void OnPlayerDamaged(float amount, Vector3 point, GameObject attacker)
        {
            damageAlpha = Mathf.Min(0.55f, damageAlpha + 0.25f);
        }

        private void OnAmmoChanged(int ammo, int reserve)
        {
            ammoText.text = ammo.ToString();
            ammoText.color = ammo <= player.Shooter.MagazineSize / 5 ? new Color(1f, 0.4f, 0.3f) : Color.white;
            reserveText.text = "/ " + reserve;
        }

        private void OnReloadStarted() => reloadText.gameObject.SetActive(true);

        private void OnReloadFinished() => reloadText.gameObject.SetActive(false);

        private void OnHitEnemy(HitResult result)
        {
            foreach (Image line in hitMarkerLines) line.color = result.Killed ? killColor : hitColor;
            hitMarker.localScale = Vector3.one * (result.Killed ? 1.4f : result.Headshot ? 1.2f : 1f);
            hitMarker.gameObject.SetActive(true);
            hitMarkerUntil = Time.unscaledTime + (result.Killed ? 0.3f : 0.12f);
            if (result.Killed && result.Headshot) ShowMessage("HEADSHOT", 0.8f, 46);
        }

        private void OnKillsChanged(int kills) => killsText.text = $"KILLS  {kills}";

        private void OnWaveStarted(int wave, int total)
        {
            waveText.text = $"WAVE {wave} / {total}";
            ShowMessage(wave == total ? $"FINAL WAVE" : $"WAVE {wave}", 2f, 90);
        }

        private void OnWaveCleared(int wave)
        {
            if (wave < waves.TotalWaves) ShowMessage("WAVE CLEARED", 2f, 70);
        }

        private void OnEnemiesChanged(int remaining) => enemiesText.text = $"ENEMIES LEFT  {remaining}";

        private void OnPickupCollected(Pickup pickup)
        {
            ShowMessage(pickup.Type == Pickup.PickupType.Health ? $"+{pickup.Amount} HEALTH" : $"+{pickup.Amount} AMMO", 1f, 40);
        }

        // ---------- Helpers ----------

        private void ShowMessage(string text, float duration, float size)
        {
            if (messageRoutine != null) StopCoroutine(messageRoutine);
            messageRoutine = StartCoroutine(MessageRoutine(text, duration, size));
        }

        private IEnumerator MessageRoutine(string text, float duration, float size)
        {
            centerMessage.text = text;
            centerMessage.fontSize = size;
            centerMessage.gameObject.SetActive(true);
            centerMessage.alpha = 1f;
            yield return new WaitForSeconds(duration);
            for (float t = 0f; t < 1f; t += Time.deltaTime * 3f)
            {
                centerMessage.alpha = 1f - t;
                yield return null;
            }
            centerMessage.gameObject.SetActive(false);
            messageRoutine = null;
        }

        private static void Deselect()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
