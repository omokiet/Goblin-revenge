using System.Collections.Generic;
using GoblinRevenge.Board;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using GoblinRevenge.UI;
using NUnit.Framework;
using UnityEngine;

namespace GoblinRevenge.Tests.EditMode
{
    /// <summary>Vàng (Shop mua đồ / đổi hàng) và hồi máu (ô 11/21, sự kiện Bàn thờ) của run.</summary>
    public class BoardRunStateEconomyTests
    {
        private readonly List<Object> createdObjects = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            BoardRunState.EndRun();
        }

        [TearDown]
        public void TearDown()
        {
            BoardRunState.EndRun();
            for (int i = createdObjects.Count - 1; i >= 0; i--)
            {
                if (createdObjects[i] != null)
                {
                    Object.DestroyImmediate(createdObjects[i]);
                }
            }

            createdObjects.Clear();
        }

        [Test]
        public void SpendGold_TakesGoldOnlyWhenEnough()
        {
            BoardRunState.AddGold(20);

            Assert.IsTrue(BoardRunState.SpendGold(15));
            Assert.AreEqual(5, BoardRunState.Gold);

            Assert.IsFalse(BoardRunState.SpendGold(15), "Không đủ vàng thì không được mua.");
            Assert.AreEqual(5, BoardRunState.Gold, "Mua thất bại không được trừ vàng.");

            Assert.IsTrue(BoardRunState.SpendGold(5), "Đủ đúng số vàng vẫn mua được.");
            Assert.AreEqual(0, BoardRunState.Gold);
        }

        [Test]
        public void SpendGold_ZeroCost_IsFreeAndKeepsGold()
        {
            BoardRunState.AddGold(3);

            Assert.IsTrue(BoardRunState.SpendGold(0), "Đổi hàng miễn phí lần đầu.");
            Assert.AreEqual(3, BoardRunState.Gold);
        }

        [Test]
        public void AddGold_IgnoresNegativeAmounts()
        {
            BoardRunState.AddGold(10);
            BoardRunState.AddGold(-50);

            Assert.AreEqual(10, BoardRunState.Gold);
        }

        [Test]
        public void Heal_NeverGoesAboveMaxHp_AndReturnsAmountHealed()
        {
            BoardRunState.InitializePlayerStateIfNeeded(100f);
            BoardRunState.SavePlayerHp(40f, 100f);

            float healed = BoardRunState.Heal(999f);

            Assert.AreEqual(60f, healed, 0.0001f);
            Assert.AreEqual(100f, BoardRunState.PlayerCurrentHp, 0.0001f);
            Assert.AreEqual(0f, BoardRunState.Heal(10f), 0.0001f, "Máu đầy thì không hồi thêm.");
        }

        [Test]
        public void Heal_WithoutActiveRunState_DoesNothing()
        {
            Assert.AreEqual(0f, BoardRunState.Heal(50f), 0.0001f);
            Assert.IsFalse(BoardRunState.HasPlayerState);
        }

        [Test]
        public void ShopMenu_RerollFreeFirstThenPaid_BuysItemsAndBlocksMaxedOrDuplicateSlot()
        {
            StoneDataSO fire = ScriptableObject.CreateInstance<StoneDataSO>();
            fire.StoneId = "fire";
            fire.DisplayName = "Fire";
            fire.Type = StoneType.Fire;
            fire.Levels = new[] { new StoneLevelStats(), new StoneLevelStats(), new StoneLevelStats() };
            createdObjects.Add(fire);

            CardDataSO card = ScriptableObject.CreateInstance<CardDataSO>();
            card.CardId = "c_test";
            card.DisplayName = "Test Card";
            createdObjects.Add(card);

            RewardPoolSO pool = ScriptableObject.CreateInstance<RewardPoolSO>();
            pool.Stones = new[] { fire };
            pool.Cards = new[] { card };
            createdObjects.Add(pool);

            BoardTileDataSO shopTile = ScriptableObject.CreateInstance<BoardTileDataSO>();
            shopTile.Type = BoardTileType.HealAndShop;
            shopTile.ShopItemCount = 2;
            shopTile.ShopItemPrice = 15;
            shopTile.FirstRerollFree = true;
            shopTile.RerollCost = 2;
            createdObjects.Add(shopTile);

            var shopGo = new GameObject("ShopMenu_Test");
            createdObjects.Add(shopGo);
            ShopMenu shop = shopGo.AddComponent<ShopMenu>();

            BoardRunState.AddGold(17);
            shop.ConfigureStock(shopTile, poolOverride: pool);

            Assert.AreEqual(15, shop.ItemPrice);
            Assert.AreEqual(0, shop.CurrentRerollCost);
            Assert.AreEqual(2, shop.CurrentOffer.Count);

            // Lần reroll đầu miễn phí, sau đó tốn 2 vàng.
            Assert.IsTrue(shop.TryReroll(pool));
            Assert.AreEqual(17, BoardRunState.Gold);
            Assert.AreEqual(2, shop.CurrentRerollCost);

            Assert.IsTrue(shop.TryReroll(pool));
            Assert.AreEqual(15, BoardRunState.Gold);

            // Mua Stone (15 vàng) thành công, slot chuyển sang đã mua và không mua lại được.
            Assert.IsTrue(shop.TryBuy(0));
            Assert.AreEqual(0, BoardRunState.Gold);
            Assert.AreEqual(1, BoardRunState.Inventory.GetStoneLevel(fire));
            Assert.IsTrue(shop.IsSlotSold(0));
            Assert.IsFalse(shop.TryBuy(0));

            // Thiếu vàng -> không reroll và không mua thêm được.
            Assert.IsFalse(shop.TryReroll(pool));
            Assert.IsFalse(shop.TryBuy(1));

            // Stone đã đạt Lv3 thì bị chặn mua dù đủ vàng.
            BoardRunState.AddGold(50);
            BoardRunState.Inventory.AddStone(fire);
            BoardRunState.Inventory.AddStone(fire);
            Assert.IsTrue(BoardRunState.Inventory.IsStoneMaxed(fire));
            Assert.IsTrue(shop.TryReroll(pool));
            Assert.IsFalse(shop.CanBuy(0, out _));
            Assert.IsFalse(shop.TryBuy(0));
        }

        [Test]
        public void EventRoom_EventsCanBeReusedAcrossEncounters()
        {
            List<string> initial = BoardController.GetAvailableEventIds();
            CollectionAssert.AreEquivalent(
                new[] { BoardController.EventTradeHpForItem, BoardController.EventTradeItemForHp },
                initial);

            BoardRunState.MarkEventUsed(BoardController.EventTradeHpForItem);
            List<string> afterUse = BoardController.GetAvailableEventIds();
            CollectionAssert.AreEquivalent(
                new[] { BoardController.EventTradeHpForItem, BoardController.EventTradeItemForHp },
                afterUse);

            BoardTileDataSO startTile = ScriptableObject.CreateInstance<BoardTileDataSO>();
            startTile.Type = BoardTileType.Start;
            BoardTileDataSO bossTile = ScriptableObject.CreateInstance<BoardTileDataSO>();
            bossTile.Type = BoardTileType.Boss;
            createdObjects.Add(startTile);
            createdObjects.Add(bossTile);
            BoardRunState.StartNewRun(new[] { startTile, bossTile }, seed: 1);
            Assert.AreEqual(2, BoardController.GetAvailableEventIds().Count);
        }
    }
}
