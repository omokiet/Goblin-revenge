using System.Collections;
using GoblinRevenge.Board;
using GoblinRevenge.Data;
using GoblinRevenge.Enemies;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GoblinRevenge.Tests.PlayMode
{
    /// <summary>
    /// Luật cốt lõi của Boss King (GDD 3.6): sang Phase 2 tại 50% HP; đang thủ thì Light Attack bị chặn,
    /// Heavy Attack phá thế (Boss choáng và vẫn mất máu). Chạy ở PlayMode vì Boss cần Awake/Start/Coroutine.
    /// </summary>
    public class KingBossRulesTests
    {
        // Qua đoạn intro (1.4s) và bất tử lúc xuất hiện (0.7s).
        private const float IntroWait = 1.6f;

        private GameObject playerGo;
        private GameObject bossGo;
        private PlayerDataSO playerData;
        private KingBoss boss;

        [SetUp]
        public void SetUp()
        {
            BoardRunState.EndRun();

            playerGo = new GameObject("TestPlayer");
            playerGo.SetActive(false);
            PlayerController player = playerGo.AddComponent<PlayerController>();
            playerData = ScriptableObject.CreateInstance<PlayerDataSO>();
            player.playerData = playerData;
            playerGo.GetComponent<Rigidbody2D>().gravityScale = 0f;
            playerGo.SetActive(true);

            bossGo = new GameObject("TestKing");
            bossGo.transform.position = new Vector3(3f, 0f, 0f);
            bossGo.AddComponent<Rigidbody2D>().gravityScale = 0f;
            boss = bossGo.AddComponent<KingBoss>();
            boss.DebugAiPaused = true;
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(bossGo);
            Object.Destroy(playerGo);
            foreach (KingFxMarker fx in Object.FindObjectsByType<KingFxMarker>())
            {
                Object.Destroy(fx.gameObject);
            }

            Object.Destroy(playerData);
            BoardRunState.EndRun();
        }

        [UnityTest]
        public IEnumerator EntersPhase2_OnlyAtHalfHp()
        {
            yield return new WaitForSeconds(IntroWait);
            Assert.AreEqual(1, boss.Phase);
            Assert.AreEqual(950f, boss.MaxHp, 0.001f, "Chỉ số mặc định theo cấu hình cân bằng khi chưa gán EnemyDataSO.");

            // DEF 50: 500 * 100/150 ≈ 333.3 → còn ≈ 616.7 HP (> 475) → vẫn Phase 1.
            boss.TakeDamage(500f, isHeavyAttack: true);
            Assert.AreEqual(1, boss.Phase);

            // Thêm 200 → còn ≈ 416.7 HP (≤ 475) → Phase 2, bất tử trong lúc gầm chuyển phase.
            boss.TakeDamage(300f, isHeavyAttack: true);
            Assert.AreEqual(2, boss.Phase);
            Assert.IsTrue(boss.IsInvulnerable);
            Assert.IsTrue(boss.IsAlive);
        }

        [UnityTest]
        public IEnumerator Guard_BlocksLightAttack_HeavyAttackBreaksGuard()
        {
            yield return new WaitForSeconds(IntroWait);
            float hp = boss.CurrentHp;

            Assert.IsTrue(boss.DebugForceAction(KingBoss.DebugAction.Guard));
            Assert.IsTrue(boss.IsGuarding);
            boss.TakeDamage(50f, isHeavyAttack: false);
            Assert.AreEqual(hp, boss.CurrentHp, 0.001f, "Light Attack vào thế thủ phải bị chặn hoàn toàn.");

            Assert.IsTrue(boss.DebugForceAction(KingBoss.DebugAction.Guard));
            Assert.IsTrue(boss.IsGuarding);
            boss.TakeDamage(50f, isHeavyAttack: true);
            Assert.Less(boss.CurrentHp, hp, "Heavy Attack phá thế vẫn gây sát thương.");
            Assert.AreEqual("Stunned", boss.DebugStateLabel, "Phá thế thì Boss bị choáng.");
        }
    }
}
