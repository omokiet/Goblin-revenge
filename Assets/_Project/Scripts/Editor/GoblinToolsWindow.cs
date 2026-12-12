using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GoblinRevenge.Editor
{
    /// <summary>
    /// Bảng điều khiển chạy toàn bộ tool Editor của dự án theo đúng thứ tự phụ thuộc:
    /// dữ liệu SO → prefab quái / Boss / trang bị → scene phòng → scene bàn cờ → UI → bể thưởng → SFX.
    /// Mở: Goblin Revenge/Tools Window. Chạy nhanh tất cả: Goblin Revenge/Run All Tools.
    /// Tool đánh dấu "GHI ĐÈ" có thể xóa chỉnh sửa tay (scene / chỉ số SO) – mặc định không tick.
    /// </summary>
    public class GoblinToolsWindow : EditorWindow
    {
        private sealed class Tool
        {
            public readonly string Label;
            public readonly string MenuPath;
            public readonly string Description;
            public readonly bool Overwrites;
            public bool Selected;
            public string LastResult;

            public Tool(string label, string menuPath, string description, bool overwrites)
            {
                Label = label;
                MenuPath = menuPath;
                Description = description;
                Overwrites = overwrites;
                Selected = !overwrites;
            }
        }

        private const string MenuRoot = "Goblin Revenge/";

        // Thứ tự chạy = thứ tự phụ thuộc (bước sau dùng kết quả bước trước).
        private static List<Tool> CreateTools()
        {
            return new List<Tool>
            {
                new Tool("Sinh dữ liệu SO mặc định", MenuRoot + "Generate Default SO Assets",
                    "Tạo/cập nhật SO quái, Stone, Card, ô, trang bị, Wave. ĐẶT LẠI chỉ số về số mặc định trong code.", true),
                new Tool("Layout bàn cờ cố định", MenuRoot + "Board/Create Fixed Board Layout",
                    "Tạo/cập nhật SO_BoardLayout_Fixed theo 3 Row trong code.", true),
                new Tool("Archer & Jester", MenuRoot + "Build Archer & Jester Animations & Prefabs",
                    "Dựng animation + prefab Archer, Jester.", false),
                new Tool("Draconic Knight", MenuRoot + "Enemies/Build Draconic Knight Prefabs",
                    "Dựng prefab Draconic Knight + cầu lửa, gắn vào SO quái.", false),
                new Tool("Boss King", MenuRoot + "Enemies/Build Boss King Prefab",
                    "Cắt sprite King (Phase 1/2 + FX), tạo clip/Animator King, dựng PF_BossKing, gắn vào SO_Enemy_King.", false),
                new Tool("Trang bị rơi đồ", MenuRoot + "Items/Build Equipment Pickup Prefabs",
                    "Dựng prefab Mũ/Giáp/Găng và gắn rơi 15% vào Soldier/Tank/Archer.", false),
                new Tool("Wave Spawner trong phòng", MenuRoot + "Rooms/Setup Wave Spawner in Rooms",
                    "Gắn WaveSpawner + bảng Wave vào Room01/Room02 (mở và lưu scene phòng).", false),
                new Tool("Dựng lại scene bàn cờ", MenuRoot + "Board/Build Board Scene",
                    "DỰNG LẠI object Board, Pawn, Dice, BoardSystems trong Board.unity (mất chỉnh tay trên các object này).", true),
                new Tool("Start Menu + UI bàn cờ", MenuRoot + "UI/Setup Start Menu + Board UI",
                    "Tạo SO_UiTheme/SO_RewardPool, DỰNG LẠI StartMenu.unity và object GameUI trong Board.unity.", true),
                new Tool("Làm mới bể thưởng", MenuRoot + "UI/Refresh Reward Pool",
                    "Đưa toàn bộ Stone + Card trong Data/ vào SO_RewardPool.", false),
                new Tool("Thư viện SFX", MenuRoot + "Audio/Refresh SFX Library",
                    "Quét Audio/SFX → SO_SfxLibrary và gắn vào SO_UiTheme.", false),
            };
        }

        private List<Tool> tools;
        private Vector2 scroll;

        [MenuItem(MenuRoot + "Tools Window", false, 0)]
        public static void Open()
        {
            GoblinToolsWindow window = GetWindow<GoblinToolsWindow>("Goblin Tools");
            window.minSize = new Vector2(520f, 460f);
            window.Show();
        }

        [MenuItem(MenuRoot + "Run All Tools", false, 1)]
        public static void RunAllFromMenu()
        {
            List<Tool> all = CreateTools();
            foreach (Tool tool in all)
            {
                tool.Selected = true;
            }

            RunTools(all, askConfirm: true);
        }

        private void OnEnable()
        {
            tools ??= CreateTools();
        }

        private void OnGUI()
        {
            tools ??= CreateTools();

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Goblin Revenge – Chạy tool Editor", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Các tool chạy theo thứ tự từ trên xuống. Mục GHI ĐÈ có thể xóa chỉnh sửa tay trong scene / chỉ số SO, " +
                "nên mặc định không được tick. Nên commit Git trước khi chạy.", MessageType.Info);

            DrawQuickTests();

            scroll = EditorGUILayout.BeginScrollView(scroll);
            for (int i = 0; i < tools.Count; i++)
            {
                DrawTool(i + 1, tools[i]);
            }

            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Chọn mục an toàn"))
                {
                    foreach (Tool tool in tools)
                    {
                        tool.Selected = !tool.Overwrites;
                    }
                }

                if (GUILayout.Button("Chọn tất cả"))
                {
                    foreach (Tool tool in tools)
                    {
                        tool.Selected = true;
                    }
                }

                if (GUILayout.Button("Bỏ chọn"))
                {
                    foreach (Tool tool in tools)
                    {
                        tool.Selected = false;
                    }
                }
            }

            EditorGUILayout.Space(4f);
            int count = 0;
            foreach (Tool tool in tools)
            {
                if (tool.Selected)
                {
                    count++;
                }
            }

            using (new EditorGUI.DisabledScope(count == 0))
            {
                if (GUILayout.Button($"CHẠY {count} TOOL ĐÃ CHỌN", GUILayout.Height(36f)))
                {
                    RunTools(tools, askConfirm: true);
                    Repaint();
                }
            }
        }

        /// <summary>
        /// Test nhanh: tách riêng khỏi danh sách tool ở dưới, nên "Run All Tools" và "CHẠY TOOL ĐÃ CHỌN"
        /// không bao giờ kích hoạt (các nút này mở scene phòng và vào Play Mode).
        /// </summary>
        private static void DrawQuickTests()
        {
            EditorGUILayout.Space(2f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Test nhanh (vào Play Mode – không nằm trong Run All)", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "Mở Room01 và vào thẳng trận Boss King, kèm bảng test trong game (F1 bất tử, F2 dừng AI, F3 Phase 2, " +
                    "F4–F8 ép đòn, F9 hồi máu, F10 hạ Boss, F11 đánh lại, F12 ẩn bảng). Thoát Play sẽ mở lại scene đang làm.",
                    EditorStyles.wordWrappedMiniLabel);
                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Test phòng Boss", GUILayout.Height(28f)))
                    {
                        EditorApplication.delayCall += () => BossRoomTestLauncher.Launch(startPhase2: false);
                    }

                    if (GUILayout.Button("Test Boss – vào thẳng Phase 2", GUILayout.Height(28f)))
                    {
                        EditorApplication.delayCall += () => BossRoomTestLauncher.Launch(startPhase2: true);
                    }
                }
            }
        }

        private static void DrawTool(int order, Tool tool)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    string title = $"{order}. {tool.Label}" + (tool.Overwrites ? "   [GHI ĐÈ]" : string.Empty);
                    tool.Selected = EditorGUILayout.ToggleLeft(title, tool.Selected, EditorStyles.boldLabel);
                    if (!string.IsNullOrEmpty(tool.LastResult))
                    {
                        GUILayout.Label(tool.LastResult, GUILayout.Width(90f));
                    }

                    if (GUILayout.Button("Chạy", GUILayout.Width(56f)))
                    {
                        RunTools(new List<Tool> { tool }, askConfirm: tool.Overwrites, onlyThis: true);
                    }
                }

                EditorGUILayout.LabelField(tool.Description, EditorStyles.wordWrappedMiniLabel);
            }
        }

        private static void RunTools(List<Tool> list, bool askConfirm, bool onlyThis = false)
        {
            var selected = new List<Tool>();
            foreach (Tool tool in list)
            {
                if (onlyThis || tool.Selected)
                {
                    selected.Add(tool);
                }
            }

            if (selected.Count == 0)
            {
                return;
            }

            if (askConfirm)
            {
                var overwriting = new List<string>();
                foreach (Tool tool in selected)
                {
                    if (tool.Overwrites)
                    {
                        overwriting.Add("• " + tool.Label);
                    }
                }

                string message = $"Sẽ chạy {selected.Count} tool theo thứ tự.";
                if (overwriting.Count > 0)
                {
                    message += "\n\nCác tool sau GHI ĐÈ dữ liệu / scene (chỉnh tay có thể mất):\n" + string.Join("\n", overwriting) +
                               "\n\nNên commit Git trước khi chạy.";
                }

                if (!EditorUtility.DisplayDialog("Goblin Tools", message, "Chạy", "Hủy"))
                {
                    return;
                }
            }

            // Hỏi lưu scene đang sửa 1 lần trước khi các tool mở / đóng scene.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            int ok = 0;
            int failed = 0;
            try
            {
                for (int i = 0; i < selected.Count; i++)
                {
                    Tool tool = selected[i];
                    EditorUtility.DisplayProgressBar("Goblin Tools", $"{i + 1}/{selected.Count}: {tool.Label}", i / (float)selected.Count);
                    bool success;
                    try
                    {
                        success = EditorApplication.ExecuteMenuItem(tool.MenuPath);
                        if (!success)
                        {
                            Debug.LogError($"[GoblinTools] Không tìm thấy menu \"{tool.MenuPath}\".");
                        }
                    }
                    catch (Exception e)
                    {
                        success = false;
                        Debug.LogError($"[GoblinTools] Lỗi khi chạy \"{tool.Label}\": {e.Message}\n{e}");
                    }

                    tool.LastResult = success ? "✓ xong" : "✗ lỗi";
                    if (success)
                    {
                        ok++;
                    }
                    else
                    {
                        failed++;
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            string summary = $"[GoblinTools] Đã chạy {ok}/{selected.Count} tool" + (failed > 0 ? $", {failed} lỗi (xem Console)." : ".");
            if (failed > 0)
            {
                Debug.LogWarning(summary);
            }
            else
            {
                Debug.Log(summary);
            }
        }
    }
}
