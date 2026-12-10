using System.Collections.Generic;
using GoblinRevenge.Board;
using GoblinRevenge.Data;
using GoblinRevenge.Rooms;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GoblinRevenge.Tests.EditMode
{
    public class WaveSpawnerTests
    {
        private const string WaveTableAssetPath = "Assets/_Project/Data/Waves/SO_MonsterWaveTable.asset";

        [TearDown]
        public void TearDown()
        {
            BoardRunState.EndRun();
        }

        [Test]
        public void WaveEncounterController_RespectsActiveCap_TriggersWave2AndCompletes()
        {
            var entry = new WaveEncounterEntry
            {
                Row = 2,
                VisitNumber = 3,
                Wave2TriggerRemainingCount = 2,
                Wave1 = new List<EnemySpawnGroup>
                {
                    new EnemySpawnGroup { Type = EnemyType.Tank, Count = 2 },
                    new EnemySpawnGroup { Type = EnemyType.Archer, Count = 3 }
                },
                Wave2 = new List<EnemySpawnGroup>
                {
                    new EnemySpawnGroup { Type = EnemyType.Tank, Count = 1 },
                    new EnemySpawnGroup { Type = EnemyType.Archer, Count = 2 },
                    new EnemySpawnGroup { Type = EnemyType.Jester, Count = 2 }
                }
            };

            var controller = new WaveEncounterController(entry, activeCap: 7);
            Assert.AreEqual(10, controller.TotalPlanned);

            while (controller.TryDequeueNext(out _)) { }
            Assert.AreEqual(5, controller.AliveCount);
            Assert.IsFalse(controller.Wave2Triggered);

            // Còn 3 quái -> chưa mở Wave 2
            controller.NotifyEnemyDefeated();
            controller.NotifyEnemyDefeated();
            Assert.AreEqual(3, controller.AliveCount);
            Assert.IsFalse(controller.Wave2Triggered);

            // Còn 2 quái -> mở Wave 2 (+5 quái vào hàng chờ, ActiveCap = 7 cho spawn đủ 5)
            controller.NotifyEnemyDefeated();
            Assert.IsTrue(controller.Wave2Triggered);
            Assert.AreEqual(5, controller.PendingCount);

            while (controller.TryDequeueNext(out _)) { }
            Assert.AreEqual(7, controller.AliveCount);
            Assert.AreEqual(0, controller.PendingCount);
            Assert.IsFalse(controller.IsCompleted);

            for (int i = 0; i < 6; i++)
            {
                controller.NotifyEnemyDefeated();
                Assert.IsFalse(controller.IsCompleted);
            }

            controller.NotifyEnemyDefeated();
            Assert.IsTrue(controller.IsCompleted);
            Assert.AreEqual(10, controller.TotalSpawned);
        }

        [Test]
        public void WaveEncounterController_EnforcesActiveCapAndDelaysWave2WhenPendingRemains()
        {
            var entry = new WaveEncounterEntry
            {
                Row = 3,
                VisitNumber = 3,
                Wave2TriggerRemainingCount = 2,
                Wave1 = new List<EnemySpawnGroup>
                {
                    new EnemySpawnGroup { Type = EnemyType.Soldier, Count = 9 }
                },
                Wave2 = new List<EnemySpawnGroup>
                {
                    new EnemySpawnGroup { Type = EnemyType.Archer, Count = 2 }
                }
            };

            var controller = new WaveEncounterController(entry, activeCap: 7);
            while (controller.TryDequeueNext(out _)) { }

            Assert.AreEqual(7, controller.AliveCount);
            Assert.AreEqual(2, controller.PendingCount);
            Assert.AreEqual(9, controller.RemainingCount);

            // Hạ 6 con -> còn 1 sống + 2 chờ = 3 > 2, chưa mở Wave 2
            for (int i = 0; i < 6; i++)
            {
                controller.NotifyEnemyDefeated();
            }
            Assert.IsFalse(controller.Wave2Triggered);

            // Hạ con thứ 7 -> còn 0 sống + 2 chờ = 2 <= 2, mở Wave 2
            controller.NotifyEnemyDefeated();
            Assert.IsTrue(controller.Wave2Triggered);
            Assert.AreEqual(4, controller.PendingCount);
        }

        [Test]
        public void MonsterWaveTableSO_GetEncounter_ClampsRowAndVisitNumber()
        {
            MonsterWaveTableSO table = ScriptableObject.CreateInstance<MonsterWaveTableSO>();
            table.Encounters = new List<WaveEncounterEntry>
            {
                new WaveEncounterEntry { Row = 1, VisitNumber = 1 },
                new WaveEncounterEntry { Row = 1, VisitNumber = 2 },
                new WaveEncounterEntry { Row = 1, VisitNumber = 3 },
                new WaveEncounterEntry { Row = 3, VisitNumber = 3 }
            };

            Assert.AreEqual(1, table.GetEncounter(0, 0).Row);
            Assert.AreEqual(1, table.GetEncounter(0, 0).VisitNumber);
            Assert.AreEqual(3, table.GetEncounter(1, 4).VisitNumber);
            Assert.AreEqual(3, table.GetEncounter(9, 9).Row);
            Assert.AreEqual(3, table.GetEncounter(9, 9).VisitNumber);

            Object.DestroyImmediate(table);
        }

        [Test]
        public void BoardRunState_MonsterRoomVisits_IncrementPerRowAndReset()
        {
            BoardTileDataSO start = ScriptableObject.CreateInstance<BoardTileDataSO>();
            BoardTileDataSO boss = ScriptableObject.CreateInstance<BoardTileDataSO>();
            BoardRunState.StartNewRun(new[] { start, boss });

            Assert.AreEqual(1, BoardRunState.RegisterMonsterRoomEntry(1));
            Assert.AreEqual(2, BoardRunState.RegisterMonsterRoomEntry(1));
            Assert.AreEqual(1, BoardRunState.RegisterMonsterRoomEntry(2));
            Assert.AreEqual(2, BoardRunState.GetMonsterRoomVisits(1));
            Assert.AreEqual(1, BoardRunState.GetMonsterRoomVisits(2));
            Assert.AreEqual(0, BoardRunState.GetMonsterRoomVisits(3));

            BoardRunState.StartNewRun(new[] { start, boss });
            Assert.AreEqual(0, BoardRunState.GetMonsterRoomVisits(1));
            Assert.AreEqual(0, BoardRunState.GetMonsterRoomVisits(2));
            Assert.AreEqual(0, BoardRunState.ActiveRoomRow);

            Object.DestroyImmediate(start);
            Object.DestroyImmediate(boss);
        }

        [Test]
        public void MonsterWaveTableAsset_MatchesGddNineEncounters()
        {
            MonsterWaveTableSO table = AssetDatabase.LoadAssetAtPath<MonsterWaveTableSO>(WaveTableAssetPath);
            Assert.IsNotNull(table, $"Thiếu asset {WaveTableAssetPath}");
            Assert.That(table.ActiveCap, Is.InRange(7, 9));
            Assert.AreEqual(0.35f, table.MinStaggerDelay, 0.001f);
            Assert.AreEqual(0.5f, table.MaxStaggerDelay, 0.001f);
            Assert.AreEqual(9, table.Encounters.Count);

            var expectedTotals = new Dictionary<(int row, int visit), int>
            {
                [(1, 1)] = 4,
                [(1, 2)] = 6,
                [(1, 3)] = 8,
                [(2, 1)] = 9,
                [(2, 2)] = 8,
                [(2, 3)] = 10,
                [(3, 1)] = 7,
                [(3, 2)] = 9,
                [(3, 3)] = 11
            };

            foreach (KeyValuePair<(int row, int visit), int> pair in expectedTotals)
            {
                WaveEncounterEntry entry = table.GetEncounter(pair.Key.row, pair.Key.visit);
                Assert.IsNotNull(entry);
                Assert.AreEqual(pair.Key.row, entry.Row);
                Assert.AreEqual(pair.Key.visit, entry.VisitNumber);
                var controller = new WaveEncounterController(entry, table.ActiveCap);
                Assert.AreEqual(pair.Value, controller.TotalPlanned, $"Row {pair.Key.row} Lần {pair.Key.visit}");
            }
        }

        [Test]
        public void MonsterWaveTableSO_ResolvePrefab_UsesCatalogAndFallsBackWhenMissing()
        {
            MonsterWaveTableSO table = ScriptableObject.CreateInstance<MonsterWaveTableSO>();
            EnemyDataSO soldierData = ScriptableObject.CreateInstance<EnemyDataSO>();
            soldierData.Type = EnemyType.Soldier;
            GameObject soldierPrefab = new GameObject("SoldierMock");
            soldierData.Prefab = soldierPrefab;

            EnemyDataSO draconicData = ScriptableObject.CreateInstance<EnemyDataSO>();
            draconicData.Type = EnemyType.DraconicKnight;
            draconicData.Prefab = null;

            GameObject fallbackPrefab = new GameObject("FallbackMock");
            table.EnemyCatalog = new List<EnemyDataSO> { soldierData, draconicData };
            table.FallbackEnemyPrefab = fallbackPrefab;

            Assert.AreSame(soldierPrefab, table.ResolvePrefab(EnemyType.Soldier, out bool soldierFallback));
            Assert.IsFalse(soldierFallback);

            Assert.AreSame(fallbackPrefab, table.ResolvePrefab(EnemyType.DraconicKnight, out bool draconicFallback));
            Assert.IsTrue(draconicFallback);

            Assert.AreSame(fallbackPrefab, table.ResolvePrefab(EnemyType.Tank, out bool missingFallback));
            Assert.IsTrue(missingFallback);

            Object.DestroyImmediate(soldierPrefab);
            Object.DestroyImmediate(fallbackPrefab);
            Object.DestroyImmediate(soldierData);
            Object.DestroyImmediate(draconicData);
            Object.DestroyImmediate(table);
        }

        [Test]
        public void MonsterWaveTableAsset_HasPrefabsForImplementedEnemies()
        {
            MonsterWaveTableSO table = AssetDatabase.LoadAssetAtPath<MonsterWaveTableSO>(WaveTableAssetPath);
            Assert.IsNotNull(table);
            Assert.IsNotNull(table.FallbackEnemyPrefab);

            EnemyType[] implemented = { EnemyType.Soldier, EnemyType.Archer, EnemyType.Tank, EnemyType.Jester };
            foreach (EnemyType enemyType in implemented)
            {
                GameObject resolved = table.ResolvePrefab(enemyType, out bool usedFallback);
                Assert.IsNotNull(resolved, $"Thiếu prefab cho {enemyType}");
                Assert.IsFalse(usedFallback, $"{enemyType} vẫn đang rơi về FallbackEnemyPrefab");
            }
        }

        [Test]
        public void ComputeSpawnPosition_KeepsTankAndArcherFootCollidersInsidePolygon()
        {
            // Mô phỏng đa giác hành lang có trần dốc ở 2 mép giống Room01.
            Vector2[] polygon =
            {
                new Vector2(-8.9f, -5.0f),
                new Vector2(8.9f, -5.0f),
                new Vector2(8.9f, -3.2f),
                new Vector2(3.5f, -2.3f),
                new Vector2(-5.7f, -2.3f),
                new Vector2(-8.9f, -3.4f)
            };

            MonsterWaveTableSO table = AssetDatabase.LoadAssetAtPath<MonsterWaveTableSO>(WaveTableAssetPath);
            Assert.IsNotNull(table);

            EnemyType[] types = { EnemyType.Tank, EnemyType.Archer, EnemyType.Soldier, EnemyType.Jester };
            foreach (EnemyType enemyType in types)
            {
                GameObject prefab = table.ResolvePrefab(enemyType, out _);
                WaveSpawner.FootColliderInfo foot = WaveSpawner.ExtractFootColliderInfo(prefab);

                for (int side = 0; side < 2; side++)
                {
                    bool spawnLeft = side == 0;
                    for (int lane = 0; lane < 4; lane++)
                    {
                        Vector3 pos = WaveSpawner.ComputeSpawnPosition(
                            polygon,
                            foot,
                            spawnLeft,
                            lane,
                            laneJitter: 0f,
                            edgeInsetX: 0.7f,
                            edgeInsetY: 0.4f,
                            fallbackMin: new Vector2(-7.8f, -4.7f),
                            fallbackMax: new Vector2(7.8f, -3.4f));

                        // Kiểm tra cả khi chưa flip (+1) lẫn khi quay mặt (-1).
                        foreach (float facingSign in new[] { 1f, -1f })
                        {
                            float footCenterX = pos.x + foot.Offset.x * facingSign;
                            float footCenterY = pos.y + foot.Offset.y;
                            float leftFootX = footCenterX - foot.HalfSize.x;
                            float rightFootX = footCenterX + foot.HalfSize.x;

                            Assert.IsTrue(WaveSpawner.TryGetVerticalSpanAtX(polygon, leftFootX, out float lMinY, out float lMaxY),
                                $"{enemyType} mép trái chân ngoài đa giác ({leftFootX})");
                            Assert.IsTrue(WaveSpawner.TryGetVerticalSpanAtX(polygon, rightFootX, out float rMinY, out float rMaxY),
                                $"{enemyType} mép phải chân ngoài đa giác ({rightFootX})");

                            float bottomFootY = footCenterY - foot.HalfSize.y;
                            float topFootY = footCenterY + foot.HalfSize.y;
                            Assert.GreaterOrEqual(bottomFootY, Mathf.Max(lMinY, rMinY) - 0.001f, $"{enemyType} chân lọt đáy");
                            Assert.LessOrEqual(topFootY, Mathf.Min(lMaxY, rMaxY) + 0.001f, $"{enemyType} chân vượt trần");
                        }
                    }
                }
            }
        }

        [Test]
        public void ComputeSpawnPosition_StepsInwardWhenEdgeIsTooNarrowForFootHeight()
        {
            // Mép trái dốc nhọn, phải dịch vào trong mới đủ chiều cao chứa hộp chân Tank.
            Vector2[] narrowEdgePolygon =
            {
                new Vector2(-9.4f, -5.5f),
                new Vector2(8.9f, -5.8f),
                new Vector2(8.9f, -2.5f),
                new Vector2(-6.0f, -2.3f),
                new Vector2(-9.4f, -5.2f)
            };

            var tankFoot = new WaveSpawner.FootColliderInfo(new Vector2(-0.44f, -2.33f), new Vector2(2.11f, 0.74f));
            Vector3 pos = WaveSpawner.ComputeSpawnPosition(
                narrowEdgePolygon,
                tankFoot,
                spawnLeft: true,
                laneIndex: 0,
                laneJitter: 0f,
                edgeInsetX: 0.7f,
                edgeInsetY: 0.4f,
                fallbackMin: new Vector2(-7.8f, -4.7f),
                fallbackMax: new Vector2(7.8f, -3.4f));

            float footCenterY = pos.y + tankFoot.Offset.y;
            Assert.IsTrue(WaveSpawner.TryGetVerticalSpanAtX(narrowEdgePolygon, pos.x - tankFoot.MaxHorizontalReach, out float lMin, out float lMax));
            Assert.IsTrue(WaveSpawner.TryGetVerticalSpanAtX(narrowEdgePolygon, pos.x + tankFoot.MaxHorizontalReach, out float rMin, out float rMax));
            Assert.GreaterOrEqual(footCenterY - tankFoot.HalfSize.y, Mathf.Max(lMin, rMin));
            Assert.LessOrEqual(footCenterY + tankFoot.HalfSize.y, Mathf.Min(lMax, rMax));
        }
    }
}
