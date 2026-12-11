using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GoblinRevenge.Board;
using GoblinRevenge.Data;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GoblinRevenge.Editor
{
    /// <summary>
    /// Dựng scene bàn cờ bằng 1 lệnh menu: Goblin Revenge/Board/Build Board Scene.
    /// Tạo (hoặc cập nhật): layout cố định tạm thời, animation xúc xắc d4, prefab ô, scene Board.unity
    /// và thêm scene vào Build Settings. Chạy lại an toàn (ghi đè các object bàn cờ trong scene).
    /// </summary>
    public static class BoardSceneBuilder
    {
        private const string ProjectRoot = "Assets/_Project";
        private const string BoardArt = ProjectRoot + "/Art/Board";
        private const string TileDataDir = ProjectRoot + "/Data/Tiles";
        private const string LayoutPath = ProjectRoot + "/Data/Board/SO_BoardLayout_Fixed.asset";
        private const string DiceClipPath = ProjectRoot + "/Animations/Board/Dice_Roll.anim";
        private const string DiceControllerPath = ProjectRoot + "/Animations/Board/Dice.controller";
        private const string TilePrefabPath = ProjectRoot + "/Prefabs/Board/PF_BoardTile.prefab";
        private const string ScenePath = ProjectRoot + "/Scenes/Board/Board.unity";
        private const string SceneTemplatePath = "Assets/Settings/Scenes/URP2DSceneTemplate.unity";

        private const string LayerBackground = "Background";
        private const string LayerGround = "Ground";
        private const string LayerCharacters = "Characters";

        private const float DiceFrameRate = 14f;
        private static readonly string[] BoardRootNames = { "Board", "Pawn", "Dice", "BoardSystems" };

        // Layout CỐ ĐỊNH TẠM THỜI, đúng số lượng từng loại ô theo Row trong tài liệu thiết kế map.
        // Ô 1 = Start, Ô 11 & 21 = Heal/Shop góc, Ô 31 = Boss. Bộ sinh map ngẫu nhiên sẽ thay phần này.
        private static readonly BoardTileType[][] FixedRows =
        {
            // Row 1: Ô 1–10
            new[]
            {
                BoardTileType.Start, BoardTileType.MonsterRoom, BoardTileType.AddGold, BoardTileType.EventRoom,
                BoardTileType.MonsterRoom, BoardTileType.MinusHP, BoardTileType.AddStoneOrCard,
                BoardTileType.ChallengeRoom, BoardTileType.EventRoom, BoardTileType.MonsterRoom
            },
            // Row 2: Ô 11–21
            new[]
            {
                BoardTileType.HealAndShop, BoardTileType.MonsterRoom, BoardTileType.AddGold,
                BoardTileType.MinusStoneOrCard, BoardTileType.EventRoom, BoardTileType.MonsterRoom,
                BoardTileType.MinusHP, BoardTileType.AddStoneOrCard, BoardTileType.ChallengeRoom,
                BoardTileType.MonsterRoom, BoardTileType.HealAndShop
            },
            // Row 3: Ô 22–31
            new[]
            {
                BoardTileType.MonsterRoom, BoardTileType.MinusHP, BoardTileType.AddStoneOrCard,
                BoardTileType.EventRoom, BoardTileType.MonsterRoom, BoardTileType.MinusStoneOrCard,
                BoardTileType.HealAndShop, BoardTileType.ChallengeRoom, BoardTileType.MonsterRoom,
                BoardTileType.Boss
            }
        };

        [MenuItem("Goblin Revenge/Board/Build Board Scene")]
        public static void BuildBoardScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            bool sceneExists = File.Exists(ScenePath);
            if (sceneExists && !EditorUtility.DisplayDialog(
                    "Board Scene",
                    $"{ScenePath} đã tồn tại.\nDựng lại các object bàn cờ (Board, Pawn, Dice, BoardSystems)?",
                    "Dựng lại", "Hủy"))
            {
                return;
            }

            try
            {
                CreateOrUpdateFixedLayout();
                CreateDiceAnimation(out string rollStateName);
                CreateTilePrefab();
                AssetDatabase.SaveAssets();

                Scene scene = OpenOrCreateScene(sceneExists);
                Camera cam = SetupCamera(scene);
                SetupGlobalLight(scene);

                // Mở scene (Single) sẽ dọn các object asset vừa tạo trong bộ nhớ,
                // nên phải load lại theo đường dẫn SAU khi mở scene, nếu không tham chiếu sẽ thành null.
                BoardLayoutSO layout = LoadRequired<BoardLayoutSO>(LayoutPath);
                AnimatorController diceController = LoadRequired<AnimatorController>(DiceControllerPath);
                BoardTileView tilePrefab = LoadRequired<GameObject>(TilePrefabPath).GetComponent<BoardTileView>();

                BoardView boardView = CreateBoard(tilePrefab);
                PawnMover pawn = CreatePawn();
                DiceRoller dice = CreateDice(diceController, rollStateName);

                var systems = new GameObject("BoardSystems");
                BoardHud hud = systems.AddComponent<BoardHud>();
                BoardController controller = systems.AddComponent<BoardController>();
                SetRefs(controller,
                    ("layout", layout),
                    ("playerData", AssetDatabase.LoadAssetAtPath<PlayerDataSO>("Assets/_Project/Data/Player/SO_Player_Default.asset")),
                    ("boardView", boardView),
                    ("pawn", pawn),
                    ("dice", dice),
                    ("hud", hud),
                    ("worldCamera", cam));

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AddSceneToBuildSettings(ScenePath);
                AssetDatabase.SaveAssets();

                Selection.activeGameObject = systems;
                Debug.Log($"[BoardSceneBuilder] Đã dựng {ScenePath}. Nhấn Play, SPACE hoặc click xúc xắc để tung.");
            }
            catch (Exception e)
            {
                Debug.LogError($"[BoardSceneBuilder] Lỗi khi dựng scene bàn cờ: {e.Message}\n{e}");
                EditorUtility.DisplayDialog("Board Scene", e.Message, "OK");
            }
        }

        [MenuItem("Goblin Revenge/Board/Create Fixed Board Layout")]
        public static void CreateFixedLayoutMenu()
        {
            BoardLayoutSO layout = CreateOrUpdateFixedLayout();
            AssetDatabase.SaveAssets();
            Selection.activeObject = layout;
        }

        // ---------------------------------------------------------------- Layout

        private static BoardLayoutSO CreateOrUpdateFixedLayout()
        {
            EnsureFolder(Path.GetDirectoryName(LayoutPath));

            BoardLayoutSO layout = AssetDatabase.LoadAssetAtPath<BoardLayoutSO>(LayoutPath);
            bool isNew = layout == null;
            if (isNew)
            {
                layout = ScriptableObject.CreateInstance<BoardLayoutSO>();
            }

            var tileCache = new Dictionary<BoardTileType, BoardTileDataSO>();
            layout.Rows = new List<BoardLayoutSO.Row>();
            for (int r = 0; r < FixedRows.Length; r++)
            {
                var row = new BoardLayoutSO.Row { Name = $"Row {r + 1}" };
                foreach (BoardTileType type in FixedRows[r])
                {
                    row.Tiles.Add(LoadTileData(type, tileCache));
                }

                layout.Rows.Add(row);
            }

            if (isNew)
            {
                AssetDatabase.CreateAsset(layout, LayoutPath);
            }
            else
            {
                EditorUtility.SetDirty(layout);
            }

            return layout;
        }

        private static BoardTileDataSO LoadTileData(BoardTileType type, Dictionary<BoardTileType, BoardTileDataSO> cache)
        {
            if (cache.TryGetValue(type, out BoardTileDataSO cached))
            {
                return cached;
            }

            string path = $"{TileDataDir}/SO_Tile_{type}.asset";
            BoardTileDataSO data = AssetDatabase.LoadAssetAtPath<BoardTileDataSO>(path);
            if (data == null)
            {
                throw new InvalidOperationException(
                    $"Không tìm thấy {path}. Chạy menu 'Goblin Revenge/Generate Default SO Assets' trước.");
            }

            cache[type] = data;
            return data;
        }

        // ---------------------------------------------------------------- Dice animation

        private static AnimatorController CreateDiceAnimation(out string rollStateName)
        {
            EnsureFolder(Path.GetDirectoryName(DiceClipPath));
            Sprite[] frames = LoadSprites($"{BoardArt}/Dice/d4_roll_sheet_8f.png");
            if (frames.Length == 0)
            {
                throw new InvalidOperationException("Không đọc được các frame trong d4_roll_sheet_8f.png.");
            }

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(DiceClipPath);
            bool isNew = clip == null;
            if (isNew)
            {
                clip = new AnimationClip();
            }

            clip.frameRate = DiceFrameRate;
            EditorCurveBinding binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
            var keys = new ObjectReferenceKeyframe[frames.Length + 1];
            for (int i = 0; i < frames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = i / DiceFrameRate, value = frames[i] };
            }

            // Key cuối giữ frame cuối đủ 1 nhịp trước khi lặp.
            keys[keys.Length - 1] = new ObjectReferenceKeyframe
            {
                time = frames.Length / DiceFrameRate,
                value = frames[frames.Length - 1]
            };
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (isNew)
            {
                AssetDatabase.CreateAsset(clip, DiceClipPath);
            }
            else
            {
                EditorUtility.SetDirty(clip);
            }

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(DiceControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPathWithClip(DiceControllerPath, clip);
            }

            rollStateName = clip.name;
            return controller;
        }

        // ---------------------------------------------------------------- Tile prefab

        private static BoardTileView CreateTilePrefab()
        {
            EnsureFolder(Path.GetDirectoryName(TilePrefabPath));
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var root = new GameObject("PF_BoardTile");
            try
            {
                var tileRenderer = root.AddComponent<SpriteRenderer>();
                tileRenderer.sprite = LoadSprite($"{BoardArt}/Tiles/tile_monster.png");
                tileRenderer.sortingLayerName = LayerGround;
                tileRenderer.sortingOrder = 0;

                SpriteRenderer highlight = CreateSprite("Highlight", root.transform,
                    LoadSprite($"{BoardArt}/Tiles/tile_highlight_overlay.png"), LayerGround, 5);
                highlight.enabled = false;

                TextMesh shadow = CreateLabel("NumberShadow", root.transform, font,
                    new Color(0f, 0f, 0f, 0.85f), new Vector3(0.91f, -0.91f, 0f), 6);
                TextMesh label = CreateLabel("Number", root.transform, font,
                    Color.white, new Vector3(0.88f, -0.88f, 0f), 7);

                BoardTileView view = root.AddComponent<BoardTileView>();
                SetRefs(view,
                    ("tileRenderer", tileRenderer),
                    ("highlightRenderer", highlight),
                    ("numberLabel", label),
                    ("numberShadow", shadow));

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, TilePrefabPath);
                return prefab.GetComponent<BoardTileView>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static TextMesh CreateLabel(string name, Transform parent, Font font, Color color, Vector3 localPos, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var meshRenderer = go.AddComponent<MeshRenderer>();
            var text = go.AddComponent<TextMesh>();
            text.text = "0";
            text.font = font;
            text.fontSize = 50;
            text.characterSize = 0.1f;
            text.fontStyle = FontStyle.Bold;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = color;

            if (font != null)
            {
                meshRenderer.sharedMaterial = font.material;
            }

            meshRenderer.sortingLayerName = LayerGround;
            meshRenderer.sortingOrder = order;
            return text;
        }

        // ---------------------------------------------------------------- Scene

        private static Scene OpenOrCreateScene(bool sceneExists)
        {
            EnsureFolder(Path.GetDirectoryName(ScenePath));

            if (sceneExists)
            {
                Scene existing = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                foreach (GameObject root in existing.GetRootGameObjects())
                {
                    if (BoardRootNames.Contains(root.name))
                    {
                        Object.DestroyImmediate(root);
                    }
                }

                return existing;
            }

            if (File.Exists(SceneTemplatePath) && AssetDatabase.CopyAsset(SceneTemplatePath, ScenePath))
            {
                return EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            return EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }

        private static Camera SetupCamera(Scene scene)
        {
            Camera cam = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                cam = root.GetComponentInChildren<Camera>(true);
                if (cam != null)
                {
                    break;
                }
            }

            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
            }

            // Bàn cờ 20.48 unit đặt ở gốc, bên phải để trống cho xúc xắc + HUD (tham chiếu 1920x1080).
            cam.orthographic = true;
            cam.orthographicSize = 10.8f;
            cam.transform.position = new Vector3(3.2f, 0f, -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.10f, 0.06f, 1f);
            EditorUtility.SetDirty(cam);
            EditorUtility.SetDirty(cam.transform);
            return cam;
        }

        /// <summary>
        /// Global Light 2D của template chỉ chiếu layer Default → sprite ở Ground/Characters bị đen.
        /// Cho đèn chiếu toàn bộ sorting layer.
        /// </summary>
        private static void SetupGlobalLight(Scene scene)
        {
            bool found = false;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Component component in root.GetComponentsInChildren<Component>(true))
                {
                    if (component == null || component.GetType().Name != "Light2D")
                    {
                        continue;
                    }

                    var so = new SerializedObject(component);
                    SerializedProperty layers = so.FindProperty("m_ApplyToSortingLayers");
                    if (layers == null || !layers.isArray)
                    {
                        continue;
                    }

                    SortingLayer[] all = SortingLayer.layers;
                    layers.arraySize = all.Length;
                    for (int i = 0; i < all.Length; i++)
                    {
                        layers.GetArrayElementAtIndex(i).intValue = all[i].id;
                    }

                    so.ApplyModifiedPropertiesWithoutUndo();
                    found = true;
                }
            }

            if (!found)
            {
                Debug.LogWarning("[BoardSceneBuilder] Không thấy Light 2D trong scene; sprite Lit có thể bị đen. " +
                                 "Hãy thêm Global Light 2D và chọn Target Sorting Layers = All.");
            }
        }

        private static BoardView CreateBoard(BoardTileView tilePrefab)
        {
            var board = new GameObject("Board");
            CreateSprite("Background", board.transform, LoadSprite($"{BoardArt}/Background/board_background.png"),
                LayerBackground, 0);

            var tiles = new GameObject("Tiles");
            tiles.transform.SetParent(board.transform, false);

            BoardView view = board.AddComponent<BoardView>();
            SetRefs(view,
                ("tilePrefab", tilePrefab),
                ("tileRoot", tiles.transform),
                ("clearedTileSprite", LoadSprite($"{BoardArt}/Tiles/tile_cleared.png")));
            return view;
        }

        private static PawnMover CreatePawn()
        {
            var pawn = new GameObject("Pawn");
            // Đặt sẵn ở Ô 1 cho dễ nhìn trong Scene view (runtime sẽ snap lại).
            pawn.transform.position = (Vector3)BoardGeometry.GetTilePosition(0, 10, 8f) + new Vector3(0f, -0.3f, 0f);

            SpriteRenderer shadow = CreateSprite("Shadow", pawn.transform,
                LoadSprite($"{BoardArt}/Pawn/pawn_shadow.png"), LayerCharacters, 0);
            shadow.transform.localPosition = new Vector3(0f, -0.03f, 0f);
            shadow.transform.localScale = Vector3.one * 0.45f;

            SpriteRenderer body = CreateSprite("Body", pawn.transform,
                LoadSprite($"{BoardArt}/Pawn/pawn.png"), LayerCharacters, 10);
            body.transform.localPosition = new Vector3(0f, 0.62f, 0f);
            body.transform.localScale = Vector3.one * 0.45f;

            PawnMover mover = pawn.AddComponent<PawnMover>();
            SetRefs(mover, ("body", body.transform), ("shadow", shadow.transform));
            return mover;
        }

        private static DiceRoller CreateDice(AnimatorController controller, string rollStateName)
        {
            var dice = new GameObject("Dice");
            dice.transform.position = new Vector3(15f, -1f, 0f);

            Sprite[] results = new Sprite[4];
            for (int i = 0; i < results.Length; i++)
            {
                results[i] = LoadSprite($"{BoardArt}/Dice/d4_result_{i + 1}.png");
            }

            SpriteRenderer shadow = CreateSprite("Shadow", dice.transform,
                LoadSprite($"{BoardArt}/Dice/d4_shadow.png"), LayerCharacters, 20);
            shadow.transform.localPosition = new Vector3(0f, -1.05f, 0f);
            shadow.transform.localScale = Vector3.one * 1.3f;

            SpriteRenderer body = CreateSprite("Body", dice.transform, results[3], LayerCharacters, 25);
            body.transform.localScale = Vector3.one * 1.3f;

            var animator = body.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;

            var click = dice.AddComponent<CircleCollider2D>();
            click.radius = 1.5f;
            click.offset = new Vector2(0f, 0.2f);

            DiceRoller roller = dice.AddComponent<DiceRoller>();
            SetRefs(roller,
                ("body", body),
                ("shadow", shadow.transform),
                ("animator", animator),
                ("clickArea", click));
            SetSpriteArray(roller, "rollFrames", LoadSprites($"{BoardArt}/Dice/d4_roll_sheet_8f.png"));
            SetSpriteArray(roller, "resultSprites", results);
            SetString(roller, "rollStateName", rollStateName);
            return roller;
        }

        private static void AddSceneToBuildSettings(string path)
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == path))
            {
                return;
            }

            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ---------------------------------------------------------------- Helpers

        private static T LoadRequired<T>(string path) where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                throw new InvalidOperationException($"Không load được {path}.");
            }

            return asset;
        }

        private static SpriteRenderer CreateSprite(string name, Transform parent, Sprite sprite, string sortingLayer, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingLayerName = sortingLayer;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static Sprite LoadSprite(string path)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                sprite = LoadSprites(path).FirstOrDefault();
            }

            if (sprite == null)
            {
                Debug.LogWarning($"[BoardSceneBuilder] Không tìm thấy sprite: {path}");
            }

            return sprite;
        }

        private static Sprite[] LoadSprites(string path)
        {
            return AssetDatabase.LoadAllAssetRepresentationsAtPath(path)
                .OfType<Sprite>()
                .OrderBy(s => s.name, StringComparer.Ordinal)
                .ToArray();
        }

        private static void SetRefs(Object target, params (string property, Object value)[] refs)
        {
            var so = new SerializedObject(target);
            foreach ((string property, Object value) in refs)
            {
                SerializedProperty p = so.FindProperty(property);
                if (p == null)
                {
                    Debug.LogError($"[BoardSceneBuilder] {target.GetType().Name} không có field '{property}'.");
                    continue;
                }

                p.objectReferenceValue = value;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSpriteArray(Object target, string property, Sprite[] values)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p == null || !p.isArray)
            {
                Debug.LogError($"[BoardSceneBuilder] {target.GetType().Name} không có mảng '{property}'.");
                return;
            }

            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetString(Object target, string property, string value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p == null)
            {
                Debug.LogError($"[BoardSceneBuilder] {target.GetType().Name} không có field '{property}'.");
                return;
            }

            p.stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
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
