using System;
using System.Collections.Generic;
using GoblinRevenge.Data;

namespace GoblinRevenge.Board
{
    /// <summary>Kết quả của 1 lần di chuyển. Index đều 0-based (index 0 = Ô 1).</summary>
    public readonly struct BoardMove
    {
        public readonly int From;
        public readonly int Steps;
        public readonly int Landing;
        /// <summary>Các ô quân cờ bước qua, phần tử cuối là ô đáp.</summary>
        public readonly int[] Path;

        public BoardMove(int from, int steps, int landing, int[] path)
        {
            From = from;
            Steps = steps;
            Landing = landing;
            Path = path;
        }
    }

    /// <summary>
    /// Trạng thái bàn cờ thuần C# (không phụ thuộc scene): danh sách ô, vị trí quân cờ, các ô đã xóa.
    /// Luật: đi một chiều từ Ô 1 tới ô cuối (Boss); tung quá số bước còn lại thì luôn dừng ở ô cuối;
    /// chỉ ô đáp được kích hoạt; ô đã đi qua bị xóa ngay sau mỗi lần di chuyển.
    /// </summary>
    public sealed class BoardModel
    {
        private readonly List<BoardTileDataSO> tiles;
        private readonly HashSet<int> removed = new HashSet<int>();

        public BoardModel(IEnumerable<BoardTileDataSO> tiles, int startIndex = 0)
        {
            if (tiles == null)
            {
                throw new ArgumentNullException(nameof(tiles));
            }

            this.tiles = new List<BoardTileDataSO>(tiles);
            if (this.tiles.Count < 2)
            {
                throw new ArgumentException("Bàn cờ cần ít nhất 2 ô.", nameof(tiles));
            }

            if (startIndex < 0 || startIndex > LastIndex)
            {
                throw new ArgumentOutOfRangeException(nameof(startIndex));
            }

            PawnIndex = startIndex;
        }

        public IReadOnlyList<BoardTileDataSO> Tiles => tiles;
        public int TileCount => tiles.Count;
        public int LastIndex => tiles.Count - 1;
        public int PawnIndex { get; private set; }
        public bool IsAtLastTile => PawnIndex >= LastIndex;

        /// <summary>Ô quân cờ đang đứng đã được hoàn thành (thắng phòng / đã áp dụng hiệu ứng) hay chưa.</summary>
        public bool LandedTileCompleted { get; private set; }

        public IReadOnlyCollection<int> RemovedTiles => removed;

        public BoardTileDataSO GetTile(int index)
        {
            return tiles[index];
        }

        public bool IsRemoved(int index)
        {
            return removed.Contains(index);
        }

        public int GetLandingIndex(int steps)
        {
            if (steps < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(steps), "Số bước phải >= 1.");
            }

            return Math.Min(PawnIndex + steps, LastIndex);
        }

        public BoardMove Move(int steps)
        {
            int from = PawnIndex;
            int landing = GetLandingIndex(steps);
            var path = new int[landing - from];
            for (int i = 0; i < path.Length; i++)
            {
                path[i] = from + 1 + i;
            }

            PawnIndex = landing;
            LandedTileCompleted = false;
            return new BoardMove(from, steps, landing, path);
        }

        public void CompleteLandedTile()
        {
            LandedTileCompleted = true;
        }

        /// <summary>
        /// Xóa toàn bộ ô nằm sau quân cờ, cộng ô đang đứng nếu đã hoàn thành.
        /// Trả về danh sách index vừa bị xóa ở lần gọi này (gọi lại nhiều lần không xóa trùng).
        /// </summary>
        public List<int> RemovePassedTiles()
        {
            var newlyRemoved = new List<int>();
            for (int i = 0; i < PawnIndex; i++)
            {
                if (removed.Add(i))
                {
                    newlyRemoved.Add(i);
                }
            }

            if (LandedTileCompleted && removed.Add(PawnIndex))
            {
                newlyRemoved.Add(PawnIndex);
            }

            return newlyRemoved;
        }
    }
}
