using System;
using System.IO;
using System.Linq;
using GoblinRevenge.Data;
using GoblinRevenge.Enemies;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GoblinRevenge.Editor
{
    /// <summary>
    /// Dựng Prefab Boss King bằng 1 lệnh menu: Goblin Revenge/Enemies/Build Boss King Prefab.
    /// Tự chạy 1 lần khi mở project nếu chưa có PF_BossKing.prefab, và gán Prefab vào SO_Enemy_King.asset
    /// để WaveSpawner spawn được Boss ở Ô 31.
    /// Chưa có art riêng cho King nên tạm dùng sprite + Animator của Draconic Knight (to hơn 1.3x, tint giáp đen viền vàng,
    /// vương miện vẽ bằng code). Khi có art thật: đổi sprite / controller / clip trong prefab là xong.
    /// </summary>
    [InitializeOnLoad]
    public static class BossKingPrefabBuilder
    {
        private const string DraconicArtDir = "Assets/_Project/Art/Characters/DraconicKnight";
        private const string DraconicAnimDir = "Assets/_Project/Animations/Enemies/Dragonic_Knight";
        private const string PrefabDir = "Assets/_Project/Prefabs/Enemies";
        private const string KingDataPath = "Assets/_Project/Data/Enemies/SO_Enemy_King.asset";
        private const string KingPrefabPath = PrefabDir + "/PF_BossKing.prefab";
        private const string ReferenceTankPrefabPath = PrefabDir + "/PF_HeavySoldier.prefab";

        private const int EnemyLayer = 6;
        private const string SortingLayerCharacters = "Characters";
        private const float KingScale = 1.3f;

        static BossKingPrefabBuilder()
        {
            EditorApplication.delayCall += BuildIfMissing;
        }

        private static void BuildIfMissing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(KingPrefabPath))
            {
                EnemyDataSO data = AssetDatabase.LoadAssetAtPath<EnemyDataSO>(KingDataPath);
                if (data != null && data.Prefab == null)
                {
                    WireEnemyDataPrefab(AssetDatabase.LoadAssetAtPath<GameObject>(KingPrefabPath));
                    AssetDatabase.SaveAssets();
                }

                return;
            }

            BuildInternal(selectCreated: false);
        }

        [MenuItem("Goblin Revenge/Enemies/Build Boss King Prefab")]
        public static void BuildPrefab()
        {
            BuildInternal(selectCreated: true);
        }

        private static void BuildInternal(bool selectCreated)
        {
            try
            {
                EnsureFolder(PrefabDir);
                GameObject prefab = CreateOrUpdateKingPrefab();
                WireEnemyDataPrefab(prefab);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                if (selectCreated)
                {
                    Selection.activeObject = prefab;
                }

                Debug.Log($"[BossKingPrefabBuilder] Đã dựng {KingPrefabPath} và gắn vào {KingDataPath}.");
            }
            catch (Exception e)
            {
                Debug.LogError($"[BossKingPrefabBuilder] Lỗi khi dựng prefab Boss King: {e.Message}\n{e}");
            }
        }

        private static GameObject CreateOrUpdateKingPrefab()
        {
            var root = new GameObject("PF_BossKing") { layer = EnemyLayer };
            root.transform.localScale = new Vector3(KingScale, KingScale, 1f);
            try
            {
                GameObject reference = AssetDatabase.LoadAssetAtPath<GameObject>(ReferenceTankPrefabPath);
                SpriteRenderer refRenderer = reference != null ? reference.GetComponent<SpriteRenderer>() : null;
                BoxCollider2D refFoot = reference != null ? reference.GetComponent<BoxCollider2D>() : null;

                Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.gravityScale = 0f;
                rb.mass = 6f;
                rb.linearDamping = 15f;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;

                // Collider chân rắn (khớp Wallablezone và WaveSpawner) – cùng kích thước Draconic, scale theo root.
                BoxCollider2D foot = root.AddComponent<BoxCollider2D>();
                foot.isTrigger = false;
                foot.offset = new Vector2(-0.015f, -1.65f);
                foot.size = new Vector2(1.2f, 0.42f);
                if (refFoot != null)
                {
                    foot.sharedMaterial = refFoot.sharedMaterial;
                }

                // Visual: SpriteRenderer + Animator nằm ở object con để Boss nhảy lên (Execution Leap) mà chân không dời.
                var visual = new GameObject("Visual") { layer = EnemyLayer };
                visual.transform.SetParent(root.transform, false);
                SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
                renderer.sprite = LoadFirstSprite($"{DraconicArtDir}/draconic_knight_idle.png");
                renderer.sortingLayerName = SortingLayerCharacters;
                renderer.sortingOrder = 0;
                renderer.color = new Color(0.62f, 0.58f, 0.55f, 1f);
                if (refRenderer != null)
                {
                    renderer.sharedMaterial = refRenderer.sharedMaterial;
                }

                Animator animator = visual.AddComponent<Animator>();
                animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(
                    $"{DraconicAnimDir}/DragonnicKnight.controller");

                // Hitbox thân (trigger) để Player đánh trúng và CombatHud canh vị trí.
                var hitbox = new GameObject("Hitbox") { layer = EnemyLayer };
                hitbox.transform.SetParent(root.transform, false);
                BoxCollider2D body = hitbox.AddComponent<BoxCollider2D>();
                body.isTrigger = true;
                body.offset = new Vector2(-0.02f, -0.01f);
                body.size = new Vector2(1.6f, 3.8f);

                KingBoss boss = root.AddComponent<KingBoss>();
                SetObjectRefs(boss,
                    ("enemyData", AssetDatabase.LoadAssetAtPath<EnemyDataSO>(KingDataPath)),
                    ("visualRoot", visual.transform),
                    ("bodyRenderer", renderer),
                    ("animator", animator),
                    ("idleAnim", AssetDatabase.LoadAssetAtPath<AnimationClip>($"{DraconicAnimDir}/DragonicKnight_Idle.anim")),
                    ("walkAnim", AssetDatabase.LoadAssetAtPath<AnimationClip>($"{DraconicAnimDir}/DragonicKnight_Walk.anim")),
                    ("dashAnim", AssetDatabase.LoadAssetAtPath<AnimationClip>($"{DraconicAnimDir}/DragonicKnight_Dash.anim")),
                    ("slamAnim", AssetDatabase.LoadAssetAtPath<AnimationClip>($"{DraconicAnimDir}/DragonicKnight_Slam.anim")),
                    ("castAnim", AssetDatabase.LoadAssetAtPath<AnimationClip>($"{DraconicAnimDir}/DragonicKnight_Cast.anim")));

                return PrefabUtility.SaveAsPrefabAsset(root, KingPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void WireEnemyDataPrefab(GameObject prefab)
        {
            EnemyDataSO data = AssetDatabase.LoadAssetAtPath<EnemyDataSO>(KingDataPath);
            if (data == null || prefab == null)
            {
                Debug.LogWarning($"[BossKingPrefabBuilder] Không tìm thấy {KingDataPath} hoặc prefab Boss.");
                return;
            }

            data.Prefab = prefab;
            EditorUtility.SetDirty(data);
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
                    Debug.LogError($"[BossKingPrefabBuilder] Không tìm thấy field '{refs[i].propertyName}' trên {target.GetType().Name}.");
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
