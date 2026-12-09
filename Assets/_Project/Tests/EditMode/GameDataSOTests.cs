using GoblinRevenge.Data;
using NUnit.Framework;
using UnityEngine;

namespace GoblinRevenge.Tests.EditMode
{
    public class GameDataSOTests
    {
        [Test]
        public void ApplyHpPenalty_NeverDropsBelowOne()
        {
            BoardTileDataSO tile = ScriptableObject.CreateInstance<BoardTileDataSO>();
            tile.HpPenalty = 15;
            tile.MinHpAfterPenalty = 1;

            Assert.AreEqual(85, tile.ApplyHpPenalty(100));
            Assert.AreEqual(1, tile.ApplyHpPenalty(10));
            Assert.AreEqual(1, tile.ApplyHpPenalty(1));

            Object.DestroyImmediate(tile);
        }

        [Test]
        public void GetLevelStats_ClampsOutOfRangeLevels()
        {
            StoneDataSO stone = ScriptableObject.CreateInstance<StoneDataSO>();
            stone.Levels = new[]
            {
                new StoneLevelStats { TriggerChance = 0.20f },
                new StoneLevelStats { TriggerChance = 0.30f },
                new StoneLevelStats { TriggerChance = 0.40f }
            };

            Assert.AreEqual(0.20f, stone.GetLevelStats(0).TriggerChance, 0.0001f);
            Assert.AreEqual(0.30f, stone.GetLevelStats(2).TriggerChance, 0.0001f);
            Assert.AreEqual(0.40f, stone.GetLevelStats(99).TriggerChance, 0.0001f);

            Object.DestroyImmediate(stone);
        }

        [Test]
        public void CardCanTargetTile_RespectsRangeClearedFixedAndBoss()
        {
            CardDataSO raidCard = ScriptableObject.CreateInstance<CardDataSO>();
            raidCard.Group = CardGroup.Landing;
            raidCard.EffectType = CardEffectType.MoveToTileType;
            raidCard.MaxStepRange = 5;
            raidCard.TargetTileTypes = new[] { BoardTileType.MonsterRoom };

            Assert.IsTrue(raidCard.CanTargetTile(BoardTileType.MonsterRoom, 5, isCleared: false, isFixedPosition: false));
            Assert.IsFalse(raidCard.CanTargetTile(BoardTileType.MonsterRoom, 6, isCleared: false, isFixedPosition: false));
            Assert.IsFalse(raidCard.CanTargetTile(BoardTileType.MonsterRoom, 2, isCleared: true, isFixedPosition: false));
            Assert.IsFalse(raidCard.CanTargetTile(BoardTileType.Boss, 2, isCleared: false, isFixedPosition: true));

            CardDataSO restCard = ScriptableObject.CreateInstance<CardDataSO>();
            restCard.Group = CardGroup.Landing;
            restCard.EffectType = CardEffectType.MoveToTileType;
            restCard.MaxStepRange = 6;
            restCard.TargetTileTypes = new[] { BoardTileType.HealAndShop };

            Assert.IsTrue(restCard.CanTargetTile(BoardTileType.HealAndShop, 3, isCleared: false, isFixedPosition: true));

            CardDataSO changeCard = ScriptableObject.CreateInstance<CardDataSO>();
            changeCard.Group = CardGroup.BoardTransform;
            changeCard.EffectType = CardEffectType.ChangeTileType;

            Assert.IsFalse(changeCard.CanTargetTile(BoardTileType.HealAndShop, 3, isCleared: false, isFixedPosition: true));
            Assert.IsTrue(changeCard.CanTargetTile(BoardTileType.MinusHP, 3, isCleared: false, isFixedPosition: false));

            Object.DestroyImmediate(raidCard);
            Object.DestroyImmediate(restCard);
            Object.DestroyImmediate(changeCard);
        }

        [Test]
        public void CalculateDamageTaken_UsesDefenseFormulaWithK100()
        {
            PlayerDataSO player = ScriptableObject.CreateInstance<PlayerDataSO>();
            player.Defense = 25f;
            player.DefenseConstantK = 100f;

            // 100 * (100 / (100 + 25)) = 80
            Assert.AreEqual(80f, player.CalculateDamageTaken(100f), 0.0001f);
            Assert.AreEqual(0f, player.CalculateDamageTaken(-10f), 0.0001f);

            Object.DestroyImmediate(player);
        }
    }
}
