using System;
using System.Collections.Generic;
using GoblinRevenge.Board;
using GoblinRevenge.Combat;
using GoblinRevenge.Data;
using GoblinRevenge.Enemies;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GoblinRevenge.Tests.EditMode
{
    public class DraconicKnightTests
    {
        private const string DraconicDataPath = "Assets/_Project/Data/Enemies/SO_Enemy_DraconicKnight.asset";

        private readonly List<Object> createdObjects = new List<Object>();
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
                    Object.DestroyImmediate(createdObjects[i]);
                }
            }

            createdObjects.Clear();
        }

        [Test]
        public void EnemyDataAsset_DraconicKnight_MatchesGddStats()
        {
            EnemyDataSO data = AssetDatabase.LoadAssetAtPath<EnemyDataSO>(DraconicDataPath);
            Assert.IsNotNull(data, "Phải tồn tại SO_Enemy_DraconicKnight.asset");

            Assert.AreEqual(EnemyType.DraconicKnight, data.Type);
            Assert.AreEqual(200, data.MaxHp);
            Assert.AreEqual(22, data.Defense);
            Assert.AreEqual(27, data.BaseDamage);
            Assert.IsTrue(data.UnblockableBasicAttack);
            Assert.IsFalse(data.BasicAttackInterruptedByHeavy);
            Assert.AreEqual(18, data.SpecialDamage);
            Assert.AreEqual(8f, data.SpecialCooldown, 0.001f);
            Assert.AreEqual(5f, data.SpecialDuration, 0.001f);
            Assert.AreEqual(2, data.TickDamagePerSecond);
        }

        [Test]
        public void DraconicKnightEnemy_TakeDamageAndStatusTarget_WorkWithDefenseAndStones()
        {
            var go = new GameObject("DraconicKnight_Test");
            createdObjects.Add(go);
            DraconicKnightEnemy knight = go.AddComponent<DraconicKnightEnemy>();

            EnemyDataSO data = ScriptableObject.CreateInstance<EnemyDataSO>();
            data.MaxHp = 260;
            data.Defense = 30;
            data.BaseDamage = 45;
            data.UnblockableBasicAttack = true;
            data.BasicAttackInterruptedByHeavy = false;
            createdObjects.Add(data);

            knight.ApplyEnemyData(data);

            Assert.IsTrue(knight is IDamageable);
            Assert.IsTrue(knight is IHealthReadable);
            Assert.IsTrue(knight is IStatusTarget);
            Assert.AreEqual(260f, knight.CurrentHp, 0.001f);
            Assert.AreEqual(30f, knight.DefenseValue, 0.001f);
            Assert.IsTrue(knight.UnblockableBasicAttack);
            Assert.IsFalse(knight.BasicAttackInterruptedByHeavy);

            // Sát thương vật lý 130 với DEF 30 => 130 * 100 / 130 = 100.
            knight.TakeDamage(130f, isHeavyAttack: true);
            Assert.AreEqual(160f, knight.CurrentHp, 0.01f);

            // Sát thương trạng thái bỏ qua DEF (Độc/Điện) trừ thẳng.
            knight.ApplyStatusDamage(20f, ignoreDefense: true);
            Assert.AreEqual(140f, knight.CurrentHp, 0.01f);

            // Sát thương trạng thái có tính DEF (Lửa): 13 * 100 / 130 = 10.
            knight.ApplyStatusDamage(13f, ignoreDefense: false);
            Assert.AreEqual(130f, knight.CurrentHp, 0.01f);

            // Làm chậm từ Stone Băng bị giới hạn trong [0.1, 1].
            knight.SetSlowMultiplier(0.6f);
            Assert.AreEqual(0.6f, knight.SlowMultiplier, 0.001f);
            knight.SetSlowMultiplier(0f);
            Assert.AreEqual(0.1f, knight.SlowMultiplier, 0.001f);
            knight.SetSlowMultiplier(2f);
            Assert.AreEqual(1f, knight.SlowMultiplier, 0.001f);

            int diedCount = 0;
            knight.OnDied += _ => diedCount++;
            knight.ApplyStatusDamage(500f, ignoreDefense: true);
            Assert.IsFalse(knight.IsAlive);
            Assert.AreEqual(0f, knight.CurrentHp, 0.001f);
            Assert.AreEqual(1, diedCount);

            // Đánh thêm sau khi chết không gọi OnDied lần 2.
            knight.TakeDamage(100f);
            Assert.AreEqual(1, diedCount);
        }

        [Test]
        public void DraconicKnightEnemy_DecisionHelpers_CoverAllBranches()
        {
            // Kiểm tra điều kiện tung Fireball.
            Assert.IsTrue(DraconicKnightEnemy.CanCastFireball(new Vector2(5f, 0.5f), 2.4f, 9.5f, 1.25f, true, true));
            Assert.IsFalse(DraconicKnightEnemy.CanCastFireball(new Vector2(5f, 0.5f), 2.4f, 9.5f, 1.25f, false, true));
            Assert.IsFalse(DraconicKnightEnemy.CanCastFireball(new Vector2(5f, 0.5f), 2.4f, 9.5f, 1.25f, true, false));
            Assert.IsFalse(DraconicKnightEnemy.CanCastFireball(new Vector2(1.5f, 0f), 2.4f, 9.5f, 1.25f, true, true));
            Assert.IsFalse(DraconicKnightEnemy.CanCastFireball(new Vector2(12f, 0f), 2.4f, 9.5f, 1.25f, true, true));
            Assert.IsFalse(DraconicKnightEnemy.CanCastFireball(new Vector2(5f, 2f), 2.4f, 9.5f, 1.25f, true, true));

            // Kiểm tra điều kiện Dash áp sát.
            Assert.IsTrue(DraconicKnightEnemy.CanDashToTarget(new Vector2(-5f, 0.8f), 3.2f, 8.5f, 1.25f, true));
            Assert.IsFalse(DraconicKnightEnemy.CanDashToTarget(new Vector2(-5f, 0.8f), 3.2f, 8.5f, 1.25f, false));
            Assert.IsFalse(DraconicKnightEnemy.CanDashToTarget(new Vector2(2f, 0f), 3.2f, 8.5f, 1.25f, true));
            Assert.IsFalse(DraconicKnightEnemy.CanDashToTarget(new Vector2(10f, 0f), 3.2f, 8.5f, 1.25f, true));
            Assert.IsFalse(DraconicKnightEnemy.CanDashToTarget(new Vector2(5f, 2f), 3.2f, 8.5f, 1.25f, true));

            // Kiểm tra không bị Heavy Attack cắt chiêu khi canBeInterruptedByHeavy = false.
            Assert.IsFalse(DraconicKnightEnemy.ShouldCancelAttackOnHeavyHit(true, true, false));
            Assert.IsFalse(DraconicKnightEnemy.ShouldCancelAttackOnHeavyHit(true, false, true));
            Assert.IsFalse(DraconicKnightEnemy.ShouldCancelAttackOnHeavyHit(false, true, true));
            Assert.IsTrue(DraconicKnightEnemy.ShouldCancelAttackOnHeavyHit(true, true, true));

            // Kiểm tra cầu lửa bay thẳng ngang theo hướng mặt đã khóa (không đuổi theo Player).
            Vector2 rightDir = DraconicKnightEnemy.ComputeFireballDirection(1f);
            Assert.AreEqual(1f, rightDir.x, 0.001f);
            Assert.AreEqual(0f, rightDir.y, 0.001f);

            Vector2 leftDir = DraconicKnightEnemy.ComputeFireballDirection(-1f);
            Assert.AreEqual(-1f, leftDir.x, 0.001f);
            Assert.AreEqual(0f, leftDir.y, 0.001f);

            Vector2 zeroFallback = DraconicKnightEnemy.ComputeFireballDirection(0f);
            Assert.AreEqual(1f, zeroFallback.x, 0.001f);
            Assert.AreEqual(0f, zeroFallback.y, 0.001f);
        }

        private PlayerController CreateTestPlayer(float maxHp = 100f, float defense = 0f)
        {
            PlayerDataSO playerData = ScriptableObject.CreateInstance<PlayerDataSO>();
            playerData.MaxHp = maxHp;
            playerData.Defense = defense;
            playerData.DefenseConstantK = 100f;
            createdObjects.Add(playerData);

            var go = new GameObject("Player_StatusTest");
            createdObjects.Add(go);
            PlayerController player = go.AddComponent<PlayerController>();
            player.playerData = playerData;
            player.currentHP = maxHp;
            BoardRunState.SavePlayerHp(maxHp, maxHp);
            return player;
        }

        [Test]
        public void PlayerController_ApplyStatusDamage_AppliesDefenseIgnoresDashIframeAndStopsAtZero()
        {
            // DEF 25 (K = 100): 10 * (100 / 125) = 8 sát thương mỗi tick.
            PlayerController player = CreateTestPlayer(maxHp: 20f, defense: 25f);

            // I-frame từ Dash không chặn sát thương trạng thái (Burn).
            player.GrantInvulnerability(5f);
            Assert.IsTrue(player.IsInvulnerable);

            float firstTick = player.ApplyStatusDamage(10f, ignoreDefense: false);
            Assert.AreEqual(8f, firstTick, 0.001f);
            Assert.AreEqual(12f, player.currentHP, 0.001f);
            Assert.AreEqual(12f, BoardRunState.PlayerCurrentHp, 0.001f);

            // Sát thương tiếp theo kết liễu Player về 0 HP; sau khi chết không trừ thêm.
            float secondTick = player.ApplyStatusDamage(20f, ignoreDefense: false);
            Assert.AreEqual(16f, secondTick, 0.001f);
            Assert.AreEqual(0f, player.currentHP, 0.001f);
            Assert.AreEqual(0f, player.ApplyStatusDamage(10f, ignoreDefense: false), 0.001f);
        }

        [Test]
        public void PlayerBurnStatus_TicksFiveSeconds_RefreshesWithoutStacking_AndStopsOnDeath()
        {
            Assert.IsNull(PlayerBurnStatus.GetOrAdd(null));

            PlayerController target = CreateTestPlayer(maxHp: 100f, defense: 0f);

            PlayerBurnStatus burn = PlayerBurnStatus.GetOrAdd(target.gameObject);
            Assert.IsNotNull(burn);

            // Tham số không hợp lệ bị bỏ qua.
            burn.ApplyBurn(0f, 5f);
            burn.ApplyBurn(4f, 0f);
            Assert.IsFalse(burn.IsBurning);

            int firePopupCount = 0;
            damageHandler = (_, _, element) =>
            {
                if (element == StoneType.Fire)
                {
                    firePopupCount++;
                }
            };
            CombatDamageEvents.DamagePopped += damageHandler;

            // Áp dụng Burn 4 HP/giây trong 5 giây (theo GDD Draconic Knight).
            burn.ApplyBurn(4f, 5f);
            Assert.IsTrue(burn.IsBurning);
            Assert.AreEqual(4f, burn.DamagePerSecond, 0.001f);

            // Gọi lại ApplyBurn ở giây thứ 1 làm mới thời gian nhưng không nhân đôi DPS.
            burn.Tick(1f);
            Assert.AreEqual(96f, target.currentHP, 0.001f);
            burn.ApplyBurn(4f, 5f);
            Assert.AreEqual(4f, burn.DamagePerSecond, 0.001f);

            for (int i = 0; i < 5; i++)
            {
                burn.Tick(1f);
            }

            Assert.AreEqual(76f, target.currentHP, 0.001f);
            Assert.AreEqual(6, firePopupCount);
            Assert.IsFalse(burn.IsBurning);

            // Sai số float khi cộng dồn frame nhỏ không làm hụt tick thứ 5 ở mốc 5 giây.
            target.currentHP = 100f;
            burn.ApplyBurn(4f, 5f);
            for (int frame = 0; frame < 300; frame++)
            {
                burn.Tick(1f / 60f);
            }

            Assert.AreEqual(80f, target.currentHP, 0.001f);
            Assert.IsFalse(burn.IsBurning);

            // Mục tiêu chết giữa chừng thì Burn tự hủy ngay.
            target.currentHP = 3f;
            burn.ApplyBurn(4f, 5f);
            burn.Tick(1f);
            Assert.AreEqual(0f, target.currentHP, 0.001f);
            Assert.IsFalse(burn.IsBurning);
        }
    }
}
