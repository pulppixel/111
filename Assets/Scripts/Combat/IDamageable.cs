namespace Steam111
{
    // 피격 가능 객체
    public interface IDamageable
    {
        // 적용됐으면 true (사망/무적 등으로 무시되면 false)
        bool TakeDamage(int damage);
    }
}
