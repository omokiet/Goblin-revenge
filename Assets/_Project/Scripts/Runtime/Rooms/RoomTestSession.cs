using GoblinRevenge.Board;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.Rooms
{
    /// <summary>
    /// Phiên test phòng Boss bật từ Editor (Goblin Revenge/Test/Test phòng Boss hoặc nút trong Goblin Tools).
    /// Editor ghi yêu cầu vào SessionState rồi vào Play; lúc khởi động runtime đọc 1 lần và xóa key,
    /// nên lần bấm Play bình thường sau đó không còn ở chế độ test. Bản build luôn tắt.
    /// </summary>
    public static class RoomTestSession
    {
        public const string KeyBossTest = "GoblinRevenge.RoomTest.Boss";
        public const string KeyStartPhase2 = "GoblinRevenge.RoomTest.BossPhase2";
        public const string KeyGodMode = "GoblinRevenge.RoomTest.GodMode";

        /// <summary>Đang test phòng Boss (WaveSpawner bỏ qua cài đặt debug trong scene và spawn Boss King).</summary>
        public static bool BossTest { get; private set; }

        /// <summary>Đẩy Boss vào Phase 2 ngay khi xuất hiện.</summary>
        public static bool StartPhase2 { get; private set; }

        /// <summary>Player không nhận sát thương (bật/tắt bằng F1 trong game).</summary>
        public static bool GodMode { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ReadRequest()
        {
            BossTest = false;
            StartPhase2 = false;
            GodMode = false;

#if UNITY_EDITOR
            BossTest = UnityEditor.SessionState.GetBool(KeyBossTest, false);
            StartPhase2 = UnityEditor.SessionState.GetBool(KeyStartPhase2, false);
            GodMode = UnityEditor.SessionState.GetBool(KeyGodMode, false);
            UnityEditor.SessionState.EraseBool(KeyBossTest);
            UnityEditor.SessionState.EraseBool(KeyStartPhase2);
            UnityEditor.SessionState.EraseBool(KeyGodMode);
#endif

            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (BossTest)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                Debug.Log("[RoomTestSession] Chế độ TEST PHÒNG BOSS đang bật (chỉ cho lần Play này).");
            }
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!BossTest || BoardRunState.IsInRoom)
            {
                return;
            }

            if (Object.FindAnyObjectByType<WaveSpawner>() == null)
            {
                return;
            }

            if (Object.FindAnyObjectByType<BossTestHarness>() == null)
            {
                new GameObject("BossTestHarness").AddComponent<BossTestHarness>();
            }
        }
    }
}
