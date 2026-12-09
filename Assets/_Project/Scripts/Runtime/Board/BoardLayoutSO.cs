using System;
using System.Collections.Generic;
using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.Board
{
    /// <summary>
    /// Bố cục bàn cờ chia theo Row (Row 1: ô 1–10, Row 2: ô 11–21, Row 3: ô 22–31).
    /// Thứ tự các ô trong list là mẫu mặc định theo từng Row; <see cref="BoardMapGenerator"/> dùng
    /// mẫu này để xáo trộn các ô không cố định trong từng Row cho mỗi run mới mà không làm đổi asset gốc.
    /// </summary>
    [CreateAssetMenu(fileName = "SO_BoardLayout_New", menuName = "Goblin Revenge/Data/Board Layout")]
    public class BoardLayoutSO : ScriptableObject
    {
        [Serializable]
        public class Row
        {
            public string Name;
            public List<BoardTileDataSO> Tiles = new List<BoardTileDataSO>();
        }

        public List<Row> Rows = new List<Row>();

        public int TotalTiles
        {
            get
            {
                int total = 0;
                foreach (Row row in Rows)
                {
                    if (row != null && row.Tiles != null)
                    {
                        total += row.Tiles.Count;
                    }
                }

                return total;
            }
        }

        /// <summary>Gộp tất cả Row thành 1 danh sách ô theo thứ tự đi (index 0 = Ô 1).</summary>
        public List<BoardTileDataSO> BuildTileList()
        {
            var tiles = new List<BoardTileDataSO>(TotalTiles);
            foreach (Row row in Rows)
            {
                if (row != null && row.Tiles != null)
                {
                    tiles.AddRange(row.Tiles);
                }
            }

            return tiles;
        }

        /// <summary>Trả về Row (0-based) chứa ô có index (0-based). -1 nếu ngoài phạm vi.</summary>
        public int GetRowOfTile(int tileIndex)
        {
            if (tileIndex < 0)
            {
                return -1;
            }

            int start = 0;
            for (int r = 0; r < Rows.Count; r++)
            {
                int count = Rows[r] != null && Rows[r].Tiles != null ? Rows[r].Tiles.Count : 0;
                if (tileIndex < start + count)
                {
                    return r;
                }

                start += count;
            }

            return -1;
        }
    }
}
