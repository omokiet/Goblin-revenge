using System.Collections;
using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.Board
{
    /// <summary>Hiển thị 1 ô trên bàn cờ: sprite loại ô, viền sáng khi là ô đáp, số thứ tự ô, hiệu ứng bị xóa.</summary>
    public class BoardTileView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer tileRenderer;
        [SerializeField] private SpriteRenderer highlightRenderer;
        [SerializeField] private TextMesh numberLabel;
        [SerializeField] private TextMesh numberShadow;

        [Header("Highlight")]
        [SerializeField] private float highlightPulseSpeed = 5f;
        [SerializeField, Range(0f, 1f)] private float highlightMinAlpha = 0.45f;

        [Header("Xóa ô")]
        [SerializeField] private float removeDuration = 0.35f;
        [SerializeField] private Color removedTint = new Color(1f, 1f, 1f, 0.85f);

        [Header("Chọn mục tiêu (Card)")]
        [SerializeField] private Color targetColor = new Color(0.35f, 0.95f, 1f, 1f);
        [SerializeField] private Color targetHoverColor = new Color(1f, 1f, 0.45f, 1f);

        private Vector3 baseScale = Vector3.one;
        private bool highlighted;
        private bool targetable;
        private bool targetHovered;
        private Color baseHighlightColor = Color.white;
        private bool baseColorCaptured;
        private float tileSize;
        private Coroutine removeRoutine;
        private Coroutine flipRoutine;

        public int Index { get; private set; }
        public BoardTileDataSO Data { get; private set; }
        public bool IsRemoved { get; private set; }

        public void Setup(int index, BoardTileDataSO data, float targetSize)
        {
            CaptureHighlightColor();
            tileSize = targetSize;
            Index = index;
            Data = data;
            IsRemoved = false;
            name = $"Tile_{index + 1:00}_{(data != null ? data.Type.ToString() : "Empty")}";

            if (tileRenderer != null)
            {
                tileRenderer.sprite = data != null ? data.TileSprite : null;
                tileRenderer.color = Color.white;
                FitToSize(targetSize);
            }

            string number = (index + 1).ToString();
            if (numberLabel != null)
            {
                numberLabel.text = number;
            }

            if (numberShadow != null)
            {
                numberShadow.text = number;
            }

            SetHighlighted(false);
        }

        public void SetHighlighted(bool value)
        {
            highlighted = value && !IsRemoved;
            ApplyHighlightState();
        }

        /// <summary>Đánh dấu ô có thể chọn làm mục tiêu Card (viền xanh), <paramref name="hovered"/> = đang rê chuột (viền vàng).</summary>
        public void SetTargetable(bool value, bool hovered = false)
        {
            targetable = value && !IsRemoved;
            targetHovered = targetable && hovered;
            ApplyHighlightState();
        }

        /// <summary>Đổi sang dữ liệu ô mới (Card Đổi hình dạng / Xáo trộn / Hoán đổi) với hiệu ứng lật.</summary>
        public void ChangeData(BoardTileDataSO data, bool animate)
        {
            if (flipRoutine != null)
            {
                StopCoroutine(flipRoutine);
                flipRoutine = null;
                transform.localScale = baseScale;
            }

            if (animate && isActiveAndEnabled)
            {
                flipRoutine = StartCoroutine(FlipRoutine(data));
            }
            else
            {
                ApplyData(data);
            }
        }

        private IEnumerator FlipRoutine(BoardTileDataSO data)
        {
            const float half = 0.14f;
            for (float t = 0f; t < half; t += Time.deltaTime)
            {
                transform.localScale = new Vector3(baseScale.x * Mathf.Lerp(1f, 0f, t / half), baseScale.y, baseScale.z);
                yield return null;
            }

            ApplyData(data);
            Vector3 target = baseScale;
            for (float t = 0f; t < half; t += Time.deltaTime)
            {
                transform.localScale = new Vector3(target.x * Mathf.Lerp(0f, 1f, t / half), target.y, target.z);
                yield return null;
            }

            transform.localScale = baseScale;
            flipRoutine = null;
        }

        private void ApplyData(BoardTileDataSO data)
        {
            bool wasHighlighted = highlighted;
            bool wasTargetable = targetable;
            Setup(Index, data, tileSize);
            highlighted = wasHighlighted;
            targetable = wasTargetable;
            ApplyHighlightState();
        }

        private void CaptureHighlightColor()
        {
            if (baseColorCaptured || highlightRenderer == null)
            {
                return;
            }

            baseHighlightColor = highlightRenderer.color;
            baseColorCaptured = true;
        }

        private void ApplyHighlightState()
        {
            if (highlightRenderer == null)
            {
                return;
            }

            CaptureHighlightColor();
            highlightRenderer.enabled = highlighted || targetable;
            Color c = targetable ? (targetHovered ? targetHoverColor : targetColor) : baseHighlightColor;
            c.a = highlightRenderer.color.a;
            highlightRenderer.color = c;
        }

        /// <summary>
        /// Chuyển ô sang trạng thái đã xóa. Ô có PersistAfterClear (Start, Boss) giữ nguyên hình,
        /// các ô khác đổi sang sprite tile_cleared.
        /// </summary>
        public void SetRemoved(Sprite clearedSprite, bool animate)
        {
            if (IsRemoved)
            {
                return;
            }

            IsRemoved = true;
            targetable = false;
            targetHovered = false;
            SetHighlighted(false);

            if (removeRoutine != null)
            {
                StopCoroutine(removeRoutine);
                removeRoutine = null;
            }

            if (animate && isActiveAndEnabled)
            {
                removeRoutine = StartCoroutine(RemoveRoutine(clearedSprite));
            }
            else
            {
                ApplyRemovedLook(clearedSprite);
            }
        }

        private void Update()
        {
            if ((!highlighted && !targetable) || highlightRenderer == null)
            {
                return;
            }

            float speed = targetable ? highlightPulseSpeed * 1.6f : highlightPulseSpeed;
            float t = (Mathf.Sin(Time.time * speed) + 1f) * 0.5f;
            Color c = highlightRenderer.color;
            c.a = targetHovered ? 1f : Mathf.Lerp(highlightMinAlpha, 1f, t);
            highlightRenderer.color = c;
        }

        private IEnumerator RemoveRoutine(Sprite clearedSprite)
        {
            float half = removeDuration * 0.5f;
            for (float t = 0f; t < half; t += Time.deltaTime)
            {
                transform.localScale = baseScale * Mathf.Lerp(1f, 0.6f, t / half);
                yield return null;
            }

            ApplyRemovedLook(clearedSprite);

            for (float t = 0f; t < half; t += Time.deltaTime)
            {
                float k = t / half;
                // Bật lại có chút nảy.
                transform.localScale = baseScale * (Mathf.Lerp(0.6f, 1f, k) + Mathf.Sin(k * Mathf.PI) * 0.08f);
                yield return null;
            }

            transform.localScale = baseScale;
            removeRoutine = null;
        }

        private void ApplyRemovedLook(Sprite clearedSprite)
        {
            bool keepSprite = Data != null && Data.PersistAfterClear;
            if (tileRenderer != null)
            {
                if (!keepSprite && clearedSprite != null)
                {
                    tileRenderer.sprite = clearedSprite;
                }

                tileRenderer.color = removedTint;
            }

            transform.localScale = baseScale;
        }

        private void FitToSize(float targetSize)
        {
            transform.localScale = Vector3.one;
            Sprite sprite = tileRenderer.sprite;
            if (sprite != null && targetSize > 0f)
            {
                Vector3 size = sprite.bounds.size;
                float largest = Mathf.Max(size.x, size.y);
                if (largest > 0.0001f)
                {
                    transform.localScale = Vector3.one * (targetSize / largest);
                }
            }

            baseScale = transform.localScale;
        }
    }
}
