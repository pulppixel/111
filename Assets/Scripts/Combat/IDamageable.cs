using UnityEngine;

namespace Steam111
{
    // 피격 가능 객체
    public interface IDamageable
    {
        // 사망/무적 등으로 무시되면 false
        bool TakeDamage(int damage, Vector2 knockback);
    }
}
