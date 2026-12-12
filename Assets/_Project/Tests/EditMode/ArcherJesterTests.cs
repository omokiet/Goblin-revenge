using GoblinRevenge.Combat;
using GoblinRevenge.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace GoblinRevenge.Tests.EditMode
{
    public class ArcherJesterTests
    {
        [Test]
        public void DamageCalculator_MatchesGddDefenseFormula()
        {
            Assert.AreEqual(19.1304f, DamageCalculator.ApplyDefense(22f, 15f), 0.01f);
            Assert.AreEqual(47.8261f, DamageCalculator.ApplyDefense(55f, 15f), 0.01f);
            Assert.AreEqual(12.7273f, DamageCalculator.ApplyDefense(14f, 10f), 0.01f);
            Assert.AreEqual(55f, DamageCalculator.ApplyDefense(55f, 0f), 0.001f);
        }

        [Test]
        public void JesterEvadeOnY_TriggersOnlyWhenDeltaReachesThreshold()
        {
            Assert.IsFalse(JesterEnemy.DidPlayerEvadeOnY(0f, 0.5f, 0.9f));
            Assert.IsTrue(JesterEnemy.DidPlayerEvadeOnY(0f, 0.9f, 0.9f));
            Assert.IsTrue(JesterEnemy.DidPlayerEvadeOnY(1.2f, 0.1f, 0.9f));
        }

        [Test]
        public void JesterShouldSelfDestruct_TriggersOnDashIframeEvenWithoutYEvade()
        {
            Assert.IsTrue(JesterEnemy.ShouldSelfDestructAfterLeap(true, evadedByDash: true, 0f, 0f, 0.9f));
            Assert.IsFalse(JesterEnemy.ShouldSelfDestructAfterLeap(true, evadedByDash: false, 0f, 0.2f, 0.9f));
            Assert.IsFalse(JesterEnemy.ShouldSelfDestructAfterLeap(false, evadedByDash: true, 0f, 2f, 0.9f));
        }

        [Test]
        public void CombatGeometry_IsTargetInFront_RejectsTargetsBehindAttacker()
        {
            Assert.IsTrue(CombatGeometry.IsTargetInFront(new Vector2(1.2f, 0f), 1f));
            Assert.IsTrue(CombatGeometry.IsTargetInFront(new Vector2(-0.2f, 0f), 1f));
            Assert.IsFalse(CombatGeometry.IsTargetInFront(new Vector2(-1.0f, 0f), 1f));
            Assert.IsTrue(CombatGeometry.IsTargetInFront(new Vector2(-1.2f, 0f), -1f));
            Assert.IsFalse(CombatGeometry.IsTargetInFront(new Vector2(1.0f, 0f), -1f));
        }
    }
}
