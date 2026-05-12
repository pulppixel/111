using UnityEngine;

namespace Steam111
{
    // 카메라 기준 x 상대 좌표로 sortingOrder, x 가 낮을수록 위로 렌더
    [RequireComponent(typeof(SpriteRenderer))]
    public class SortByX : MonoBehaviour
    {
        [SerializeField] private float multiplier2 = 10f;
        [SerializeField] private int offset = 0;

        private SpriteRenderer sr;
        private Transform camTr;

        private void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            camTr = Camera.main!.transform;
        }

        private void LateUpdate()
        {
            float relX = transform.position.x - camTr.position.x;
            sr.sortingOrder = offset - Mathf.RoundToInt(relX * multiplier2);
        }
    }
}