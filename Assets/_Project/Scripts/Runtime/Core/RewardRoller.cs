using System;
using System.Collections.Generic;
using GoblinRevenge.Data;

namespace GoblinRevenge.Core
{
    /// <summary>Một lần mở Menu thưởng: tối đa 3 Stone + 3 Card, người chơi chọn đúng 1 món.</summary>
    public class RewardOffer
    {
        public readonly List<StoneDataSO> Stones = new List<StoneDataSO>();
        public readonly List<CardDataSO> Cards = new List<CardDataSO>();

        public int Count => Stones.Count + Cards.Count;
        public bool IsEmpty => Count == 0;
    }

    /// <summary>Bốc ngẫu nhiên phần thưởng (logic thuần, có Unit Test).</summary>
    public static class RewardRoller
    {
        public static RewardOffer Roll(RewardPoolSO pool, RunInventory inventory, Random rng)
        {
            return pool == null
                ? new RewardOffer()
                : Roll(pool, inventory, rng, pool.StoneChoices, pool.CardChoices);
        }

        /// <summary>Bốc với số lựa chọn tuỳ chỉnh (ví dụ sự kiện đổi máu: 2 Stone + 2 Card).</summary>
        public static RewardOffer Roll(RewardPoolSO pool, RunInventory inventory, Random rng, int stoneChoices, int cardChoices)
        {
            var offer = new RewardOffer();
            if (pool == null)
            {
                return offer;
            }

            rng ??= new Random();

            var stoneCandidates = new List<StoneDataSO>();
            if (pool.Stones != null)
            {
                foreach (StoneDataSO stone in pool.Stones)
                {
                    if (stone == null || stoneCandidates.Contains(stone))
                    {
                        continue;
                    }

                    if (pool.ExcludeMaxedStones && inventory != null && inventory.IsStoneMaxed(stone))
                    {
                        continue;
                    }

                    stoneCandidates.Add(stone);
                }
            }

            var cardCandidates = new List<CardDataSO>();
            if (pool.Cards != null)
            {
                foreach (CardDataSO card in pool.Cards)
                {
                    if (card == null || cardCandidates.Contains(card))
                    {
                        continue;
                    }

                    if (card.IsExtendedCard && !pool.IncludeExtendedCards)
                    {
                        continue;
                    }

                    cardCandidates.Add(card);
                }
            }

            offer.Stones.AddRange(PickDistinct(stoneCandidates, stoneChoices, rng));
            offer.Cards.AddRange(PickDistinct(cardCandidates, cardChoices, rng));
            return offer;
        }

        /// <summary>Chọn tối đa <paramref name="count"/> phần tử khác nhau (Fisher–Yates một phần).</summary>
        public static List<T> PickDistinct<T>(IList<T> source, int count, Random rng)
        {
            var pool = new List<T>(source);
            int take = Math.Min(Math.Max(0, count), pool.Count);
            for (int i = 0; i < take; i++)
            {
                int j = rng.Next(i, pool.Count);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            return pool.GetRange(0, take);
        }
    }
}
