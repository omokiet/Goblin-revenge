using System;
using System.Collections.Generic;
using GoblinRevenge.Data;

namespace GoblinRevenge.Core
{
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

    public class RunInventory
    {
        private readonly List<OwnedStone> stones = new List<OwnedStone>();
        private readonly List<CardDataSO> cards = new List<CardDataSO>();
        private readonly Dictionary<EquipmentSlot, EquipmentDataSO> equipment = new Dictionary<EquipmentSlot, EquipmentDataSO>();

        public event Action Changed;

        public IReadOnlyList<OwnedStone> Stones => stones;
        public IReadOnlyList<CardDataSO> Cards => cards;

        public static readonly EquipmentSlot[] EquipmentSlots = { EquipmentSlot.Helmet, EquipmentSlot.Armor, EquipmentSlot.Gloves };

        public int StoneCount => stones.Count;
        public int CardCount => cards.Count;
        public int EquippedCount => equipment.Count;
        public bool IsEmpty => stones.Count == 0 && cards.Count == 0 && equipment.Count == 0;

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

        public int GetStoneLevel(StoneDataSO stone)
        {
            OwnedStone owned = FindStone(stone);
            return owned != null ? owned.Level : 0;
        }

        public bool IsStoneMaxed(StoneDataSO stone)
        {
            return GetStoneLevel(stone) >= StoneDataSO.MaxLevel;
        }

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

        public void ClearCards()
        {
            if (cards.Count == 0)
            {
                return;
            }

            cards.Clear();
            Changed?.Invoke();
        }

        public EquipmentDataSO GetEquipment(EquipmentSlot slot)
        {
            return equipment.TryGetValue(slot, out EquipmentDataSO item) ? item : null;
        }

        public bool HasEquipment(EquipmentDataSO item)
        {
            return item != null && GetEquipment(item.Slot) == item;
        }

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
