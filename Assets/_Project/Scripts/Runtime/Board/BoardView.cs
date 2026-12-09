using System.Collections.Generic;
using UnityEngine;

namespace GoblinRevenge.Board
{
    /// <summary>Sinh các ô bàn cờ từ BoardModel và đặt đúng vào các khe trên board_background.</summary>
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

                // Ô đã xóa từ trước thì hiện luôn trạng thái xóa; ô đang chờ hiệu ứng xóa để PlayRemoval chạy.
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

        /// <summary>Chỉ bật highlight cho đúng 1 ô (truyền -1 để tắt hết).</summary>
        public void HighlightOnly(int index)
        {
            for (int i = 0; i < tileViews.Count; i++)
            {
                tileViews[i].SetHighlighted(i == index);
            }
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
