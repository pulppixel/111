using UnityEngine;

namespace Steam111
{
    // facing 방향 박스로 OverlapBox, 맞은 IDamageable 모두에 데미지 1회 적용
    public static class Hitbox
    {
        public static int Strike(Transform attacker, int facing, Vector2 localOffset, Vector2 size, int damage, LayerMask hitMask)
        {
            Vector2 center = (Vector2)attacker.position + new Vector2(localOffset.x * facing, localOffset.y);
            Collider2D[] hits = Physics2D.OverlapBoxAll(center, size, 0f, hitMask);
            int count = 0;
            foreach (var c in hits)
            {
                if (c.TryGetComponent<IDamageable>(out var d) && d.TakeDamage(damage))
                {
                    count++;
                }
            }

            return count;
        }
    }
}