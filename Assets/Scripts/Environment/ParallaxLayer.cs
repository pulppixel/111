using UnityEngine;

namespace Steam111
{
    // 카메라 이동에 비례해 배경을 이동시켜 원근감 효과를 나타낸다.
    // CinemachineBrain 이후에 LateUpdate, 최신 카메라 위치 기준 배치
    [DefaultExecutionOrder(1000)]
    public class ParallaxLayer : MonoBehaviour
    {
        // 0 = 카메라 무시 (앞 배경처럼 빠르게), 1 = 카메라와 동일 이동 (스크린 고정)
        [SerializeField] private Vector2 parallaxFactor = new(0.5f, 0f);

        // 가로로 무한 반복 (SpriteRenderer Draw Mode = Tiled와 함께 사용)
        [SerializeField] private bool wrapHorizontally;

        private Transform cam;
        private Vector3 startCamPos;
        private Vector3 startPos;
        private float tileWidth;

        private void Start()
        {
            cam = Camera.main!.transform;
            startCamPos = cam.position;
            startPos = transform.position;

            if (wrapHorizontally)
            {
                SpriteRenderer sr = GetComponent<SpriteRenderer>();
                if (sr != null && sr.sprite != null)
                {
                    tileWidth = sr.sprite.rect.width / sr.sprite.pixelsPerUnit;
                }
            }
        }

        private void LateUpdate()
        {
            Vector3 delta = cam.position - startCamPos;
            Vector3 newPos = startPos + new Vector3(
                delta.x * parallaxFactor.x,
                delta.y * parallaxFactor.y,
                0f);

            if (wrapHorizontally && tileWidth > 0f)
            {
                // 카메라 X 기준 한 타일 폭 단위로 스냅, 항상 카메라 주변을 덮음
                float offset = newPos.x - cam.position.x;
                offset -= Mathf.Round(offset / tileWidth) * tileWidth;
                newPos.x = cam.position.x + offset;
            }

            transform.position = newPos;
        }
    }
}