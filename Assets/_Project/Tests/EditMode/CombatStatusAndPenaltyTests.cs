using System;
using System.Collections;
using System.Collections.Generic;
using GoblinRevenge.Board;
using GoblinRevenge.Combat;
using GoblinRevenge.Data;
using GoblinRevenge.Enemies;
using GoblinRevenge.UI;
using NUnit.Framework;
using UnityEngine;

namespace GoblinRevenge.Tests.EditMode
{
    public class CombatStatusAndPenaltyTests
    {
        private class DummyStatusEnemy : MonoBehaviour, IDamageable, IHealthReadable, IStatusTarget
        {
            public float CurrentHp { get; set; } = 100f;
            public float MaxHp { get; set; } = 100f;
            public bool IsAlive => CurrentHp > 0f;
            public float DefenseValue { get; set; }
            public float SlowMultiplier { get; private set; } = 1f;
            public bool BlockLightAttacks { get; set; }

            public void TakeDamage(float rawDamage, bool isHeavyAttack = false)
            {
                if (!IsAlive) return;
                if (BlockLightAttacks && !isHeavyAttack) return;

                CurrentHp = Mathf.Max(0f, CurrentHp - DamageCalculator.ApplyDefense(rawDamage, DefenseValue));
            }

            public void ApplyStatusDamage(float damage, bool ignoreDefense)
            {
                if (!IsAlive) return;

                float actual = ignoreDefense ? Mathf.Max(0f, damage) : DamageCalculator.ApplyDefense(damage, DefenseValue);
                CurrentHp = Mathf.Max(0f, CurrentHp - actual);
            }

            public void SetSlowMultiplier(float multiplier)
            {
                SlowMultiplier = multiplier;
            }
        }

        private readonly List<UnityEngine.Object> createdObjects = new List<UnityEngine.Object>();
        private Action<Vector3, float, StoneType?> damageHandler;

        [TearDown]
        public void TearDown()
        {
            if (damageHandler != null)
            {
                CombatDamageEvents.DamagePopped -= damageHandler;
                damageHandler = null;
            }

            BoardRunState.EndRun();

            for (int i = createdObjects.Count - 1; i >= 0; i--)
            {
                if (createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(createdObjects[i]);
                }
            }

            createdObjects.Clear();
        }

        private GameObject TrackGo(string name, Vector3 position = default)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            createdObjects.Add(go);
            return go;
        }

        private DummyStatusEnemy CreateDummyEnemy(string name, float hp, float defense = 0f, Vector3 position = default)
        {
            GameObject go = TrackGo(name, position);
            DummyStatusEnemy enemy = go.AddComponent<DummyStatusEnemy>();
            enemy.MaxHp = hp;
            enemy.CurrentHp = hp;
            enemy.DefenseValue = defense;
            return enemy;
        }

        private StoneDataSO CreateStone(string id, StoneType type, bool ignoreDefense, params StoneLevelStats[] levels)
        {
            StoneDataSO stone = ScriptableObject.CreateInstance<StoneDataSO>();
            stone.StoneId = id;
            stone.DisplayName = id;
            stone.Type = type;
            stone.IgnoreDefense = ignoreDefense;
            stone.Levels = levels;
            createdObjects.Add(stone);
            return stone;
        }

        private CardDataSO CreateCard(string id)
        {
            CardDataSO card = ScriptableObject.CreateInstance<CardDataSO>();
            card.CardId = id;
            card.DisplayName = id;
            card.Description = id;
            createdObjects.Add(card);
            return card;
        }

        [Test]
        public void JesterEnemy_ImplementsIStatusTarget_ReceivesSlowAndLightningChain()
        {
            GameObject jesterGo = TrackGo("Jester", new Vector3(2f, 0f, 0f));
            JesterEnemy jester = jesterGo.AddComponent<JesterEnemy>();
            Assert.IsTrue(jester is IStatusTarget);

            IStatusTarget statusTarget = jester;
            Assert.AreEqual(0f, statusTarget.DefenseValue, 0.0001f);

            StoneDataSO ice = CreateStone("ice", StoneType.Ice, false, new StoneLevelStats
            {
                TriggerChance = 1.1f,
                SlowPercent = 0.40f,
                Duration = 2f
            });
            EnemyStatusController jesterStatus = EnemyStatusController.GetOrAdd(jesterGo);
            jesterStatus.ApplyStoneHit(ice, 1, 10f);
            Assert.IsTrue(jesterStatus.IsSlowed);

            DummyStatusEnemy primary = CreateDummyEnemy("Primary", 100f, 0f, Vector3.zero);
            StoneDataSO lightning = CreateStone("lightning", StoneType.Lightning, false, new StoneLevelStats
            {
                TriggerChance = 1.1f,
                ChainTargets = 1,
                ChainDamageMultiplier = 0.50f
            });
            EnemyStatusController primaryStatus = EnemyStatusController.GetOrAdd(primary.gameObject);
            primaryStatus.ApplyStoneHit(lightning, 1, 20f);

            Assert.AreEqual(20f, jester.CurrentHp, 0.0001f);
            Assert.IsTrue(jesterStatus.IsShocked);
        }

        [Test]
        public void ResolveHitOnTarget_BlockedLightAttack_SkipsPopupAndStone_HeavyBreaksThrough()
        {
            DummyStatusEnemy enemy = CreateDummyEnemy("GuardingEnemy", 100f, 0f);
            enemy.BlockLightAttacks = true;

            StoneDataSO ice = CreateStone("ice", StoneType.Ice, false, new StoneLevelStats
            {
                TriggerChance = 1.1f,
                SlowPercent = 0.30f,
                Duration = 2f
            });
            BoardRunState.Inventory.AddStone(ice);

            int popupCount = 0;
            float lastPopupDamage = 0f;
            damageHandler = (_, amount, _) =>
            {
                popupCount++;
                lastPopupDamage = amount;
            };
            CombatDamageEvents.DamagePopped += damageHandler;

            bool lightHit = PlayerController.ResolveHitOnTarget(enemy, 10f, isHeavyAttack: false);
            Assert.IsFalse(lightHit);
            Assert.AreEqual(0, popupCount);
            Assert.AreEqual(100f, enemy.CurrentHp, 0.0001f);
            Assert.IsNull(enemy.GetComponent<EnemyStatusController>());

            bool heavyHit = PlayerController.ResolveHitOnTarget(enemy, 25f, isHeavyAttack: true);
            Assert.IsTrue(heavyHit);
            Assert.AreEqual(1, popupCount);
            Assert.AreEqual(25f, lastPopupDamage, 0.0001f);
            Assert.AreEqual(75f, enemy.CurrentHp, 0.0001f);
            EnemyStatusController status = enemy.GetComponent<EnemyStatusController>();
            Assert.IsNotNull(status);
            Assert.IsTrue(status.IsSlowed);
        }

        [Test]
        public void EnemyStatusController_FireAndIce_ApplyDefenseSlowAndExpire()
        {
            DummyStatusEnemy enemy = CreateDummyEnemy("Enemy", 100f, defense: 100f);
            StoneDataSO fire = CreateStone("fire", StoneType.Fire, false, new StoneLevelStats
            {
                TriggerChance = 1.1f,
                DamagePerSecond = 4,
                Duration = 3f
            });
            StoneDataSO ice = CreateStone("ice", StoneType.Ice, false, new StoneLevelStats
            {
                TriggerChance = 1.1f,
                SlowPercent = 0.40f,
                Duration = 2.5f
            });

            EnemyStatusController status = EnemyStatusController.GetOrAdd(enemy.gameObject);
            status.ApplyStoneHit(fire, 1, 10f);
            status.ApplyStoneHit(ice, 1, 10f);

            Assert.IsTrue(status.IsBurning);
            Assert.IsTrue(status.IsSlowed);
            Assert.AreEqual(0.60f, enemy.SlowMultiplier, 0.0001f);

            status.Tick(1f);
            status.Tick(1f);
            status.Tick(1f);

            Assert.AreEqual(94f, enemy.CurrentHp, 0.0001f);
            Assert.IsFalse(status.IsBurning);
            Assert.IsFalse(status.IsSlowed);
            Assert.AreEqual(1f, enemy.SlowMultiplier, 0.0001f);
        }

        [Test]
        public void EnemyStatusController_Poison_EscalatesByTwoIgnoresDefenseAndCapsStacks()
        {
            DummyStatusEnemy enemy = CreateDummyEnemy("PoisonTarget", 100f, defense: 100f);
            StoneDataSO poison = CreateStone("poison", StoneType.Poison, true, new StoneLevelStats
            {
                TriggerChance = 1.1f,
                DamagePerSecond = 2,
                Duration = 6f,
                MaxStacks = 3
            });

            EnemyStatusController status = EnemyStatusController.GetOrAdd(enemy.gameObject);
            status.ApplyStoneHit(poison, 1, 10f);

            for (int second = 0; second < 6; second++)
            {
                status.Tick(1f);
            }

            Assert.AreEqual(58f, enemy.CurrentHp, 0.0001f);
            Assert.AreEqual(0, status.PoisonStacksCount);

            for (int i = 0; i < 4; i++)
            {
                status.ApplyStoneHit(poison, 1, 10f);
            }

            Assert.AreEqual(3, status.PoisonStacksCount);
        }

        [Test]
        public void EnemyStatusController_Lightning_ChainsNearestLivingAcrossRoomWithoutDoubleDefense()
        {
            DummyStatusEnemy primary = CreateDummyEnemy("Primary", 100f, 0f, Vector3.zero);
            DummyStatusEnemy dead = CreateDummyEnemy("Dead", 0f, 100f, new Vector3(1f, 0f, 0f));
            DummyStatusEnemy near = CreateDummyEnemy("Near", 100f, 100f, new Vector3(2f, 0f, 0f));
            DummyStatusEnemy far = CreateDummyEnemy("Far", 100f, 100f, new Vector3(18f, 0f, 0f));

            StoneDataSO lightningSingle = CreateStone("lightning_single", StoneType.Lightning, false, new StoneLevelStats
            {
                TriggerChance = 1.1f,
                ChainTargets = 1,
                ChainDamageMultiplier = 0.50f
            });

            EnemyStatusController status = EnemyStatusController.GetOrAdd(primary.gameObject);
            status.ApplyStoneHit(lightningSingle, 1, 20f);

            Assert.AreEqual(0f, dead.CurrentHp, 0.0001f);
            Assert.AreEqual(90f, near.CurrentHp, 0.0001f);
            Assert.AreEqual(100f, far.CurrentHp, 0.0001f);

            EnemyStatusController nearStatus = near.GetComponent<EnemyStatusController>();
            Assert.IsNotNull(nearStatus);
            Assert.IsTrue(nearStatus.IsShocked);

            // Sét nảy toàn phòng (không giới hạn 4 unit) khi tăng số mục tiêu nảy.
            StoneDataSO lightningMulti = CreateStone("lightning_multi", StoneType.Lightning, false, new StoneLevelStats
            {
                TriggerChance = 1.1f,
                ChainTargets = 2,
                ChainDamageMultiplier = 0.50f
            });
            status.ApplyStoneHit(lightningMulti, 1, 20f);
            Assert.AreEqual(80f, near.CurrentHp, 0.0001f);
            Assert.AreEqual(90f, far.CurrentHp, 0.0001f);
        }

        [Test]
        public void EnemyStatusController_Tick_StopsPoisonWhenFireKillsTargetSameFrame()
        {
            DummyStatusEnemy enemy = CreateDummyEnemy("FragileTarget", 2f, defense: 0f);
            StoneDataSO fire = CreateStone("fire", StoneType.Fire, true, new StoneLevelStats
            {
                TriggerChance = 1.1f,
                DamagePerSecond = 4,
                Duration = 3f
            });
            StoneDataSO poison = CreateStone("poison", StoneType.Poison, true, new StoneLevelStats
            {
                TriggerChance = 1.1f,
                DamagePerSecond = 2,
                Duration = 6f,
                MaxStacks = 3
            });

            int poisonPopupCount = 0;
            damageHandler = (_, _, element) =>
            {
                if (element == StoneType.Poison)
                {
                    poisonPopupCount++;
                }
            };
            CombatDamageEvents.DamagePopped += damageHandler;

            EnemyStatusController status = EnemyStatusController.GetOrAdd(enemy.gameObject);
            status.ApplyStoneHit(fire, 1, 10f);
            status.ApplyStoneHit(poison, 1, 10f);

            status.Tick(1f);

            Assert.AreEqual(0f, enemy.CurrentHp, 0.0001f);
            Assert.AreEqual(0, poisonPopupCount);
        }

        [Test]
        public void PenaltyMenu_EmptySkips_PopulatedOffersMax2EachAndAppliesStoneOrCardPenalty()
        {
            GameObject uiGo = TrackGo("PenaltyMenuHost");
            PenaltyMenu menu = uiGo.AddComponent<PenaltyMenu>();

            IEnumerator emptyRoutine = menu.ShowAndWait();
            Assert.IsFalse(emptyRoutine.MoveNext());
            Assert.IsFalse(menu.IsOpen);

            StoneDataSO s1 = CreateStone("s1", StoneType.Fire, false);
            StoneDataSO s2 = CreateStone("s2", StoneType.Ice, false);
            StoneDataSO s3 = CreateStone("s3", StoneType.Poison, true);
            BoardRunState.Inventory.AddStone(s1);
            BoardRunState.Inventory.AddStone(s1);
            BoardRunState.Inventory.AddStone(s2);
            BoardRunState.Inventory.AddStone(s3);

            CardDataSO c1 = CreateCard("c1");
            CardDataSO c2 = CreateCard("c2");
            CardDataSO c3 = CreateCard("c3");
            BoardRunState.Inventory.AddCard(c1);
            BoardRunState.Inventory.AddCard(c2);
            BoardRunState.Inventory.AddCard(c3);

            int totalLevelBefore = BoardRunState.Inventory.GetStoneLevel(s1)
                + BoardRunState.Inventory.GetStoneLevel(s2)
                + BoardRunState.Inventory.GetStoneLevel(s3);
            int cardsBefore = BoardRunState.Inventory.CardCount;

            IEnumerator stonePickRoutine = menu.ShowAndWait();
            Assert.IsTrue(stonePickRoutine.MoveNext());
            Assert.IsTrue(menu.IsOpen);
            Assert.AreEqual(2, menu.OfferedStones.Count);
            Assert.AreEqual(2, menu.OfferedCards.Count);

            menu.ConfirmSelection(0);
            stonePickRoutine.MoveNext();

            int totalLevelAfter = BoardRunState.Inventory.GetStoneLevel(s1)
                + BoardRunState.Inventory.GetStoneLevel(s2)
                + BoardRunState.Inventory.GetStoneLevel(s3);
            Assert.AreEqual(totalLevelBefore - 1, totalLevelAfter);
            menu.Close();

            IEnumerator cardPickRoutine = menu.ShowAndWait();
            Assert.IsTrue(cardPickRoutine.MoveNext());
            int cardSlotIndex = menu.OfferedStones.Count;
            menu.ConfirmSelection(cardSlotIndex);
            cardPickRoutine.MoveNext();

            Assert.AreEqual(cardsBefore - 1, BoardRunState.Inventory.CardCount);
            menu.Close();
        }
    }
}
