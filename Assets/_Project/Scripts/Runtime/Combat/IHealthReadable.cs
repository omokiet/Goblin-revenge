namespace GoblinRevenge.Combat
{
    public interface IHealthReadable
    {
        float CurrentHp { get; }
        float MaxHp { get; }
        bool IsAlive { get; }
    }
}
