namespace GoblinRevenge.Combat
{
    public interface IStatusTarget
    {
        float DefenseValue { get; }
        void ApplyStatusDamage(float damage, bool ignoreDefense);
        void SetSlowMultiplier(float multiplier);
    }
}
