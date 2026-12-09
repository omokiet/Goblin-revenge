using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GoblinRevenge.Combat;
using GoblinRevenge.Data;
using GoblinRevenge.Enemies;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace GoblinRevenge.Editor
{
    public static class ArcherJesterSetupBuilder
    {
        private const string ArcherArtDir = "Assets/_Project/Art/Characters/Archer";
        private const string JesterArtDir = "Assets/_Project/Art/Characters/Jester";
        private const string ArcherAnimDir = "Assets/_Project/Animations/Enemies/Archer";
        private const string JesterAnimDir = "Assets/_Project/Animations/Enemies/Jester";
        private const string PrefabDir = "Assets/_Project/Prefabs/Enemies";
        private const string EnemyDataDir = "Assets/_Project/Data/Enemies";
        private const string NoBounceMaterialPath = "Assets/_Project/Data/Physics/PM_CharactersNoBounce.physicsMaterial2D";

        [MenuItem("Goblin Revenge/Build Archer & Jester Animations & Prefabs")]
        public static void BuildAll()
        {
            EnsureFolder(ArcherAnimDir);
            EnsureFolder(JesterAnimDir);
            EnsureFolder(PrefabDir);

            EnemyBoltProjectile boltPrefab = BuildArcherBoltPrefab();
            BuildArcherPrefab(boltPrefab);
            BuildJesterPrefab();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GoblinRevenge] Built Archer & Jester animations, controllers, and prefabs.");
        }

        private static EnemyBoltProjectile BuildArcherBoltPrefab()
        {
            Sprite[] boltSprites = LoadSortedSprites($"{ArcherArtDir}/archer_bolt_projectile.png");
            GameObject go = new GameObject("PF_ArcherBolt");
            try
            {
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = boltSprites.Length > 0 ? boltSprites[0] : null;
                sr.sortingLayerName = "Characters";

                BoxCollider2D col = go.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                col.size = new Vector2(0.55f, 0.18f);

                go.AddComponent<EnemyBoltProjectile>();

                string prefabPath = $"{PrefabDir}/PF_ArcherBolt.prefab";
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                return saved.GetComponent<EnemyBoltProjectile>();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void BuildArcherPrefab(EnemyBoltProjectile boltPrefab)
        {
            AnimationClip idle = CreateOrUpdateClip($"{ArcherArtDir}/archer_idle.png", $"{ArcherAnimDir}/Archer_Idle.anim", 0.16f, loop: true);
            AnimationClip walk = CreateOrUpdateClip($"{ArcherArtDir}/archer_walk.png", $"{ArcherAnimDir}/Archer_Walk.anim", 0.14f, loop: true);
            AnimationClip shoot = CreateOrUpdateClip($"{ArcherArtDir}/archer_shoot.png", $"{ArcherAnimDir}/Archer_Shoot.anim", 0.12f, loop: false);
            AnimationClip rapidFire = CreateOrUpdateClip($"{ArcherArtDir}/archer_rapid_fire.png", $"{ArcherAnimDir}/Archer_RapidFire.anim", 0.10f, loop: false);
            AnimationClip knife = CreateOrUpdateClip($"{ArcherArtDir}/archer_knife.png", $"{ArcherAnimDir}/Archer_Knife.anim", 0.11f, loop: false);
            AnimationClip hurt = CreateOrUpdateClip($"{ArcherArtDir}/archer_hurt.png", $"{ArcherAnimDir}/Archer_Hurt.anim", 0.12f, loop: false);

            AnimatorController controller = BuildFlatController(
                $"{ArcherAnimDir}/Archer.controller",
                idle, walk, shoot, rapidFire, knife, hurt);

            Sprite[] idleSprites = LoadSortedSprites($"{ArcherArtDir}/archer_idle.png");
            GameObject go = CreateBaseEnemyObject("PF_Archer", idleSprites.Length > 0 ? idleSprites[0] : null, controller);
            try
            {
                ArcherEnemy enemy = go.AddComponent<ArcherEnemy>();
                SerializedObject so = new SerializedObject(enemy);
                so.FindProperty("enemyData").objectReferenceValue = AssetDatabase.LoadAssetAtPath<EnemyDataSO>($"{EnemyDataDir}/SO_Enemy_Archer.asset");
                so.FindProperty("idleAnim").objectReferenceValue = idle;
                so.FindProperty("walkAnim").objectReferenceValue = walk;
                so.FindProperty("shootAnim").objectReferenceValue = shoot;
                so.FindProperty("rapidFireAnim").objectReferenceValue = rapidFire;
                so.FindProperty("knifeAnim").objectReferenceValue = knife;
                so.FindProperty("hurtAnim").objectReferenceValue = hurt;
                so.FindProperty("boltPrefab").objectReferenceValue = boltPrefab;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/PF_Archer.prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void BuildJesterPrefab()
        {
            AnimationClip run = CreateOrUpdateClip($"{JesterArtDir}/jester_run.png", $"{JesterAnimDir}/Jester_Run.anim", 0.11f, loop: true);
            AnimationClip leap = CreateOrUpdateClip($"{JesterArtDir}/jester_leap.png", $"{JesterAnimDir}/Jester_Leap.anim", 0.12f, loop: false);
            AnimationClip latch = CreateOrUpdateClip($"{JesterArtDir}/jester_latch.png", $"{JesterAnimDir}/Jester_Latch.anim", 0.12f, loop: true);
            AnimationClip stunned = CreateOrUpdateClip($"{JesterArtDir}/jester_stunned.png", $"{JesterAnimDir}/Jester_Stunned.anim", 0.15f, loop: true);
            AnimationClip flee = CreateOrUpdateClip($"{JesterArtDir}/jester_flee.png", $"{JesterAnimDir}/Jester_Flee.anim", 0.11f, loop: true);
            AnimationClip fall = CreateOrUpdateClip($"{JesterArtDir}/jester_fall.png", $"{JesterAnimDir}/Jester_Fall.anim", 0.12f, loop: false);
            AnimationClip explosion = CreateOrUpdateClip($"{JesterArtDir}/jester_explosion.png", $"{JesterAnimDir}/Jester_Explosion.anim", 0.10f, loop: false);

            AnimatorController controller = BuildFlatController(
                $"{JesterAnimDir}/Jester.controller",
                run, leap, latch, stunned, flee, fall, explosion);

            Sprite[] runSprites = LoadSortedSprites($"{JesterArtDir}/jester_run.png");
            GameObject go = CreateBaseEnemyObject("PF_Jester", runSprites.Length > 0 ? runSprites[0] : null, controller);
            try
            {
                JesterEnemy enemy = go.AddComponent<JesterEnemy>();
                SerializedObject so = new SerializedObject(enemy);
                so.FindProperty("enemyData").objectReferenceValue = AssetDatabase.LoadAssetAtPath<EnemyDataSO>($"{EnemyDataDir}/SO_Enemy_Jester.asset");
                so.FindProperty("runAnim").objectReferenceValue = run;
                so.FindProperty("leapAnim").objectReferenceValue = leap;
                so.FindProperty("latchAnim").objectReferenceValue = latch;
                so.FindProperty("stunnedAnim").objectReferenceValue = stunned;
                so.FindProperty("fleeAnim").objectReferenceValue = flee;
                so.FindProperty("fallAnim").objectReferenceValue = fall;
                so.FindProperty("explosionAnim").objectReferenceValue = explosion;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/PF_Jester.prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static GameObject CreateBaseEnemyObject(string name, Sprite defaultSprite, AnimatorController controller)
        {
            GameObject go = new GameObject(name);
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0)
            {
                go.layer = enemyLayer;
            }
            else
            {
                Debug.LogWarning("[GoblinRevenge] Layer 'Enemy' not found; leaving prefab on Default layer.");
            }

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = defaultSprite;
            sr.sortingLayerName = "Characters";

            Animator anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;

            Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.linearDamping = 15f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            BoxCollider2D footCollider = go.AddComponent<BoxCollider2D>();
            footCollider.isTrigger = false;
            footCollider.offset = new Vector2(0f, -1.25f);
            footCollider.size = new Vector2(0.85f, 0.35f);
            footCollider.sharedMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(NoBounceMaterialPath);

            GameObject hitbox = new GameObject("Hitbox");
            hitbox.transform.SetParent(go.transform, false);
            hitbox.layer = go.layer;

            BoxCollider2D hurtBox = hitbox.AddComponent<BoxCollider2D>();
            hurtBox.isTrigger = true;
            hurtBox.size = new Vector2(1.35f, 2.6f);

            return go;
        }

        private static AnimationClip CreateOrUpdateClip(string texturePath, string clipPath, float frameInterval, bool loop)
        {
            Sprite[] sprites = LoadSortedSprites(texturePath);
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            bool isNew = clip == null;
            if (isNew)
            {
                clip = new AnimationClip();
            }

            clip.frameRate = 60f;
            EditorCurveBinding binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");

            if (sprites.Length > 0)
            {
                int keyCount = loop ? sprites.Length + 1 : sprites.Length;
                ObjectReferenceKeyframe[] keyframes = new ObjectReferenceKeyframe[keyCount];
                for (int i = 0; i < sprites.Length; i++)
                {
                    keyframes[i] = new ObjectReferenceKeyframe
                    {
                        time = i * frameInterval,
                        value = sprites[i]
                    };
                }

                if (loop)
                {
                    keyframes[sprites.Length] = new ObjectReferenceKeyframe
                    {
                        time = sprites.Length * frameInterval,
                        value = sprites[0]
                    };
                }

                AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (isNew)
            {
                AssetDatabase.CreateAsset(clip, clipPath);
            }
            else
            {
                EditorUtility.SetDirty(clip);
            }

            return clip;
        }

        private static AnimatorController BuildFlatController(string controllerPath, params AnimationClip[] clips)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            }

            AnimatorStateMachine rootSm = controller.layers[0].stateMachine;
            Dictionary<string, AnimatorState> existing = new Dictionary<string, AnimatorState>();
            foreach (ChildAnimatorState child in rootSm.states)
            {
                existing[child.state.name] = child.state;
            }

            for (int i = 0; i < clips.Length; i++)
            {
                AnimationClip clip = clips[i];
                if (clip == null) continue;

                if (!existing.TryGetValue(clip.name, out AnimatorState state))
                {
                    state = rootSm.AddState(clip.name);
                }

                state.motion = clip;
                if (i == 0)
                {
                    rootSm.defaultState = state;
                }
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static Sprite[] LoadSortedSprites(string texturePath)
        {
            return AssetDatabase.LoadAllAssetsAtPath(texturePath)
                .OfType<Sprite>()
                .OrderBy(GetTrailingIndex)
                .ThenBy(s => s.name, StringComparer.Ordinal)
                .ToArray();
        }

        private static int GetTrailingIndex(Sprite sprite)
        {
            int underscore = sprite.name.LastIndexOf('_');
            if (underscore >= 0 && int.TryParse(sprite.name.Substring(underscore + 1), out int index))
            {
                return index;
            }
            return int.MaxValue;
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (!Directory.Exists(assetFolderPath))
            {
                Directory.CreateDirectory(assetFolderPath);
            }
        }
    }
}
