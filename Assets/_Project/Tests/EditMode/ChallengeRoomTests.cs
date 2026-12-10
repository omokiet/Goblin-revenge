using System.Collections.Generic;
using GoblinRevenge.Board;
using GoblinRevenge.Combat;
using GoblinRevenge.Data;
using GoblinRevenge.Rooms;
using GoblinRevenge.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GoblinRevenge.Tests.EditMode
{
    public class ChallengeRoomTests
    {
        private const string ChallengeTablePath = "Assets/_Project/Data/Waves/SO_ChallengeWaveTable.asset";
        private const string MonsterTablePath = "Assets/_Project/Data/Waves/SO_MonsterWaveTable.asset";

        private readonly List<Object> createdObjects = new List<Object>();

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

        private T TrackAsset<T>(T asset) where T : Object
        {
            createdObjects.Add(asset);
            return asset;
        }

        private GameObject TrackGo(string name)
        {
            var go = new GameObject(name);
            createdObjects.Add(go);
            return go;
        }

        private void SetupBoardOnChallengeTile(int goldReward = 30, int startingGold = 0)
        {
            BoardTileDataSO startTile = TrackAsset(ScriptableObject.CreateInstance<BoardTileDataSO>());
            startTile.Type = BoardTileType.Start;

            BoardTileDataSO challengeTile = TrackAsset(ScriptableObject.CreateInstance<BoardTileDataSO>());
            challengeTile.Type = BoardTileType.ChallengeRoom;
            challengeTile.GoldReward = goldReward;

            BoardTileDataSO bossTile = TrackAsset(ScriptableObject.CreateInstance<BoardTileDataSO>());
            bossTile.Type = BoardTileType.Boss;

            BoardModel model = BoardRunState.StartNewRun(new[] { startTile, challengeTile, bossTile });
            model.Move(1);
            BoardRunState.ActiveRoomTile = challengeTile;
            BoardRunState.ActiveRoomRow = 1;
            BoardRunState.IsInRoom = true;
            BoardRunState.AddGold(startingGold);
        }

        private PlayerController CreatePlayer(float currentHp, float maxHp = 200f, float defense = 15f)
        {
            PlayerDataSO playerData = TrackAsset(ScriptableObject.CreateInstance<PlayerDataSO>());
            playerData.MaxHp = maxHp;
            playerData.Defense = defense;
            playerData.DefenseConstantK = 100f;

            BoardRunState.SavePlayerHp(currentHp, maxHp);

            GameObject go = TrackGo("Player_ChallengeTest");
            go.SetActive(false);
            PlayerController player = go.AddComponent<PlayerController>();
            player.playerData = playerData;
            go.SetActive(true);
            player.currentHP = currentHp;
            return player;
        }

        private WaveSpawner CreateSpawner()
        {
            GameObject go = TrackGo("WaveSpawner_ChallengeTest");
            return go.AddComponent<WaveSpawner>();
        }

        private RoomController CreateRoomController()
        {
            GameObject go = TrackGo("RoomController_ChallengeTest");
            return go.AddComponent<RoomController>();
        }

        [Test]
        public void ChallengeWaveTableAsset_MatchesAllSixGddEncounters()
        {
            ChallengeWaveTableSO challengeTable = AssetDatabase.LoadAssetAtPath<ChallengeWaveTableSO>(ChallengeTablePath);
            MonsterWaveTableSO monsterTable = AssetDatabase.LoadAssetAtPath<MonsterWaveTableSO>(MonsterTablePath);

            Assert.IsNotNull(challengeTable, $"Thiếu asset {ChallengeTablePath}");
            Assert.IsNotNull(monsterTable, $"Thiếu asset {MonsterTablePath}");
            Assert.AreSame(challengeTable, monsterTable.ChallengeTable);
            Assert.AreEqual(6, challengeTable.Entries.Count);

            var expected = new Dictionary<(int row, ChallengeMode mode), (int total, float timeLimit, int w2Kills, int w3TotalKills)>
            {
                [(1, ChallengeMode.NoDamage)] = (9, 0f, 2, 4),
                [(1, ChallengeMode.Timer)] = (7, 120f, 2, 4),
                [(2, ChallengeMode.NoDamage)] = (15, 0f, 3, 7),
                [(2, ChallengeMode.Timer)] = (13, 210f, 3, 6),
                [(3, ChallengeMode.NoDamage)] = (14, 0f, 3, 6),
                [(3, ChallengeMode.Timer)] = (11, 300f, 3, 6)
            };

            foreach (var pair in expected)
            {
                ChallengeWaveEntry entry = challengeTable.GetEntry(pair.Key.row, pair.Key.mode);
                Assert.IsNotNull(entry);
                Assert.AreEqual(pair.Key.row, entry.Row);
                Assert.AreEqual(pair.Key.mode, entry.Mode);
                Assert.AreEqual(pair.Value.timeLimit, entry.TimeLimitSeconds, 0.001f);
                Assert.AreEqual(pair.Value.w2Kills, entry.Wave2KillThreshold);
                Assert.AreEqual(pair.Value.w3TotalKills, entry.Wave3TotalKillThreshold);

                var controller = new WaveEncounterController(entry, monsterTable.ActiveCap);
                Assert.AreEqual(pair.Value.total, controller.TotalPlanned);
            }

            GameObject draconicPrefab = monsterTable.ResolvePrefab(EnemyType.DraconicKnight, out bool usedFallback);
            Assert.IsNotNull(draconicPrefab);
            Assert.IsFalse(usedFallback);
        }

        [Test]
        public void WaveEncounterController_ChallengeThreeWaves_RespectsKillThresholdsAndActiveCap()
        {
            ChallengeWaveEntry entry = ChallengeWaveTableSO.FindDefaultEntry(2, ChallengeMode.NoDamage);
            var controller = new WaveEncounterController(entry, activeCap: 8);

            Assert.AreEqual(15, controller.TotalPlanned);
            while (controller.TryDequeueNext(out _)) { }
            Assert.AreEqual(5, controller.AliveCount);
            Assert.IsFalse(controller.Wave2Triggered);
            Assert.IsFalse(controller.Wave3Triggered);

            controller.NotifyEnemyDefeated();
            controller.NotifyEnemyDefeated();
            Assert.IsFalse(controller.Wave2Triggered);

            controller.NotifyEnemyDefeated();
            Assert.IsTrue(controller.Wave2Triggered);
            Assert.IsFalse(controller.Wave3Triggered);

            while (controller.TryDequeueNext(out _)) { }
            Assert.AreEqual(8, controller.AliveCount);
            Assert.AreEqual(2, controller.PendingCount);

            for (int i = 0; i < 3; i++)
            {
                controller.NotifyEnemyDefeated();
                while (controller.TryDequeueNext(out _)) { }
            }

            Assert.AreEqual(6, controller.DefeatedCount);
            Assert.IsFalse(controller.Wave3Triggered);

            controller.NotifyEnemyDefeated();
            Assert.AreEqual(7, controller.DefeatedCount);
            Assert.IsTrue(controller.Wave3Triggered);

            while (controller.AliveCount > 0 || controller.PendingCount > 0)
            {
                while (controller.TryDequeueNext(out _)) { }
                Assert.LessOrEqual(controller.AliveCount, 8);
                controller.NotifyEnemyDefeated();
            }

            Assert.IsTrue(controller.IsCompleted);
            Assert.AreEqual(15, controller.TotalSpawned);
            Assert.AreEqual(15, controller.DefeatedCount);
        }

        [Test]
        public void NoDamageChallenge_LethalHitFailsImmediately_WithoutSubtractingHp_WithoutReward_AndClearsTile()
        {
            SetupBoardOnChallengeTile(goldReward: 30, startingGold: 5);
            PlayerController player = CreatePlayer(currentHp: 12f, maxHp: 200f);
            WaveSpawner spawner = CreateSpawner();
            Assert.IsTrue(spawner.ConfigureChallengeEncounter(1, ChallengeMode.NoDamage));

            RoomController room = CreateRoomController();
            room.ConfigureChallenge(player, spawner, ChallengeMode.NoDamage, 0f);

            player.TakeDamage(55f);
            player.TakeDamage(45f);

            Assert.IsTrue(room.IsChallengeFailed);
            Assert.IsFalse(room.IsPlayerDefeated);
            Assert.AreEqual(12f, player.currentHP, 0.001f);
            Assert.AreEqual(12f, BoardRunState.PlayerCurrentHp, 0.001f);
            Assert.AreEqual(5, BoardRunState.Gold);
            Assert.IsTrue(BoardRunState.HasActiveRun);
            Assert.IsTrue(BoardRunState.Current.LandedTileCompleted);
            CollectionAssert.Contains(BoardRunState.Current.RemovePassedTiles(), 1);
        }

        [Test]
        public void NoDamageChallenge_DashInvulnerabilityDodgesHit_DoesNotFail()
        {
            SetupBoardOnChallengeTile();
            PlayerController player = CreatePlayer(currentHp: 150f);
            WaveSpawner spawner = CreateSpawner();
            spawner.ConfigureChallengeEncounter(1, ChallengeMode.NoDamage);

            RoomController room = CreateRoomController();
            room.ConfigureChallenge(player, spawner, ChallengeMode.NoDamage, 0f);

            player.GrantInvulnerability(0.25f);
            player.TakeDamage(45f);
            Assert.IsFalse(room.IsChallengeFailed);
            Assert.AreEqual(150f, player.currentHP, 0.001f);

            player.GrantInvulnerability(0f);
            player.TakeDamage(45f);
            Assert.IsTrue(room.IsChallengeFailed);
            Assert.AreEqual(150f, player.currentHP, 0.001f);
        }

        [Test]
        public void TimerChallenge_TimeoutFailsWithoutReward_KeepsLostHp_ClearsBurn_AndRemovesTile()
        {
            SetupBoardOnChallengeTile(goldReward: 30, startingGold: 10);
            PlayerController player = CreatePlayer(currentHp: 200f, maxHp: 200f, defense: 15f);
            WaveSpawner spawner = CreateSpawner();
            spawner.ConfigureChallengeEncounter(1, ChallengeMode.Timer);

            RoomController room = CreateRoomController();
            room.ConfigureChallenge(player, spawner, ChallengeMode.Timer, 120f);

            player.TakeDamage(45f);
            float expectedRemainingHp = player.currentHP;
            Assert.Less(expectedRemainingHp, 200f);

            PlayerBurnStatus burn = PlayerBurnStatus.GetOrAdd(player.gameObject);
            burn.ApplyBurn(4f, 5f);
            Assert.IsTrue(burn.IsBurning);

            room.TickRoom(120f);

            Assert.IsTrue(room.IsChallengeFailed);
            Assert.IsFalse(burn.IsBurning);
            Assert.AreEqual(expectedRemainingHp, BoardRunState.PlayerCurrentHp, 0.001f);
            Assert.AreEqual(10, BoardRunState.Gold);
            Assert.IsTrue(BoardRunState.Current.LandedTileCompleted);

            player.TakeDamage(45f);
            Assert.AreEqual(expectedRemainingHp, player.currentHP, 0.001f);
        }

        [Test]
        public void ChallengeRoom_VictoryGrants30Gold_AndTimerDeathTriggersRunDefeat()
        {
            SetupBoardOnChallengeTile(goldReward: 30, startingGold: 10);
            PlayerController player = CreatePlayer(currentHp: 180f);
            WaveSpawner spawner = CreateSpawner();
            spawner.ConfigureChallengeEncounter(1, ChallengeMode.Timer);

            RoomController room = CreateRoomController();
            room.ConfigureChallenge(player, spawner, ChallengeMode.Timer, 120f);

            while (!spawner.IsEncounterCompleted)
            {
                while (spawner.Encounter.TryDequeueNext(out _)) { }
                spawner.Encounter.NotifyEnemyDefeated();
            }

            room.TickRoom(1f);

            Assert.IsTrue(room.IsRoomCompleted);
            Assert.IsFalse(room.IsChallengeFailed);
            Assert.AreEqual(40, BoardRunState.Gold);
            Assert.IsTrue(BoardRunState.Current.LandedTileCompleted);

            BoardRunState.EndRun();
            SetupBoardOnChallengeTile(goldReward: 30, startingGold: 10);
            PlayerController dyingPlayer = CreatePlayer(currentHp: 50f);
            WaveSpawner spawner2 = CreateSpawner();
            spawner2.ConfigureChallengeEncounter(1, ChallengeMode.Timer);

            RoomController room2 = CreateRoomController();
            room2.ConfigureChallenge(dyingPlayer, spawner2, ChallengeMode.Timer, 120f);

            dyingPlayer.currentHP = 0f;
            room2.TickRoom(120f);

            Assert.IsTrue(room2.IsPlayerDefeated);
            Assert.IsFalse(room2.IsChallengeFailed);
            Assert.IsFalse(BoardRunState.HasActiveRun);
        }

        [Test]
        public void CombatHud_FormatCountdown_HandlesBoundaries()
        {
            Assert.AreEqual("02:00", CombatHud.FormatCountdown(120f));
            Assert.AreEqual("03:30", CombatHud.FormatCountdown(210f));
            Assert.AreEqual("05:00", CombatHud.FormatCountdown(300f));
            Assert.AreEqual("00:01", CombatHud.FormatCountdown(0.2f));
            Assert.AreEqual("00:00", CombatHud.FormatCountdown(0f));
        }
    }
}
