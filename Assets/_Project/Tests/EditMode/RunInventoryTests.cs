using System.Collections.Generic;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using NUnit.Framework;
using UnityEngine;

namespace GoblinRevenge.Tests.EditMode
{
    public class RunInventoryTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in created)
            {
                Object.DestroyImmediate(o);
            }

            created.Clear();
        }

        private StoneDataSO MakeStone(string id)
        {
            StoneDataSO stone = ScriptableObject.CreateInstance<StoneDataSO>();
            stone.StoneId = id;
            stone.DisplayName = id;
            created.Add(stone);
            return stone;
        }

        private CardDataSO MakeCard(string id, bool extended = false)
        {
            CardDataSO card = ScriptableObject.CreateInstance<CardDataSO>();
            card.CardId = id;
            card.DisplayName = id;
            card.IsExtendedCard = extended;
            created.Add(card);
            return card;
        }

        private RewardPoolSO MakePool(StoneDataSO[] stones, CardDataSO[] cards)
        {
            RewardPoolSO pool = ScriptableObject.CreateInstance<RewardPoolSO>();
            pool.Stones = stones;
            pool.Cards = cards;
            created.Add(pool);
            return pool;
        }

        [Test]
        public void AddStone_NewStartsAtLv1_DuplicateLevelsUp_CapsAtLv3()
        {
            var inventory = new RunInventory();
            StoneDataSO fire = MakeStone("fire");

            Assert.AreEqual(1, inventory.AddStone(fire));
            Assert.AreEqual(2, inventory.AddStone(fire));
            Assert.AreEqual(3, inventory.AddStone(fire));
            Assert.AreEqual(3, inventory.AddStone(fire), "Không vượt Lv3");
            Assert.AreEqual(1, inventory.StoneCount, "Nhặt trùng không tạo thêm ô Stone mới");
            Assert.IsTrue(inventory.IsStoneMaxed(fire));
        }

        [Test]
        public void DowngradeStone_RemovesAtZero()
        {
            var inventory = new RunInventory();
            StoneDataSO ice = MakeStone("ice");
            inventory.AddStone(ice);
            inventory.AddStone(ice);

            Assert.AreEqual(1, inventory.DowngradeStone(ice));
            Assert.AreEqual(0, inventory.DowngradeStone(ice));
            Assert.AreEqual(0, inventory.StoneCount);
        }

        [Test]
        public void Cards_AreUnlimited_AndStackForDisplay()
        {
            var inventory = new RunInventory();
            CardDataSO a = MakeCard("a");
            CardDataSO b = MakeCard("b");
            for (int i = 0; i < 10; i++)
            {
                inventory.AddCard(a);
            }

            inventory.AddCard(b);

            Assert.AreEqual(11, inventory.CardCount);
            List<CardStack> stacks = inventory.GetCardStacks();
            Assert.AreEqual(2, stacks.Count);
            Assert.AreEqual(a, stacks[0].Card);
            Assert.AreEqual(10, stacks[0].Count);
            Assert.AreEqual(1, stacks[1].Count);
        }

        private EquipmentDataSO MakeEquipment(EquipmentSlot slot)
        {
            EquipmentDataSO item = ScriptableObject.CreateInstance<EquipmentDataSO>();
            item.Slot = slot;
            created.Add(item);
            return item;
        }

        [Test]
        public void Equip_OneItemPerSlot_ReplacesSameSlotOnly()
        {
            var inventory = new RunInventory();
            EquipmentDataSO helmet = MakeEquipment(EquipmentSlot.Helmet);
            EquipmentDataSO armor = MakeEquipment(EquipmentSlot.Armor);
            EquipmentDataSO gloves = MakeEquipment(EquipmentSlot.Gloves);
            EquipmentDataSO helmet2 = MakeEquipment(EquipmentSlot.Helmet);

            Assert.IsNull(inventory.Equip(helmet));
            Assert.IsNull(inventory.Equip(armor));
            Assert.IsNull(inventory.Equip(gloves));
            Assert.AreEqual(3, inventory.EquippedCount);

            Assert.AreEqual(helmet, inventory.Equip(helmet2), "Cùng ô Mũ thì thay thế món cũ");
            Assert.AreEqual(3, inventory.EquippedCount);
            Assert.AreEqual(helmet2, inventory.GetEquipment(EquipmentSlot.Helmet));
            Assert.AreEqual(armor, inventory.GetEquipment(EquipmentSlot.Armor));

            Assert.AreEqual(gloves, inventory.Unequip(EquipmentSlot.Gloves));
            Assert.IsNull(inventory.GetEquipment(EquipmentSlot.Gloves));
        }

        [Test]
        public void Clear_EmptiesEverything()
        {
            var inventory = new RunInventory();
            inventory.AddStone(MakeStone("s"));
            inventory.AddCard(MakeCard("c"));
            inventory.Equip(MakeEquipment(EquipmentSlot.Armor));
            inventory.Clear();
            Assert.IsTrue(inventory.IsEmpty);
        }

        [Test]
        public void Roll_AlwaysOffersThreeDistinctStonesAndThreeDistinctCards()
        {
            StoneDataSO[] stones = { MakeStone("fire"), MakeStone("ice"), MakeStone("poison"), MakeStone("lightning") };
            CardDataSO[] cards = { MakeCard("1"), MakeCard("2"), MakeCard("3"), MakeCard("4"), MakeCard("5"), MakeCard("6") };
            RewardPoolSO pool = MakePool(stones, cards);
            var rng = new System.Random(123);

            for (int run = 0; run < 50; run++)
            {
                RewardOffer offer = RewardRoller.Roll(pool, new RunInventory(), rng);
                Assert.AreEqual(3, offer.Stones.Count);
                Assert.AreEqual(3, offer.Cards.Count);
                CollectionAssert.AllItemsAreUnique(offer.Stones);
                CollectionAssert.AllItemsAreUnique(offer.Cards);
            }
        }

        [Test]
        public void Roll_SkipsMaxedStones_AndExtendedCardsByDefault()
        {
            StoneDataSO fire = MakeStone("fire");
            StoneDataSO ice = MakeStone("ice");
            CardDataSO basic = MakeCard("basic");
            CardDataSO extended = MakeCard("extended", extended: true);
            RewardPoolSO pool = MakePool(new[] { fire, ice }, new[] { basic, extended });

            var inventory = new RunInventory();
            inventory.AddStone(fire);
            inventory.AddStone(fire);
            inventory.AddStone(fire);

            RewardOffer offer = RewardRoller.Roll(pool, inventory, new System.Random(1));
            CollectionAssert.AreEqual(new[] { ice }, offer.Stones);
            CollectionAssert.AreEqual(new[] { basic }, offer.Cards);

            pool.IncludeExtendedCards = true;
            offer = RewardRoller.Roll(pool, inventory, new System.Random(1));
            Assert.AreEqual(2, offer.Cards.Count);
        }

        [Test]
        public void Roll_EmptyOrMissingPool_ReturnsEmptyOffer()
        {
            Assert.IsTrue(RewardRoller.Roll(null, new RunInventory(), new System.Random(1)).IsEmpty);
            RewardPoolSO pool = MakePool(new StoneDataSO[0], new CardDataSO[0]);
            Assert.IsTrue(RewardRoller.Roll(pool, new RunInventory(), new System.Random(1)).IsEmpty);
        }
    }
}
