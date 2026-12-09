using System.Collections.Generic;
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

        public static BoardModel Current { get; private set; }
        public static bool HasActiveRun => Current != null;
        public static int CurrentSeed { get; private set; }
        public static IReadOnlyList<BoardTileDataSO> LastRunTiles { get; private set; }
        public static int LastRoll { get; set; }

        /// <summary>Tên scene bàn cờ, được ghi lại khi scene bàn cờ khởi động.</summary>
        public static string BoardSceneName { get; set; }

        /// <summary>True khi đang rời bàn cờ để vào phòng (để bàn cờ biết phải fade-in lúc quay về).</summary>
        public static bool IsInRoom { get; set; }

        public static BoardModel StartNewRun(IEnumerable<BoardTileDataSO> tiles, int seed = 0)
        {
            Current = new BoardModel(tiles);
            CurrentSeed = seed;
            LastRunTiles = new List<BoardTileDataSO>(Current.Tiles);
            LastRoll = 0;
            IsInRoom = false;
            pendingRemovalVisuals.Clear();
            return Current;
        }

        public static void EndRun()
        {
            Current = null;
            CurrentSeed = 0;
            LastRoll = 0;
            IsInRoom = false;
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
