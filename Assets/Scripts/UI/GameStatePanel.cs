using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Steam111
{
    public enum PanelMode { Pause, Victory, GameOver }

    [RequireComponent(typeof(CanvasGroup))]
    public class GameStatePanel : MonoBehaviour
    {
        public static GameStatePanel Instance { get; private set; }

        [Header("Refs")]
        [SerializeField] private TMP_Text titleLabel;

        [Header("Buttons (left to right)")]
        [SerializeField] private Button button1;
        [SerializeField] private TMP_Text button1Label;
        [SerializeField] private Button button2;
        [SerializeField] private TMP_Text button2Label;
        [SerializeField] private Button button3;
        [SerializeField] private TMP_Text button3Label;

        [Header("Title Colors")]
        [SerializeField] private Color pauseColor = new(0.784f, 0.831f, 0.878f);
        [SerializeField] private Color victoryColor = new(0.910f, 0.773f, 0.278f);
        [SerializeField] private Color gameOverColor = new(0.784f, 0.290f, 0.290f);

        [Header("Audio")]
        [SerializeField] private MusicManager music;
        [SerializeField] private AudioClip buttonClickClip;
        [SerializeField, Range(0f, 1f)] private float buttonClickVolume = 1f;
        [SerializeField, Range(0f, 0.3f)] private float buttonClickPitchJitter = 0.05f;

        private CanvasGroup canvasGroup;

        public PanelMode? CurrentMode { get; private set; }
        public bool IsPaused => CurrentMode == PanelMode.Pause;
        public bool IsBlocking => CurrentMode == PanelMode.Victory || CurrentMode == PanelMode.GameOver;

        private void Awake()
        {
            Instance = this;
            canvasGroup = GetComponent<CanvasGroup>();
            SetVisible(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // PlayerController.OnPause 에서 호출
        public void TogglePause()
        {
            if (CurrentMode == PanelMode.Pause) Hide();
            else if (!CurrentMode.HasValue) Show(PanelMode.Pause);
            // Victory/GameOver 중이면 무시
        }

        public void Show(PanelMode mode)
        {
            if (mode == PanelMode.Pause && IsBlocking) return;

            if (CurrentMode == PanelMode.Pause && mode != PanelMode.Pause) SetPaused(false);

            CurrentMode = mode;
            ConfigureFor(mode);
            SetVisible(true);

            if (mode == PanelMode.Pause) SetPaused(true);
        }

        public void Hide()
        {
            if (CurrentMode == PanelMode.Pause) SetPaused(false);
            SetVisible(false);
            CurrentMode = null;
        }

        // alpha만으로는 클릭은 통과되므로 raycast/interactable 같이 토글
        private void SetVisible(bool visible)
        {
            canvasGroup.alpha = visible ? 1f : 0f;
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible;
        }

        private void ConfigureFor(PanelMode mode)
        {
            ClearListeners();

            switch (mode)
            {
                case PanelMode.Pause:
                    titleLabel.text = "Paused";
                    titleLabel.color = pauseColor;
                    AssignButton(button1, button1Label, "Resume", Hide);
                    AssignButton(button2, button2Label, "Restart", Restart);
                    AssignButton(button3, button3Label, "Quit", Quit);
                    break;

                case PanelMode.Victory:
                    titleLabel.text = "Victory";
                    titleLabel.color = victoryColor;
                    AssignButton(button1, button1Label, "Restart", Restart);
                    AssignButton(button2, button2Label, "Quit", Quit);
                    button3.gameObject.SetActive(false);
                    break;

                case PanelMode.GameOver:
                    titleLabel.text = "Game Over";
                    titleLabel.color = gameOverColor;
                    AssignButton(button1, button1Label, "Restart", Restart);
                    AssignButton(button2, button2Label, "Quit", Quit);
                    button3.gameObject.SetActive(false);
                    break;
            }
        }

        private void AssignButton(Button btn, TMP_Text label, string text, UnityAction action)
        {
            btn.gameObject.SetActive(true);
            label.text = text;
            btn.onClick.AddListener(() =>
            {
                Sfx.Play(buttonClickClip, buttonClickVolume, buttonClickPitchJitter);
                action();
            });
        }

        private void ClearListeners()
        {
            button1.onClick.RemoveAllListeners();
            button2.onClick.RemoveAllListeners();
            button3.onClick.RemoveAllListeners();
        }

        private void SetPaused(bool paused)
        {
            Time.timeScale = paused ? 0f : 1f;
            if (music != null) music.SetPaused(paused);
        }

        private void Restart()
        {
            Time.timeScale = 1f;
            // GameOver 면 죽은 wave 부터 재시작, Pause/Victory 는 wave 1 부터
            if (CurrentMode == PanelMode.GameOver)
            {
                WaveManager wm = FindAnyObjectByType<WaveManager>();
                WaveManager.restartFromWave = wm != null ? wm.CurrentWaveIndex : 0;
            }
            else
            {
                WaveManager.restartFromWave = 0;
            }
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}