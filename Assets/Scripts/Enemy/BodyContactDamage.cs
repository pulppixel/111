using UnityEngine;

namespace Steam111
{
    // 자식 trigger collider에 붙여 닿은 IDamageable에 쿨다운 기반 데미지/넉백 적용
    [RequireComponent(typeof(Collider2D))]
    public class BodyContactDamage : MonoBehaviour
    {
        [SerializeField] private int damage = 5;
        [SerializeField] private float cooldown = 0.8f;
        // x는 자기로부터 멀어지는 방향으로 부호 결정, y는 그대로
        [SerializeField] private Vector2 knockback = new(6f, 4f);

        private float lastHitTime = -999f;

        private void Reset()
        {
            var c = GetComponent<Collider2D>();
            if (c != null) c.isTrigger = true;
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (Time.time < lastHitTime + cooldown) return;
            if (!TryFindDamageable(other, out var d)) return;

            int sign = other.transform.position.x >= transform.position.x ? 1 : -1;
            Vector2 kb = new Vector2(knockback.x * sign, knockback.y);
            if (d.TakeDamage(damage, kb))
            {
                lastHitTime = Time.time;
            }
        }

        private static bool TryFindDamageable(Collider2D c, out IDamageable d)
        {
            if (c.TryGetComponent(out d)) return true;
            var rb = c.attachedRigidbody;
            return rb != null && rb.TryGetComponent(out d);
        }
    }
}