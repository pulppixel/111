using UnityEngine;

namespace Steam111
{
    // 같은 layer 의 가까운 적들로부터 멀어지는 boid-style velocity 제공, AI 가 본인 이동에 합산
    public class EnemySeparation : MonoBehaviour
    {
        [SerializeField] private float radius = 1.2f;
        // 정확히 겹쳤을 때 최대 회피 속도 (u/s), 거리 비례 선형 감쇠
        [SerializeField] private float strength = 2.5f;
        [SerializeField] private LayerMask enemyMask;

        private static readonly Collider2D[] buffer = new Collider2D[8];
        private ContactFilter2D filter;
        private bool filterReady;

        public Vector2 Velocity { get; private set; }

        private void FixedUpdate()
        {
            if (!filterReady)
            {
                filter.useTriggers = false;
                filter.SetLayerMask(enemyMask);
                filter.useLayerMask = true;
                filterReady = true;
            }

            int count = Physics2D.OverlapCircle(transform.position, radius, filter, buffer);
            Vector2 sum = Vector2.zero;
            int neighbors = 0;
            for (int i = 0; i < count; i++)
            {
                Rigidbody2D other = buffer[i].attachedRigidbody;
                if (other == null || other.gameObject == gameObject) continue;
                if (!other.TryGetComponent<EnemySeparation>(out _)) continue;

                Vector2 delta = (Vector2)transform.position - other.position;
                float dist = delta.magnitude;
                if (dist < 0.001f)
                {
                    // 동시 스폰으로 정확히 겹친 경우 좌우 임의 분리
                    delta = new Vector2(Random.value > 0.5f ? 1f : -1f, 0f);
                    dist = 0.01f;
                }

                float weight = 1f - Mathf.Clamp01(dist / radius);
                sum += delta / dist * weight;
                neighbors++;
            }

            Velocity = neighbors > 0 ? sum * strength : Vector2.zero;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
#endif
    }
}
