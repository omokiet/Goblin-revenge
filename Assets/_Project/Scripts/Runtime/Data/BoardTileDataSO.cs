using UnityEngine;

namespace GoblinRevenge.Data
{
    [CreateAssetMenu(fileName = "SO_Tile_New", menuName = "Goblin Revenge/Data/Board Tile Data")]
    public class BoardTileDataSO : ScriptableObject
    {
        [Header("Identity")]
        public BoardTileType Type;
        public string DisplayName;
        [TextArea(2, 4)]
        public string Description;
        public Sprite TileSprite;

        [Header("Board Rules")]
        public bool FixedByDefault;
        public bool TriggersOnPassThrough;
        public bool PersistAfterClear;

        [Header("Direct Effects & Economy")]
        [Min(0)] public int GoldReward;
        [Min(0)] public int HpPenalty;
        [Min(1)] public int MinHpAfterPenalty = 1;
        [Range(0f, 1f)] public float HealMaxHpPercent;
        [Min(0)] public int ShopItemCount;
        [Min(0)] public int ShopItemPrice;
        public bool FirstRerollFree;
        [Min(0)] public int RerollCost;

        public int ApplyHpPenalty(int currentHp)
        {
            if (HpPenalty <= 0)
            {
                return currentHp;
            }

            int floor = Mathf.Max(1, MinHpAfterPenalty);
            return Mathf.Max(floor, currentHp - HpPenalty);
        }

        private void OnValidate()
        {
            GoldReward = Mathf.Max(0, GoldReward);
            HpPenalty = Mathf.Max(0, HpPenalty);
            MinHpAfterPenalty = Mathf.Max(1, MinHpAfterPenalty);
            HealMaxHpPercent = Mathf.Clamp01(HealMaxHpPercent);
            ShopItemCount = Mathf.Max(0, ShopItemCount);
            ShopItemPrice = Mathf.Max(0, ShopItemPrice);
            RerollCost = Mathf.Max(0, RerollCost);
        }
    }
}
