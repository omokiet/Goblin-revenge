using System.Collections.Generic;
using System.Linq;
using GoblinRevenge.Board;
using GoblinRevenge.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GoblinRevenge.Tests.EditMode
{
    public class BoardModelTests
    {
        private const string FixedLayoutPath = "Assets/_Project/Data/Board/SO_BoardLayout_Fixed.asset";

        private readonly List<BoardTileDataSO> createdTiles = new List<BoardTileDataSO>();

        [TearDown]
        public void TearDown()
        {
            foreach (BoardTileDataSO tile in createdTiles)
            {
                Object.DestroyImmediate(tile);
            }

            createdTiles.Clear();
        }

        // TB-01
        [Test]
        public void D4_RollsOnlyOneToFour_RoughlyUniform()
        {
            var dice = new D4Dice(12345);
            var counts = new int[5];
            const int rolls = 4000;
            for (int i = 0; i < rolls; i++)
            {
                int value = dice.Roll();
                Assert.That(value, Is.InRange(1, 4));
                counts[value]++;
            }

            for (int face = 1; face <= 4; face++)
            {
                Assert.AreEqual(0.25f, counts[face] / (float)rolls, 0.05f, $"Mặt {face}");
            }
        }

        // TB-02, TB-06
        [Test]
        public void Move_FromTile5_Roll3_LandsOnTile8_PathEndsAtLanding()
        {
            BoardModel model = CreateModel(31, startIndex: 4);

            BoardMove move = model.Move(3);

            Assert.AreEqual(7, move.Landing, "Phải đáp Ô 8");
            Assert.AreEqual(7, model.PawnIndex);
            CollectionAssert.AreEqual(new[] { 5, 6, 7 }, move.Path);
            Assert.AreEqual(move.Landing, move.Path.Last(), "Ô kích hoạt duy nhất là ô cuối đường đi");
        }

        // TB-03
        [Test]
        public void Move_FromTile29_Roll4_StopsAtBossTile31()
        {
            BoardModel model = CreateModel(31, startIndex: 28);

            BoardMove move = model.Move(4);

            Assert.AreEqual(30, move.Landing);
            Assert.IsTrue(model.IsAtLastTile);
            CollectionAssert.AreEqual(new[] { 29, 30 }, move.Path);
        }

        // TB-07
        [Test]
        public void RemovePassedTiles_RemovesTilesBehindPawn_AndLandingOnlyWhenCompleted()
        {
            BoardModel model = CreateModel(31);
            model.Move(3); // đứng Ô 4

            List<int> removed = model.RemovePassedTiles();
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, removed);
            Assert.IsFalse(model.IsRemoved(3), "Ô đang đứng chưa hoàn thành thì chưa xóa");
            Assert.IsFalse(model.IsRemoved(4));

            model.CompleteLandedTile();
            removed = model.RemovePassedTiles();
            CollectionAssert.AreEqual(new[] { 3 }, removed);

            Assert.IsEmpty(model.RemovePassedTiles(), "Gọi lại không xóa trùng");
        }

        [Test]
        public void Move_ResetsCompletedFlag()
        {
            BoardModel model = CreateModel(31);
            model.Move(2);
            model.CompleteLandedTile();
            model.Move(1);
            Assert.IsFalse(model.LandedTileCompleted);
        }

        [Test]
        public void Geometry_CornersMatchBoardBackground()
        {
            Assert.AreEqual(10, BoardGeometry.GetStepsPerSide(31));
            AssertVector(new Vector2(-8f, -8f), BoardGeometry.GetTilePosition(0, 10, 8f));  // Ô 1
            AssertVector(new Vector2(-8f, 8f), BoardGeometry.GetTilePosition(10, 10, 8f));  // Ô 11
            AssertVector(new Vector2(8f, 8f), BoardGeometry.GetTilePosition(20, 10, 8f));   // Ô 21
            AssertVector(new Vector2(8f, -8f), BoardGeometry.GetTilePosition(30, 10, 8f));  // Ô 31
            AssertVector(new Vector2(-8f, -6.4f), BoardGeometry.GetTilePosition(1, 10, 8f)); // Ô 2
        }

        // TB-08 (phần layout cố định tạm thời)
        [Test]
        public void FixedLayout_HasCorrectRowSizes_FixedTiles_AndCounts()
        {
            BoardLayoutSO layout = AssetDatabase.LoadAssetAtPath<BoardLayoutSO>(FixedLayoutPath);
            if (layout == null)
            {
                Assert.Inconclusive("Chưa có layout. Chạy menu 'Goblin Revenge/Board/Build Board Scene' trước.");
            }

            Assert.AreEqual(3, layout.Rows.Count);
            Assert.AreEqual(10, layout.Rows[0].Tiles.Count, "Row 1");
            Assert.AreEqual(11, layout.Rows[1].Tiles.Count, "Row 2");
            Assert.AreEqual(10, layout.Rows[2].Tiles.Count, "Row 3");

            List<BoardTileDataSO> tiles = layout.BuildTileList();
            Assert.AreEqual(31, tiles.Count);
            Assert.That(tiles, Has.None.Null);
            Assert.AreEqual(BoardTileType.Start, tiles[0].Type, "Ô 1");
            Assert.AreEqual(BoardTileType.HealAndShop, tiles[10].Type, "Ô 11");
            Assert.AreEqual(BoardTileType.HealAndShop, tiles[20].Type, "Ô 21");
            Assert.AreEqual(BoardTileType.Boss, tiles[30].Type, "Ô 31");

            AssertRowCounts(layout.Rows[0], new Dictionary<BoardTileType, int>
            {
                { BoardTileType.Start, 1 }, { BoardTileType.AddGold, 1 }, { BoardTileType.AddStoneOrCard, 1 },
                { BoardTileType.MinusHP, 1 }, { BoardTileType.MonsterRoom, 3 }, { BoardTileType.ChallengeRoom, 1 },
                { BoardTileType.EventRoom, 2 }
            });
            AssertRowCounts(layout.Rows[1], new Dictionary<BoardTileType, int>
            {
                { BoardTileType.HealAndShop, 2 }, { BoardTileType.AddGold, 1 }, { BoardTileType.AddStoneOrCard, 1 },
                { BoardTileType.MinusHP, 1 }, { BoardTileType.MinusStoneOrCard, 1 }, { BoardTileType.MonsterRoom, 3 },
                { BoardTileType.ChallengeRoom, 1 }, { BoardTileType.EventRoom, 1 }
            });
            AssertRowCounts(layout.Rows[2], new Dictionary<BoardTileType, int>
            {
                { BoardTileType.Boss, 1 }, { BoardTileType.HealAndShop, 1 }, { BoardTileType.AddStoneOrCard, 1 },
                { BoardTileType.MinusHP, 1 }, { BoardTileType.MinusStoneOrCard, 1 }, { BoardTileType.MonsterRoom, 3 },
                { BoardTileType.ChallengeRoom, 1 }, { BoardTileType.EventRoom, 1 }
            });
        }

        private static void AssertRowCounts(BoardLayoutSO.Row row, Dictionary<BoardTileType, int> expected)
        {
            Dictionary<BoardTileType, int> actual = row.Tiles
                .GroupBy(t => t.Type)
                .ToDictionary(g => g.Key, g => g.Count());
            CollectionAssert.AreEquivalent(expected, actual, row.Name);
        }

        private BoardModel CreateModel(int count, int startIndex = 0)
        {
            var tiles = new List<BoardTileDataSO>(count);
            for (int i = 0; i < count; i++)
            {
                BoardTileDataSO tile = ScriptableObject.CreateInstance<BoardTileDataSO>();
                tile.Type = i == 0 ? BoardTileType.Start : i == count - 1 ? BoardTileType.Boss : BoardTileType.MonsterRoom;
                tiles.Add(tile);
                createdTiles.Add(tile);
            }

            return new BoardModel(tiles, startIndex);
        }

        private static void AssertVector(Vector2 expected, Vector2 actual)
        {
            Assert.AreEqual(expected.x, actual.x, 0.0001f);
            Assert.AreEqual(expected.y, actual.y, 0.0001f);
        }
    }
}
