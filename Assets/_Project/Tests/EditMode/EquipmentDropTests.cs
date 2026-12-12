using System;
using System.Collections.Generic;
using GoblinRevenge.Board;
using GoblinRevenge.Combat;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GoblinRevenge.Tests.EditMode
{
    public class EquipmentDropTests
    {
        private const string HelmetAssetPath = "Assets/_Project/Data/Equipment/SO_Equip_Helmet.asset";
        private const string ArmorAssetPath = "Assets/_Project/Data/Equipment/SO_Equip_Armor.asset";
        private const string GlovesAssetPath = "Assets/_Project/Data/Equipment/SO_Equip_Gloves.asset";

        private const string SoldierAssetPath = "Assets/_Project/Data/Enemies/SO_Enemy_Soldier.asset";
        private const string TankAssetPath = "Assets/_Project/Data/Enemies/SO_Enemy_Tank.asset";
        private const string ArcherAssetPath = "Assets/_Project/Data/Enemies/SO_Enemy_Archer.asset";

        private readonly List<Object> createdObjects = new List<Object>();
        private Action<Vector3, string, Color> textPopupHandler;

        [TearDown]
        public void TearDown()
        {
            if (textPopupHandler != null)
            {
                CombatDamageEvents.TextPopped -= textPopupHandler;
                textPopupHandler = null;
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
        public void EquipmentAssetsAndEnemyDrops_MatchGddSpec()
        {
            EquipmentDataSO helmet = AssetDatabase.LoadAssetAtPath<EquipmentDataSO>(HelmetAssetPath);
            EquipmentDataSO armor = AssetDatabase.LoadAssetAtPath<EquipmentDataSO>(ArmorAssetPath);
            EquipmentDataSO gloves = AssetDatabase.LoadAssetAtPath<EquipmentDataSO>(GlovesAssetPath);

            Assert.IsNotNull(helmet, "Phải có SO_Equip_Helmet.asset");
            Assert.IsNotNull(armor, "Phải có SO_Equip_Armor.asset");
            Assert.IsNotNull(gloves, "Phải có SO_Equip_Gloves.asset");

            Assert.AreEqual(EquipmentSlot.Helmet, helmet.Slot);
            Assert.AreEqual(50, helmet.BonusMaxHp);
            Assert.AreEqual(0, helmet.BonusDefense);
            Assert.AreEqual(0, helmet.BonusAttack);
            Assert.AreEqual(0.35f, helmet.DropRate, 0.0001f);
            Assert.IsNotNull(helmet.Icon);

            Assert.AreEqual(EquipmentSlot.Armor, armor.Slot);
            Assert.AreEqual(0, armor.BonusMaxHp);
            Assert.AreEqual(20, armor.BonusDefense);
            Assert.AreEqual(0, armor.BonusAttack);
            Assert.AreEqual(0.35f, armor.DropRate, 0.0001f);
            Assert.IsNotNull(armor.Icon);

            Assert.AreEqual(EquipmentSlot.Gloves, gloves.Slot);
            Assert.AreEqual(0, gloves.BonusMaxHp);
            Assert.AreEqual(0, gloves.BonusDefense);
            Assert.AreEqual(7, gloves.BonusAttack);
            Assert.AreEqual(0.35f, gloves.DropRate, 0.0001f);
            Assert.IsNotNull(gloves.Icon);

            EnemyDataSO soldier = AssetDatabase.LoadAssetAtPath<EnemyDataSO>(SoldierAssetPath);
            EnemyDataSO tank = AssetDatabase.LoadAssetAtPath<EnemyDataSO>(TankAssetPath);
            EnemyDataSO archer = AssetDatabase.LoadAssetAtPath<EnemyDataSO>(ArcherAssetPath);

            Assert.AreEqual(helmet, soldier.DropEquipment, "Soldier phải rơi Mũ");
            Assert.AreEqual(0.35f, soldier.DropChance, 0.0001f);

            Assert.AreEqual(armor, tank.DropEquipment, "Tank phải rơi Giáp");
            Assert.AreEqual(0.35f, tank.DropChance, 0.0001f);

            Assert.AreEqual(gloves, archer.DropEquipment, "Archer phải rơi Găng tay");
            Assert.AreEqual(0.35f, archer.DropChance, 0.0001f);
        }

        [Test]
        public void RunInventory_AggregatesEquipmentStatBonusesCorrectly()
        {
            var inventory = new RunInventory();
            Assert.AreEqual(0, inventory.TotalBonusMaxHp);
            Assert.AreEqual(0, inventory.TotalBonusDefense);
            Assert.AreEqual(0, inventory.TotalBonusAttack);

            EquipmentDataSO helmet = CreateEquipment(EquipmentSlot.Helmet, "Mũ", "+50 Max HP", maxHp: 50);
            EquipmentDataSO armor = CreateEquipment(EquipmentSlot.Armor, "Giáp", "+20 DEF", def: 20);
            EquipmentDataSO gloves = CreateEquipment(EquipmentSlot.Gloves, "Găng tay", "+7 Attack", atk: 7);

            inventory.Equip(helmet);
            inventory.Equip(armor);
            inventory.Equip(gloves);

            Assert.IsTrue(inventory.HasEquipment(helmet));
            Assert.IsTrue(inventory.HasEquipment(armor));
            Assert.IsTrue(inventory.HasEquipment(gloves));
            Assert.IsFalse(inventory.HasEquipment(null));

            Assert.AreEqual(50, inventory.TotalBonusMaxHp);
            Assert.AreEqual(20, inventory.TotalBonusDefense);
            Assert.AreEqual(7, inventory.TotalBonusAttack);

            inventory.Unequip(EquipmentSlot.Armor);
            Assert.AreEqual(0, inventory.TotalBonusDefense);
            Assert.AreEqual(50, inventory.TotalBonusMaxHp);
            Assert.AreEqual(7, inventory.TotalBonusAttack);

            inventory.Clear();
            Assert.AreEqual(0, inventory.TotalBonusMaxHp);
            Assert.AreEqual(0, inventory.TotalBonusDefense);
            Assert.AreEqual(0, inventory.TotalBonusAttack);
        }

        [Test]
        public void PlayerController_AppliesHelmetMaxHp_ArmorDefense_AndGlovesAttack()
        {
            PlayerDataSO playerData = ScriptableObject.CreateInstance<PlayerDataSO>();
            playerData.MaxHp = 200f;
            playerData.Defense = 15f;
            playerData.DefenseConstantK = 100f;
            playerData.LightComboDamages = new[] { 14f, 16f, 18f, 24f };
            playerData.HeavyComboDamages = new[] { 34f, 46f };
            createdObjects.Add(playerData);

            var playerGo = new GameObject("Player_EquipmentTest");
            createdObjects.Add(playerGo);
            PlayerController player = playerGo.AddComponent<PlayerController>();
            player.playerData = playerData;
            player.currentHP = 150f;
            BoardRunState.SavePlayerHp(150f, 200f);

            Assert.AreEqual(200f, player.EffectiveMaxHp, 0.001f);
            Assert.AreEqual(15f, player.EffectiveDefense, 0.001f);
            Assert.AreEqual(14f, player.CalculateAttackDamage(14f), 0.001f);

            // Nhặt Mũ (+50 Max HP): Max HP 200 -> 250, HP 150 -> 200.
            EquipmentDataSO helmet = CreateEquipment(EquipmentSlot.Helmet, "Mũ", "+50 Max HP", maxHp: 50);
            EquipmentDataSO prevHelmet = BoardRunState.Inventory.Equip(helmet);
            player.ApplyEquipmentPickedUp(helmet, prevHelmet);
            Assert.AreEqual(250f, player.EffectiveMaxHp, 0.001f);
            Assert.AreEqual(200f, player.currentHP, 0.001f);
            Assert.AreEqual(250f, BoardRunState.PlayerMaxHp, 0.001f);

            // Nhặt trùng cùng Mũ: không cộng thêm máu miễn phí.
            EquipmentDataSO dupPrev = BoardRunState.Inventory.Equip(helmet);
            player.ApplyEquipmentPickedUp(helmet, dupPrev);
            Assert.AreEqual(250f, player.EffectiveMaxHp, 0.001f);
            Assert.AreEqual(200f, player.currentHP, 0.001f);

            // Nhặt Giáp (+20 DEF): DEF 15 -> 35; nhận 135 sát thương => 135 * 100 / 135 = 100.
            EquipmentDataSO armor = CreateEquipment(EquipmentSlot.Armor, "Giáp", "+20 DEF", def: 20);
            EquipmentDataSO prevArmor = BoardRunState.Inventory.Equip(armor);
            player.ApplyEquipmentPickedUp(armor, prevArmor);
            Assert.AreEqual(35f, player.EffectiveDefense, 0.001f);

            player.TakeDamage(135f);
            Assert.AreEqual(100f, player.currentHP, 0.01f);

            // Nhặt Găng tay (+7 ATK): đòn Light 14 -> 21, đòn Heavy 46 -> 53.
            EquipmentDataSO gloves = CreateEquipment(EquipmentSlot.Gloves, "Găng tay", "+7 Attack", atk: 7);
            BoardRunState.Inventory.Equip(gloves);
            Assert.AreEqual(7f, player.BonusAttack, 0.001f);
            Assert.AreEqual(21f, player.CalculateAttackDamage(14f), 0.001f);
            Assert.AreEqual(53f, player.CalculateAttackDamage(46f), 0.001f);
        }

        [Test]
        public void EquipmentPickup_TryCollectAndCollectAll_EquipAndPreventDoubleCollect()
        {
            PlayerDataSO playerData = ScriptableObject.CreateInstance<PlayerDataSO>();
            playerData.MaxHp = 200f;
            playerData.Defense = 15f;
            createdObjects.Add(playerData);

            var playerGo = new GameObject("Player_PickupTest");
            createdObjects.Add(playerGo);
            PlayerController player = playerGo.AddComponent<PlayerController>();
            player.playerData = playerData;
            player.currentHP = 200f;

            var popupMessages = new List<string>();
            textPopupHandler = (_, text, _) => popupMessages.Add(text);
            CombatDamageEvents.TextPopped += textPopupHandler;

            // Pickup chưa gán dữ liệu không được nhặt.
            var emptyGo = new GameObject("Pickup_Empty");
            createdObjects.Add(emptyGo);
            emptyGo.AddComponent<CircleCollider2D>().isTrigger = true;
            EquipmentPickup emptyPickup = emptyGo.AddComponent<EquipmentPickup>();
            Assert.IsFalse(emptyPickup.TryCollect(player));

            // Nhặt Găng tay qua TryCollect.
            EquipmentDataSO gloves = CreateEquipment(EquipmentSlot.Gloves, "Găng tay", "+7 Attack", atk: 7);
            var glovesGo = new GameObject("Pickup_Gloves");
            createdObjects.Add(glovesGo);
            glovesGo.AddComponent<CircleCollider2D>().isTrigger = true;
            EquipmentPickup glovesPickup = glovesGo.AddComponent<EquipmentPickup>();
            glovesPickup.Configure(gloves);

            Assert.IsTrue(glovesPickup.TryCollect(player));
            Assert.IsTrue(glovesPickup.IsCollected);
            Assert.IsFalse(glovesPickup.TryCollect(player), "Không thể nhặt cùng 1 pickup 2 lần");
            Assert.AreEqual(gloves, BoardRunState.Inventory.GetEquipment(EquipmentSlot.Gloves));

            // Thu gom tự động mọi pickup còn lại trong phòng qua CollectAllInScene.
            EquipmentDataSO helmet = CreateEquipment(EquipmentSlot.Helmet, "Mũ", "+50 Max HP", maxHp: 50);
            var helmetGo = new GameObject("Pickup_Helmet");
            createdObjects.Add(helmetGo);
            helmetGo.AddComponent<CircleCollider2D>().isTrigger = true;
            EquipmentPickup helmetPickup = helmetGo.AddComponent<EquipmentPickup>();
            helmetPickup.Configure(helmet);

            int collectedCount = EquipmentPickup.CollectAllInScene(player);
            Assert.AreEqual(1, collectedCount);
            Assert.AreEqual(helmet, BoardRunState.Inventory.GetEquipment(EquipmentSlot.Helmet));
            Assert.AreEqual(250f, player.EffectiveMaxHp, 0.001f);
            Assert.AreEqual(2, popupMessages.Count);
        }

        [Test]
        public void EquipmentPickup_TryDrop_SkipsAlreadyOwnedEquipmentInSameRun()
        {
            EquipmentDataSO helmet = CreateEquipment(EquipmentSlot.Helmet, "Mũ", "+50 Max HP", maxHp: 50);
            EnemyDataSO soldierData = ScriptableObject.CreateInstance<EnemyDataSO>();
            soldierData.DisplayName = "Soldier";
            soldierData.DropEquipment = helmet;
            soldierData.DropChance = 1.1f;
            createdObjects.Add(soldierData);

            var pickupTemplate = new GameObject("PickupTemplate");
            pickupTemplate.AddComponent<CircleCollider2D>().isTrigger = true;
            pickupTemplate.AddComponent<EquipmentPickup>();
            createdObjects.Add(pickupTemplate);

            EquipmentPickup firstDrop = EquipmentPickup.TryDrop(soldierData, pickupTemplate, Vector3.zero);
            Assert.IsNotNull(firstDrop);
            createdObjects.Add(firstDrop.gameObject);
            Assert.AreEqual(helmet, firstDrop.EquipmentData);
            Assert.IsTrue(EquipmentPickup.HasAnyPendingInScene());

            EquipmentPickup pendingDuplicateDrop = EquipmentPickup.TryDrop(soldierData, pickupTemplate, Vector3.zero);
            Assert.IsNull(pendingDuplicateDrop, "Món trang bị đang nằm sẵn trên sàn không được phép rơi trùng");

            BoardRunState.Inventory.Equip(helmet);
            EquipmentPickup duplicateDrop = EquipmentPickup.TryDrop(soldierData, pickupTemplate, Vector3.zero);
            Assert.IsNull(duplicateDrop, "Món trang bị đã mặc trong run không được phép rơi lại");
        }

        private EquipmentDataSO CreateEquipment(
            EquipmentSlot slot,
            string displayName,
            string description,
            int maxHp = 0,
            int def = 0,
            int atk = 0)
        {
            EquipmentDataSO item = ScriptableObject.CreateInstance<EquipmentDataSO>();
            item.Slot = slot;
            item.DisplayName = displayName;
            item.Description = description;
            item.BonusMaxHp = maxHp;
            item.BonusDefense = def;
            item.BonusAttack = atk;
            item.DropRate = 0.35f;
            createdObjects.Add(item);
            return item;
        }
    }
}
