using System;
using System.Collections.Generic;
using GoblinRevenge.Data;

namespace GoblinRevenge.Core
{
    /// <summary>Một Stone người chơi đang sở hữu kèm cấp hiện tại (Lv1 → Lv3).</summary>
    [Serializable]
    public class OwnedStone
    {
        public StoneDataSO Data;
        public int Level;

        public OwnedStone(StoneDataSO data, int level)
        {
            Data = data;
            Level = level;
        }

        public bool IsMaxLevel => Level >= StoneDataSO.MaxLevel;
    }

    /// <summary>Một nhóm Card giống nhau trong túi đồ (để hiển thị "x2", "x3"...).</summary>
    public readonly struct CardStack
    {
        public readonly CardDataSO Card;
        public readonly int Count;

        public CardStack(CardDataSO card, int count)
        {
            Card = card;
            Count = count;
        }
    }

    /// <summary>
    /// Kho đồ trong 1 run: Stone (nhặt trùng thì lên cấp, tối đa Lv3), Card (không giới hạn),
    /// Trang bị 3 ô Mũ / Giáp / Găng (mỗi ô 1 món, nhặt món cùng ô thì thay thế).
    /// Logic thuần C#, không phụ thuộc scene — BoardRunState giữ 1 instance sống qua các lần chuyển cảnh.
    /// </summary>
    public class RunInventory
    {
        private readonly List<OwnedStone> stones = new List<OwnedStone>();
        private readonly List<CardDataSO> cards = new List<CardDataSO>();
        private readonly Dictionary<EquipmentSlot, EquipmentDataSO> equipment = new Dictionary<EquipmentSlot, EquipmentDataSO>();

        /// <summary>Bắn ra mỗi khi kho thay đổi (UI có thể dùng để làm mới).</summary>
        public event Action Changed;

        public IReadOnlyList<OwnedStone> Stones => stones;
        public IReadOnlyList<CardDataSO> Cards => cards;

        /// <summary>Thứ tự 3 ô trang bị hiển thị trong Túi đồ (Mũ, Giáp, Găng) – mỗi ô tối đa 1 món.</summary>
        public static readonly EquipmentSlot[] EquipmentSlots = { EquipmentSlot.Helmet, EquipmentSlot.Armor, EquipmentSlot.Gloves };

        public int StoneCount => stones.Count;
        public int CardCount => cards.Count;
        public int EquippedCount => equipment.Count;
        public bool IsEmpty => stones.Count == 0 && cards.Count == 0 && equipment.Count == 0;

        /// <summary>Tổng Max HP cộng thêm từ toàn bộ trang bị đang mặc.</summary>
        public int TotalBonusMaxHp
        {
            get
            {
                int total = 0;
                foreach (EquipmentDataSO item in equipment.Values)
                {
                    if (item != null)
                    {
                        total += item.BonusMaxHp;
                    }
                }

                return total;
            }
        }

        /// <summary>Tổng Phòng thủ (DEF) cộng thêm từ toàn bộ trang bị đang mặc.</summary>
        public int TotalBonusDefense
        {
            get
            {
                int total = 0;
                foreach (EquipmentDataSO item in equipment.Values)
                {
                    if (item != null)
                    {
                        total += item.BonusDefense;
                    }
                }

                return total;
            }
        }

        /// <summary>Tổng Tấn công (ATK) cộng thêm vào mỗi đòn đánh từ toàn bộ trang bị đang mặc.</summary>
        public int TotalBonusAttack
        {
            get
            {
                int total = 0;
                foreach (EquipmentDataSO item in equipment.Values)
                {
                    if (item != null)
                    {
                        total += item.BonusAttack;
                    }
                }

                return total;
            }
        }

        // ---------------------------------------------------------------- Stone

        /// <summary>Cấp hiện tại của Stone (0 = chưa có).</summary>
        public int GetStoneLevel(StoneDataSO stone)
        {
            OwnedStone owned = FindStone(stone);
            return owned != null ? owned.Level : 0;
        }

        public bool IsStoneMaxed(StoneDataSO stone)
        {
            return GetStoneLevel(stone) >= StoneDataSO.MaxLevel;
        }

        /// <summary>
        /// Thêm Stone: chưa có → Lv1, đã có → lên 1 cấp. Đã Lv3 thì không đổi.
        /// Trả về cấp sau khi thêm (0 nếu stone null).
        /// </summary>
        public int AddStone(StoneDataSO stone)
        {
            if (stone == null)
            {
                return 0;
            }

            OwnedStone owned = FindStone(stone);
            if (owned == null)
            {
                stones.Add(new OwnedStone(stone, 1));
                Changed?.Invoke();
                return 1;
            }

            if (owned.IsMaxLevel)
            {
                return owned.Level;
            }

            owned.Level++;
            Changed?.Invoke();
            return owned.Level;
        }

        /// <summary>Giảm 1 cấp Stone (luật mất Stone đã chốt: giảm cấp). Về 0 thì bỏ khỏi kho. Trả về cấp mới.</summary>
        public int DowngradeStone(StoneDataSO stone)
        {
            OwnedStone owned = FindStone(stone);
            if (owned == null)
            {
                return 0;
            }

            owned.Level--;
            if (owned.Level <= 0)
            {
                stones.Remove(owned);
            }

            Changed?.Invoke();
            return Math.Max(0, owned.Level);
        }

        // ---------------------------------------------------------------- Card

        public void AddCard(CardDataSO card)
        {
            if (card == null)
            {
                return;
            }

            cards.Add(card);
            Changed?.Invoke();
        }

        public bool RemoveCard(CardDataSO card)
        {
            bool removed = card != null && cards.Remove(card);
            if (removed)
            {
                Changed?.Invoke();
            }

            return removed;
        }

        public int CountCard(CardDataSO card)
        {
            int count = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] == card)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>Gom Card giống nhau thành từng nhóm, giữ thứ tự nhặt lần đầu.</summary>
        public List<CardStack> GetCardStacks()
        {
            var order = new List<CardDataSO>();
            var counts = new Dictionary<CardDataSO, int>();
            for (int i = 0; i < cards.Count; i++)
            {
                CardDataSO card = cards[i];
                if (counts.TryGetValue(card, out int n))
                {
                    counts[card] = n + 1;
                }
                else
                {
                    counts[card] = 1;
                    order.Add(card);
                }
            }

            var result = new List<CardStack>(order.Count);
            for (int i = 0; i < order.Count; i++)
            {
                result.Add(new CardStack(order[i], counts[order[i]]));
            }

            return result;
        }

        /// <summary>Vào ô Boss: mất toàn bộ Card chưa dùng.</summary>
        public void ClearCards()
        {
            if (cards.Count == 0)
            {
                return;
            }

            cards.Clear();
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- Equipment

        /// <summary>Món đang mặc ở ô <paramref name="slot"/> (null = trống).</summary>
        public EquipmentDataSO GetEquipment(EquipmentSlot slot)
        {
            return equipment.TryGetValue(slot, out EquipmentDataSO item) ? item : null;
        }

        /// <summary>Kiểm tra người chơi có đang mặc đúng món trang bị này hay không.</summary>
        public bool HasEquipment(EquipmentDataSO item)
        {
            return item != null && GetEquipment(item.Slot) == item;
        }

        /// <summary>Mặc trang bị vào đúng ô của nó; ô đã có đồ thì thay thế. Trả về món cũ ở ô đó (nếu có).</summary>
        public EquipmentDataSO Equip(EquipmentDataSO item)
        {
            if (item == null)
            {
                return null;
            }

            EquipmentDataSO previous = GetEquipment(item.Slot);
            equipment[item.Slot] = item;
            if (previous != item)
            {
                Changed?.Invoke();
            }

            return previous;
        }

        /// <summary>Tháo trang bị ở ô <paramref name="slot"/>, trả về món vừa tháo.</summary>
        public EquipmentDataSO Unequip(EquipmentSlot slot)
        {
            EquipmentDataSO previous = GetEquipment(slot);
            if (previous != null)
            {
                equipment.Remove(slot);
                Changed?.Invoke();
            }

            return previous;
        }

        // ---------------------------------------------------------------- Run

        public void Clear()
        {
            stones.Clear();
            cards.Clear();
            equipment.Clear();
            Changed?.Invoke();
        }

        private OwnedStone FindStone(StoneDataSO stone)
        {
            if (stone == null)
            {
                return null;
            }

            for (int i = 0; i < stones.Count; i++)
            {
                if (stones[i].Data == stone)
                {
                    return stones[i];
                }
            }

            return null;
        }
    }
}
