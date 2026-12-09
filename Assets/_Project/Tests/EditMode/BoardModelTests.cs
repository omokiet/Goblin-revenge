using System;
using System.Collections.Generic;
using System.Linq;
using GoblinRevenge.Board;
using GoblinRevenge.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GoblinRevenge.Tests.EditMode
{
    public class BoardModelTests
    {
        private const string FixedLayoutPath = "Assets/_Project/Data/Board/SO_BoardLayout_Fixed.asset";

        private readonly List<BoardTileDataSO> createdTiles = new List<BoardTileDataSO>();

        [TearDown]
        public void TearDown()
        {
            BoardRunState.EndRun();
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

        [Test]
        public void Geometry_CornerStopAndFixedIndices_HandleValidAndEdgeCounts()
        {
            CollectionAssert.AreEqual(new[] { 10, 20 }, BoardGeometry.GetCornerStopIndices(31));
            CollectionAssert.AreEqual(new[] { 0, 10, 20, 30 }, BoardGeometry.GetFixedIndices(31));

            CollectionAssert.AreEqual(new[] { 3, 6 }, BoardGeometry.GetCornerStopIndices(10));
            CollectionAssert.AreEqual(new[] { 0, 3, 6, 9 }, BoardGeometry.GetFixedIndices(10));

            CollectionAssert.IsEmpty(BoardGeometry.GetCornerStopIndices(5));
            CollectionAssert.AreEqual(new[] { 0, 4 }, BoardGeometry.GetFixedIndices(5));
            CollectionAssert.IsEmpty(BoardGeometry.GetCornerStopIndices(4));
            CollectionAssert.AreEqual(new[] { 0, 3 }, BoardGeometry.GetFixedIndices(4));

            CollectionAssert.AreEqual(new[] { 0 }, BoardGeometry.GetFixedIndices(1));
            CollectionAssert.IsEmpty(BoardGeometry.GetFixedIndices(0));
            CollectionAssert.IsEmpty(BoardGeometry.GetCornerStopIndices(0));
            CollectionAssert.IsEmpty(BoardGeometry.GetCornerStopIndices(-3));
        }

        [Test]
        public void Move_PassingTile11_StopsAt11ThenContinuesToLanding()
        {
            BoardModel model = CreateModel(31, startIndex: 8); // Ô 9

            BoardMove move = model.Move(4); // Ô 9 + 4 → Ô 13 (qua Ô 11)

            Assert.AreEqual(12, move.Landing);
            Assert.AreEqual(12, model.PawnIndex);
            CollectionAssert.AreEqual(new[] { 9, 10, 11, 12 }, move.Path);
            Assert.IsTrue(move.HasIntermediateStops);
            CollectionAssert.AreEqual(new[] { 10 }, move.StopIndices);

            List<int[]> segments = move.GetMoveSegments();
            Assert.AreEqual(2, segments.Count);
            CollectionAssert.AreEqual(new[] { 9, 10 }, segments[0]);
            CollectionAssert.AreEqual(new[] { 11, 12 }, segments[1]);
        }

        [Test]
        public void Move_FromTile10Roll3_StopsAtTile11FirstThenContinues()
        {
            BoardModel model = CreateModel(31, startIndex: 9); // Ô 10

            BoardMove move = model.Move(3); // Ô 10 + 3 → Ô 13

            Assert.AreEqual(12, move.Landing);
            CollectionAssert.AreEqual(new[] { 10 }, move.StopIndices);

            List<int[]> segments = move.GetMoveSegments();
            Assert.AreEqual(2, segments.Count);
            CollectionAssert.AreEqual(new[] { 10 }, segments[0]);
            CollectionAssert.AreEqual(new[] { 11, 12 }, segments[1]);
        }

        [Test]
        public void Move_LandingExactlyOnTile11_HasNoIntermediateStop_AndRecognizesStopTile()
        {
            BoardModel model = CreateModel(31, startIndex: 7); // Ô 8

            BoardMove move = model.Move(3); // Đáp đúng Ô 11

            Assert.AreEqual(10, move.Landing);
            Assert.IsTrue(model.IsStopTile(10));
            Assert.IsFalse(move.HasIntermediateStops);
            CollectionAssert.IsEmpty(move.StopIndices);

            List<int[]> segments = move.GetMoveSegments();
            Assert.AreEqual(1, segments.Count);
            CollectionAssert.AreEqual(new[] { 8, 9, 10 }, segments[0]);
        }

        [Test]
        public void Move_StartingOnTile11_DoesNotReTriggerTile11()
        {
            BoardModel model = CreateModel(31, startIndex: 10); // Đang đứng Ô 11

            BoardMove move = model.Move(3); // Ô 11 + 3 → Ô 14

            Assert.AreEqual(13, move.Landing);
            Assert.IsFalse(move.HasIntermediateStops);
            CollectionAssert.AreEqual(new[] { 11, 12, 13 }, move.Path);
        }

        [Test]
        public void Move_PassingTile21_StopsAt21ThenContinuesToLanding()
        {
            BoardModel model = CreateModel(31, startIndex: 18); // Ô 19

            BoardMove move = model.Move(4); // Ô 19 + 4 → Ô 23 (qua Ô 21)

            Assert.AreEqual(22, move.Landing);
            Assert.IsTrue(move.HasIntermediateStops);
            CollectionAssert.AreEqual(new[] { 20 }, move.StopIndices);

            List<int[]> segments = move.GetMoveSegments();
            Assert.AreEqual(2, segments.Count);
            CollectionAssert.AreEqual(new[] { 19, 20 }, segments[0]);
            CollectionAssert.AreEqual(new[] { 21, 22 }, segments[1]);
        }

        [Test]
        public void Move_LandingExactlyOnTile21_AndStartingFromTile21()
        {
            BoardModel model = CreateModel(31, startIndex: 17); // Ô 18

            BoardMove landMove = model.Move(3); // Đáp đúng Ô 21
            Assert.AreEqual(20, landMove.Landing);
            Assert.IsTrue(model.IsStopTile(20));
            Assert.IsFalse(landMove.HasIntermediateStops);

            BoardMove nextMove = model.Move(2); // Đi tiếp từ Ô 21 → Ô 23
            Assert.AreEqual(22, nextMove.Landing);
            Assert.IsFalse(nextMove.HasIntermediateStops);
        }

        [Test]
        public void Move_LongJumpCrossingBoth11And21_SplitsIntoThreeSegments()
        {
            BoardModel model = CreateModel(31, startIndex: 8); // Ô 9

            BoardMove move = model.Move(15); // Ô 9 + 15 → Ô 24

            Assert.AreEqual(23, move.Landing);
            CollectionAssert.AreEqual(new[] { 10, 20 }, move.StopIndices);

            List<int[]> segments = move.GetMoveSegments();
            Assert.AreEqual(3, segments.Count);
            CollectionAssert.AreEqual(new[] { 9, 10 }, segments[0]);
            CollectionAssert.AreEqual(new[] { 11, 12, 13, 14, 15, 16, 17, 18, 19, 20 }, segments[1]);
            CollectionAssert.AreEqual(new[] { 21, 22, 23 }, segments[2]);
        }

        [Test]
        public void BoardModel_EdgeCases_AndPassThroughTileFlag()
        {
            BoardModel model = CreateModel(31, startIndex: 30);
            Assert.IsFalse(model.IsStopTile(-1));
            Assert.IsFalse(model.IsStopTile(31));
            Assert.IsFalse(model.IsStopTile(0));
            Assert.IsTrue(model.IsStopTile(10));
            Assert.IsTrue(model.IsStopTile(20));

            // Khi đang đứng ở ô cuối, Move trả về đường đi rỗng.
            BoardMove atEnd = model.Move(2);
            Assert.AreEqual(30, atEnd.Landing);
            CollectionAssert.IsEmpty(atEnd.Path);
            CollectionAssert.IsEmpty(atEnd.GetMoveSegments());

            Assert.Throws<ArgumentOutOfRangeException>(() => model.Move(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => model.Move(-2));
            Assert.Throws<ArgumentNullException>(() => new BoardModel(null));
            Assert.Throws<ArgumentException>(() => new BoardModel(new[] { CreateTile(BoardTileType.Start) }));
            Assert.Throws<ArgumentOutOfRangeException>(() => CreateModel(5, startIndex: 5));

            // Ô có cờ TriggersOnPassThrough = true cũng được tính là ô dừng.
            var customTiles = new List<BoardTileDataSO>
            {
                CreateTile(BoardTileType.Start, fixedByDefault: true),
                CreateTile(BoardTileType.MonsterRoom),
                CreateTile(BoardTileType.HealAndShop, triggersOnPassThrough: true),
                CreateTile(BoardTileType.AddGold),
                CreateTile(BoardTileType.Boss, fixedByDefault: true)
            };
            var customModel = new BoardModel(customTiles, startIndex: 0, stopIndices: Array.Empty<int>());
            Assert.IsTrue(customModel.IsStopTile(2));
            BoardMove passMove = customModel.Move(3);
            CollectionAssert.AreEqual(new[] { 2 }, passMove.StopIndices);
        }

        [Test]
        public void MapGenerator_FixedLayout_PreservesFixedTilesAndRowCountsAcrossRuns()
        {
            BoardLayoutSO layout = AssetDatabase.LoadAssetAtPath<BoardLayoutSO>(FixedLayoutPath);
            if (layout == null)
            {
                Assert.Inconclusive("Chưa có layout. Chạy menu 'Goblin Revenge/Board/Build Board Scene' trước.");
            }

            var expectedRow1 = new Dictionary<BoardTileType, int>
            {
                { BoardTileType.Start, 1 }, { BoardTileType.AddGold, 1 }, { BoardTileType.AddStoneOrCard, 1 },
                { BoardTileType.MinusHP, 1 }, { BoardTileType.MonsterRoom, 3 }, { BoardTileType.ChallengeRoom, 1 },
                { BoardTileType.EventRoom, 2 }
            };
            var expectedRow2 = new Dictionary<BoardTileType, int>
            {
                { BoardTileType.HealAndShop, 2 }, { BoardTileType.AddGold, 1 }, { BoardTileType.AddStoneOrCard, 1 },
                { BoardTileType.MinusHP, 1 }, { BoardTileType.MinusStoneOrCard, 1 }, { BoardTileType.MonsterRoom, 3 },
                { BoardTileType.ChallengeRoom, 1 }, { BoardTileType.EventRoom, 1 }
            };
            var expectedRow3 = new Dictionary<BoardTileType, int>
            {
                { BoardTileType.Boss, 1 }, { BoardTileType.HealAndShop, 1 }, { BoardTileType.AddStoneOrCard, 1 },
                { BoardTileType.MinusHP, 1 }, { BoardTileType.MinusStoneOrCard, 1 }, { BoardTileType.MonsterRoom, 3 },
                { BoardTileType.ChallengeRoom, 1 }, { BoardTileType.EventRoom, 1 }
            };

            List<BoardTileDataSO> previousRun = null;
            var row3HealPositions = new HashSet<int>();
            const int runCount = 40;

            for (int run = 0; run < runCount; run++)
            {
                List<BoardTileDataSO> tiles = BoardMapGenerator.GenerateForNewRun(layout, out int _, previousRun);

                Assert.AreEqual(31, tiles.Count);
                Assert.That(tiles, Has.None.Null);
                Assert.AreEqual(BoardTileType.Start, tiles[0].Type, "Ô 1 phải cố định Start");
                Assert.AreEqual(BoardTileType.HealAndShop, tiles[10].Type, "Ô 11 phải cố định HealAndShop");
                Assert.AreEqual(BoardTileType.HealAndShop, tiles[20].Type, "Ô 21 phải cố định HealAndShop");
                Assert.AreEqual(BoardTileType.Boss, tiles[30].Type, "Ô 31 phải cố định Boss");

                AssertTileCounts(tiles.GetRange(0, 10), expectedRow1, $"Run {run} - Row 1");
                AssertTileCounts(tiles.GetRange(10, 11), expectedRow2, $"Run {run} - Row 2");
                AssertTileCounts(tiles.GetRange(21, 10), expectedRow3, $"Run {run} - Row 3");

                if (previousRun != null)
                {
                    Assert.IsFalse(
                        BoardMapGenerator.AreTileSequencesEqual(previousRun, tiles),
                        $"Run {run} phải có map khác với run liền trước");
                }

                // Kiểm tra ô HealAndShop thứ 3 (nằm trong Row 3, ô 22-30) thực sự thay đổi vị trí giữa các run.
                for (int i = 21; i < 30; i++)
                {
                    if (tiles[i].Type == BoardTileType.HealAndShop)
                    {
                        row3HealPositions.Add(i);
                    }
                }

                previousRun = tiles;
            }

            Assert.Greater(row3HealPositions.Count, 1, "Ô HealAndShop trong Row 3 phải được xáo vị trí qua các run");
        }

        [Test]
        public void MapGenerator_SameSeed_IsDeterministic_AndDoesNotMutateLayout()
        {
            BoardLayoutSO layout = AssetDatabase.LoadAssetAtPath<BoardLayoutSO>(FixedLayoutPath);
            if (layout == null)
            {
                Assert.Inconclusive("Chưa có layout. Chạy menu 'Goblin Revenge/Board/Build Board Scene' trước.");
            }

            List<BoardTileDataSO> originalSnapshot = layout.BuildTileList();

            List<BoardTileDataSO> first = BoardMapGenerator.Generate(layout, 2026);
            List<BoardTileDataSO> second = BoardMapGenerator.Generate(layout, 2026);

            Assert.IsTrue(BoardMapGenerator.AreTileSequencesEqual(first, second), "Cùng seed phải sinh ra cùng một map");
            CollectionAssert.AreEqual(originalSnapshot, layout.BuildTileList(), "Không được sửa đổi BoardLayoutSO gốc");
        }

        [Test]
        public void MapGenerator_SmallBoard_GuaranteesDifferentMapWhenPossible_AndHandlesIdenticalMovableTiles()
        {
            BoardTileDataSO start = CreateTile(BoardTileType.Start, fixedByDefault: true);
            BoardTileDataSO gold = CreateTile(BoardTileType.AddGold);
            BoardTileDataSO monster = CreateTile(BoardTileType.MonsterRoom);
            BoardTileDataSO boss = CreateTile(BoardTileType.Boss, fixedByDefault: true);

            var rows = new List<IReadOnlyList<BoardTileDataSO>>
            {
                new List<BoardTileDataSO> { start, gold, monster, boss }
            };

            List<BoardTileDataSO> previous = BoardMapGenerator.Generate(rows, 100);
            for (int i = 0; i < 10; i++)
            {
                List<BoardTileDataSO> next = BoardMapGenerator.GenerateForNewRun(rows, out int _, previous);
                Assert.AreEqual(BoardTileType.Start, next[0].Type);
                Assert.AreEqual(BoardTileType.Boss, next[3].Type);
                Assert.IsFalse(BoardMapGenerator.AreTileSequencesEqual(previous, next));
                previous = next;
            }

            // Khi mọi ô không cố định đều cùng loại, không có hoán vị khác biệt và phải trả về bình thường.
            var uniformRows = new List<IReadOnlyList<BoardTileDataSO>>
            {
                new List<BoardTileDataSO> { start, monster, monster, boss }
            };
            List<BoardTileDataSO> uniformFirst = BoardMapGenerator.Generate(uniformRows, 1);
            List<BoardTileDataSO> uniformSecond = BoardMapGenerator.GenerateForNewRun(uniformRows, out int _, uniformFirst);
            Assert.IsTrue(BoardMapGenerator.AreTileSequencesEqual(uniformFirst, uniformSecond));
        }

        [Test]
        public void MapGenerator_ExtraFixedIndices_InvalidInputs_AndSequenceComparison()
        {
            BoardTileDataSO start = CreateTile(BoardTileType.Start, fixedByDefault: true);
            BoardTileDataSO gold = CreateTile(BoardTileType.AddGold);
            BoardTileDataSO monster = CreateTile(BoardTileType.MonsterRoom);
            BoardTileDataSO eventTile = CreateTile(BoardTileType.EventRoom);
            BoardTileDataSO boss = CreateTile(BoardTileType.Boss, fixedByDefault: true);

            var rows = new List<IReadOnlyList<BoardTileDataSO>>
            {
                new List<BoardTileDataSO> { start, gold, monster, eventTile, boss }
            };

            for (int seed = 0; seed < 15; seed++)
            {
                List<BoardTileDataSO> generated = BoardMapGenerator.Generate(rows, seed, extraFixedIndices: new[] { 2 });
                Assert.AreEqual(BoardTileType.MonsterRoom, generated[2].Type, "Extra fixed index phải đứng yên");
            }

            Assert.Throws<ArgumentNullException>(() => BoardMapGenerator.Generate((BoardLayoutSO)null, 1));
            Assert.Throws<ArgumentNullException>(() => BoardMapGenerator.Generate((IReadOnlyList<IReadOnlyList<BoardTileDataSO>>)null, 1));

            BoardLayoutSO emptyLayout = ScriptableObject.CreateInstance<BoardLayoutSO>();
            try
            {
                Assert.Throws<ArgumentException>(() => BoardMapGenerator.Generate(emptyLayout, 1));
            }
            finally
            {
                Object.DestroyImmediate(emptyLayout);
            }

            Assert.Throws<ArgumentException>(() => BoardMapGenerator.Generate(
                new List<IReadOnlyList<BoardTileDataSO>> { new List<BoardTileDataSO> { start } }, 1));

            Assert.IsTrue(BoardMapGenerator.AreTileSequencesEqual(null, null));
            Assert.IsFalse(BoardMapGenerator.AreTileSequencesEqual(new[] { start }, null));
            Assert.IsFalse(BoardMapGenerator.AreTileSequencesEqual(new[] { start }, new[] { start, boss }));
            Assert.IsFalse(BoardMapGenerator.AreTileSequencesEqual(new BoardTileDataSO[] { null }, new[] { start }));
        }

        [Test]
        public void BoardRunState_EndRun_PreservesLastRunTilesForNextRun()
        {
            BoardTileDataSO start = CreateTile(BoardTileType.Start, fixedByDefault: true);
            BoardTileDataSO gold = CreateTile(BoardTileType.AddGold);
            BoardTileDataSO boss = CreateTile(BoardTileType.Boss, fixedByDefault: true);

            BoardRunState.StartNewRun(new[] { start, gold, boss }, seed: 777);
            Assert.IsTrue(BoardRunState.HasActiveRun);
            Assert.AreEqual(777, BoardRunState.CurrentSeed);
            Assert.IsNotNull(BoardRunState.LastRunTiles);
            Assert.AreEqual(3, BoardRunState.LastRunTiles.Count);

            BoardRunState.EndRun();
            Assert.IsFalse(BoardRunState.HasActiveRun);
            Assert.AreEqual(0, BoardRunState.CurrentSeed);
            Assert.IsNotNull(BoardRunState.LastRunTiles, "LastRunTiles phải được giữ lại để run kế tiếp sinh map khác");
            Assert.AreEqual(3, BoardRunState.LastRunTiles.Count);
        }

        private static void AssertRowCounts(BoardLayoutSO.Row row, Dictionary<BoardTileType, int> expected)
        {
            AssertTileCounts(row.Tiles, expected, row.Name);
        }

        private static void AssertTileCounts(IEnumerable<BoardTileDataSO> tiles, Dictionary<BoardTileType, int> expected, string label)
        {
            Dictionary<BoardTileType, int> actual = tiles
                .GroupBy(t => t.Type)
                .ToDictionary(g => g.Key, g => g.Count());
            CollectionAssert.AreEquivalent(expected, actual, label);
        }

        private BoardTileDataSO CreateTile(
            BoardTileType type,
            bool fixedByDefault = false,
            bool triggersOnPassThrough = false)
        {
            BoardTileDataSO tile = ScriptableObject.CreateInstance<BoardTileDataSO>();
            tile.Type = type;
            tile.FixedByDefault = fixedByDefault;
            tile.TriggersOnPassThrough = triggersOnPassThrough;
            createdTiles.Add(tile);
            return tile;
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
