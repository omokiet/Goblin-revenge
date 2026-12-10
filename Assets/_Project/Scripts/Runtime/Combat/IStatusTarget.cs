namespace GoblinRevenge.Combat
{
    /// <summary>
    /// Cho phép EnemyStatusController trừ máu từ hiệu ứng Stone (Lửa/Độc/Điện)
    /// mà không kích hoạt animation Hurt/Guard, và áp dụng làm chậm từ Băng.
    /// </summary>
    public interface IStatusTarget
    {
        float DefenseValue { get; }
        void ApplyStatusDamage(float damage, bool ignoreDefense);
        void SetSlowMultiplier(float multiplier);
    }
}
