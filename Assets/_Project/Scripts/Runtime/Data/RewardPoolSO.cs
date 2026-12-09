using System;
using UnityEngine;

namespace GoblinRevenge.Data
{
    /// <summary>
    /// Bể phần thưởng cho Menu thưởng (chọn 1 trong 6: 3 Stone + 3 Card).
    /// Tạo/cập nhật tự động bằng menu "Goblin Revenge/UI/Setup Start Menu + Board UI".
    /// </summary>
    [CreateAssetMenu(fileName = "SO_RewardPool", menuName = "Goblin Revenge/Data/Reward Pool")]
    public class RewardPoolSO : ScriptableObject
    {
        [Header("Bể vật phẩm")]
        public StoneDataSO[] Stones = Array.Empty<StoneDataSO>();
        public CardDataSO[] Cards = Array.Empty<CardDataSO>();

        [Header("Số lựa chọn mỗi lần thưởng")]
        [Min(0)] public int StoneChoices = 3;
        [Min(0)] public int CardChoices = 3;

        [Header("Luật")]
        [Tooltip("Cho Card mở rộng (Nhặt vàng, Hoán đổi...) xuất hiện trong Menu thưởng.")]
        public bool IncludeExtendedCards;
        [Tooltip("Không đưa Stone đã đạt Lv3 vào lựa chọn (tránh chọn phải món không có tác dụng).")]
        public bool ExcludeMaxedStones = true;

        private void OnValidate()
        {
            StoneChoices = Mathf.Max(0, StoneChoices);
            CardChoices = Mathf.Max(0, CardChoices);
        }
    }
}
