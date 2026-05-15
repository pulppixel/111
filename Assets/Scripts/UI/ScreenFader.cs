using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Steam111
{
    // 풀스크린 검은 오버레이 페이드 싱글톤, 보스전 맵 스왑 / 텔레포트 가리는 용도
    // HitStop / ImpactPunch / Sfx 와 동일하게 카메라에 상주, overlay Canvas 는 런타임 구성
    public class ScreenFader : MonoBehaviour
    {
        public static ScreenFader Instance { get; private set; }

        // FadeOut / FadeIn 에서 duration 생략 시 사용
        [SerializeField] private float defaultFadeDuration = 0.4f;
        // overlay Canvas sortingOrder, 모든 UI 위를 덮도록 크게
        [SerializeField] private int sortingOrder = 999;

        private CanvasGroup group;
        private Coroutine fadeRoutine;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildOverlay();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // 화면 전체를 덮는 검은 Image 를 자식 Canvas 로 생성, 초기 alpha 0
        private void BuildOverlay()
        {
            GameObject canvasGo = new GameObject("FadeCanvas");
            canvasGo.transform.SetParent(transform, false);

            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            group = canvasGo.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            GameObject imageGo = new GameObject("Black");
            imageGo.transform.SetParent(canvasGo.transform, false);
            Image image = imageGo.AddComponent<Image>();
            image.color = Color.black;

            RectTransform rt = image.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        // 검은 화면으로 페이드, Instance 없으면 호출측 영향 없이 no-op
        public static void FadeOut(float duration = -1f)
        {
            if (Instance != null) Instance.StartFade(1f, duration);
        }

        // 화면을 다시 드러내는 페이드
        public static void FadeIn(float duration = -1f)
        {
            if (Instance != null) Instance.StartFade(0f, duration);
        }

        private void StartFade(float target, float duration)
        {
            if (duration < 0f) duration = defaultFadeDuration;
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeRoutine(target, duration));
        }

        // ImpactPunch 슬로모션 중에도 실시간 진행되도록 unscaled time 사용
        private IEnumerator FadeRoutine(float target, float duration)
        {
            float start = group.alpha;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(start, target, t / duration);
                yield return null;
            }
            group.alpha = target;
            fadeRoutine = null;
        }
    }
}
