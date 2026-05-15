using System.Collections.Generic;
using UnityEngine;

namespace Steam111
{
    // facing 방향 박스로 OverlapBox, 맞은 IDamageable에 데미지/넉백 적용
    public static class Hitbox
    {
        // 재사용 버퍼, GC 회피용, 한 swing 당 최대 16타겟까지만 채움
        private static readonly Collider2D[] buffer = new Collider2D[16];

        // alreadyHit 넘기면 같은 스윙 내 중복 히트 차단 (null이면 매 호출 독립)
        // onHit 콜백은 적중한 collider 의 bounds.center 를 전달 (VFX spawn에 사용)
        public static int Strike(Transform attacker, int facing, Vector2 localOffset, Vector2 size,
            int damage, Vector2 knockback, LayerMask hitMask, HashSet<IDamageable> alreadyHit = null,
            System.Action<Vector2> onHit = null)
        {
            Vector2 center = (Vector2)attacker.position + new Vector2(localOffset.x * facing, localOffset.y);
            Vector2 kb = new Vector2(knockback.x * facing, knockback.y);
            ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(hitMask);
            int found = Physics2D.OverlapBox(center, size, 0f, filter, buffer);
            int applied = 0;
            for (int i = 0; i < found; i++)
            {
                if (!TryFindDamageable(buffer[i], out var d)) continue;
                if (alreadyHit != null && !alreadyHit.Add(d)) continue;
                if (d.TakeDamage(damage, kb))
                {
                    applied++;
                    onHit?.Invoke(buffer[i].bounds.center);
                }
            }

            return applied;
        }

        // trigger collider 자체 또는 attached Rigidbody2D 의 GO 에서 IDamageable 검색
        // 자식 hurtbox + 본체 양쪽 hookup
        public static bool TryFindDamageable(Collider2D c, out IDamageable d)
        {
            if (c.TryGetComponent(out d)) return true;
            var rb = c.attachedRigidbody;
            return rb != null && rb.TryGetComponent(out d);
        }
    }
}