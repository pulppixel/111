using System.Collections;
using UnityEngine;

namespace Steam111
{
    // wave 마무리 시 극적 slow-mo, ease-in -> hold -> ease-out tweening
    public class ImpactPunch : MonoBehaviour
    {
        public static ImpactPunch Instance { get; private set; }

        [SerializeField] private float slowMoScale = 0.15f;
        [SerializeField] private float fadeInDuration = 0.20f;
        [SerializeField] private float holdDuration = 0.50f;
        [SerializeField] private float fadeOutDuration = 0.55f;

        private Coroutine slowCo;

        public static void Punch()
        {
            if (Instance != null) Instance.Trigger(Instance.slowMoScale, Instance.fadeInDuration, Instance.holdDuration, Instance.fadeOutDuration);
        }

        // 보스 처치 등 강한 슬로우 호출용, 인스펙터 기본값을 인자로 덮어씀
        public static void Punch(float scale, float fadeIn, float hold, float fadeOut)
        {
            if (Instance != null) Instance.Trigger(scale, fadeIn, hold, fadeOut);
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Trigger(float scale, float fadeIn, float hold, float fadeOut)
        {
            if (slowCo != null) StopCoroutine(slowCo);
            slowCo = StartCoroutine(SlowMoRoutine(scale, fadeIn, hold, fadeOut));
        }

        // 진입/복귀 smoothstep tweening, 매 frame 직접 셋해 HitStop 의 덮어쓰기 무력화
        private IEnumerator SlowMoRoutine(float scale, float fadeIn, float hold, float fadeOut)
        {
            float t = 0f;
            while (t < fadeIn)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / fadeIn);
                Time.timeScale = Mathf.Lerp(1f, scale, Smoothstep(k));
                yield return null;
            }
            Time.timeScale = scale;

            t = 0f;
            while (t < hold)
            {
                Time.timeScale = scale;
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            t = 0f;
            while (t < fadeOut)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / fadeOut);
                Time.timeScale = Mathf.Lerp(scale, 1f, Smoothstep(k));
                yield return null;
            }
            Time.timeScale = 1f;
        }

        // smoothstep, 0/1 끝에서 도함수 0 이라 가속/감속 부드러움
        private static float Smoothstep(float k)
        {
            return k * k * (3f - 2f * k);
        }
    }
}
