using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using GoblinRevenge.Data;

namespace GoblinRevenge.Board
{
    /// <summary>
    /// Bộ sinh bản đồ bàn cờ ngẫu nhiên theo từng Row cho mỗi run mới.
    /// Quy tắc:
    /// - Xáo trộn độc lập trong từng Row nên luôn giữ đúng số lượng từng loại ô của mỗi Row.
    /// - Giữ cố định vị trí các ô đầu/cuối (Ô 1 Start, Ô 31 Boss), các ô góc dừng (Ô 11, Ô 21)
    ///   và mọi ô có <see cref="BoardTileDataSO.FixedByDefault"/> bằng true.
    /// - Không làm thay đổi asset <see cref="BoardLayoutSO"/> gốc.
    /// </summary>
    public static class BoardMapGenerator
    {
        private const int MaxDistinctAttempts = 8;

        /// <summary>Tạo seed ngẫu nhiên mới không bị trùng theo tick đồng hồ khi gọi liên tiếp.</summary>
        public static int CreateRandomSeed()
        {
            byte[] bytes = new byte[4];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }

            return BitConverter.ToInt32(bytes, 0);
        }

        /// <summary>
        /// Sinh danh sách ô ngẫu nhiên theo Row từ <see cref="BoardLayoutSO"/> cho một run mới,
        /// đảm bảo khác với <paramref name="previousRunTiles"/> nếu có thể và trả về seed đã dùng.
        /// </summary>
        public static List<BoardTileDataSO> GenerateForNewRun(
            BoardLayoutSO layout,
            out int usedSeed,
            IReadOnlyList<BoardTileDataSO> previousRunTiles = null,
            IEnumerable<int> extraFixedIndices = null)
        {
            List<IReadOnlyList<BoardTileDataSO>> rows = ExtractRows(layout);
            return GenerateForNewRun(rows, out usedSeed, previousRunTiles, extraFixedIndices);
        }

        /// <summary>
        /// Sinh danh sách ô ngẫu nhiên theo Row từ danh sách Row thuần cho một run mới,
        /// đảm bảo khác với <paramref name="previousRunTiles"/> nếu có thể và trả về seed đã dùng.
        /// </summary>
        public static List<BoardTileDataSO> GenerateForNewRun(
            IReadOnlyList<IReadOnlyList<BoardTileDataSO>> rows,
            out int usedSeed,
            IReadOnlyList<BoardTileDataSO> previousRunTiles = null,
            IEnumerable<int> extraFixedIndices = null)
        {
            int totalTiles = CountTotalTiles(rows);
            HashSet<int> fixedSet = BuildFixedIndexSet(totalTiles, rows.Count >= BoardGeometry.Sides, extraFixedIndices);
            bool canDiffer = previousRunTiles != null && HasDistinctPermutation(rows, fixedSet);

            usedSeed = CreateRandomSeed();
            List<BoardTileDataSO> generated = GenerateOnce(rows, totalTiles, fixedSet, new Random(usedSeed));

            if (!canDiffer || !AreTileSequencesEqual(generated, previousRunTiles))
            {
                return generated;
            }

            for (int attempt = 1; attempt < MaxDistinctAttempts; attempt++)
            {
                usedSeed = CreateRandomSeed();
                generated = GenerateOnce(rows, totalTiles, fixedSet, new Random(usedSeed));
                if (!AreTileSequencesEqual(generated, previousRunTiles))
                {
                    return generated;
                }
            }

            // Trường hợp hiếm trên bàn cờ quá nhỏ: đổi chỗ 2 ô khác loại trong cùng 1 Row để đảm bảo khác run trước.
            ForceDifferentWithinRow(rows, fixedSet, generated);
            return generated;
        }

        /// <summary>
        /// Sinh danh sách ô ngẫu nhiên theo Row từ <see cref="BoardLayoutSO"/> với seed cố định (hỗ trợ tái lập khi test).
        /// </summary>
        public static List<BoardTileDataSO> Generate(
            BoardLayoutSO layout,
            int seed,
            IEnumerable<int> extraFixedIndices = null)
        {
            List<IReadOnlyList<BoardTileDataSO>> rows = ExtractRows(layout);
            return Generate(rows, seed, extraFixedIndices);
        }

        /// <summary>
        /// Sinh danh sách ô ngẫu nhiên theo Row từ danh sách Row thuần với seed cố định.
        /// </summary>
        public static List<BoardTileDataSO> Generate(
            IReadOnlyList<IReadOnlyList<BoardTileDataSO>> rows,
            int seed,
            IEnumerable<int> extraFixedIndices = null)
        {
            int totalTiles = CountTotalTiles(rows);
            HashSet<int> fixedSet = BuildFixedIndexSet(totalTiles, rows.Count >= BoardGeometry.Sides, extraFixedIndices);
            return GenerateOnce(rows, totalTiles, fixedSet, new Random(seed));
        }

        /// <summary>Kiểm tra hai chuỗi ô có cùng thứ tự loại ô hay không.</summary>
        public static bool AreTileSequencesEqual(
            IReadOnlyList<BoardTileDataSO> first,
            IReadOnlyList<BoardTileDataSO> second)
        {
            if (ReferenceEquals(first, second))
            {
                return true;
            }

            if (first == null || second == null || first.Count != second.Count)
            {
                return false;
            }

            for (int i = 0; i < first.Count; i++)
            {
                if (!IsSameTileKind(first[i], second[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private static List<IReadOnlyList<BoardTileDataSO>> ExtractRows(BoardLayoutSO layout)
        {
            if (layout == null)
            {
                throw new ArgumentNullException(nameof(layout));
            }

            if (layout.Rows == null || layout.Rows.Count == 0)
            {
                throw new ArgumentException("BoardLayoutSO chưa có Row nào.", nameof(layout));
            }

            var rows = new List<IReadOnlyList<BoardTileDataSO>>(layout.Rows.Count);
            for (int r = 0; r < layout.Rows.Count; r++)
            {
                BoardLayoutSO.Row row = layout.Rows[r];
                rows.Add(row != null && row.Tiles != null ? (IReadOnlyList<BoardTileDataSO>)row.Tiles : Array.Empty<BoardTileDataSO>());
            }

            return rows;
        }

        private static int CountTotalTiles(IReadOnlyList<IReadOnlyList<BoardTileDataSO>> rows)
        {
            if (rows == null)
            {
                throw new ArgumentNullException(nameof(rows));
            }

            int total = 0;
            for (int r = 0; r < rows.Count; r++)
            {
                if (rows[r] != null)
                {
                    total += rows[r].Count;
                }
            }

            if (total < 2)
            {
                throw new ArgumentException("Bàn cờ cần ít nhất 2 ô để sinh map.", nameof(rows));
            }

            return total;
        }

        private static HashSet<int> BuildFixedIndexSet(int totalTiles, bool includeCorners, IEnumerable<int> extraFixedIndices)
        {
            var fixedSet = new HashSet<int>();
            if (includeCorners)
            {
                foreach (int index in BoardGeometry.GetFixedIndices(totalTiles))
                {
                    fixedSet.Add(index);
                }
            }
            else if (totalTiles > 0)
            {
                fixedSet.Add(0);
                fixedSet.Add(totalTiles - 1);
            }

            if (extraFixedIndices != null)
            {
                foreach (int index in extraFixedIndices)
                {
                    if (index >= 0 && index < totalTiles)
                    {
                        fixedSet.Add(index);
                    }
                }
            }

            return fixedSet;
        }

        private static List<BoardTileDataSO> GenerateOnce(
            IReadOnlyList<IReadOnlyList<BoardTileDataSO>> rows,
            int totalTiles,
            HashSet<int> fixedSet,
            Random random)
        {
            var result = new List<BoardTileDataSO>(totalTiles);

            for (int r = 0; r < rows.Count; r++)
            {
                IReadOnlyList<BoardTileDataSO> row = rows[r];
                if (row == null || row.Count == 0)
                {
                    continue;
                }

                int rowStartIndex = result.Count;
                var rowBuffer = new BoardTileDataSO[row.Count];
                var movableSlots = new List<int>(row.Count);
                var movableTiles = new List<BoardTileDataSO>(row.Count);

                for (int i = 0; i < row.Count; i++)
                {
                    BoardTileDataSO tile = row[i];
                    int globalIndex = rowStartIndex + i;
                    if (IsFixedSlot(globalIndex, tile, fixedSet))
                    {
                        rowBuffer[i] = tile;
                    }
                    else
                    {
                        movableSlots.Add(i);
                        movableTiles.Add(tile);
                    }
                }

                Shuffle(movableTiles, random);

                for (int i = 0; i < movableSlots.Count; i++)
                {
                    rowBuffer[movableSlots[i]] = movableTiles[i];
                }

                result.AddRange(rowBuffer);
            }

            return result;
        }

        private static bool HasDistinctPermutation(
            IReadOnlyList<IReadOnlyList<BoardTileDataSO>> rows,
            HashSet<int> fixedSet)
        {
            int globalIndex = 0;
            for (int r = 0; r < rows.Count; r++)
            {
                IReadOnlyList<BoardTileDataSO> row = rows[r];
                if (row == null)
                {
                    continue;
                }

                bool hasFirstMovable = false;
                BoardTileDataSO firstMovable = null;

                for (int i = 0; i < row.Count; i++)
                {
                    BoardTileDataSO tile = row[i];
                    if (!IsFixedSlot(globalIndex, tile, fixedSet))
                    {
                        if (!hasFirstMovable)
                        {
                            hasFirstMovable = true;
                            firstMovable = tile;
                        }
                        else if (!IsSameTileKind(firstMovable, tile))
                        {
                            return true;
                        }
                    }

                    globalIndex++;
                }
            }

            return false;
        }

        private static void ForceDifferentWithinRow(
            IReadOnlyList<IReadOnlyList<BoardTileDataSO>> rows,
            HashSet<int> fixedSet,
            List<BoardTileDataSO> generated)
        {
            int globalIndex = 0;
            for (int r = 0; r < rows.Count; r++)
            {
                IReadOnlyList<BoardTileDataSO> row = rows[r];
                if (row == null)
                {
                    continue;
                }

                int firstMovableIndex = -1;
                for (int i = 0; i < row.Count; i++)
                {
                    int currentGlobal = globalIndex + i;
                    if (IsFixedSlot(currentGlobal, generated[currentGlobal], fixedSet))
                    {
                        continue;
                    }

                    if (firstMovableIndex < 0)
                    {
                        firstMovableIndex = currentGlobal;
                    }
                    else if (!IsSameTileKind(generated[firstMovableIndex], generated[currentGlobal]))
                    {
                        BoardTileDataSO temp = generated[firstMovableIndex];
                        generated[firstMovableIndex] = generated[currentGlobal];
                        generated[currentGlobal] = temp;
                        return;
                    }
                }

                globalIndex += row.Count;
            }
        }

        private static bool IsFixedSlot(int globalIndex, BoardTileDataSO tile, HashSet<int> fixedSet)
        {
            return fixedSet.Contains(globalIndex) || (tile != null && tile.FixedByDefault);
        }

        private static bool IsSameTileKind(BoardTileDataSO first, BoardTileDataSO second)
        {
            if (ReferenceEquals(first, second))
            {
                return true;
            }

            if (first == null || second == null)
            {
                return false;
            }

            return first.Type == second.Type;
        }

        private static void Shuffle(List<BoardTileDataSO> list, Random random)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int swapIndex = random.Next(i + 1);
                BoardTileDataSO temp = list[i];
                list[i] = list[swapIndex];
                list[swapIndex] = temp;
            }
        }
    }
}
