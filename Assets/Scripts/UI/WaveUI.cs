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
        // 보스 wave 등 enemyCount 영구 숨김 플래그, HandleCountChanged 에서 참조
        private bool hideCount;

        private void Awake()
        {
            victoryPanel.SetActive(false);
            gameOverPanel.SetActive(false);
            SetAlpha(intermissionLabel, 0f);
        }

        private void OnEnable()
        {
            manager.OnWaveStart += HandleWaveStart;
            manager.OnAliveCountChanged += HandleCountChanged;
            manager.OnVictory += HandleVictory;
            playerHealth.OnDied += HandleGameOver;
            restartButton.onClick.AddListener(Restart);
            gameOverRestartButton.onClick.AddListener(Restart);
        }

        private void OnDisable()
        {
            manager.OnWaveStart -= HandleWaveStart;
            manager.OnAliveCountChanged -= HandleCountChanged;
            manager.OnVictory -= HandleVictory;
            playerHealth.OnDied -= HandleGameOver;
            restartButton.onClick.RemoveListener(Restart);
            gameOverRestartButton.onClick.RemoveListener(Restart);
        }

        private void HandleWaveStart(int idx, string label, bool hideEnemyCount)
        {
            hideCount = hideEnemyCount;
            waveLabel.text = $"Wave {idx + 1} / {manager.TotalWaves}";
            // intermission 라벨 뜨는 동안 HUD 숨김, 첫 스폰 때 다시 표시
            waveLabel.gameObject.SetActive(false);
            enemyCountLabel.gameObject.SetActive(false);
            if (intermissionRoutine != null) StopCoroutine(intermissionRoutine);
            intermissionRoutine = StartCoroutine(FlashIntermission(label));
        }

        private void HandleCountChanged(int aliveCount, int spawnedTotal, int waveTotal)
        {
            // 첫 스폰 시점에 HUD 노출, 보스 wave 는 hideCount 로 계속 숨김
            waveLabel.gameObject.SetActive(!hideCount);
            enemyCountLabel.gameObject.SetActive(!hideCount);
            // remaining = 미스폰 + 살아있는 = waveTotal - 처치된
            int remaining = waveTotal - (spawnedTotal - aliveCount);
            enemyCountLabel.text = $"Enemies Left: {remaining}";
        }

        private void HandleVictory()
        {
            victoryPanel.SetActive(true);
        }

        private void HandleGameOver()
        {
            gameOverPanel.SetActive(true);
        }

        private void Restart()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private IEnumerator FlashIntermission(string label)
        {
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
            Color c = text.color;
            c.a = a;
            text.color = c;
        }
    }
}