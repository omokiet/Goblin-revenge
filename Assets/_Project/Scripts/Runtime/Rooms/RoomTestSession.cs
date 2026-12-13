using GoblinRevenge.Board;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.Rooms
{
    public static class RoomTestSession
    {
        public const string KeyBossTest = "GoblinRevenge.RoomTest.Boss";
        public const string KeyStartPhase2 = "GoblinRevenge.RoomTest.BossPhase2";
        public const string KeyGodMode = "GoblinRevenge.RoomTest.GodMode";

        public static bool BossTest { get; private set; }

        public static bool StartPhase2 { get; private set; }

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
