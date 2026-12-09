namespace GoblinRevenge.Combat
{
    public interface IDamageable
    {
        void TakeDamage(float rawDamage, bool isHeavyAttack = false);
    }
}
