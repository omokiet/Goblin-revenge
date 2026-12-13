using System.Collections.Generic;
using UnityEngine;

namespace GoblinRevenge.Board
{
    public class BoardView : MonoBehaviour
    {
        [SerializeField] private BoardTileView tilePrefab;
        [SerializeField] private Transform tileRoot;
        [SerializeField] private Sprite clearedTileSprite;

        [Header("Kích thước (khớp board_background 2048px, PPU 100)")]
        [Tooltip("Khoảng cách từ tâm bàn cờ tới tâm hàng ô ngoài cùng.")]
        [SerializeField] private float halfExtent = 8f;
        [Tooltip("Cạnh lớn nhất của 1 ô (world unit).")]
        [SerializeField] private float tileSize = 1.48f;

        private readonly List<BoardTileView> tileViews = new List<BoardTileView>();

        public int Count => tileViews.Count;

        public void Build(BoardModel model)
        {
            Clear();
            if (tilePrefab == null)
            {
                Debug.LogError("[BoardView] Chưa gán Tile Prefab (PF_BoardTile).");
                return;
            }

            Transform parent = tileRoot != null ? tileRoot : transform;
            int stepsPerSide = BoardGeometry.GetStepsPerSide(model.TileCount);
            if (stepsPerSide == 0)
            {
                Debug.LogWarning($"[BoardView] {model.TileCount} ô không chia đều cho 3 cạnh, vị trí ô sẽ bị sai.");
            }

            for (int i = 0; i < model.TileCount; i++)
            {
                BoardTileView view = Instantiate(tilePrefab, parent);
                view.transform.localPosition = BoardGeometry.GetTilePosition(i, stepsPerSide, halfExtent);
                view.Setup(i, model.GetTile(i), tileSize);

                if (model.IsRemoved(i) && !BoardRunState.IsRemovalVisualPending(i))
                {
                    view.SetRemoved(clearedTileSprite, animate: false);
                }

                tileViews.Add(view);
            }
        }

        public BoardTileView GetTileView(int index)
        {
            return index >= 0 && index < tileViews.Count ? tileViews[index] : null;
        }

        public Vector3 GetTileWorldPosition(int index)
        {
            BoardTileView view = GetTileView(index);
            return view != null ? view.transform.position : transform.position;
        }

        public void HighlightOnly(int index)
        {
            for (int i = 0; i < tileViews.Count; i++)
            {
                tileViews[i].SetHighlighted(i == index);
            }
        }

        public void RefreshTiles(BoardModel model, IEnumerable<int> indices, bool animate = true)
        {
            if (model == null || indices == null)
            {
                return;
            }

            foreach (int index in indices)
            {
                BoardTileView view = GetTileView(index);
                if (view != null && index >= 0 && index < model.TileCount)
                {
                    view.ChangeData(model.GetTile(index), animate);
                }
            }
        }

        public void SetTargetables(ICollection<int> validIndices, int hoveredIndex)
        {
            for (int i = 0; i < tileViews.Count; i++)
            {
                bool valid = validIndices != null && validIndices.Contains(i);
                tileViews[i].SetTargetable(valid, valid && i == hoveredIndex);
            }
        }

        public void ClearTargetables()
        {
            for (int i = 0; i < tileViews.Count; i++)
            {
                tileViews[i].SetTargetable(false);
            }
        }

        public int GetTileIndexAt(Vector3 worldPoint)
        {
            Transform parent = tileRoot != null ? tileRoot : transform;
            float radius = tileSize * 0.55f * Mathf.Max(0.0001f, Mathf.Abs(parent.lossyScale.x));
            float bestSqr = radius * radius;
            int best = -1;
            for (int i = 0; i < tileViews.Count; i++)
            {
                Vector3 p = tileViews[i].transform.position;
                float dx = p.x - worldPoint.x;
                float dy = p.y - worldPoint.y;
                float sqr = dx * dx + dy * dy;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = i;
                }
            }

            return best;
        }

        public void PlayRemoval(IEnumerable<int> indices, bool animate = true)
        {
            foreach (int index in indices)
            {
                BoardTileView view = GetTileView(index);
                if (view != null)
                {
                    view.SetRemoved(clearedTileSprite, animate);
                }
            }
        }

        private void Clear()
        {
            foreach (BoardTileView view in tileViews)
            {
                if (view != null)
                {
                    Destroy(view.gameObject);
                }
            }

            tileViews.Clear();
        }
    }
}
