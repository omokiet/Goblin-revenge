using System.Collections.Generic;
using GoblinRevenge.Combat;
using GoblinRevenge.Enemies;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GoblinRevenge.Tests.EditMode
{
    public class TankGuardTests
    {
        private readonly List<Object> createdObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = createdObjects.Count - 1; i >= 0; i--)
            {
                if (createdObjects[i] != null)
                {
                    Object.DestroyImmediate(createdObjects[i]);
                }
            }

            createdObjects.Clear();
        }

        private HeavySoldierEnemy CreateTank(string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            createdObjects.Add(go);
            HeavySoldierEnemy tank = go.AddComponent<HeavySoldierEnemy>();
            SetCurrentHp(tank, 140f);
            return tank;
        }

        private ArcherEnemy CreateArcher(string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            createdObjects.Add(go);
            ArcherEnemy archer = go.AddComponent<ArcherEnemy>();
            SetCurrentHp(archer, 45f);
            return archer;
        }

        private static void SetCurrentHp(Object target, float hp)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty("currentHP").floatValue = hp;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void TwoTanks_OneArcher_OnlyOneTankGuardsArcherAndSecondTakesOverAfterRelease()
        {
            ArcherEnemy archer = CreateArcher("Archer_1", Vector3.zero);
            HeavySoldierEnemy tank1 = CreateTank("Tank_1", new Vector3(1f, 0f, 0f));
            HeavySoldierEnemy tank2 = CreateTank("Tank_2", new Vector3(3f, 0f, 0f));

            tank1.FindNearestLivingArcher();
            tank2.FindNearestLivingArcher();

            Assert.AreSame(archer, tank1.ProtectedArcher);
            Assert.IsFalse(tank1.CanUseCharge);
            Assert.IsNull(tank2.ProtectedArcher);
            Assert.IsTrue(tank2.CanUseCharge);

            SetCurrentHp(tank1, 0f);
            tank2.FindNearestLivingArcher();

            Assert.IsFalse(tank1.IsAlive);
            Assert.AreSame(archer, tank2.ProtectedArcher);
            Assert.IsFalse(tank2.CanUseCharge);

            Object.DestroyImmediate(tank1.gameObject);
            tank2.FindNearestLivingArcher();
            Assert.AreSame(archer, tank2.ProtectedArcher);
        }

        [Test]
        public void OneTank_TwoArchers_GuardsNearestThenSwitchesWhenFirstDies()
        {
            ArcherEnemy nearArcher = CreateArcher("Archer_Near", new Vector3(1f, 0f, 0f));
            ArcherEnemy farArcher = CreateArcher("Archer_Far", new Vector3(5f, 0f, 0f));
            HeavySoldierEnemy tank = CreateTank("Tank_1", Vector3.zero);

            tank.FindNearestLivingArcher();
            Assert.AreSame(nearArcher, tank.ProtectedArcher);

            SetCurrentHp(nearArcher, 0f);
            tank.FindNearestLivingArcher();
            Assert.AreSame(farArcher, tank.ProtectedArcher);
        }

        [Test]
        public void GetFootDeltaToPlayer_IgnoresPivotOffsetMismatchAtSameFloorY()
        {
            var tankGo = new GameObject("Tank_FootTest");
            createdObjects.Add(tankGo);
            BoxCollider2D tankCol = tankGo.AddComponent<BoxCollider2D>();
            tankCol.offset = new Vector2(-0.4393f, -2.3338f);
            tankCol.size = new Vector2(2.1114f, 0.7424f);
            HeavySoldierEnemy tank = tankGo.AddComponent<HeavySoldierEnemy>();
            tankGo.transform.position = new Vector3(1.4f, 0.705f, 0f);

            var playerGo = new GameObject("Player_FootTest");
            createdObjects.Add(playerGo);
            BoxCollider2D playerCol = playerGo.AddComponent<BoxCollider2D>();
            playerCol.offset = new Vector2(0.2737f, -1.2915f);
            playerCol.size = new Vector2(0.6956f, 0.3199f);
            PlayerController player = playerGo.AddComponent<PlayerController>();
            playerGo.transform.position = new Vector3(-0.2737f, -0.5485f, 0f);

            var serializedTank = new SerializedObject(tank);
            serializedTank.FindProperty("targetPlayer").objectReferenceValue = playerGo.transform;
            serializedTank.ApplyModifiedPropertiesWithoutUndo();

            Physics2D.SyncTransforms();
            tank.ResolvePlayerReference();

            Vector2 footDelta = tank.GetFootDeltaToPlayer();
            Assert.AreEqual(0f, footDelta.y, 0.01f);
            Assert.LessOrEqual(Mathf.Abs(footDelta.x), 1.9f);
        }

        [Test]
        public void CombatGeometry_WalkablePolygonClamp_KeepsPointInside()
        {
            Vector2[] poly =
            {
                new Vector2(-8.9f, -5.0f),
                new Vector2(8.9f, -5.0f),
                new Vector2(8.9f, -2.3f),
                new Vector2(-8.9f, -2.3f)
            };

            Vector2 inside = new Vector2(0f, -3.5f);
            Assert.IsTrue(CombatGeometry.IsPointInPolygon(poly, inside));
            Assert.AreEqual(inside, CombatGeometry.ClampPointToPolygon(poly, inside));

            Vector2 dashedOutTop = new Vector2(2.5f, -1.8f);
            Assert.IsFalse(CombatGeometry.IsPointInPolygon(poly, dashedOutTop));
            Vector2 clamped = CombatGeometry.ClampPointToPolygon(poly, dashedOutTop, 0.05f);
            Assert.IsTrue(CombatGeometry.IsPointInPolygon(poly, clamped));
            Assert.LessOrEqual(clamped.y, -2.3f);
        }
    }
}
