using System;
using System.IO;
using System.Linq;
using GoblinRevenge.Combat;
using GoblinRevenge.Data;
using GoblinRevenge.Enemies;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GoblinRevenge.Editor
{
    /// <summary>
    /// Dựng Prefab hoàn chỉnh cho Draconic Knight và Fireball bằng 1 lệnh menu:
    /// Goblin Revenge/Enemies/Build Draconic Knight Prefabs.
    /// Tự động tạo/cập nhật PF_DraconicFireball.prefab, PF_DraconicKnight.prefab
    /// và gán Prefab vào SO_Enemy_DraconicKnight.asset để WaveSpawner spawn được ngay.
    /// </summary>
    [InitializeOnLoad]
    public static class DraconicKnightPrefabBuilder
    {
        private const string ArtDir = "Assets/_Project/Art/Characters/DraconicKnight";
        private const string AnimDir = "Assets/_Project/Animations/Enemies/Dragonic_Knight";
        private const string PrefabDir = "Assets/_Project/Prefabs/Enemies";
        private const string EnemyDataPath = "Assets/_Project/Data/Enemies/SO_Enemy_DraconicKnight.asset";
        private const string FireballPrefabPath = PrefabDir + "/PF_DraconicFireball.prefab";
        private const string KnightPrefabPath = PrefabDir + "/PF_DraconicKnight.prefab";
        private const string ReferenceTankPrefabPath = PrefabDir + "/PF_HeavySoldier.prefab";

        private const int EnemyLayer = 6;
        private const string SortingLayerCharacters = "Characters";

        static DraconicKnightPrefabBuilder()
        {
            EditorApplication.delayCall += BuildIfMissing;
        }

        private static void BuildIfMissing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(KnightPrefabPath) && File.Exists(FireballPrefabPath))
            {
                EnemyDataSO data = AssetDatabase.LoadAssetAtPath<EnemyDataSO>(EnemyDataPath);
                if (data != null && data.Prefab == null)
                {
                    GameObject existingKnight = AssetDatabase.LoadAssetAtPath<GameObject>(KnightPrefabPath);
                    if (existingKnight != null)
                    {
                        WireEnemyDataPrefab(existingKnight);
                        AssetDatabase.SaveAssets();
                    }
                }

                ReplaceScriptlessDraconicInOpenScenes();
                return;
            }

            BuildPrefabsInternal(selectCreated: false);
            ReplaceScriptlessDraconicInOpenScenes();
        }

        [MenuItem("Goblin Revenge/Enemies/Build Draconic Knight Prefabs")]
        public static void BuildPrefabs()
        {
            BuildPrefabsInternal(selectCreated: true);
            ReplaceScriptlessDraconicInOpenScenes();
        }

        /// <summary>
        /// Thay thế object DragonnicKnight / DragonicKnight_FireBall chưa gắn script trong Room01 đang mở
        /// bằng instance của PF_DraconicKnight đặt gọn bên trong hành lang Wallablezone.
        /// </summary>
        private static void ReplaceScriptlessDraconicInOpenScenes()
        {
            GameObject knightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KnightPrefabPath);
            if (knightPrefab == null)
            {
                return;
            }

            int sceneCount = SceneManager.sceneCount;
            for (int s = 0; s < sceneCount; s++)
            {
                Scene scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded || scene.name != "Room01")
                {
                    continue;
                }

                bool modified = false;
                bool spawnedReplacement = false;
                Vector3 spawnPos = new Vector3(2.77f, -2.0f, 0f);
                GameObject[] roots = scene.GetRootGameObjects();

                for (int i = 0; i < roots.Length; i++)
                {
                    GameObject root = roots[i];
                    if (root == null)
                    {
                        continue;
                    }

                    if (root.name == "DragonnicKnight" && root.GetComponent<DraconicKnightEnemy>() == null)
                    {
                        spawnPos = new Vector3(root.transform.position.x, -2.0f, 0f);
                        Object.DestroyImmediate(root);
                        modified = true;
                        spawnedReplacement = true;
                    }
                    else if (root.name == "DragonicKnight_FireBall" && root.GetComponent<DraconicFireballProjectile>() == null)
                    {
                        Object.DestroyImmediate(root);
                        modified = true;
                    }
                }

                if (spawnedReplacement)
                {
                    var instance = PrefabUtility.InstantiatePrefab(knightPrefab, scene) as GameObject;
                    if (instance != null)
                    {
                        instance.transform.position = spawnPos;
                    }
                }

                if (modified)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    Debug.Log("[DraconicKnightPrefabBuilder] Đã thay DragonnicKnight tạm trong Room01 bằng PF_DraconicKnight hoàn chỉnh.");
                }
            }
        }

        private static void BuildPrefabsInternal(bool selectCreated)
        {
            try
            {
                EnsureFolder(PrefabDir);

                Material spriteMaterial = ResolveSpriteMaterial();
                PhysicsMaterial2D footPhysicsMaterial = ResolveFootPhysicsMaterial();

                DraconicFireballProjectile fireballPrefab = CreateOrUpdateFireballPrefab(spriteMaterial);
                GameObject knightPrefab = CreateOrUpdateKnightPrefab(spriteMaterial, footPhysicsMaterial, fireballPrefab);
                WireEnemyDataPrefab(knightPrefab);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                if (selectCreated)
                {
                    Selection.activeObject = knightPrefab;
                }

                Debug.Log($"[DraconicKnightPrefabBuilder] Đã dựng {FireballPrefabPath}, {KnightPrefabPath} và gắn vào {EnemyDataPath}.");
            }
            catch (Exception e)
            {
                Debug.LogError($"[DraconicKnightPrefabBuilder] Lỗi khi dựng prefab Draconic Knight: {e.Message}\n{e}");
            }
        }

        private static DraconicFireballProjectile CreateOrUpdateFireballPrefab(Material spriteMaterial)
        {
            var root = new GameObject("PF_DraconicFireball");
            try
            {
                SpriteRenderer renderer = root.AddComponent<SpriteRenderer>();
                renderer.sprite = LoadFirstSprite($"{ArtDir}/draconic_knight_fireball_projectile.png");
                renderer.sortingLayerName = SortingLayerCharacters;
                renderer.sortingOrder = 5;
                if (spriteMaterial != null)
                {
                    renderer.sharedMaterial = spriteMaterial;
                }

                Animator animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(
                    $"{AnimDir}/DragonicKnight_FireBall.controller");

                Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.gravityScale = 0f;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;

                BoxCollider2D hitbox = root.AddComponent<BoxCollider2D>();
                hitbox.isTrigger = true;
                hitbox.size = new Vector2(1.3f, 0.65f);

                root.AddComponent<DraconicFireballProjectile>();

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, FireballPrefabPath);
                return saved.GetComponent<DraconicFireballProjectile>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static GameObject CreateOrUpdateKnightPrefab(
            Material spriteMaterial,
            PhysicsMaterial2D footPhysicsMaterial,
            DraconicFireballProjectile fireballPrefab)
        {
            var root = new GameObject("PF_DraconicKnight") { layer = EnemyLayer };
            root.transform.position = new Vector3(2.77f, -2.0f, 0f);
            try
            {
                SpriteRenderer renderer = root.AddComponent<SpriteRenderer>();
                renderer.sprite = LoadFirstSprite($"{ArtDir}/draconic_knight_idle.png");
                renderer.sortingLayerName = SortingLayerCharacters;
                renderer.sortingOrder = 0;
                if (spriteMaterial != null)
                {
                    renderer.sharedMaterial = spriteMaterial;
                }

                Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.gravityScale = 0f;
                rb.linearDamping = 15f;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;

                // Collider chân dạng rắn (isTrigger = false) khớp với Wallablezone và WaveSpawner.
                BoxCollider2D footCollider = root.AddComponent<BoxCollider2D>();
                footCollider.isTrigger = false;
                footCollider.offset = new Vector2(-0.015f, -1.65f);
                footCollider.size = new Vector2(1.2f, 0.42f);
                if (footPhysicsMaterial != null)
                {
                    footCollider.sharedMaterial = footPhysicsMaterial;
                }

                Animator animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(
                    $"{AnimDir}/DragonnicKnight.controller");

                // Hitbox thân (trigger) để Player đánh trúng và CombatHud canh đỉnh thanh máu.
                var hitboxGo = new GameObject("Hitbox") { layer = EnemyLayer };
                hitboxGo.transform.SetParent(root.transform, false);
                BoxCollider2D bodyHitbox = hitboxGo.AddComponent<BoxCollider2D>();
                bodyHitbox.isTrigger = true;
                bodyHitbox.offset = new Vector2(-0.02f, -0.01f);
                bodyHitbox.size = new Vector2(1.52f, 3.76f);

                var attackPointGo = new GameObject("AttackPoint");
                attackPointGo.transform.SetParent(root.transform, false);
                attackPointGo.transform.localPosition = new Vector3(1.35f, -0.35f, 0f);

                var firePointGo = new GameObject("FirePoint");
                firePointGo.transform.SetParent(root.transform, false);
                firePointGo.transform.localPosition = new Vector3(0.95f, 0.35f, 0f);

                DraconicKnightEnemy enemy = root.AddComponent<DraconicKnightEnemy>();
                SetObjectRefs(enemy,
                    ("enemyData", AssetDatabase.LoadAssetAtPath<EnemyDataSO>(EnemyDataPath)),
                    ("idleAnim", AssetDatabase.LoadAssetAtPath<AnimationClip>($"{AnimDir}/DragonicKnight_Idle.anim")),
                    ("walkAnim", AssetDatabase.LoadAssetAtPath<AnimationClip>($"{AnimDir}/DragonicKnight_Walk.anim")),
                    ("dashAnim", AssetDatabase.LoadAssetAtPath<AnimationClip>($"{AnimDir}/DragonicKnight_Dash.anim")),
                    ("slamAnim", AssetDatabase.LoadAssetAtPath<AnimationClip>($"{AnimDir}/DragonicKnight_Slam.anim")),
                    ("castAnim", AssetDatabase.LoadAssetAtPath<AnimationClip>($"{AnimDir}/DragonicKnight_Cast.anim")),
                    ("attackPoint", attackPointGo.transform),
                    ("firePoint", firePointGo.transform),
                    ("fireballPrefab", fireballPrefab),
                    ("burnEffectSprite", LoadFirstSprite($"{ArtDir}/draconic_knight_burn_effect.png")));

                return PrefabUtility.SaveAsPrefabAsset(root, KnightPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void WireEnemyDataPrefab(GameObject knightPrefab)
        {
            EnemyDataSO data = AssetDatabase.LoadAssetAtPath<EnemyDataSO>(EnemyDataPath);
            if (data == null)
            {
                Debug.LogWarning($"[DraconicKnightPrefabBuilder] Không tìm thấy {EnemyDataPath}.");
                return;
            }

            data.Prefab = knightPrefab;
            EditorUtility.SetDirty(data);
        }

        private static Material ResolveSpriteMaterial()
        {
            GameObject refPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ReferenceTankPrefabPath);
            SpriteRenderer refRenderer = refPrefab != null ? refPrefab.GetComponent<SpriteRenderer>() : null;
            return refRenderer != null ? refRenderer.sharedMaterial : null;
        }

        private static PhysicsMaterial2D ResolveFootPhysicsMaterial()
        {
            GameObject refPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ReferenceTankPrefabPath);
            BoxCollider2D refCollider = refPrefab != null ? refPrefab.GetComponent<BoxCollider2D>() : null;
            return refCollider != null ? refCollider.sharedMaterial : null;
        }

        private static Sprite LoadFirstSprite(string path)
        {
            Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (direct != null)
            {
                return direct;
            }

            return AssetDatabase.LoadAllAssetRepresentationsAtPath(path)
                .OfType<Sprite>()
                .OrderBy(s => s.name, StringComparer.Ordinal)
                .FirstOrDefault();
        }

        private static void SetObjectRefs(Object target, params (string propertyName, Object value)[] refs)
        {
            var serialized = new SerializedObject(target);
            for (int i = 0; i < refs.Length; i++)
            {
                SerializedProperty prop = serialized.FindProperty(refs[i].propertyName);
                if (prop == null)
                {
                    Debug.LogError($"[DraconicKnightPrefabBuilder] Không tìm thấy field '{refs[i].propertyName}' trên {target.GetType().Name}.");
                    continue;
                }

                prop.objectReferenceValue = refs[i].value;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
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
