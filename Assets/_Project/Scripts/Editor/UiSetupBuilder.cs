using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GoblinRevenge.Board;
using GoblinRevenge.Data;
using GoblinRevenge.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GoblinRevenge.Editor
{
    /// <summary>
    /// Dựng UI bằng 1 lệnh menu: Goblin Revenge/UI/Setup Start Menu + Board UI.
    /// - Tạo/cập nhật SO_UiTheme (texture UI) và SO_RewardPool (toàn bộ Stone + Card trong Data/).
    /// - Dựng scene Boot/StartMenu.unity (màn hình bắt đầu) và đặt lên đầu Build Settings.
    /// - Thêm object "GameUI" (Túi đồ + Menu thưởng) vào Board.unity, gán theme cho BoardHud.
    /// Chạy lại an toàn: chỉ ghi đè object "GameUI" trong Board và dựng lại StartMenu.
    /// </summary>
    public static class UiSetupBuilder
    {
        private const string ProjectRoot = "Assets/_Project";
        private const string ArtUi = ProjectRoot + "/Art/UI";
        private const string ArtItems = ProjectRoot + "/Art/Items";
        private const string ThemePath = ProjectRoot + "/Data/UI/SO_UiTheme.asset";
        private const string RewardPoolPath = ProjectRoot + "/Data/Rewards/SO_RewardPool.asset";
        private const string StonesDir = ProjectRoot + "/Data/Stones";
        private const string CardsDir = ProjectRoot + "/Data/Cards";
        private const string TilesDir = ProjectRoot + "/Data/Tiles";
        private const string StartScenePath = ProjectRoot + "/Scenes/Boot/StartMenu.unity";
        private const string BoardScenePath = ProjectRoot + "/Scenes/Board/Board.unity";
        private const string GameUiRootName = "GameUI";

        // Ảnh do nhóm tạo thêm (cần import dạng Sprite).
        private static readonly string[] ScreenTextures =
        {
            ArtUi + "/Screens/start_menu_background.png",
            ArtUi + "/Screens/start_menu_title_logo.png",
            ArtUi + "/Buttons/round_pause.png"
        };

        [MenuItem("Goblin Revenge/UI/Setup Start Menu + Board UI")]
        public static void SetupAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            try
            {
                ConfigureScreenTextures();
                CreateOrUpdateTheme();
                CreateOrUpdateRewardPool();
                AssetDatabase.SaveAssets();

                BuildStartMenuScene();
                bool boardWired = WireBoardScene();
                AddSceneToBuildSettings(StartScenePath, first: true);
                AssetDatabase.SaveAssets();

                EditorSceneManager.OpenScene(StartScenePath, OpenSceneMode.Single);
                Debug.Log("[UiSetupBuilder] Xong: StartMenu.unity (đầu Build Settings), SO_UiTheme, SO_RewardPool" +
                          (boardWired ? ", GameUI trong Board.unity." : ". (Chưa có Board.unity – chạy 'Build Board Scene' rồi chạy lại menu này.)") +
                          " Nhấn Play để test.");
            }
            catch (Exception e)
            {
                Debug.LogError($"[UiSetupBuilder] Lỗi: {e.Message}\n{e}");
                EditorUtility.DisplayDialog("UI Setup", e.Message, "OK");
            }
        }

        [MenuItem("Goblin Revenge/UI/Refresh Reward Pool")]
        public static void RefreshRewardPoolMenu()
        {
            RewardPoolSO pool = CreateOrUpdateRewardPool();
            AssetDatabase.SaveAssets();
            Selection.activeObject = pool;
        }

        // ---------------------------------------------------------------- Assets

        private static void ConfigureScreenTextures()
        {
            foreach (string path in ScreenTextures)
            {
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                {
                    Debug.LogWarning($"[UiSetupBuilder] Không tìm thấy {path}.");
                    continue;
                }

                bool changed = importer.textureType != TextureImporterType.Sprite
                               || importer.spriteImportMode != SpriteImportMode.Single
                               || importer.mipmapEnabled
                               || importer.maxTextureSize != 2048
                               || !importer.alphaIsTransparency;
                if (!changed)
                {
                    continue;
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
        }

        private static UiThemeSO CreateOrUpdateTheme()
        {
            EnsureFolder(Path.GetDirectoryName(ThemePath));
            UiThemeSO theme = AssetDatabase.LoadAssetAtPath<UiThemeSO>(ThemePath);
            bool isNew = theme == null;
            if (isNew)
            {
                theme = ScriptableObject.CreateInstance<UiThemeSO>();
            }

            theme.StartBackground = Tex(ScreenTextures[0]);
            theme.StartTitleLogo = Tex(ScreenTextures[1]);

            theme.PanelDark = Tex($"{ArtUi}/Panels/panel_dark_9slice.png");
            theme.PanelWood = Tex($"{ArtUi}/Panels/panel_wood_9slice.png");
            theme.RewardSlot = Tex($"{ArtUi}/Panels/reward_slot.png");
            theme.RewardSlotSelected = Tex($"{ArtUi}/Panels/reward_slot_selected.png");
            theme.BannerRed = Tex($"{ArtUi}/Panels/banner_red.png");
            theme.BannerBlue = Tex($"{ArtUi}/Panels/banner_blue.png");
            theme.BannerPurple = Tex($"{ArtUi}/Panels/banner_purple.png");

            theme.ButtonGold = Tex($"{ArtUi}/Buttons/button_gold_normal.png");
            theme.ButtonGoldPressed = Tex($"{ArtUi}/Buttons/button_gold_pressed.png");
            theme.ButtonGreen = Tex($"{ArtUi}/Buttons/button_green_normal.png");
            theme.ButtonGreenPressed = Tex($"{ArtUi}/Buttons/button_green_pressed.png");
            theme.ButtonRed = Tex($"{ArtUi}/Buttons/button_red_normal.png");
            theme.ButtonRedPressed = Tex($"{ArtUi}/Buttons/button_red_pressed.png");
            theme.ButtonBlue = Tex($"{ArtUi}/Buttons/button_blue_normal.png");
            theme.ButtonBluePressed = Tex($"{ArtUi}/Buttons/button_blue_pressed.png");
            theme.ButtonDisabled = Tex($"{ArtUi}/Buttons/button_disabled.png");
            theme.RoundClose = Tex($"{ArtUi}/Buttons/round_close.png");
            theme.RoundPause = Tex($"{ArtUi}/Buttons/round_pause.png");

            theme.HpBarFrame = Tex($"{ArtUi}/HUD/hp_bar_frame.png");
            theme.HpBarFill = Tex($"{ArtUi}/HUD/hp_bar_fill.png");
            theme.HpBarFillDamage = Tex($"{ArtUi}/HUD/hp_bar_fill_damage.png");
            theme.GoldPlate = Tex($"{ArtUi}/HUD/gold_plate.png");
            theme.StoneLevelBadges = new[]
            {
                Tex($"{ArtUi}/HUD/stone_level_badge_lv1.png"),
                Tex($"{ArtUi}/HUD/stone_level_badge_lv2.png"),
                Tex($"{ArtUi}/HUD/stone_level_badge_lv3.png")
            };

            theme.IconBag = Tex($"{ArtUi}/Icons/icon_bag.png");
            theme.IconCoin = Tex($"{ArtUi}/Icons/icon_coin.png");
            theme.IconHeart = Tex($"{ArtUi}/Icons/icon_heart.png");
            theme.CardBack = Tex($"{ArtItems}/Cards/Frames/card_back.png");
            theme.EquipSlotIcons = new[]
            {
                Tex($"{ArtItems}/Equipment/equip_helmet.png"),
                Tex($"{ArtItems}/Equipment/equip_armor.png"),
                Tex($"{ArtItems}/Equipment/equip_gauntlet.png")
            };

            // Bảng Hướng dẫn ở màn hình bắt đầu.
            theme.TutorialTiles = FindAssets<BoardTileDataSO>(TilesDir).OrderBy(tile => (int)tile.Type).ToArray();
            theme.TutorialHero = AssetDatabase.LoadAllAssetsAtPath($"{ProjectRoot}/Art/Characters/Player/player_idle.png")
                .OfType<Sprite>()
                .OrderBy(sprite => sprite.name == "player_idle_0" ? 0 : 1)
                .ThenBy(sprite => sprite.name, StringComparer.Ordinal)
                .FirstOrDefault();
            theme.TutorialDice = Tex($"{ProjectRoot}/Art/Board/Dice/d4_result_4.png");
            theme.TutorialCrown = Tex($"{ArtUi}/Icons/icon_crown.png");

            if (isNew)
            {
                AssetDatabase.CreateAsset(theme, ThemePath);
            }
            else
            {
                EditorUtility.SetDirty(theme);
            }

            return theme;
        }

        private static RewardPoolSO CreateOrUpdateRewardPool()
        {
            EnsureFolder(Path.GetDirectoryName(RewardPoolPath));
            RewardPoolSO pool = AssetDatabase.LoadAssetAtPath<RewardPoolSO>(RewardPoolPath);
            bool isNew = pool == null;
            if (isNew)
            {
                pool = ScriptableObject.CreateInstance<RewardPoolSO>();
            }

            pool.Stones = FindAssets<StoneDataSO>(StonesDir);
            pool.Cards = FindAssets<CardDataSO>(CardsDir);
            if (pool.Stones.Length == 0 || pool.Cards.Length == 0)
            {
                Debug.LogWarning("[UiSetupBuilder] Bể thưởng thiếu Stone/Card. Chạy 'Goblin Revenge/Generate Default SO Assets' trước.");
            }

            if (isNew)
            {
                AssetDatabase.CreateAsset(pool, RewardPoolPath);
            }
            else
            {
                EditorUtility.SetDirty(pool);
            }

            return pool;
        }

        private static T[] FindAssets<T>(string folder) where T : Object
        {
            if (!AssetDatabase.IsValidFolder(folder))
            {
                return Array.Empty<T>();
            }

            return AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { folder })
                .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => AssetDatabase.LoadAssetAtPath<T>(path))
                .Where(a => a != null)
                .ToArray();
        }

        // ---------------------------------------------------------------- Scenes

        private static void BuildStartMenuScene()
        {
            EnsureFolder(Path.GetDirectoryName(StartScenePath));
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Load lại asset SAU khi mở scene mới (tránh tham chiếu null).
            UiThemeSO theme = LoadRequired<UiThemeSO>(ThemePath);
            RewardPoolSO pool = LoadRequired<RewardPoolSO>(RewardPoolPath);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0f, 0f, -10f);

            var menuGo = new GameObject("StartMenu");
            StartMenuScreen menu = menuGo.AddComponent<StartMenuScreen>();
            SetRefs(menu, ("theme", theme));
            SetString(menu, "boardSceneName", Path.GetFileNameWithoutExtension(BoardScenePath));

            CreateGameUi(theme, pool);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, StartScenePath))
            {
                throw new InvalidOperationException($"Không lưu được {StartScenePath}.");
            }
        }

        private static bool WireBoardScene()
        {
            if (!File.Exists(BoardScenePath))
            {
                Debug.LogWarning($"[UiSetupBuilder] Chưa có {BoardScenePath}.");
                return false;
            }

            Scene scene = EditorSceneManager.OpenScene(BoardScenePath, OpenSceneMode.Single);
            UiThemeSO theme = LoadRequired<UiThemeSO>(ThemePath);
            RewardPoolSO pool = LoadRequired<RewardPoolSO>(RewardPoolPath);

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == GameUiRootName)
                {
                    Object.DestroyImmediate(root);
                }
            }

            CreateGameUi(theme, pool);

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (BoardHud hud in root.GetComponentsInChildren<BoardHud>(true))
                {
                    SetRefs(hud, ("theme", theme));
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddSceneToBuildSettings(BoardScenePath, first: false);
            return true;
        }

        private static void CreateGameUi(UiThemeSO theme, RewardPoolSO pool)
        {
            var go = new GameObject(GameUiRootName);
            GameUi gameUi = go.AddComponent<GameUi>();
            go.AddComponent<InventoryMenu>();
            go.AddComponent<RewardMenu>();
            SetRefs(gameUi, ("theme", theme), ("rewardPool", pool));
        }

        private static void AddSceneToBuildSettings(string path, bool first)
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            int existing = scenes.FindIndex(s => s.path == path);
            if (existing >= 0)
            {
                if (!first || existing == 0)
                {
                    return;
                }

                scenes.RemoveAt(existing);
            }

            var entry = new EditorBuildSettingsScene(path, true);
            if (first)
            {
                scenes.Insert(0, entry);
            }
            else
            {
                scenes.Add(entry);
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ---------------------------------------------------------------- Helpers

        private static Texture2D Tex(string path)
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null)
            {
                Debug.LogWarning($"[UiSetupBuilder] Không tìm thấy texture: {path}");
            }

            return tex;
        }

        private static T LoadRequired<T>(string path) where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                throw new InvalidOperationException($"Không load được {path}.");
            }

            return asset;
        }

        private static void SetRefs(Object target, params (string property, Object value)[] refs)
        {
            var so = new SerializedObject(target);
            foreach ((string property, Object value) in refs)
            {
                SerializedProperty p = so.FindProperty(property);
                if (p == null)
                {
                    Debug.LogError($"[UiSetupBuilder] {target.GetType().Name} không có field '{property}'.");
                    continue;
                }

                p.objectReferenceValue = value;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetString(Object target, string property, string value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p == null)
            {
                Debug.LogError($"[UiSetupBuilder] {target.GetType().Name} không có field '{property}'.");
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
