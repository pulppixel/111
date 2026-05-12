using UnityEngine;

namespace Steam111
{
    // transform.position.y가 낮을수록 sortingOrder 큼, 카메라 쪽에 가까운 발이 위로 렌더
    [RequireComponent(typeof(SpriteRenderer))]
    public class SortByY : MonoBehaviour
    {
        [SerializeField] private float multiplier = 100f;
        [SerializeField] private int offset = 0;

        private SpriteRenderer sr;

        private void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
        }

        private void LateUpdate()
        {
            sr.sortingOrder = offset - Mathf.RoundToInt(transform.position.y * multiplier);
        }
    }
}