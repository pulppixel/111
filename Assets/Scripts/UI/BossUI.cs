using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Steam111
{
    // 보스 체력바 + 페이즈 라벨, BossAI 의 인트로/페이즈 이벤트로 등장/전환
    // 보스는 WaveManager 가 instantiate 하므로 인스펙터 ref 못 박음, scene 검색 polling
    public class BossUI : MonoBehaviour
    {
        private BossAI bossAI;
        private EnemyHealth bossHealth;
        private bool bound;

        [Header("Panel")]
        // CanvasGroup 만으로 가시성 토글, SetActive 쓰면 BossUI 가 panel 자식일 때 자기 자신도 꺼져 polling 중단
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private float fadeInDuration = 0.5f;
        [SerializeField] private float fadeOutDuration = 1.0f;

        [Header("Fill")]
        [SerializeField] private Image fillImage;
        // 부드럽게 따라가는 속도, 1당 1초 길이
        [SerializeField] private float fillLerpSpeed = 1.5f;
        [SerializeField] private Color phase1Color = new(0.85f, 0.15f, 0.15f, 1f);
        [SerializeField] private Color phase2Color = new(0.55f, 0.05f, 0.45f, 1f);

        [Header("Labels")]
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private string nameText = "M1M1C-III";
        [SerializeField] private TMP_Text phaseLabel;
        [SerializeField] private string phase2Text = "PHASE 2";
        [SerializeField] private float phaseFlashHold = 0.8f;
        [SerializeField] private float phaseFlashFade = 0.4f;

        private float targetFill = 1f;

        private void Awake()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }

            if (phaseLabel != null) SetAlpha(phaseLabel, 0f);
            if (nameLabel != null) nameLabel.text = nameText;
            if (fillImage != null)
            {
                fillImage.fillAmount = 1f;
                fillImage.color = phase1Color;
            }
        }

        private void OnDisable()
        {
            if (bound) Unbind();
        }

        private void Update()
        {
            if (!bound) TryBind();

            if (fillImage != null)
            {
                fillImage.fillAmount = Mathf.MoveTowards(fillImage.fillAmount, targetFill, fillLerpSpeed * Time.deltaTime);
            }
        }

        private void TryBind()
        {
            BossAI ai = FindAnyObjectByType<BossAI>();
            if (ai == null) return;
            bossAI = ai;
            bossHealth = ai.GetComponent<EnemyHealth>();

            bossAI.OnIntroComplete += HandleIntroComplete;
            bossAI.OnPhase2Entered += HandlePhase2Entered;
            if (bossHealth != null)
            {
                bossHealth.OnHurtTaken += HandleHurtTaken;
                bossHealth.OnDied += HandleDied;
            }

            bound = true;
        }

        private void Unbind()
        {
            if (bossAI != null)
            {
                bossAI.OnIntroComplete -= HandleIntroComplete;
                bossAI.OnPhase2Entered -= HandlePhase2Entered;
            }

            if (bossHealth != null)
            {
                bossHealth.OnHurtTaken -= HandleHurtTaken;
                bossHealth.OnDied -= HandleDied;
            }

            bound = false;
        }

        private void HandleIntroComplete()
        {
            if (canvasGroup != null) canvasGroup.blocksRaycasts = true;
            targetFill = 1f;
            if (fillImage != null)
            {
                fillImage.fillAmount = 1f;
                fillImage.color = phase1Color;
            }

            StartCoroutine(FadeIn());
        }

        private void HandleHurtTaken()
        {
            if (bossHealth != null) targetFill = bossHealth.HpRatio;
        }

        private void HandlePhase2Entered()
        {
            if (fillImage != null) fillImage.color = phase2Color;
            StartCoroutine(FlashPhaseLabel());
        }

        private void HandleDied()
        {
            targetFill = 0f;
            StartCoroutine(FadeOut());
        }

        private IEnumerator FadeIn()
        {
            if (canvasGroup == null) yield break;
            float t = 0f;
            while (t < fadeInDuration)
            {
                t += Time.deltaTime;
                canvasGroup.alpha = Mathf.Clamp01(t / fadeInDuration);
                yield return null;
            }

            canvasGroup.alpha = 1f;
        }

        private IEnumerator FadeOut()
        {
            if (canvasGroup == null) yield break;
            float t = 0f;
            float start = canvasGroup.alpha;
            while (t < fadeOutDuration)
            {
                t += Time.deltaTime;
                canvasGroup.alpha = Mathf.Lerp(start, 0f, t / fadeOutDuration);
                yield return null;
            }

            canvasGroup.alpha = 0f;
            if (canvasGroup != null) canvasGroup.blocksRaycasts = false;
        }

        // PHASE 2 텍스트 펄스 1회, 슬로모션 cinematic 중에도 보이게 unscaled 시간
        private IEnumerator FlashPhaseLabel()
        {
            if (phaseLabel == null) yield break;
            phaseLabel.text = phase2Text;

            float t = 0f;
            while (t < phaseFlashFade)
            {
                t += Time.unscaledDeltaTime;
                SetAlpha(phaseLabel, Mathf.Clamp01(t / phaseFlashFade));
                yield return null;
            }

            SetAlpha(phaseLabel, 1f);
            yield return new WaitForSecondsRealtime(phaseFlashHold);
            t = 0f;
            while (t < phaseFlashFade)
            {
                t += Time.unscaledDeltaTime;
                SetAlpha(phaseLabel, 1f - Mathf.Clamp01(t / phaseFlashFade));
                yield return null;
            }

            SetAlpha(phaseLabel, 0f);
        }

        private static void SetAlpha(TMP_Text label, float a)
        {
            Color c = label.color;
            c.a = a;
            label.color = c;
        }
    }
}