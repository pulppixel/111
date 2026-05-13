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
            if (Instance != null) Instance.Trigger();
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Trigger()
        {
            if (slowCo != null) StopCoroutine(slowCo);
            slowCo = StartCoroutine(SlowMoRoutine());
        }

        // 진입/복귀 smoothstep tweening, 매 frame 직접 셋해 HitStop 의 덮어쓰기 무력화
        private IEnumerator SlowMoRoutine()
        {
            float t = 0f;
            while (t < fadeInDuration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / fadeInDuration);
                Time.timeScale = Mathf.Lerp(1f, slowMoScale, Smoothstep(k));
                yield return null;
            }
            Time.timeScale = slowMoScale;

            t = 0f;
            while (t < holdDuration)
            {
                Time.timeScale = slowMoScale;
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            t = 0f;
            while (t < fadeOutDuration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / fadeOutDuration);
                Time.timeScale = Mathf.Lerp(slowMoScale, 1f, Smoothstep(k));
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
