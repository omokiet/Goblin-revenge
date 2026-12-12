using System.IO;
using GoblinRevenge.Data;
using GoblinRevenge.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.Editor
{
    /// <summary>
    /// Test nhanh trận Boss King: mở Room01 (phòng của Ô 31), bật RoomTestSession rồi vào Play Mode.
    /// Trong game có bảng BossTestHarness (F1–F12). Thoát Play thì mở lại scene đang làm trước đó.
    /// Không có trong danh sách của GoblinToolsWindow nên "Run All Tools" không bao giờ gọi tới.
    /// Không sửa scene hay prefab nào: cài đặt test chỉ sống trong SessionState cho đúng lần Play đó.
    /// </summary>
    [InitializeOnLoad]
    public static class BossRoomTestLauncher
    {
        private const string BossRoomScenePath = "Assets/_Project/Scenes/Rooms/Room01.unity";
        private const string KingDataPath = "Assets/_Project/Data/Enemies/SO_Enemy_King.asset";
        private const string BuildBossMenu = "Goblin Revenge/Enemies/Build Boss King Prefab";
        private const string ReturnSceneKey = "GoblinRevenge.RoomTest.ReturnScene";

        static BossRoomTestLauncher()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Goblin Revenge/Test/Test phòng Boss", false, 200)]
        public static void TestBossRoom()
        {
            Launch(startPhase2: false);
        }

        [MenuItem("Goblin Revenge/Test/Test phòng Boss (vào thẳng Phase 2)", false, 201)]
        public static void TestBossRoomPhase2()
        {
            Launch(startPhase2: true);
        }

        [MenuItem("Goblin Revenge/Test/Test phòng Boss", true)]
        [MenuItem("Goblin Revenge/Test/Test phòng Boss (vào thẳng Phase 2)", true)]
        private static bool CanLaunch()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        public static void Launch(bool startPhase2, bool godMode = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[BossTest] Đang ở Play Mode – thoát Play rồi chạy lại.");
                return;
            }

            if (!File.Exists(BossRoomScenePath))
            {
                Debug.LogError($"[BossTest] Không tìm thấy scene {BossRoomScenePath}.");
                return;
            }

            // Prefab Boss chưa gắn vào SO thì dựng trước, tránh vào phòng mà không có Boss.
            EnemyDataSO kingData = AssetDatabase.LoadAssetAtPath<EnemyDataSO>(KingDataPath);
            if (kingData == null || kingData.Prefab == null)
            {
                EditorApplication.ExecuteMenuItem(BuildBossMenu);
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string currentScene = SceneManager.GetActiveScene().path;
            SessionState.SetString(ReturnSceneKey, currentScene != BossRoomScenePath ? currentScene : string.Empty);

            EditorSceneManager.OpenScene(BossRoomScenePath, OpenSceneMode.Single);

            SessionState.SetBool(RoomTestSession.KeyBossTest, true);
            SessionState.SetBool(RoomTestSession.KeyStartPhase2, startPhase2);
            SessionState.SetBool(RoomTestSession.KeyGodMode, godMode);
            Debug.Log($"[BossTest] Vào Play: test phòng Boss{(startPhase2 ? " (Phase 2)" : string.Empty)}.");
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode)
            {
                return;
            }

            // Dọn key phòng khi Play bị hủy trước khi runtime kịp đọc.
            SessionState.EraseBool(RoomTestSession.KeyBossTest);
            SessionState.EraseBool(RoomTestSession.KeyStartPhase2);
            SessionState.EraseBool(RoomTestSession.KeyGodMode);

            string returnScene = SessionState.GetString(ReturnSceneKey, string.Empty);
            SessionState.EraseString(ReturnSceneKey);
            if (string.IsNullOrEmpty(returnScene) || !File.Exists(returnScene))
            {
                return;
            }

            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode && SceneManager.GetActiveScene().path == BossRoomScenePath)
                {
                    EditorSceneManager.OpenScene(returnScene, OpenSceneMode.Single);
                }
            };
        }
    }
}
