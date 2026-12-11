using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GoblinRevenge.Data;
using GoblinRevenge.Enemies;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GoblinRevenge.Editor
{
    /// <summary>
    /// Dựng Boss King từ art thật bằng 1 lệnh menu: Goblin Revenge/Enemies/Build Boss King Prefab.
    ///   1. Cắt sprite sheet trong Art/Characters/BossKing (Phase1/, Phase2/: khung 1280x1024; Fx/: sóng lửa + vòng cảnh báo).
    ///   2. Tạo clip King_P1_* / King_P2_* + King.controller trong Animations/Enemies/King (nhịp khung khớp thời gian đòn trong KingBoss).
    ///   3. Dựng lại PF_BossKing.prefab (giữ GUID) và gán vào SO_Enemy_King.asset.
    /// Tự chạy khi mở project nếu prefab chưa có hoặc vẫn còn là bản tạm dùng Draconic Knight.
    /// </summary>
    [InitializeOnLoad]
    public static class BossKingPrefabBuilder
    {
        private const string ArtDir = "Assets/_Project/Art/Characters/BossKing";
        private const string Phase1Dir = ArtDir + "/Phase1";
        private const string Phase2Dir = ArtDir + "/Phase2";
        private const string FxDir = ArtDir + "/Fx";
        private const string AnimDir = "Assets/_Project/Animations/Enemies/King";
        private const string ControllerPath = AnimDir + "/King.controller";
        private const string PrefabDir = "Assets/_Project/Prefabs/Enemies";
        private const string KingDataPath = "Assets/_Project/Data/Enemies/SO_Enemy_King.asset";
        private const string KingPrefabPath = PrefabDir + "/PF_BossKing.prefab";
        private const string ReferenceTankPrefabPath = PrefabDir + "/PF_HeavySoldier.prefab";
        private const string NoBounceMaterialPath = "Assets/_Project/Data/Physics/PM_CharactersNoBounce.physicsMaterial2D";

        private const int EnemyLayer = 6;
        private const string SortingLayerCharacters = "Characters";

        // Khung nhân vật: 1280x1024, nhân vật quay phải, chân ở ~34px từ đáy, thân giữa ở x ~550px.
        // PPU 100 → King cao ~4.95 unit (~1.7x Knight Goblin 2.9 unit, theo GDD 3.6).
        // Pivot đặt sao cho chân nằm ở y = -2.45 so với tâm object (giống bố cục tâm-giữa của các quái khác).
        private const int CharFrameWidth = 1280;
        private const int CharFrameHeight = 1024;
        private const float CharPpu = 100f;
        private static readonly Vector2 CharPivot = new Vector2(550f / 1280f, 279f / 1024f);

        // FX: sóng lửa 4 khung 512x384 (pivot sát đáy), vòng cảnh báo 4 khung 384x160 (2 vàng bám theo, 2 đỏ khóa).
        private const string FlameWaveSheet = FxDir + "/king_fx_flame_wave.png";
        private const string LeapWarningSheet = FxDir + "/king_fx_leap_warning.png";

        private sealed class ClipSpec
        {
            public readonly string Field;
            public readonly string Sheet;
            public readonly string Suffix;
            public readonly int[] Frames;
            public readonly float[] Durations;
            public readonly bool Loop;
            public readonly bool Phase1Only;

            public ClipSpec(string field, string sheet, string suffix, int[] frames, float[] durations, bool loop, bool phase1Only = false)
            {
                Field = field;
                Sheet = sheet;
                Suffix = suffix;
                Frames = frames;
                Durations = durations;
                Loop = loop;
                Phase1Only = phase1Only;
            }
        }

        // Thời lượng từng khung khớp với mốc ra đòn mặc định trong KingBoss:
        //   Cleave: khung chém (2) ở 0.45s = cleaveTelegraph. Slam: khung đập đất (2) ở 0.30s = comboSlamDelay.
        //   Thrust: khung lướt (2) ở 0.55s = thrustTelegraph. Cast: khung sóng lửa (2) ở 0.50s = flameTelegraph.
        //   Riposte: khung chém phản (1) ở 0.12s. SwordStuck tổng 1.5s = leapStuckTime. Roar tổng 1.2s = phaseShiftDuration.
        private static readonly ClipSpec[] ClipSpecs =
        {
            new ClipSpec("idle", "king_idle", "Idle", null, new[] { 0.2f, 0.2f, 0.2f, 0.2f }, true),
            new ClipSpec("walk", "king_walk", "Walk", null, new[] { 0.16f, 0.16f, 0.16f, 0.16f }, true),
            new ClipSpec("cleave", "king_attack_cleave", "Cleave", null, new[] { 0.30f, 0.15f, 0.15f, 0.35f }, false),
            new ClipSpec("slam", "king_attack_slam", "Slam", null, new[] { 0.15f, 0.15f, 0.15f, 0.40f }, false),
            new ClipSpec("thrust", "king_attack_thrust", "Thrust", null, new[] { 0.30f, 0.25f, 0.15f, 0.45f }, false),
            new ClipSpec("castFlame", "king_cast_flame", "CastFlame", null, new[] { 0.30f, 0.20f, 0.20f, 0.40f }, false),
            new ClipSpec("guardLoop", "king_guard_loop", "GuardLoop", null, new[] { 0.15f, 0.15f, 0.15f }, true),
            new ClipSpec("guardRiposte", "king_guard_riposte", "GuardRiposte", null, new[] { 0.12f, 0.18f, 0.40f }, false),
            new ClipSpec("stunned", "king_stunned", "Stunned", new[] { 0 }, new[] { 0.25f }, false),
            new ClipSpec("stunnedLoop", "king_stunned", "StunnedLoop", new[] { 1, 2, 3 }, new[] { 0.2f, 0.2f, 0.2f }, true),
            new ClipSpec("leapUp", "king_leap_up", "LeapUp", new[] { 0, 1 }, new[] { 0.18f, 0.40f }, false),
            new ClipSpec("leapFall", "king_leap_up", "LeapFall", new[] { 2 }, new[] { 0.2f }, false),
            new ClipSpec("swordStuck", "king_sword_stuck", "SwordStuck", null, new[] { 0.6f, 0.6f, 0.3f }, false),
            new ClipSpec("hurt", "king_hurt", "Hurt", null, new[] { 0.08f, 0.10f }, false),
            new ClipSpec("death", "king_death", "Death", null, new[] { 0.35f, 0.35f, 0.35f, 0.60f }, false),
            new ClipSpec("phaseRoar", "king_phase_roar", "PhaseRoar", null, new[] { 0.20f, 0.30f, 0.35f, 0.35f }, false, phase1Only: true),
        };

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

            if (!File.Exists($"{Phase1Dir}/king_idle.png"))
            {
                // Chưa có art King trong project → không đụng vào prefab hiện tại.
                return;
            }

            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(KingPrefabPath);
            if (existing != null && !NeedsRebuild(existing))
            {
                EnemyDataSO data = AssetDatabase.LoadAssetAtPath<EnemyDataSO>(KingDataPath);
                if (data != null && data.Prefab == null)
                {
                    WireEnemyDataPrefab(existing);
                    AssetDatabase.SaveAssets();
                }

                return;
            }

            BuildInternal(selectCreated: false);
        }

        /// <summary>Prefab cũ (bản tạm dùng Animator Draconic Knight) hoặc thiếu clip King → dựng lại.</summary>
        private static bool NeedsRebuild(GameObject prefab)
        {
            Animator animator = prefab.GetComponentInChildren<Animator>(true);
            if (animator == null || animator.runtimeAnimatorController == null
                || AssetDatabase.GetAssetPath(animator.runtimeAnimatorController) != ControllerPath)
            {
                return true;
            }

            KingBoss boss = prefab.GetComponent<KingBoss>();
            if (boss == null)
            {
                return true;
            }

            var so = new SerializedObject(boss);
            SerializedProperty idle = so.FindProperty("phase1Anims.idle");
            SerializedProperty idle2 = so.FindProperty("phase2Anims.idle");
            return idle == null || idle.objectReferenceValue == null || idle2 == null || idle2.objectReferenceValue == null;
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
                if (!File.Exists($"{Phase1Dir}/king_idle.png") || !File.Exists($"{Phase2Dir}/king_idle.png"))
                {
                    Debug.LogError($"[BossKingPrefabBuilder] Thiếu art King trong {Phase1Dir} / {Phase2Dir}.");
                    return;
                }

                EnsureFolder(AnimDir);
                EnsureFolder(PrefabDir);

                ConfigureAllSheets();

                var phase1 = BuildClipSet(Phase1Dir, "King_P1");
                var phase2 = BuildClipSet(Phase2Dir, "King_P2");
                AnimatorController controller = BuildController(phase1.Values.Concat(phase2.Values).ToArray(), phase1["idle"]);
                AssetDatabase.SaveAssets();

                GameObject prefab = CreateOrUpdateKingPrefab(controller, phase1, phase2);
                WireEnemyDataPrefab(prefab);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                if (selectCreated)
                {
                    Selection.activeObject = prefab;
                }

                Debug.Log($"[BossKingPrefabBuilder] Đã cắt sprite King, tạo {phase1.Count + phase2.Count} clip + {ControllerPath}, dựng {KingPrefabPath} và gắn vào {KingDataPath}.");
            }
            catch (Exception e)
            {
                Debug.LogError($"[BossKingPrefabBuilder] Lỗi khi dựng prefab Boss King: {e.Message}\n{e}");
            }
        }

        // ---------------------------------------------------------------- Cắt sprite

        private static void ConfigureAllSheets()
        {
            var factory = new SpriteDataProviderFactories();
            factory.Init();

            foreach (string dir in new[] { Phase1Dir, Phase2Dir })
            {
                foreach (string path in Directory.GetFiles(dir, "*.png").Select(p => p.Replace('\\', '/')))
                {
                    ConfigureSheet(factory, path, CharFrameWidth, CharFrameHeight, CharPpu, CharPivot);
                }
            }

            ConfigureSheet(factory, FlameWaveSheet, 512, 384, 200f, new Vector2(0.5f, 0.03f));
            ConfigureSheet(factory, LeapWarningSheet, 384, 160, 100f, new Vector2(0.5f, 0.5f));
        }

        /// <summary>Cắt sheet 1 hàng thành các khung bằng nhau. Bỏ qua nếu đã đúng thiết lập (chạy lại an toàn).</summary>
        private static void ConfigureSheet(SpriteDataProviderFactories factory, string path, int frameW, int frameH, float ppu, Vector2 pivot)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[BossKingPrefabBuilder] Không tìm thấy texture {path}.");
                return;
            }

            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            int count = Mathf.Max(1, width / frameW);
            int maxSize = Mathf.Min(16384, Mathf.NextPowerOfTwo(Mathf.Max(width, height)));
            string baseName = Path.GetFileNameWithoutExtension(path);

            bool settingsMatch = importer.textureType == TextureImporterType.Sprite
                                 && importer.spriteImportMode == SpriteImportMode.Multiple
                                 && Mathf.Approximately(importer.spritePixelsPerUnit, ppu)
                                 && !importer.mipmapEnabled
                                 && importer.maxTextureSize >= maxSize;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = ppu;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = Mathf.Max(importer.maxTextureSize, maxSize);

            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] existing = provider.GetSpriteRects() ?? Array.Empty<SpriteRect>();

            var rects = new SpriteRect[count];
            bool rectsMatch = existing.Length == count;
            for (int i = 0; i < count; i++)
            {
                string name = $"{baseName}_{i}";
                var rect = new Rect(i * frameW, height - frameH, frameW, frameH);
                SpriteRect old = existing.FirstOrDefault(r => r.name == name);
                rectsMatch &= old != null && old.rect == rect && old.alignment == SpriteAlignment.Custom && old.pivot == pivot;
                rects[i] = new SpriteRect
                {
                    name = name,
                    spriteID = old != null ? old.spriteID : GUID.Generate(),
                    rect = rect,
                    alignment = SpriteAlignment.Custom,
                    pivot = pivot,
                    border = Vector4.zero
                };
            }

            if (rectsMatch && settingsMatch)
            {
                return;
            }

            provider.SetSpriteRects(rects);
            ISpriteNameFileIdDataProvider idProvider = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            idProvider?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToList());
            provider.Apply();
            importer.SaveAndReimport();
        }

        // ---------------------------------------------------------------- Clip & Animator

        private static Dictionary<string, AnimationClip> BuildClipSet(string artDir, string prefix)
        {
            var result = new Dictionary<string, AnimationClip>();
            bool isPhase1 = artDir == Phase1Dir;
            foreach (ClipSpec spec in ClipSpecs)
            {
                if (spec.Phase1Only && !isPhase1)
                {
                    continue;
                }

                string sheetPath = $"{artDir}/{spec.Sheet}.png";
                AnimationClip clip = CreateOrUpdateClip(sheetPath, $"{AnimDir}/{prefix}_{spec.Suffix}.anim", spec.Frames, spec.Durations, spec.Loop);
                if (clip != null)
                {
                    result[spec.Field] = clip;
                }
            }

            return result;
        }

        private static AnimationClip CreateOrUpdateClip(string sheetPath, string clipPath, int[] frames, float[] durations, bool loop)
        {
            Sprite[] sprites = LoadSortedSprites(sheetPath);
            if (sprites.Length == 0)
            {
                Debug.LogWarning($"[BossKingPrefabBuilder] {sheetPath} chưa có sprite, bỏ qua {clipPath}.");
                return null;
            }

            int[] order = frames ?? Enumerable.Range(0, sprites.Length).ToArray();
            var keys = new List<ObjectReferenceKeyframe>();
            float time = 0f;
            for (int i = 0; i < order.Length; i++)
            {
                keys.Add(new ObjectReferenceKeyframe { time = time, value = sprites[Mathf.Clamp(order[i], 0, sprites.Length - 1)] });
                time += durations[Mathf.Min(i, durations.Length - 1)];
            }

            // Khóa cuối để clip có đúng độ dài: loop quay về khung đầu, không loop giữ khung cuối.
            int endFrame = loop ? order[0] : order[order.Length - 1];
            keys.Add(new ObjectReferenceKeyframe { time = time, value = sprites[Mathf.Clamp(endFrame, 0, sprites.Length - 1)] });

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            bool isNew = clip == null;
            if (isNew)
            {
                clip = new AnimationClip();
            }

            clip.frameRate = 60f;
            EditorCurveBinding binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys.ToArray());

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

        private static AnimatorController BuildController(AnimationClip[] clips, AnimationClip defaultClip)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            var existing = new Dictionary<string, AnimatorState>();
            foreach (ChildAnimatorState child in sm.states)
            {
                existing[child.state.name] = child.state;
            }

            // State đặt đúng tên clip: KingBoss gọi animator.Play(clip.name).
            foreach (AnimationClip clip in clips)
            {
                if (clip == null)
                {
                    continue;
                }

                if (!existing.TryGetValue(clip.name, out AnimatorState state))
                {
                    state = sm.AddState(clip.name);
                    existing[clip.name] = state;
                }

                state.motion = clip;
                state.writeDefaultValues = false;
                if (clip == defaultClip)
                {
                    sm.defaultState = state;
                }
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        // ---------------------------------------------------------------- Prefab

        private static GameObject CreateOrUpdateKingPrefab(
            AnimatorController controller,
            Dictionary<string, AnimationClip> phase1,
            Dictionary<string, AnimationClip> phase2)
        {
            var root = new GameObject("PF_BossKing") { layer = EnemyLayer };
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

                // Collider chân rắn: đáy trùng chân sprite (y = -2.45), khớp Wallablezone và WaveSpawner.
                BoxCollider2D foot = root.AddComponent<BoxCollider2D>();
                foot.isTrigger = false;
                foot.offset = new Vector2(0f, -2.25f);
                foot.size = new Vector2(1.3f, 0.42f);
                foot.sharedMaterial = refFoot != null && refFoot.sharedMaterial != null
                    ? refFoot.sharedMaterial
                    : AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(NoBounceMaterialPath);

                // Visual: SpriteRenderer + Animator ở object con để Boss nhảy lên (Execution Leap) mà chân không dời.
                var visual = new GameObject("Visual") { layer = EnemyLayer };
                visual.transform.SetParent(root.transform, false);
                SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
                Sprite[] idleSprites = LoadSortedSprites($"{Phase1Dir}/king_idle.png");
                renderer.sprite = idleSprites.Length > 0 ? idleSprites[0] : null;
                renderer.sortingLayerName = SortingLayerCharacters;
                renderer.sortingOrder = 0;
                if (refRenderer != null)
                {
                    renderer.sharedMaterial = refRenderer.sharedMaterial;
                }

                Animator animator = visual.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;

                // Hitbox thân (trigger): từ chân tới vương miện, rộng bằng thân (không tính kiếm).
                var hitbox = new GameObject("Hitbox") { layer = EnemyLayer };
                hitbox.transform.SetParent(root.transform, false);
                BoxCollider2D body = hitbox.AddComponent<BoxCollider2D>();
                body.isTrigger = true;
                body.offset = new Vector2(0.05f, 0.0f);
                body.size = new Vector2(1.9f, 4.8f);

                KingBoss boss = root.AddComponent<KingBoss>();
                var so = new SerializedObject(boss);
                SetRef(so, "enemyData", AssetDatabase.LoadAssetAtPath<EnemyDataSO>(KingDataPath));
                SetRef(so, "visualRoot", visual.transform);
                SetRef(so, "bodyRenderer", renderer);
                SetRef(so, "animator", animator);
                foreach (var pair in phase1)
                {
                    SetRef(so, $"phase1Anims.{pair.Key}", pair.Value);
                }

                foreach (var pair in phase2)
                {
                    SetRef(so, $"phase2Anims.{pair.Key}", pair.Value);
                }

                SetSpriteArray(so, "flameWaveSprites", LoadSortedSprites(FlameWaveSheet));
                SetSpriteArray(so, "leapWarningSprites", LoadSortedSprites(LeapWarningSheet));
                so.ApplyModifiedPropertiesWithoutUndo();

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

        // ---------------------------------------------------------------- Tiện ích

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
            return underscore >= 0 && int.TryParse(sprite.name.Substring(underscore + 1), out int index) ? index : int.MaxValue;
        }

        private static void SetRef(SerializedObject so, string propertyPath, Object value)
        {
            SerializedProperty prop = so.FindProperty(propertyPath);
            if (prop == null)
            {
                Debug.LogError($"[BossKingPrefabBuilder] Không tìm thấy field '{propertyPath}' trên KingBoss.");
                return;
            }

            prop.objectReferenceValue = value;
        }

        private static void SetSpriteArray(SerializedObject so, string propertyPath, Sprite[] sprites)
        {
            SerializedProperty prop = so.FindProperty(propertyPath);
            if (prop == null || !prop.isArray)
            {
                Debug.LogError($"[BossKingPrefabBuilder] Không tìm thấy mảng '{propertyPath}' trên KingBoss.");
                return;
            }

            prop.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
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
