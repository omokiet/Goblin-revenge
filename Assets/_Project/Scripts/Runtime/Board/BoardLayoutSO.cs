using System;
using System.Collections.Generic;
using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.Board
{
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
