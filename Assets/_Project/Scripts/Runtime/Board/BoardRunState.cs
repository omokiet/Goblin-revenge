using System;
using System.Collections.Generic;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.Board
{
    /// <summary>
    /// Giữ trạng thái bàn cờ qua các lần chuyển cảnh Bàn cờ ↔ Phòng (static nên sống qua LoadScene).
    /// Scene phòng dùng: BoardRunState.ReturnToBoard(roomCleared) khi kết thúc phòng.
    /// </summary>
    public static class BoardRunState
    {
        private static readonly List<int> pendingRemovalVisuals = new List<int>();
        private static readonly int[] monsterRoomVisitsByRow = new int[3];
        private static readonly HashSet<string> usedEvents = new HashSet<string>();

        public static BoardModel Current { get; private set; }
        public static bool HasActiveRun => Current != null;
        public static int CurrentSeed { get; private set; }
        public static IReadOnlyList<BoardTileDataSO> LastRunTiles { get; private set; }
        public static int LastRoll { get; set; }

        /// <summary>Tên scene bàn cờ, được ghi lại khi scene bàn cờ khởi động.</summary>
        public static string BoardSceneName { get; set; }

        /// <summary>True khi đang rời bàn cờ để vào phòng (để bàn cờ biết phải fade-in lúc quay về).</summary>
        public static bool IsInRoom { get; set; }

        /// <summary>Dữ liệu ô phòng vừa bước vào (để scene phòng biết thưởng vàng/loại phòng).</summary>
        public static BoardTileDataSO ActiveRoomTile { get; set; }

        /// <summary>Row (1–3) của ô phòng vừa bước vào.</summary>
        public static int ActiveRoomRow { get; set; }

        /// <summary>Số lần đã bước vào Phòng quái ở Row hiện tại (1-based).</summary>
        public static int ActiveMonsterVisitNumber { get; private set; }

        public static bool HasPlayerState { get; private set; }
        public static float PlayerCurrentHp { get; private set; }
        public static float PlayerMaxHp { get; private set; }
        public static int Gold { get; private set; }

        /// <summary>Số phòng (quái / thử thách) đã thắng trong run, dùng cho màn tổng kết.</summary>
        public static int RoomsCleared { get; private set; }

        /// <summary>Thời điểm (realtime) bắt đầu run, dùng để tính thời gian chơi.</summary>
        public static float RunStartRealtime { get; private set; }

        /// <summary>Số giây đã chơi trong run hiện tại.</summary>
        public static float RunElapsedSeconds => HasActiveRun ? Mathf.Max(0f, Time.realtimeSinceStartup - RunStartRealtime) : 0f;

        /// <summary>Kho đồ của run hiện tại (Stone, Card, Trang bị). Xóa trắng khi bắt đầu/kết thúc run.</summary>
        public static RunInventory Inventory { get; } = new RunInventory();

        public static void InitializePlayerStateIfNeeded(float maxHp)
        {
            if (HasPlayerState)
            {
                return;
            }

            PlayerMaxHp = Mathf.Max(1f, maxHp);
            PlayerCurrentHp = PlayerMaxHp;
            Gold = 0;
            HasPlayerState = true;
        }

        public static void SavePlayerHp(float currentHp, float maxHp)
        {
            PlayerMaxHp = Mathf.Max(1f, maxHp);
            PlayerCurrentHp = Mathf.Clamp(currentHp, 0f, PlayerMaxHp);
            HasPlayerState = true;
        }

        public static void AddGold(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            Gold += amount;
        }

        /// <summary>Hồi máu (không vượt Max HP). Trả về lượng máu thực tế được hồi.</summary>
        public static float Heal(float amount)
        {
            if (!HasPlayerState || amount <= 0f)
            {
                return 0f;
            }

            float before = PlayerCurrentHp;
            SavePlayerHp(PlayerCurrentHp + amount, PlayerMaxHp);
            return PlayerCurrentHp - before;
        }

        public static bool SpendGold(int amount)
        {
            if (amount <= 0)
            {
                return true;
            }

            if (Gold < amount)
            {
                return false;
            }

            Gold -= amount;
            return true;
        }

        public static int RegisterMonsterRoomEntry(int rowNumber)
        {
            int clampedRow = Mathf.Clamp(rowNumber, 1, 3);
            ActiveRoomRow = clampedRow;
            int idx = clampedRow - 1;
            monsterRoomVisitsByRow[idx]++;
            ActiveMonsterVisitNumber = monsterRoomVisitsByRow[idx];
            return ActiveMonsterVisitNumber;
        }

        public static void RegisterRoomCleared()
        {
            RoomsCleared++;
        }

        /// <summary>Sự kiện của Phòng sự kiện đã xuất hiện trong run (mỗi sự kiện chỉ xuất hiện 1 lần / run).</summary>
        public static bool IsEventUsed(string eventId)
        {
            return !string.IsNullOrEmpty(eventId) && usedEvents.Contains(eventId);
        }

        public static void MarkEventUsed(string eventId)
        {
            if (!string.IsNullOrEmpty(eventId))
            {
                usedEvents.Add(eventId);
            }
        }

        public static int GetMonsterRoomVisits(int rowNumber)
        {
            int idx = Mathf.Clamp(rowNumber, 1, 3) - 1;
            return monsterRoomVisitsByRow[idx];
        }

        public static BoardModel StartNewRun(IEnumerable<BoardTileDataSO> tiles, int seed = 0)
        {
            Current = new BoardModel(tiles);
            CurrentSeed = seed;
            LastRunTiles = new List<BoardTileDataSO>(Current.Tiles);
            LastRoll = 0;
            IsInRoom = false;
            ActiveRoomTile = null;
            ActiveRoomRow = 0;
            ActiveMonsterVisitNumber = 0;
            Array.Clear(monsterRoomVisitsByRow, 0, monsterRoomVisitsByRow.Length);
            HasPlayerState = false;
            PlayerCurrentHp = 0f;
            PlayerMaxHp = 0f;
            Gold = 0;
            RoomsCleared = 0;
            RunStartRealtime = Time.realtimeSinceStartup;
            usedEvents.Clear();
            Inventory.Clear();
            pendingRemovalVisuals.Clear();
            return Current;
        }

        public static void EndRun()
        {
            Current = null;
            CurrentSeed = 0;
            LastRoll = 0;
            IsInRoom = false;
            ActiveRoomTile = null;
            ActiveRoomRow = 0;
            ActiveMonsterVisitNumber = 0;
            Array.Clear(monsterRoomVisitsByRow, 0, monsterRoomVisitsByRow.Length);
            HasPlayerState = false;
            PlayerCurrentHp = 0f;
            PlayerMaxHp = 0f;
            Gold = 0;
            RoomsCleared = 0;
            usedEvents.Clear();
            Inventory.Clear();
            pendingRemovalVisuals.Clear();
        }

        /// <summary>Đánh dấu ô đang đứng đã hoàn thành (thắng phòng) để bị xóa khi quay về bàn cờ.</summary>
        public static void MarkCurrentTileCompleted()
        {
            if (Current != null)
            {
                Current.CompleteLandedTile();
            }
        }

        /// <summary>Gọi từ scene phòng để quay lại bàn cờ.</summary>
        public static void ReturnToBoard(bool roomCleared)
        {
            if (roomCleared)
            {
                MarkCurrentTileCompleted();
            }

            if (!string.IsNullOrEmpty(BoardSceneName))
            {
                SceneManager.LoadScene(BoardSceneName);
            }
            else
            {
                Debug.LogWarning("[BoardRunState] Chưa biết tên scene bàn cờ để quay về.");
            }
        }

        /// <summary>Các ô đã bị xóa trong model nhưng chưa chạy hiệu ứng xóa trên màn hình.</summary>
        public static void QueueRemovalVisuals(IEnumerable<int> indices)
        {
            foreach (int index in indices)
            {
                if (!pendingRemovalVisuals.Contains(index))
                {
                    pendingRemovalVisuals.Add(index);
                }
            }
        }

        public static bool IsRemovalVisualPending(int index)
        {
            return pendingRemovalVisuals.Contains(index);
        }

        public static List<int> TakeRemovalVisuals()
        {
            var result = new List<int>(pendingRemovalVisuals);
            pendingRemovalVisuals.Clear();
            return result;
        }

        // Đặt lại biến static khi vào Play Mode mà tắt Domain Reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            EndRun();
            LastRunTiles = null;
            BoardSceneName = null;
        }
    }
}
