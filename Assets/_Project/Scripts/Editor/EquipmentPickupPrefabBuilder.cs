using System;
using System.IO;
using GoblinRevenge.Combat;
using GoblinRevenge.Data;
using GoblinRevenge.Enemies;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GoblinRevenge.Editor
{
    /// <summary>
    /// Dựng 3 prefab vật phẩm trang bị rơi cơ bản (Mũ, Giáp, Găng tay) và gắn vào 3 prefab quái
    /// Soldier (Mũ 15%), Tank / HeavySoldier (Giáp 15%), Archer (Găng tay 15%).
    /// Lệnh menu: Goblin Revenge/Items/Build Equipment Pickup Prefabs.
    /// </summary>
    [InitializeOnLoad]
    public static class EquipmentPickupPrefabBuilder
    {
        private const string PrefabDir = "Assets/_Project/Prefabs/Items";
        private const string DataDir = "Assets/_Project/Data/Equipment";
        private const string EnemyPrefabDir = "Assets/_Project/Prefabs/Enemies";

        private const string HelmetDataPath = DataDir + "/SO_Equip_Helmet.asset";
        private const string ArmorDataPath = DataDir + "/SO_Equip_Armor.asset";
        private const string GlovesDataPath = DataDir + "/SO_Equip_Gloves.asset";

        private const string HelmetPrefabPath = PrefabDir + "/PF_Pickup_Helmet.prefab";
        private const string ArmorPrefabPath = PrefabDir + "/PF_Pickup_Armor.prefab";
        private const string GlovesPrefabPath = PrefabDir + "/PF_Pickup_Gloves.prefab";

        private const string SoldierPrefabPath = EnemyPrefabDir + "/Soldier.prefab";
        private const string TankPrefabPath = EnemyPrefabDir + "/PF_HeavySoldier.prefab";
        private const string ArcherPrefabPath = EnemyPrefabDir + "/PF_Archer.prefab";

        private const string SortingLayerCharacters = "Characters";
        private const float TargetPickupWorldSize = 0.85f;

        static EquipmentPickupPrefabBuilder()
        {
            EditorApplication.delayCall += BuildIfMissing;
        }

        private static void BuildIfMissing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            bool allPrefabsExist = File.Exists(HelmetPrefabPath)
                && File.Exists(ArmorPrefabPath)
                && File.Exists(GlovesPrefabPath);

            if (allPrefabsExist && AreAllEnemyPrefabsWired())
            {
                return;
            }

            BuildPrefabsInternal(selectCreated: false);
        }

        [MenuItem("Goblin Revenge/Items/Build Equipment Pickup Prefabs")]
        public static void BuildPrefabs()
        {
            BuildPrefabsInternal(selectCreated: true);
        }

        private static void BuildPrefabsInternal(bool selectCreated)
        {
            try
            {
                EnsureFolder(PrefabDir);
                Material spriteMaterial = ResolveSpriteMaterial();

                GameObject helmetPrefab = CreateOrUpdatePickupPrefab("PF_Pickup_Helmet", HelmetPrefabPath, HelmetDataPath, spriteMaterial);
                GameObject armorPrefab = CreateOrUpdatePickupPrefab("PF_Pickup_Armor", ArmorPrefabPath, ArmorDataPath, spriteMaterial);
                GameObject glovesPrefab = CreateOrUpdatePickupPrefab("PF_Pickup_Gloves", GlovesPrefabPath, GlovesDataPath, spriteMaterial);

                WireEnemyPickupPrefab<SoldierEnemy>(SoldierPrefabPath, helmetPrefab);
                WireEnemyPickupPrefab<HeavySoldierEnemy>(TankPrefabPath, armorPrefab);
                WireEnemyPickupPrefab<ArcherEnemy>(ArcherPrefabPath, glovesPrefab);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (selectCreated && helmetPrefab != null)
                {
                    Selection.activeObject = helmetPrefab;
                }

                Debug.Log("[EquipmentPickupPrefabBuilder] Đã dựng 3 prefab trang bị (Mũ/Giáp/Găng tay) và gắn rơi 15% vào Soldier, Tank, Archer.");
            }
            catch (Exception e)
            {
                Debug.LogError($"[EquipmentPickupPrefabBuilder] Lỗi khi dựng prefab trang bị: {e.Message}\n{e}");
            }
        }

        private static GameObject CreateOrUpdatePickupPrefab(
            string prefabName,
            string prefabPath,
            string dataPath,
            Material spriteMaterial)
        {
            EquipmentDataSO data = AssetDatabase.LoadAssetAtPath<EquipmentDataSO>(dataPath);
            if (data == null)
            {
                throw new InvalidOperationException($"Không tìm thấy {dataPath}. Hãy chạy 'Goblin Revenge/Generate Default SO Assets' trước.");
            }

            var root = new GameObject(prefabName);
            try
            {
                var visual = new GameObject("Icon");
                visual.transform.SetParent(root.transform, false);

                SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
                renderer.sprite = data.Icon;
                renderer.sortingLayerName = SortingLayerCharacters;
                renderer.sortingOrder = 5;
                if (spriteMaterial != null)
                {
                    renderer.sharedMaterial = spriteMaterial;
                }

                if (data.Icon != null)
                {
                    Vector3 boundsSize = data.Icon.bounds.size;
                    float largest = Mathf.Max(boundsSize.x, boundsSize.y);
                    if (largest > 0.0001f)
                    {
                        visual.transform.localScale = Vector3.one * (TargetPickupWorldSize / largest);
                    }
                }

                CircleCollider2D trigger = root.AddComponent<CircleCollider2D>();
                trigger.isTrigger = true;
                trigger.radius = 0.65f;

                EquipmentPickup pickup = root.AddComponent<EquipmentPickup>();
                var serialized = new SerializedObject(pickup);
                SetRef(serialized, "equipmentData", data);
                SetRef(serialized, "iconRenderer", renderer);
                serialized.ApplyModifiedPropertiesWithoutUndo();

                return PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void WireEnemyPickupPrefab<TEnemy>(string enemyPrefabPath, GameObject pickupPrefab)
            where TEnemy : Component
        {
            if (pickupPrefab == null || !File.Exists(enemyPrefabPath))
            {
                return;
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(enemyPrefabPath);
            try
            {
                TEnemy enemy = contents.GetComponent<TEnemy>();
                if (enemy == null)
                {
                    Debug.LogWarning($"[EquipmentPickupPrefabBuilder] Không tìm thấy {typeof(TEnemy).Name} trên {enemyPrefabPath}.");
                    return;
                }

                var serialized = new SerializedObject(enemy);
                SerializedProperty prop = serialized.FindProperty("equipmentPickupPrefab");
                if (prop == null)
                {
                    Debug.LogWarning($"[EquipmentPickupPrefabBuilder] {typeof(TEnemy).Name} không có field 'equipmentPickupPrefab'.");
                    return;
                }

                if (prop.objectReferenceValue != pickupPrefab)
                {
                    prop.objectReferenceValue = pickupPrefab;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(contents, enemyPrefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static bool AreAllEnemyPrefabsWired()
        {
            return IsEnemyPrefabWired<SoldierEnemy>(SoldierPrefabPath)
                && IsEnemyPrefabWired<HeavySoldierEnemy>(TankPrefabPath)
                && IsEnemyPrefabWired<ArcherEnemy>(ArcherPrefabPath);
        }

        private static bool IsEnemyPrefabWired<TEnemy>(string enemyPrefabPath) where TEnemy : Component
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(enemyPrefabPath);
            if (prefab == null)
            {
                return true;
            }

            TEnemy enemy = prefab.GetComponent<TEnemy>();
            if (enemy == null)
            {
                return true;
            }

            var serialized = new SerializedObject(enemy);
            SerializedProperty prop = serialized.FindProperty("equipmentPickupPrefab");
            return prop != null && prop.objectReferenceValue != null;
        }

        private static Material ResolveSpriteMaterial()
        {
            GameObject refPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TankPrefabPath);
            SpriteRenderer refRenderer = refPrefab != null ? refPrefab.GetComponent<SpriteRenderer>() : null;
            return refRenderer != null ? refRenderer.sharedMaterial : null;
        }

        private static void SetRef(SerializedObject serialized, string propertyName, Object value)
        {
            SerializedProperty prop = serialized.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
            }
        }

        private static void EnsureFolder(string folder)
        {
            folder = folder.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
