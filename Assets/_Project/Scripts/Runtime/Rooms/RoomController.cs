using System.Collections;
using System.Collections.Generic;
using GoblinRevenge.Board;
using GoblinRevenge.Combat;
using GoblinRevenge.Data;
using GoblinRevenge.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.Rooms
{
    /// <summary>
    /// Theo dõi quái và Player trong scene phòng chiến đấu:
    /// - Khi toàn bộ quái bị hạ: lưu HP hiện tại, cộng vàng thưởng từ ô phòng, mở Menu thưởng (chọn 1/6: 3 Stone + 3 Card),
    ///   rồi xóa ô vừa vào và quay về bàn cờ. Phòng Boss không mở Menu thưởng.
    /// - Khi Player chết: kết thúc run và quay về bàn cờ để chơi lại.
    /// </summary>
    public class RoomController : MonoBehaviour
    {
        [Header("Hoàn thành phòng")]
        [SerializeField] private float returnDelay = 1.0f;
        [SerializeField] private int fallbackGoldReward = 10;
        [Tooltip("Mở Menu thưởng 1/6 sau khi dọn sạch phòng (trừ phòng Boss).")]
        [SerializeField] private bool showRewardMenu = true;

        [Header("Tạm thời: Tự hoàn thành sau N giây để test")]
        [SerializeField] private bool enableAutoCompleteTimer = true;
        [SerializeField] private float autoCompleteDelay = 10f;

        private readonly List<MonoBehaviour> trackedEnemies = new List<MonoBehaviour>();
        private PlayerController player;
        private WaveSpawner waveSpawner;
        private bool hasInitialEnemies;
        private bool isFinishing;
        private float roomTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneLoadedHook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!BoardRunState.IsInRoom)
            {
                return;
            }

            if (FindAnyObjectByType<RoomController>() == null)
            {
                var go = new GameObject("RoomController");
                go.AddComponent<RoomController>();
            }
        }

        private void Start()
        {
            player = FindAnyObjectByType<PlayerController>();
            waveSpawner = FindAnyObjectByType<WaveSpawner>();
            if (waveSpawner != null && waveSpawner.IsHandlingRoom)
            {
                return;
            }

            MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null || mb == player)
                {
                    continue;
                }

                if (mb is IDamageable)
                {
                    trackedEnemies.Add(mb);
                }
            }

            hasInitialEnemies = trackedEnemies.Count > 0;
        }

        private void Update()
        {
            if (isFinishing || !BoardRunState.IsInRoom)
            {
                return;
            }

            if (player != null && player.currentHP <= 0f)
            {
                StartCoroutine(HandlePlayerDefeat());
                return;
            }

            if (waveSpawner != null && waveSpawner.IsHandlingRoom)
            {
                if (waveSpawner.IsEncounterCompleted)
                {
                    StartCoroutine(HandleRoomVictory(skipReturnDelay: false));
                }

                return;
            }

            if (!hasInitialEnemies)
            {
                if (enableAutoCompleteTimer)
                {
                    roomTimer += Time.deltaTime;
                    if (roomTimer >= autoCompleteDelay)
                    {
                        Debug.Log($"[RoomController] Hết {autoCompleteDelay:0.#}s test: tự động hoàn thành phòng và quay về bàn cờ.");
                        StartCoroutine(HandleRoomVictory(skipReturnDelay: true));
                    }
                }

                return;
            }

            for (int i = trackedEnemies.Count - 1; i >= 0; i--)
            {
                if (trackedEnemies[i] == null)
                {
                    trackedEnemies.RemoveAt(i);
                }
            }

            if (trackedEnemies.Count == 0)
            {
                StartCoroutine(HandleRoomVictory(skipReturnDelay: false));
            }
        }

        private IEnumerator HandleRoomVictory(bool skipReturnDelay)
        {
            isFinishing = true;

            if (player != null && player.playerData != null)
            {
                BoardRunState.SavePlayerHp(player.currentHP, player.playerData.MaxHp);
            }

            BoardTileDataSO roomTile = BoardRunState.ActiveRoomTile;
            int goldReward = roomTile != null ? roomTile.GoldReward : fallbackGoldReward;
            BoardRunState.AddGold(goldReward);
            BoardRunState.ActiveRoomTile = null;

            bool isBossRoom = roomTile != null && roomTile.Type == BoardTileType.Boss;
            if (showRewardMenu && !isBossRoom && GameUi.Instance != null)
            {
                yield return ShowRewardMenu();
                skipReturnDelay = true; // Đã dừng ở menu thưởng, về bàn cờ ngay.
            }

            if (!skipReturnDelay && returnDelay > 0f)
            {
                yield return new WaitForSeconds(returnDelay);
            }

            BoardRunState.ReturnToBoard(roomCleared: true);
        }

        /// <summary>Dừng combat (đóng băng thời gian + khóa điều khiển Player) trong lúc người chơi chọn thưởng.</summary>
        private IEnumerator ShowRewardMenu()
        {
            bool playerWasEnabled = player != null && player.enabled;
            if (player != null)
            {
                player.enabled = false;
            }

            Time.timeScale = 0f;
            try
            {
                yield return GameUi.Instance.Reward.ShowAndWait("PHÒNG ĐÃ SẠCH!");
            }
            finally
            {
                Time.timeScale = 1f;
                if (player != null && playerWasEnabled)
                {
                    player.enabled = true;
                }
            }
        }

        private IEnumerator HandlePlayerDefeat()
        {
            isFinishing = true;
            yield return new WaitForSeconds(returnDelay);

            string boardScene = BoardRunState.BoardSceneName;
            BoardRunState.EndRun();

            if (!string.IsNullOrEmpty(boardScene))
            {
                SceneManager.LoadScene(boardScene);
            }
        }
    }
}
