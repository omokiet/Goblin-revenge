namespace GoblinRevenge.Combat
{
    /// <summary>Đọc máu hiện tại / tối đa của 1 đối tượng (dùng cho thanh máu trên đầu quái).</summary>
    public interface IHealthReadable
    {
        float CurrentHp { get; }
        float MaxHp { get; }
        bool IsAlive { get; }
    }
}
