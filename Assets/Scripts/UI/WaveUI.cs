using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Steam111
{
    // WaveManager 이벤트를 구독해 화면 텍스트와 Victory 패널 갱신
    public class WaveUI : MonoBehaviour
    {
        [SerializeField] private WaveManager manager;

        [Header("HUD")]
        [SerializeField] private TMP_Text waveLabel;
        [SerializeField] private TMP_Text enemyCountLabel;

        [Header("Intermission Flash")]
        [SerializeField] private TMP_Text intermissionLabel;
        [SerializeField] private float fadeIn = 0.4f;
        [SerializeField] private float hold = 1.4f;
        [SerializeField] private float fadeOut = 0.5f;

        [Header("Victory")]
        [SerializeField] private GameObject victoryPanel;
        [SerializeField] private Button restartButton;

        [Header("Game Over")]
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private Button gameOverRestartButton;

        private Coroutine intermissionRoutine;

        private void Awake()
        {
            if (victoryPanel != null) victoryPanel.SetActive(false);
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
            SetAlpha(intermissionLabel, 0f);
        }

        private void OnEnable()
        {
            if (manager != null)
            {
                manager.OnWaveStart += HandleWaveStart;
                manager.OnAliveCountChanged += HandleCountChanged;
                manager.OnVictory += HandleVictory;
            }

            if (playerHealth != null) playerHealth.OnDied += HandleGameOver;

            if (restartButton != null) restartButton.onClick.AddListener(Restart);
            if (gameOverRestartButton != null) gameOverRestartButton.onClick.AddListener(Restart);
        }

        private void OnDisable()
        {
            if (manager != null)
            {
                manager.OnWaveStart -= HandleWaveStart;
                manager.OnAliveCountChanged -= HandleCountChanged;
                manager.OnVictory -= HandleVictory;
            }

            if (playerHealth != null) playerHealth.OnDied -= HandleGameOver;

            if (restartButton != null) restartButton.onClick.RemoveListener(Restart);
            if (gameOverRestartButton != null) gameOverRestartButton.onClick.RemoveListener(Restart);
        }

        private void HandleWaveStart(int idx, string label, bool hideEnemyCount)
        {
            if (waveLabel != null) waveLabel.text = $"Wave {idx + 1} / {manager.TotalWaves}";
            if (enemyCountLabel != null) enemyCountLabel.gameObject.SetActive(!hideEnemyCount);
            if (intermissionRoutine != null) StopCoroutine(intermissionRoutine);
            intermissionRoutine = StartCoroutine(FlashIntermission(label));
        }

        private void HandleCountChanged(int aliveCount, int spawnedTotal, int waveTotal)
        {
            // remaining = 미스폰 + 살아있는 = waveTotal - 처치된
            if (enemyCountLabel != null)
            {
                int remaining = waveTotal - (spawnedTotal - aliveCount);
                enemyCountLabel.text = $"Enemies: {remaining} / {waveTotal}";
            }
        }

        private void HandleVictory()
        {
            if (victoryPanel != null) victoryPanel.SetActive(true);
        }

        private void HandleGameOver()
        {
            if (gameOverPanel != null) gameOverPanel.SetActive(true);
        }

        private void Restart()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private IEnumerator FlashIntermission(string label)
        {
            if (intermissionLabel == null) yield break;
            intermissionLabel.text = label;

            float t = 0f;
            while (t < fadeIn)
            {
                SetAlpha(intermissionLabel, Mathf.Lerp(0f, 1f, t / fadeIn));
                t += Time.deltaTime;
                yield return null;
            }

            SetAlpha(intermissionLabel, 1f);

            yield return new WaitForSeconds(hold);

            t = 0f;
            while (t < fadeOut)
            {
                SetAlpha(intermissionLabel, Mathf.Lerp(1f, 0f, t / fadeOut));
                t += Time.deltaTime;
                yield return null;
            }

            SetAlpha(intermissionLabel, 0f);
            intermissionRoutine = null;
        }

        private static void SetAlpha(TMP_Text text, float a)
        {
            if (text == null) return;
            Color c = text.color;
            c.a = a;
            text.color = c;
        }
    }
}