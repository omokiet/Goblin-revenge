using System;
using System.Collections.Generic;
using System.IO;
using GoblinRevenge.Data;
using UnityEditor;
using UnityEngine;

namespace GoblinRevenge.Editor
{
    public static class GameDataAssetGenerator
    {
        private const string DataRoot = "Assets/_Project/Data";
        private const string ArtRoot = "Assets/_Project/Art";

        [MenuItem("Goblin Revenge/Generate Default SO Assets")]
        public static void GenerateAll()
        {
            GeneratePlayer();

            EquipmentDataSO helmet = UpsertAsset<EquipmentDataSO>(
                $"{DataRoot}/Equipment/SO_Equip_Helmet.asset",
                so =>
                {
                    so.EquipmentId = "equip_helmet";
                    so.DisplayName = "Mũ";
                    so.Description = "+50 Max HP";
                    so.Slot = EquipmentSlot.Helmet;
                    so.Icon = LoadSprite($"{ArtRoot}/Items/Equipment/equip_helmet.png");
                    so.BonusMaxHp = 50;
                    so.BonusDefense = 0;
                    so.BonusAttack = 0;
                    so.DropRate = 0.15f;
                });

            EquipmentDataSO armor = UpsertAsset<EquipmentDataSO>(
                $"{DataRoot}/Equipment/SO_Equip_Armor.asset",
                so =>
                {
                    so.EquipmentId = "equip_armor";
                    so.DisplayName = "Giáp";
                    so.Description = "+20 DEF";
                    so.Slot = EquipmentSlot.Armor;
                    so.Icon = LoadSprite($"{ArtRoot}/Items/Equipment/equip_armor.png");
                    so.BonusMaxHp = 0;
                    so.BonusDefense = 20;
                    so.BonusAttack = 0;
                    so.DropRate = 0.15f;
                });

            EquipmentDataSO gloves = UpsertAsset<EquipmentDataSO>(
                $"{DataRoot}/Equipment/SO_Equip_Gloves.asset",
                so =>
                {
                    so.EquipmentId = "equip_gloves";
                    so.DisplayName = "Găng tay";
                    so.Description = "+7 Attack";
                    so.Slot = EquipmentSlot.Gloves;
                    so.Icon = LoadSprite($"{ArtRoot}/Items/Equipment/equip_gauntlet.png");
                    so.BonusMaxHp = 0;
                    so.BonusDefense = 0;
                    so.BonusAttack = 7;
                    so.DropRate = 0.15f;
                });

            EnemyDataSO[] enemies = GenerateEnemies(helmet, armor, gloves);
            GenerateStones();
            GenerateCards();
            GenerateTiles();
            GenerateWaveTable(enemies);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GoblinRevenge] Generated/updated all default ScriptableObject assets under Assets/_Project/Data.");
        }

        private static void GeneratePlayer()
        {
            UpsertAsset<PlayerDataSO>($"{DataRoot}/Player/SO_Player_Default.asset", so =>
            {
                so.MaxHp = 200f;
                so.Defense = 15f;
                so.DefenseConstantK = 100f;
                so.SpeedX = 6.5f;
                so.SpeedY = 4.2f;
                so.SprintMultiplier = 1.45f;
                so.DashSpeed = 16f;
                so.DashDuration = 0.18f;
                so.MaxDashCharges = 2;
                so.DashRechargeDuration = 1f;
                so.LightComboDamages = new[] { 14f, 16f, 18f, 24f };
                so.HeavyComboDamages = new[] { 34f, 46f };
                so.ComboResetTime = 2f;
                so.LightFinisherRecoveryTime = 0.75f;
                so.HeavyFinisherRecoveryTime = 1.5f;
                so.FallbackAttackDuration = 0.28f;
                so.LightHitstopDuration = 0.04f;
                so.FinisherHitstopDuration = 0.08f;
                so.LightLungeDistance = 0.18f;
                so.HeavyLungeDistance = 0.28f;
                so.AttackLungeDuration = 0.08f;
            });
        }

        private static EnemyDataSO[] GenerateEnemies(
            EquipmentDataSO helmet,
            EquipmentDataSO armor,
            EquipmentDataSO gloves)
        {
            EnemyDataSO soldier = UpsertAsset<EnemyDataSO>($"{DataRoot}/Enemies/SO_Enemy_Soldier.asset", so =>
            {
                so.EnemyId = "enemy_soldier";
                so.DisplayName = "Soldier";
                so.Type = EnemyType.Soldier;
                so.IsBoss = false;
                so.Icon = LoadSprite($"{ArtRoot}/Characters/Soldier/soldier_idle.png");
                so.Prefab = LoadPrefab("Assets/_Project/Prefabs/Enemies/Soldier.prefab");
                so.MaxHp = 75;
                so.Defense = 10;
                so.SpeedX = 4.0f;
                so.SpeedY = 2.6f;
                so.BaseDamage = 22;
                so.MeleeFallbackDamage = 0;
                so.UnblockableBasicAttack = false;
                so.BasicAttackInterruptedByHeavy = true;
                so.SpecialDamage = 0;
                so.SpecialCooldown = 4f;
                so.SpecialDuration = 2f;
                so.SecondaryDuration = 0f;
                so.SpecialMinCount = 0;
                so.SpecialMaxCount = 0;
                so.TickDamagePerSecond = 0;
                so.ProtectsAllyArcher = false;
                so.SelfDestructOnEvade = false;
                so.PhaseCount = 1;
                so.DropEquipment = helmet;
                so.DropChance = 0.15f;
            });

            EnemyDataSO archer = UpsertAsset<EnemyDataSO>($"{DataRoot}/Enemies/SO_Enemy_Archer.asset", so =>
            {
                so.EnemyId = "enemy_archer";
                so.DisplayName = "Archer";
                so.Type = EnemyType.Archer;
                so.IsBoss = false;
                so.Icon = LoadSprite($"{ArtRoot}/Characters/Archer/archer_idle.png");
                so.Prefab = LoadPrefab("Assets/_Project/Prefabs/Enemies/PF_Archer.prefab");
                so.MaxHp = 55;
                so.Defense = 5;
                so.SpeedX = 4.2f;
                so.SpeedY = 2.7f;
                so.BaseDamage = 16;
                so.MeleeFallbackDamage = 16;
                so.UnblockableBasicAttack = false;
                so.BasicAttackInterruptedByHeavy = true;
                so.SpecialDamage = 11;
                so.SpecialCooldown = 0f;
                so.SpecialDuration = 0f;
                so.SecondaryDuration = 0f;
                so.SpecialMinCount = 4;
                so.SpecialMaxCount = 5;
                so.TickDamagePerSecond = 0;
                so.ProtectsAllyArcher = false;
                so.SelfDestructOnEvade = false;
                so.PhaseCount = 1;
                so.DropEquipment = gloves;
                so.DropChance = 0.15f;
            });

            EnemyDataSO tank = UpsertAsset<EnemyDataSO>($"{DataRoot}/Enemies/SO_Enemy_Tank.asset", so =>
            {
                so.EnemyId = "enemy_tank";
                so.DisplayName = "Heavy Armored Soldier";
                so.Type = EnemyType.Tank;
                so.IsBoss = false;
                so.Icon = LoadSprite($"{ArtRoot}/Characters/HeavySoldier/heavy_soldier_idle.png");
                so.Prefab = LoadPrefab("Assets/_Project/Prefabs/Enemies/PF_HeavySoldier.prefab");
                so.MaxHp = 180;
                so.Defense = 45;
                so.SpeedX = 3.0f;
                so.SpeedY = 2.0f;
                so.BaseDamage = 42;
                so.MeleeFallbackDamage = 15;
                so.UnblockableBasicAttack = false;
                so.BasicAttackInterruptedByHeavy = false;
                so.SpecialDamage = 36;
                so.SpecialCooldown = 15f;
                so.SpecialDuration = 1.5f;
                so.SecondaryDuration = 1f;
                so.SpecialMinCount = 0;
                so.SpecialMaxCount = 0;
                so.TickDamagePerSecond = 0;
                so.ProtectsAllyArcher = true;
                so.SelfDestructOnEvade = false;
                so.PhaseCount = 1;
                so.DropEquipment = armor;
                so.DropChance = 0.15f;
            });

            EnemyDataSO jester = UpsertAsset<EnemyDataSO>($"{DataRoot}/Enemies/SO_Enemy_Jester.asset", so =>
            {
                so.EnemyId = "enemy_jester";
                so.DisplayName = "Jester";
                so.Type = EnemyType.Jester;
                so.IsBoss = false;
                so.Icon = LoadSprite($"{ArtRoot}/Characters/Jester/jester_run.png");
                so.Prefab = LoadPrefab("Assets/_Project/Prefabs/Enemies/PF_Jester.prefab");
                so.MaxHp = 35;
                so.Defense = 0;
                so.SpeedX = 7.5f;
                so.SpeedY = 4.9f;
                so.BaseDamage = 0;
                so.MeleeFallbackDamage = 0;
                so.UnblockableBasicAttack = false;
                so.BasicAttackInterruptedByHeavy = false;
                so.SpecialDamage = 55;
                so.SpecialCooldown = 0f;
                so.SpecialDuration = 1f;
                so.SecondaryDuration = 2f;
                so.SpecialMinCount = 0;
                so.SpecialMaxCount = 0;
                so.TickDamagePerSecond = 0;
                so.ProtectsAllyArcher = false;
                so.SelfDestructOnEvade = true;
                so.PhaseCount = 1;
                so.DropEquipment = null;
                so.DropChance = 0f;
            });

            EnemyDataSO draconic = UpsertAsset<EnemyDataSO>($"{DataRoot}/Enemies/SO_Enemy_DraconicKnight.asset", so =>
            {
                so.EnemyId = "enemy_draconic_knight";
                so.DisplayName = "Draconic Knight";
                so.Type = EnemyType.DraconicKnight;
                so.IsBoss = false;
                so.Icon = LoadSprite($"{ArtRoot}/Characters/DraconicKnight/draconic_knight_idle.png");
                so.Prefab = LoadPrefab("Assets/_Project/Prefabs/Enemies/PF_DraconicKnight.prefab");
                so.MaxHp = 260;
                so.Defense = 30;
                so.SpeedX = 5.0f;
                so.SpeedY = 3.2f;
                so.BaseDamage = 45;
                so.MeleeFallbackDamage = 0;
                so.UnblockableBasicAttack = true;
                so.BasicAttackInterruptedByHeavy = false;
                so.SpecialDamage = 30;
                so.SpecialCooldown = 8f;
                so.SpecialDuration = 5f;
                so.SecondaryDuration = 0f;
                so.SpecialMinCount = 0;
                so.SpecialMaxCount = 0;
                so.TickDamagePerSecond = 4;
                so.ProtectsAllyArcher = false;
                so.SelfDestructOnEvade = false;
                so.PhaseCount = 1;
                so.DropEquipment = null;
                so.DropChance = 0f;
            });

            EnemyDataSO king = UpsertAsset<EnemyDataSO>($"{DataRoot}/Enemies/SO_Enemy_King.asset", so =>
            {
                so.EnemyId = "enemy_king";
                so.DisplayName = "King";
                so.Type = EnemyType.King;
                so.IsBoss = true;
                so.Icon = null;
                // Theo GDD mục 3.6 Boss (King): BaseDamage = Royal Cleave, Special = Flame Decree (+ Bỏng 4 HP/s trong 4s).
                so.MaxHp = 700;
                so.Defense = 40;
                so.SpeedX = 4.2f;
                so.SpeedY = 2.7f;
                so.BaseDamage = 36;
                so.MeleeFallbackDamage = 0;
                so.UnblockableBasicAttack = true;
                so.BasicAttackInterruptedByHeavy = false;
                so.SpecialDamage = 30;
                so.SpecialCooldown = 8f;
                so.SpecialDuration = 4f;
                so.TickDamagePerSecond = 4;
                so.PhaseCount = 2;
                so.DropEquipment = null;
                so.DropChance = 0f;
            });

            return new[] { soldier, archer, tank, jester, draconic, king };
        }

        private static void GenerateStones()
        {
            UpsertAsset<StoneDataSO>($"{DataRoot}/Stones/SO_Stone_Fire.asset", so =>
            {
                so.StoneId = "stone_fire";
                so.DisplayName = "Stone Lửa";
                so.Description = "Đốt 4 HP/giây trong 3 giây khi đánh trúng.";
                so.Type = StoneType.Fire;
                so.StatusIcon = LoadSprite($"{ArtRoot}/UI/HUD/status_burn.png");
                so.IgnoreDefense = false;
                so.Levels = new[]
                {
                    new StoneLevelStats { Icon = LoadSprite($"{ArtRoot}/Items/Stones/stone_fire_lv1.png"), TriggerChance = 0.20f, DamagePerSecond = 4, Duration = 3f },
                    new StoneLevelStats { Icon = LoadSprite($"{ArtRoot}/Items/Stones/stone_fire_lv2.png"), TriggerChance = 0.30f, DamagePerSecond = 4, Duration = 3f },
                    new StoneLevelStats { Icon = LoadSprite($"{ArtRoot}/Items/Stones/stone_fire_lv3.png"), TriggerChance = 0.40f, DamagePerSecond = 4, Duration = 3f }
                };
            });

            UpsertAsset<StoneDataSO>($"{DataRoot}/Stones/SO_Stone_Ice.asset", so =>
            {
                so.StoneId = "stone_ice";
                so.DisplayName = "Stone Băng";
                so.Description = "Giảm tốc độ di chuyển và tốc độ tấn công của địch.";
                so.Type = StoneType.Ice;
                so.StatusIcon = LoadSprite($"{ArtRoot}/UI/HUD/status_slow.png");
                so.IgnoreDefense = false;
                so.Levels = new[]
                {
                    new StoneLevelStats { Icon = LoadSprite($"{ArtRoot}/Items/Stones/stone_ice_lv1.png"), TriggerChance = 1f, SlowPercent = 0.30f, Duration = 2.0f },
                    new StoneLevelStats { Icon = LoadSprite($"{ArtRoot}/Items/Stones/stone_ice_lv2.png"), TriggerChance = 1f, SlowPercent = 0.40f, Duration = 2.5f },
                    new StoneLevelStats { Icon = LoadSprite($"{ArtRoot}/Items/Stones/stone_ice_lv3.png"), TriggerChance = 1f, SlowPercent = 0.50f, Duration = 3.0f }
                };
            });

            UpsertAsset<StoneDataSO>($"{DataRoot}/Stones/SO_Stone_Poison.asset", so =>
            {
                so.StoneId = "stone_poison";
                so.DisplayName = "Stone Độc";
                so.Description = "Cộng dồn sát thương theo thời gian, bỏ qua DEF.";
                so.Type = StoneType.Poison;
                so.StatusIcon = LoadSprite($"{ArtRoot}/UI/HUD/status_poison.png");
                so.IgnoreDefense = true;
                so.Levels = new[]
                {
                    new StoneLevelStats { Icon = LoadSprite($"{ArtRoot}/Items/Stones/stone_poison_lv1.png"), TriggerChance = 0.40f, DamagePerSecond = 2, Duration = 6f, MaxStacks = 3 },
                    new StoneLevelStats { Icon = LoadSprite($"{ArtRoot}/Items/Stones/stone_poison_lv2.png"), TriggerChance = 0.40f, DamagePerSecond = 2, Duration = 6f, MaxStacks = 4 },
                    new StoneLevelStats { Icon = LoadSprite($"{ArtRoot}/Items/Stones/stone_poison_lv3.png"), TriggerChance = 0.40f, DamagePerSecond = 2, Duration = 6f, MaxStacks = 5 }
                };
            });

            UpsertAsset<StoneDataSO>($"{DataRoot}/Stones/SO_Stone_Lightning.asset", so =>
            {
                so.StoneId = "stone_lightning";
                so.DisplayName = "Stone Điện";
                so.Description = "Đòn đánh trúng nảy sang kẻ địch gần nhất.";
                so.Type = StoneType.Lightning;
                so.StatusIcon = LoadSprite($"{ArtRoot}/UI/HUD/status_shock.png");
                so.IgnoreDefense = false;
                so.Levels = new[]
                {
                    new StoneLevelStats { Icon = LoadSprite($"{ArtRoot}/Items/Stones/stone_lightning_lv1.png"), TriggerChance = 0.70f, ChainTargets = 1, ChainDamageMultiplier = 0.40f },
                    new StoneLevelStats { Icon = LoadSprite($"{ArtRoot}/Items/Stones/stone_lightning_lv2.png"), TriggerChance = 0.70f, ChainTargets = 2, ChainDamageMultiplier = 0.50f },
                    new StoneLevelStats { Icon = LoadSprite($"{ArtRoot}/Items/Stones/stone_lightning_lv3.png"), TriggerChance = 0.70f, ChainTargets = 3, ChainDamageMultiplier = 0.60f }
                };
            });
        }

        private static void GenerateCards()
        {
            CreateCard(
                "SO_Card_DotKich", "card_dot_kich", "Đột kích",
                "Chọn 1 Phòng quái bất kỳ trong phạm vi 5 bước phía trước và đi thẳng tới đó.",
                "card_dot_kich", "card_dot_kich_art",
                CardGroup.Landing, CardEffectType.MoveToTileType, false, 5, BoardTileType.MonsterRoom);

            CreateCard(
                "SO_Card_TimNoiNghi", "card_tim_noi_nghi", "Tìm nơi nghỉ",
                "Chọn 1 ô Heal/Shop bất kỳ trong phạm vi 6 bước phía trước và đi thẳng tới đó.",
                "card_tim_noi_nghi", "card_tim_noi_nghi_art",
                CardGroup.Landing, CardEffectType.MoveToTileType, false, 6, BoardTileType.HealAndShop);

            CreateCard(
                "SO_Card_TimKhoBau", "card_tim_kho_bau", "Tìm kho báu",
                "Chọn 1 ô +Stone/Card bất kỳ trong phạm vi 4 bước phía trước và đi thẳng tới đó.",
                "card_tim_kho_bau", "card_tim_kho_bau_art",
                CardGroup.Landing, CardEffectType.MoveToTileType, false, 4, BoardTileType.AddStoneOrCard);

            CreateCard(
                "SO_Card_NhatVang", "card_nhat_vang", "Nhặt vàng",
                "Chọn 1 ô +Vàng bất kỳ trong phạm vi 2 bước phía trước và đi thẳng tới đó.",
                "card_nhat_vang", "card_nhat_vang_art",
                CardGroup.Landing, CardEffectType.MoveToTileType, true, 2, BoardTileType.AddGold);

            CreateCard(
                "SO_Card_XaoTron", "card_xao_tron", "Xáo trộn (Shuffle)",
                "Xáo trộn ngẫu nhiên toàn bộ các ô phía trước (trừ ô Start, Boss, 11/21 và ô đã xóa).",
                "card_xao_tron", "card_xao_tron_art",
                CardGroup.BoardTransform, CardEffectType.ShuffleAhead, false, 0);

            CreateCard(
                "SO_Card_DoiHinhDang", "card_doi_hinh_dang", "Đổi hình dạng",
                "Đổi loại của 1 ô phía trước (trừ ô cố định và ô Boss).",
                "card_doi_hinh_dang", "card_doi_hinh_dang_art",
                CardGroup.BoardTransform, CardEffectType.ChangeTileType, false, 0);

            CreateCard(
                "SO_Card_DonDuong", "card_don_duong", "Dọn đường",
                "Xóa 1 ô -HP hoặc -Card/Stone phía trước trong phạm vi 5 bước.",
                "card_don_duong", "card_don_duong_art",
                CardGroup.BoardTransform, CardEffectType.RemoveTile, false, 5,
                BoardTileType.MinusHP, BoardTileType.MinusStoneOrCard);

            CreateCard(
                "SO_Card_HoanDoi", "card_hoan_doi", "Hoán đổi",
                "Đổi chỗ vị trí 2 ô phía trước bất kỳ (trừ ô cố định).",
                "card_hoan_doi", "card_hoan_doi_art",
                CardGroup.BoardTransform, CardEffectType.SwapTiles, true, 0);
        }

        private static void CreateCard(
            string assetName,
            string id,
            string displayName,
            string description,
            string cardFile,
            string artFile,
            CardGroup group,
            CardEffectType effectType,
            bool isExtended,
            int maxStepRange,
            params BoardTileType[] targetTileTypes)
        {
            UpsertAsset<CardDataSO>($"{DataRoot}/Cards/{assetName}.asset", so =>
            {
                so.CardId = id;
                so.DisplayName = displayName;
                so.Description = description;
                so.CardSprite = LoadSprite($"{ArtRoot}/Items/Cards/Full/{cardFile}.png");
                so.Artwork = LoadSprite($"{ArtRoot}/Items/Cards/Art/{artFile}.png");
                so.Group = group;
                so.EffectType = effectType;
                so.IsExtendedCard = isExtended;
                so.RollsDiceAfterUse = group == CardGroup.BoardTransform;
                so.MaxStepRange = maxStepRange;
                so.TargetTileTypes = targetTileTypes ?? Array.Empty<BoardTileType>();
            });
        }

        private static void GenerateTiles()
        {
            CreateTile("SO_Tile_Start", BoardTileType.Start, "Start",
                "Bắt đầu.", "tile_start",
                fixedByDefault: true, passThrough: false, persist: true);

            CreateTile("SO_Tile_AddGold", BoardTileType.AddGold, "+Vàng",
                "Nhận ngay 5 vàng.", "tile_gold",
                goldReward: 5);

            CreateTile("SO_Tile_AddStoneOrCard", BoardTileType.AddStoneOrCard, "+Stone/Card",
                "Chọn 1 phần thưởng (1 Stone hoặc 1 Card ngẫu nhiên).", "tile_stone_card");

            CreateTile("SO_Tile_HealAndShop", BoardTileType.HealAndShop, "Heal + Shop",
                "Hồi máu và mua đồ", "tile_heal_shop",
                healPercent: 0.20f, shopCount: 6, shopPrice: 15, firstRerollFree: true, rerollCost: 2);

            CreateTile("SO_Tile_MonsterRoom", BoardTileType.MonsterRoom, "Phòng quái",
                "Đánh bại kẻ địch để nhận thưởng", "tile_monster",
                goldReward: 10);

            CreateTile("SO_Tile_ChallengeRoom", BoardTileType.ChallengeRoom, "Phòng thử thách",
                "Tham gia thử thách. Thua không nhận thưởng.", "tile_challenge",
                goldReward: 30);

            CreateTile("SO_Tile_EventRoom", BoardTileType.EventRoom, "Phòng sự kiện",
                "Sự kiện non-combat, có thể bỏ qua nếu muốn.", "tile_event");

            CreateTile("SO_Tile_MinusHP", BoardTileType.MinusHP, "-HP",
                "Trừ 15 HP (còn 1 HP nếu không đủ máu, không gây chết).", "tile_minus_hp",
                hpPenalty: 15, minHp: 1);

            CreateTile("SO_Tile_MinusStoneOrCard", BoardTileType.MinusStoneOrCard, "-Card/Stone",
                "Mất 1 món trong 4 món hiện có hoặc giảm cấp Stone.", "tile_minus_stone_card");

            CreateTile("SO_Tile_Boss", BoardTileType.Boss, "Boss",
                "Boss - Thử thách cuối cùng.", "tile_boss",
                fixedByDefault: true, passThrough: false, persist: true);
        }

        private static void CreateTile(
            string assetName,
            BoardTileType type,
            string displayName,
            string description,
            string spriteFile,
            bool fixedByDefault = false,
            bool passThrough = false,
            bool persist = false,
            int goldReward = 0,
            int hpPenalty = 0,
            int minHp = 1,
            float healPercent = 0f,
            int shopCount = 0,
            int shopPrice = 0,
            bool firstRerollFree = false,
            int rerollCost = 0)
        {
            UpsertAsset<BoardTileDataSO>($"{DataRoot}/Tiles/{assetName}.asset", so =>
            {
                so.Type = type;
                so.DisplayName = displayName;
                so.Description = description;
                so.TileSprite = LoadSprite($"{ArtRoot}/Board/Tiles/{spriteFile}.png");
                so.FixedByDefault = fixedByDefault;
                so.TriggersOnPassThrough = passThrough;
                so.PersistAfterClear = persist;
                so.GoldReward = goldReward;
                so.HpPenalty = hpPenalty;
                so.MinHpAfterPenalty = minHp;
                so.HealMaxHpPercent = healPercent;
                so.ShopItemCount = shopCount;
                so.ShopItemPrice = shopPrice;
                so.FirstRerollFree = firstRerollFree;
                so.RerollCost = rerollCost;
            });
        }

        private static T UpsertAsset<T>(string assetPath, Action<T> configure) where T : ScriptableObject
        {
            string directory = Path.GetDirectoryName(assetPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            bool isNew = asset == null;
            if (isNew)
            {
                asset = ScriptableObject.CreateInstance<T>();
            }

            configure(asset);

            if (isNew)
            {
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            else
            {
                EditorUtility.SetDirty(asset);
            }

            return asset;
        }

        private static void GenerateWaveTable(EnemyDataSO[] enemies)
        {
            ChallengeWaveTableSO challengeTable = UpsertAsset<ChallengeWaveTableSO>(
                $"{DataRoot}/Waves/SO_ChallengeWaveTable.asset",
                so =>
                {
                    so.Entries = ChallengeWaveTableSO.BuildDefaultEntries();
                });

            UpsertAsset<MonsterWaveTableSO>($"{DataRoot}/Waves/SO_MonsterWaveTable.asset", so =>
            {
                so.ActiveCap = 8;
                so.MinStaggerDelay = 0.35f;
                so.MaxStaggerDelay = 0.5f;
                so.EnemyCatalog = new List<EnemyDataSO>(enemies);
                so.FallbackEnemyPrefab = LoadPrefab("Assets/_Project/Prefabs/Enemies/Soldier.prefab");
                so.ChallengeTable = challengeTable;
                so.Encounters = new List<WaveEncounterEntry>
                {
                    CreateWaveEntry(1, 1, 1,
                        new[] { Group(EnemyType.Soldier, 3) },
                        new[] { Group(EnemyType.Soldier, 1) }),
                    CreateWaveEntry(1, 2, 1,
                        new[] { Group(EnemyType.Soldier, 4) },
                        new[] { Group(EnemyType.Soldier, 2) }),
                    CreateWaveEntry(1, 3, 2,
                        new[] { Group(EnemyType.Soldier, 3), Group(EnemyType.Archer, 2) },
                        new[] { Group(EnemyType.Soldier, 2), Group(EnemyType.Archer, 1) }),

                    CreateWaveEntry(2, 1, 2,
                        new[] { Group(EnemyType.Soldier, 3), Group(EnemyType.Jester, 2) },
                        new[] { Group(EnemyType.Soldier, 2), Group(EnemyType.Jester, 2) }),
                    CreateWaveEntry(2, 2, 2,
                        new[] { Group(EnemyType.Tank, 1), Group(EnemyType.Soldier, 3) },
                        new[] { Group(EnemyType.Tank, 2), Group(EnemyType.Jester, 2) }),
                    CreateWaveEntry(2, 3, 2,
                        new[] { Group(EnemyType.Tank, 2), Group(EnemyType.Archer, 3) },
                        new[] { Group(EnemyType.Tank, 1), Group(EnemyType.Archer, 2), Group(EnemyType.Jester, 2) }),

                    CreateWaveEntry(3, 1, 2,
                        new[] { Group(EnemyType.Tank, 2), Group(EnemyType.Archer, 2) },
                        new[] { Group(EnemyType.DraconicKnight, 1), Group(EnemyType.Archer, 2) }),
                    CreateWaveEntry(3, 2, 2,
                        new[] { Group(EnemyType.Tank, 2), Group(EnemyType.DraconicKnight, 1), Group(EnemyType.Archer, 2) },
                        new[] { Group(EnemyType.Tank, 1), Group(EnemyType.DraconicKnight, 1), Group(EnemyType.Jester, 2) }),
                    CreateWaveEntry(3, 3, 2,
                        new[] { Group(EnemyType.Tank, 2), Group(EnemyType.DraconicKnight, 2), Group(EnemyType.Archer, 2) },
                        new[] { Group(EnemyType.Tank, 1), Group(EnemyType.DraconicKnight, 1), Group(EnemyType.Archer, 3) })
                };
            });
        }

        private static WaveEncounterEntry CreateWaveEntry(
            int row,
            int visit,
            int triggerRemaining,
            EnemySpawnGroup[] wave1,
            EnemySpawnGroup[] wave2)
        {
            return new WaveEncounterEntry
            {
                Row = row,
                VisitNumber = visit,
                Wave2TriggerRemainingCount = triggerRemaining,
                Wave1 = new List<EnemySpawnGroup>(wave1),
                Wave2 = new List<EnemySpawnGroup>(wave2)
            };
        }

        private static EnemySpawnGroup Group(EnemyType type, int count)
        {
            return new EnemySpawnGroup { Type = type, Count = count };
        }

        private static Sprite LoadSprite(string path)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static GameObject LoadPrefab(string path)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
    }
}
