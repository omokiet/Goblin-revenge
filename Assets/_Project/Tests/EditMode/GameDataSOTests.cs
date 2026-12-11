using GoblinRevenge.Combat;
using GoblinRevenge.Data;
using NUnit.Framework;
using UnityEditor;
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
        public void ApplyDefense_UsesDefenseFormulaWithK100()
        {
            // Công thức dùng chung cho Player (PlayerController.TakeDamage) và mọi quái.
            // 100 * (100 / (100 + 25)) = 80
            Assert.AreEqual(80f, DamageCalculator.ApplyDefense(100f, 25f), 0.0001f);
            Assert.AreEqual(80f, DamageCalculator.ApplyDefense(100f, 25f, 100f), 0.0001f);
            Assert.AreEqual(0f, DamageCalculator.ApplyDefense(-10f, 25f), 0.0001f);
            Assert.AreEqual(100f, DamageCalculator.ApplyDefense(100f, -5f), 0.0001f);
        }

        [Test]
        public void StoneAssets_MatchFinalizedGddValues()
        {
            StoneDataSO fire = AssetDatabase.LoadAssetAtPath<StoneDataSO>("Assets/_Project/Data/Stones/SO_Stone_Fire.asset");
            Assert.IsNotNull(fire);
            Assert.AreEqual(StoneType.Fire, fire.Type);
            Assert.IsFalse(fire.IgnoreDefense);
            Assert.AreEqual(0.20f, fire.GetLevelStats(1).TriggerChance, 0.0001f);
            Assert.AreEqual(0.30f, fire.GetLevelStats(2).TriggerChance, 0.0001f);
            Assert.AreEqual(0.40f, fire.GetLevelStats(3).TriggerChance, 0.0001f);
            for (int level = 1; level <= 3; level++)
            {
                StoneLevelStats s = fire.GetLevelStats(level);
                Assert.AreEqual(4, s.DamagePerSecond);
                Assert.AreEqual(3f, s.Duration, 0.0001f);
            }

            StoneDataSO ice = AssetDatabase.LoadAssetAtPath<StoneDataSO>("Assets/_Project/Data/Stones/SO_Stone_Ice.asset");
            Assert.IsNotNull(ice);
            Assert.AreEqual(StoneType.Ice, ice.Type);
            for (int level = 1; level <= 3; level++)
            {
                Assert.AreEqual(1f, ice.GetLevelStats(level).TriggerChance, 0.0001f);
            }
            Assert.AreEqual(0.30f, ice.GetLevelStats(1).SlowPercent, 0.0001f);
            Assert.AreEqual(0.40f, ice.GetLevelStats(2).SlowPercent, 0.0001f);
            Assert.AreEqual(0.50f, ice.GetLevelStats(3).SlowPercent, 0.0001f);
            Assert.AreEqual(2f, ice.GetLevelStats(1).Duration, 0.0001f);
            Assert.AreEqual(2.5f, ice.GetLevelStats(2).Duration, 0.0001f);
            Assert.AreEqual(3f, ice.GetLevelStats(3).Duration, 0.0001f);

            StoneDataSO poison = AssetDatabase.LoadAssetAtPath<StoneDataSO>("Assets/_Project/Data/Stones/SO_Stone_Poison.asset");
            Assert.IsNotNull(poison);
            Assert.AreEqual(StoneType.Poison, poison.Type);
            Assert.IsTrue(poison.IgnoreDefense);
            for (int level = 1; level <= 3; level++)
            {
                StoneLevelStats s = poison.GetLevelStats(level);
                Assert.AreEqual(0.40f, s.TriggerChance, 0.0001f);
                Assert.AreEqual(2, s.DamagePerSecond);
                Assert.AreEqual(6f, s.Duration, 0.0001f);
            }
            Assert.AreEqual(3, poison.GetLevelStats(1).MaxStacks);
            Assert.AreEqual(4, poison.GetLevelStats(2).MaxStacks);
            Assert.AreEqual(5, poison.GetLevelStats(3).MaxStacks);

            StoneDataSO lightning = AssetDatabase.LoadAssetAtPath<StoneDataSO>("Assets/_Project/Data/Stones/SO_Stone_Lightning.asset");
            Assert.IsNotNull(lightning);
            Assert.AreEqual(StoneType.Lightning, lightning.Type);
            for (int level = 1; level <= 3; level++)
            {
                StoneLevelStats s = lightning.GetLevelStats(level);
                Assert.AreEqual(0.70f, s.TriggerChance, 0.0001f);
                Assert.AreEqual(level, s.ChainTargets);
            }
            Assert.AreEqual(0.40f, lightning.GetLevelStats(1).ChainDamageMultiplier, 0.0001f);
            Assert.AreEqual(0.50f, lightning.GetLevelStats(2).ChainDamageMultiplier, 0.0001f);
            Assert.AreEqual(0.60f, lightning.GetLevelStats(3).ChainDamageMultiplier, 0.0001f);
        }
    }
}
