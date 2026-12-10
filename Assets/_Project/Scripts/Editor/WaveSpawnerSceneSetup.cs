using GoblinRevenge.Combat;
using GoblinRevenge.Data;
using GoblinRevenge.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.Editor
{
    public static class WaveSpawnerSceneSetup
    {
        private const string WaveTablePath = "Assets/_Project/Data/Waves/SO_MonsterWaveTable.asset";
        private const string ChallengeWaveTablePath = "Assets/_Project/Data/Waves/SO_ChallengeWaveTable.asset";
        private static readonly string[] RoomScenes =
        {
            "Assets/_Project/Scenes/Rooms/Room01.unity",
            "Assets/_Project/Scenes/Rooms/Room02.unity"
        };

        [MenuItem("Goblin Revenge/Rooms/Setup Wave Spawner in Rooms")]
        public static void SetupRooms()
        {
            GameDataAssetGenerator.GenerateAll();

            foreach (string scenePath in RoomScenes)
            {
                ConfigureRoomScene(scenePath);
            }

            AssetDatabase.SaveAssets();
        }

        private static void ConfigureRoomScene(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            MonsterWaveTableSO waveTable = AssetDatabase.LoadAssetAtPath<MonsterWaveTableSO>(WaveTablePath);
            if (waveTable == null)
            {
                Debug.LogError($"[WaveSpawnerSceneSetup] Không tìm thấy {WaveTablePath}.");
                return;
            }

            // Xóa quái đặt tĩnh cũ trong scene để WaveSpawner sinh đúng theo bảng Wave.
            MonoBehaviour[] behaviours = Object.FindObjectsByType<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb != null && mb is IHealthReadable)
                {
                    Object.DestroyImmediate(mb.gameObject);
                }
            }

            WaveSpawner spawner = Object.FindAnyObjectByType<WaveSpawner>();
            if (spawner == null)
            {
                var go = new GameObject("WaveSpawner");
                spawner = go.AddComponent<WaveSpawner>();
            }

            EdgeCollider2D walkableCollider = null;
            GameObject zone = GameObject.Find("Wallablezone");
            if (zone != null)
            {
                walkableCollider = zone.GetComponent<EdgeCollider2D>();
            }

            var so = new SerializedObject(spawner);
            so.FindProperty("waveTable").objectReferenceValue = waveTable;
            SerializedProperty challengeProp = so.FindProperty("challengeWaveTable");
            if (challengeProp != null)
            {
                challengeProp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<ChallengeWaveTableSO>(ChallengeWaveTablePath);
            }
            so.FindProperty("walkableBoundsCollider").objectReferenceValue = walkableCollider;
            so.FindProperty("useDebugOverride").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
