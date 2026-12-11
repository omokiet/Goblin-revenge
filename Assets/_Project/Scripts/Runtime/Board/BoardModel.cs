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
        /// <summary>Các ô góc (11/21) nằm TRÊN đường đi (trước ô đáp) cần dừng kích hoạt sự kiện rồi đi tiếp.</summary>
        public readonly int[] StopIndices;

        public BoardMove(int from, int steps, int landing, int[] path)
            : this(from, steps, landing, path, Array.Empty<int>())
        {
        }

        public BoardMove(int from, int steps, int landing, int[] path, int[] stopIndices)
        {
            From = from;
            Steps = steps;
            Landing = landing;
            Path = path ?? Array.Empty<int>();
            StopIndices = stopIndices ?? Array.Empty<int>();
        }

        public bool HasIntermediateStops => StopIndices != null && StopIndices.Length > 0;

        /// <summary>
        /// Tách đường đi thành các chặng liên tiếp: mỗi chặng trung gian kết thúc tại ô dừng (11/21),
        /// chặng cuối kết thúc tại ô đáp.
        /// </summary>
        public List<int[]> GetMoveSegments()
        {
            var segments = new List<int[]>();
            if (Path == null || Path.Length == 0)
            {
                return segments;
            }

            if (StopIndices == null || StopIndices.Length == 0)
            {
                segments.Add(Path);
                return segments;
            }

            var stopSet = new HashSet<int>(StopIndices);
            int segmentStart = 0;
            for (int i = 0; i < Path.Length; i++)
            {
                bool isStop = stopSet.Contains(Path[i]);
                bool isEnd = i == Path.Length - 1;
                if (isStop || isEnd)
                {
                    int length = i - segmentStart + 1;
                    var segment = new int[length];
                    Array.Copy(Path, segmentStart, segment, 0, length);
                    segments.Add(segment);
                    segmentStart = i + 1;
                }
            }

            return segments;
        }
    }

    /// <summary>
    /// Trạng thái bàn cờ thuần C# (không phụ thuộc scene): danh sách ô, vị trí quân cờ, các ô đã xóa.
    /// Luật: đi một chiều từ Ô 1 tới ô cuối (Boss); tung quá số bước còn lại thì luôn dừng ở ô cuối;
    /// đi ngang ô góc 11/21 sẽ dừng kích hoạt sự kiện rồi đi tiếp phần bước còn lại;
    /// ô đã đi qua bị xóa ngay sau mỗi lần di chuyển.
    /// </summary>
    public sealed class BoardModel
    {
        private readonly List<BoardTileDataSO> tiles;
        private readonly HashSet<int> removed = new HashSet<int>();
        private readonly HashSet<int> stopIndices;

        public BoardModel(IEnumerable<BoardTileDataSO> tiles, int startIndex = 0, IEnumerable<int> stopIndices = null)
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

            IEnumerable<int> resolvedStops = stopIndices ?? BoardGeometry.GetCornerStopIndices(this.tiles.Count);
            this.stopIndices = new HashSet<int>();
            foreach (int index in resolvedStops)
            {
                if (index > 0 && index < LastIndex)
                {
                    this.stopIndices.Add(index);
                }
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
        public IReadOnlyCollection<int> StopIndices => stopIndices;

        public BoardTileDataSO GetTile(int index)
        {
            return tiles[index];
        }

        public bool IsRemoved(int index)
        {
            return removed.Contains(index);
        }

        /// <summary>Trả về true nếu ô tại index phải dừng lại kích hoạt sự kiện khi đi ngang qua (ví dụ Ô 11 và Ô 21).</summary>
        public bool IsStopTile(int index)
        {
            if (index < 0 || index >= tiles.Count)
            {
                return false;
            }

            if (stopIndices.Contains(index))
            {
                return true;
            }

            BoardTileDataSO tile = tiles[index];
            return tile != null && tile.TriggersOnPassThrough;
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
            int landing = GetLandingIndex(steps);
            return MoveTo(landing, steps);
        }

        /// <summary>
        /// Đi thẳng tới ô <paramref name="targetIndex"/> (dùng cho Card đáp vào ô, không tung xúc xắc).
        /// Các ô góc 11/21 nằm giữa đường vẫn được đưa vào danh sách dừng trung gian.
        /// </summary>
        public BoardMove MoveTo(int targetIndex)
        {
            if (targetIndex <= PawnIndex || targetIndex > LastIndex)
            {
                throw new ArgumentOutOfRangeException(nameof(targetIndex), "Ô đích phải nằm phía trước quân cờ.");
            }

            return MoveTo(targetIndex, targetIndex - PawnIndex);
        }

        private BoardMove MoveTo(int landing, int steps)
        {
            int from = PawnIndex;
            var path = new int[landing - from];
            List<int> intermediateStops = null;
            for (int i = 0; i < path.Length; i++)
            {
                int tileIndex = from + 1 + i;
                path[i] = tileIndex;

                // Chỉ đưa vào danh sách dừng trung gian nếu nằm trước ô đáp (đáp đúng ô 11/21 sẽ kích hoạt ở pha đáp).
                if (tileIndex < landing && IsStopTile(tileIndex) && !removed.Contains(tileIndex))
                {
                    if (intermediateStops == null)
                    {
                        intermediateStops = new List<int>(2);
                    }

                    intermediateStops.Add(tileIndex);
                }
            }

            PawnIndex = landing;
            LandedTileCompleted = false;
            return new BoardMove(
                from,
                steps,
                landing,
                path,
                intermediateStops != null ? intermediateStops.ToArray() : Array.Empty<int>());
        }

        // ---------------------------------------------------------------- Card: biến đổi bàn cờ

        /// <summary>Ô cố định vị trí: Ô 1 (Start), ô góc 11/21 và ô cuối (Boss). Card biến đổi không được động vào.</summary>
        public bool IsFixedIndex(int index)
        {
            return index == 0 || index == LastIndex || stopIndices.Contains(index);
        }

        /// <summary>Số bước từ quân cờ tới ô (âm hoặc 0 nếu ô nằm phía sau / đang đứng).</summary>
        public int StepsAhead(int index)
        {
            return index - PawnIndex;
        }

        /// <summary>Ô phía trước, chưa bị xóa, không cố định: được phép xáo / đổi loại / hoán đổi.</summary>
        public bool IsMutableAhead(int index)
        {
            return index > PawnIndex && index < LastIndex && !IsFixedIndex(index) && !removed.Contains(index);
        }

        /// <summary>Đổi loại ô (Card "Đổi hình dạng").</summary>
        public bool SetTile(int index, BoardTileDataSO data)
        {
            if (data == null || !IsMutableAhead(index))
            {
                return false;
            }

            tiles[index] = data;
            return true;
        }

        /// <summary>Hoán đổi 2 ô phía trước (Card "Hoán đổi").</summary>
        public bool SwapTiles(int a, int b)
        {
            if (a == b || !IsMutableAhead(a) || !IsMutableAhead(b))
            {
                return false;
            }

            (tiles[a], tiles[b]) = (tiles[b], tiles[a]);
            return true;
        }

        /// <summary>Danh sách ô được phép xáo (phía trước quân cờ, bỏ qua ô cố định và ô đã xóa).</summary>
        public List<int> GetShufflableIndices()
        {
            var result = new List<int>();
            for (int i = PawnIndex + 1; i < LastIndex; i++)
            {
                if (IsMutableAhead(i))
                {
                    result.Add(i);
                }
            }

            return result;
        }

        /// <summary>
        /// Xáo trộn toàn bộ ô phía trước (Card "Xáo trộn"): giữ nguyên Start, ô góc 11/21, Boss và ô đã xóa.
        /// Tổng số lượng từng loại ô không đổi. Trả về các index có loại ô bị thay đổi.
        /// </summary>
        public List<int> ShuffleAhead(Random rng)
        {
            rng ??= new Random();
            List<int> slots = GetShufflableIndices();
            var changed = new List<int>();
            if (slots.Count < 2)
            {
                return changed;
            }

            var before = new List<BoardTileDataSO>(slots.Count);
            for (int i = 0; i < slots.Count; i++)
            {
                before.Add(tiles[slots[i]]);
            }

            var shuffled = new List<BoardTileDataSO>(before);
            for (int i = shuffled.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
            }

            for (int i = 0; i < slots.Count; i++)
            {
                tiles[slots[i]] = shuffled[i];
                if (shuffled[i] != before[i])
                {
                    changed.Add(slots[i]);
                }
            }

            return changed;
        }

        /// <summary>
        /// Dọn 1 ô phía trước (Card "Dọn đường"): ô bị đánh dấu đã xóa, đáp vào sẽ không kích hoạt gì.
        /// </summary>
        public bool ClearTileAhead(int index)
        {
            if (!IsMutableAhead(index))
            {
                return false;
            }

            return removed.Add(index);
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
