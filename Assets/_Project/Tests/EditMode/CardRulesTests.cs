using System;
using System.Collections.Generic;
using System.Linq;
using GoblinRevenge.Board;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace GoblinRevenge.Tests.EditMode
{
    /// <summary>Test case TC-02 → TC-07: luật chọn ô và hiệu ứng của 6 Card cơ bản (+ Hoán đổi).</summary>
    public class CardRulesTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            BoardRunState.EndRun();
            foreach (Object obj in created)
            {
                Object.DestroyImmediate(obj);
            }

            created.Clear();
        }

        // TC-02
        [Test]
        public void LandingCard_MoveTo_GoesStraightToTarget_WithCornerStopOnTheWay()
        {
            BoardModel model = CreateBoard(startIndex: 7);
            CardDataSO raid = CreateCard(CardGroup.Landing, CardEffectType.MoveToTileType, 5, BoardTileType.MonsterRoom);
            model.SetTileForTest(11, Tile(BoardTileType.MonsterRoom));

            List<int> targets = CardRules.GetValidTargets(model, raid);
            CollectionAssert.Contains(targets, 11);

            BoardMove move = model.MoveTo(11);
            Assert.AreEqual(11, move.Landing);
            Assert.AreEqual(11, model.PawnIndex);
            CollectionAssert.AreEqual(new[] { 10 }, move.StopIndices, "Đi ngang Ô 11 phải được hỏi dừng lại");
        }

        // TC-03
        [Test]
        public void LandingCard_CannotTarget_RemovedOutOfRangeWrongTypeOrBoss()
        {
            BoardModel model = CreateBoard(startIndex: 25);
            CardDataSO raid = CreateCard(CardGroup.Landing, CardEffectType.MoveToTileType, 5, BoardTileType.MonsterRoom, BoardTileType.Boss);
            model.SetTileForTest(26, Tile(BoardTileType.MonsterRoom));
            model.SetTileForTest(27, Tile(BoardTileType.AddGold));
            model.SetTileForTest(28, Tile(BoardTileType.MonsterRoom));
            Assert.IsTrue(model.ClearTileAhead(28));

            List<int> targets = CardRules.GetValidTargets(model, raid);

            CollectionAssert.AreEqual(new[] { 26 }, targets, "Chỉ ô quái chưa xóa trong 5 bước, không bao giờ là Boss");
            Assert.IsFalse(CardRules.IsValidTarget(model, raid, 30), "Không Card nào nhắm ô Boss");
            Assert.IsFalse(CardRules.IsValidTarget(model, raid, 24), "Không nhắm ô phía sau");
        }

        // TC-04
        [Test]
        public void ChangeTileType_OnlyMutableTilesAhead_AndOptionsExcludeStartBossAndCurrent()
        {
            BoardModel model = CreateBoard(startIndex: 5);
            CardDataSO change = CreateCard(CardGroup.BoardTransform, CardEffectType.ChangeTileType, 8);

            List<int> targets = CardRules.GetValidTargets(model, change);
            CollectionAssert.DoesNotContain(targets, 10, "Ô 11 cố định");
            CollectionAssert.DoesNotContain(targets, 20, "Ô 21 cố định");
            CollectionAssert.DoesNotContain(targets, 30, "Boss cố định");
            CollectionAssert.DoesNotContain(targets, 5, "Ô đang đứng");
            CollectionAssert.Contains(targets, 6);
            CollectionAssert.Contains(targets, 13, "Ô trong phạm vi 8 bước phải chọn được");
            CollectionAssert.DoesNotContain(targets, 14, "Ô vượt quá 8 bước không được chọn");

            BoardTileDataSO current = model.GetTile(6);
            var catalog = new List<BoardTileDataSO>
            {
                Tile(BoardTileType.Start), Tile(BoardTileType.Boss), current, Tile(BoardTileType.AddGold), Tile(BoardTileType.AddGold),
                Tile(BoardTileType.MonsterRoom), Tile(BoardTileType.MinusHP), Tile(BoardTileType.MinusStoneOrCard)
            };
            List<BoardTileDataSO> options = CardRules.GetChangeOptions(catalog, current);
            Assert.IsTrue(options.All(o =>
                o.Type != BoardTileType.Start
                && o.Type != BoardTileType.Boss
                && o.Type != BoardTileType.MinusHP
                && o.Type != BoardTileType.MinusStoneOrCard
                && o.Type != current.Type));
            Assert.AreEqual(2, options.Count);
            Assert.AreEqual(options.Count, options.Select(o => o.Type).Distinct().Count(), "Mỗi loại ô chỉ hiện 1 lần");

            BoardTileDataSO newTile = Tile(BoardTileType.EventRoom);
            Assert.IsTrue(model.SetTile(6, newTile));
            Assert.AreSame(newTile, model.GetTile(6));
            Assert.IsFalse(model.SetTile(10, newTile), "Không đổi được ô góc 11");
            Assert.IsTrue(CardRules.TargetCount(change) == 1);
        }

        // TC-05
        [Test]
        public void ShuffleAhead_KeepsFixedRemovedAndBehindTiles_AndTileCounts()
        {
            BoardModel model = CreateBoard(startIndex: 3);
            Assert.IsTrue(model.ClearTileAhead(8));
            BoardTileDataSO[] before = model.Tiles.ToArray();

            model.ShuffleAhead(new Random(7));

            for (int i = 0; i <= 3; i++)
            {
                Assert.AreSame(before[i], model.GetTile(i), $"Ô {i + 1} phía sau không đổi");
            }

            Assert.AreSame(before[8], model.GetTile(8), "Ô đã xóa không bị xáo");
            Assert.AreSame(before[10], model.GetTile(10), "Ô 11 đứng yên");
            Assert.AreSame(before[20], model.GetTile(20), "Ô 21 đứng yên");
            Assert.AreSame(before[30], model.GetTile(30), "Boss đứng yên");
            CollectionAssert.AreEquivalent(before, model.Tiles.ToArray(), "Tổng số mỗi loại ô không đổi");
        }

        // TC-06
        [Test]
        public void ClearRoad_RemovesHpTileAhead_LandingThereDoesNothing()
        {
            BoardModel model = CreateBoard(startIndex: 2);
            model.SetTileForTest(4, Tile(BoardTileType.MinusHP));
            CardDataSO clear = CreateCard(CardGroup.BoardTransform, CardEffectType.RemoveTile, 5,
                BoardTileType.MinusHP, BoardTileType.MinusStoneOrCard);

            CollectionAssert.Contains(CardRules.GetValidTargets(model, clear), 4);
            Assert.IsTrue(model.ClearTileAhead(4));
            Assert.IsTrue(model.IsRemoved(4));
            CollectionAssert.DoesNotContain(CardRules.GetValidTargets(model, clear), 4);

            model.Move(2);
            Assert.IsTrue(model.IsRemoved(model.PawnIndex), "Đáp vào ô đã dọn: BoardController bỏ qua kích hoạt");
        }

        [Test]
        public void Swap_ExchangesTwoMutableTiles_NotFixedOnes()
        {
            BoardModel model = CreateBoard(startIndex: 0);
            BoardTileDataSO a = model.GetTile(3);
            BoardTileDataSO b = model.GetTile(14);
            CardDataSO swap = CreateCard(CardGroup.BoardTransform, CardEffectType.SwapTiles, 0);

            Assert.AreEqual(2, CardRules.TargetCount(swap));
            CollectionAssert.DoesNotContain(CardRules.GetValidTargets(model, swap, excludeIndex: 3), 3);
            Assert.IsTrue(model.SwapTiles(3, 14));
            Assert.AreSame(b, model.GetTile(3));
            Assert.AreSame(a, model.GetTile(14));
            Assert.IsFalse(model.SwapTiles(3, 10), "Không hoán đổi với ô góc");
        }

        // TC-07
        [Test]
        public void EnteringBoss_ClearsUnusedCards()
        {
            var inventory = new RunInventory();
            CardDataSO card = CreateCard(CardGroup.BoardTransform, CardEffectType.ShuffleAhead, 0);
            inventory.AddCard(card);
            inventory.AddCard(card);

            inventory.ClearCards();

            Assert.AreEqual(0, inventory.CardCount);
        }

        [Test]
        public void CanUse_FalseWhenNoValidTarget()
        {
            BoardModel model = CreateBoard(startIndex: 26);
            CardDataSO gold = CreateCard(CardGroup.Landing, CardEffectType.MoveToTileType, 2, BoardTileType.AddGold);
            for (int i = 27; i < 30; i++)
            {
                model.SetTileForTest(i, Tile(BoardTileType.MonsterRoom));
            }

            Assert.IsFalse(CardRules.CanUse(model, gold));
        }

        [Test]
        public void RewardRoller_CustomCounts_GivesTwoStonesTwoCards()
        {
            RewardPoolSO pool = Track(ScriptableObject.CreateInstance<RewardPoolSO>());
            pool.Stones = new[] { Stone(StoneType.Fire), Stone(StoneType.Ice), Stone(StoneType.Poison) };
            pool.Cards = new[]
            {
                CreateCard(CardGroup.Landing, CardEffectType.MoveToTileType, 5, BoardTileType.MonsterRoom),
                CreateCard(CardGroup.BoardTransform, CardEffectType.ShuffleAhead, 0),
                CreateCard(CardGroup.BoardTransform, CardEffectType.RemoveTile, 5, BoardTileType.MinusHP)
            };

            RewardOffer offer = RewardRoller.Roll(pool, new RunInventory(), new Random(1), 2, 2);

            Assert.AreEqual(2, offer.Stones.Count);
            Assert.AreEqual(2, offer.Cards.Count);
        }

        // ---------------------------------------------------------------- Helpers

        /// <summary>31 ô: Start, góc 11/21 Heal/Shop, Boss cuối, còn lại xen kẽ Quái / Vàng / Event.</summary>
        private BoardModel CreateBoard(int startIndex)
        {
            var tiles = new List<BoardTileDataSO>();
            BoardTileType[] filler = { BoardTileType.MonsterRoom, BoardTileType.AddGold, BoardTileType.EventRoom, BoardTileType.MinusHP };
            for (int i = 0; i < 31; i++)
            {
                if (i == 0)
                {
                    tiles.Add(Tile(BoardTileType.Start));
                }
                else if (i == 10 || i == 20)
                {
                    tiles.Add(Tile(BoardTileType.HealAndShop));
                }
                else if (i == 30)
                {
                    tiles.Add(Tile(BoardTileType.Boss));
                }
                else
                {
                    tiles.Add(Tile(filler[i % filler.Length]));
                }
            }

            var model = new BoardModel(tiles, startIndex);
            model.RemovePassedTiles();
            return model;
        }

        private BoardTileDataSO Tile(BoardTileType type)
        {
            BoardTileDataSO tile = Track(ScriptableObject.CreateInstance<BoardTileDataSO>());
            tile.Type = type;
            tile.DisplayName = type.ToString();
            return tile;
        }

        private StoneDataSO Stone(StoneType type)
        {
            StoneDataSO stone = Track(ScriptableObject.CreateInstance<StoneDataSO>());
            stone.Type = type;
            return stone;
        }

        private CardDataSO CreateCard(CardGroup group, CardEffectType effect, int range, params BoardTileType[] targets)
        {
            CardDataSO card = Track(ScriptableObject.CreateInstance<CardDataSO>());
            card.Group = group;
            card.EffectType = effect;
            card.MaxStepRange = range;
            card.TargetTileTypes = targets ?? Array.Empty<BoardTileType>();
            card.DisplayName = effect.ToString();
            return card;
        }

        private T Track<T>(T obj) where T : Object
        {
            created.Add(obj);
            return obj;
        }
    }

    internal static class BoardModelTestExtensions
    {
        /// <summary>Đặt thẳng dữ liệu ô cho test (bỏ qua luật ô cố định của SetTile).</summary>
        public static void SetTileForTest(this BoardModel model, int index, BoardTileDataSO tile)
        {
            var list = (List<BoardTileDataSO>)typeof(BoardModel)
                .GetField("tiles", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .GetValue(model);
            list[index] = tile;
        }
    }
}
