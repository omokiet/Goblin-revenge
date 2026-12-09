using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GoblinRevenge.Board
{
    /// <summary>Quân tốt nhảy từng ô một (có vòng cung, bóng đổ co lại khi bay, nhún khi đáp).</summary>
    public class PawnMover : MonoBehaviour
    {
        [SerializeField] private Transform body;
        [SerializeField] private Transform shadow;

        [Header("Nhảy ô")]
        [SerializeField] private float hopDuration = 0.24f;
        [SerializeField] private float hopHeight = 0.6f;
        [SerializeField] private float pauseBetweenHops = 0.04f;
        [Tooltip("Lệch so với tâm ô để chân quân cờ đứng giữa ô.")]
        [SerializeField] private Vector3 standOffset = new Vector3(0f, -0.3f, 0f);

        [Header("Nhún khi đáp")]
        [SerializeField] private float landSquash = 0.15f;
        [SerializeField] private float landDuration = 0.12f;

        private Vector3 bodyBaseLocalPos;
        private Vector3 bodyBaseScale = Vector3.one;
        private Vector3 shadowBaseScale = Vector3.one;

        /// <summary>Gọi mỗi khi quân cờ đặt chân xuống 1 ô trên đường đi (chỉ để hiệu ứng, KHÔNG kích hoạt ô).</summary>
        public event Action<int> StepLanded;

        public bool IsMoving { get; private set; }

        private void Awake()
        {
            if (body != null)
            {
                bodyBaseLocalPos = body.localPosition;
                bodyBaseScale = body.localScale;
            }

            if (shadow != null)
            {
                shadowBaseScale = shadow.localScale;
            }
        }

        public void SnapTo(Vector3 tileCenter)
        {
            transform.position = tileCenter + standOffset;
        }

        /// <summary>Đi lần lượt qua các ô (tileCenters[i] ứng với pathIndices[i]).</summary>
        public IEnumerator MoveAlong(IReadOnlyList<Vector3> tileCenters, IReadOnlyList<int> pathIndices)
        {
            IsMoving = true;
            for (int i = 0; i < tileCenters.Count; i++)
            {
                yield return Hop(tileCenters[i] + standOffset);
                StepLanded?.Invoke(pathIndices != null && i < pathIndices.Count ? pathIndices[i] : -1);

                bool isLast = i == tileCenters.Count - 1;
                yield return Squash(isLast ? landSquash * 1.6f : landSquash);
                if (!isLast && pauseBetweenHops > 0f)
                {
                    yield return new WaitForSeconds(pauseBetweenHops);
                }
            }

            IsMoving = false;
        }

        private IEnumerator Hop(Vector3 target)
        {
            Vector3 start = transform.position;
            for (float t = 0f; t < hopDuration; t += Time.deltaTime)
            {
                float k = t / hopDuration;
                float arc = Mathf.Sin(k * Mathf.PI);
                transform.position = Vector3.Lerp(start, target, Smooth(k));
                if (body != null)
                {
                    body.localPosition = bodyBaseLocalPos + Vector3.up * (arc * hopHeight);
                }

                if (shadow != null)
                {
                    shadow.localScale = shadowBaseScale * Mathf.Lerp(1f, 0.65f, arc);
                }

                yield return null;
            }

            transform.position = target;
            if (body != null)
            {
                body.localPosition = bodyBaseLocalPos;
            }

            if (shadow != null)
            {
                shadow.localScale = shadowBaseScale;
            }
        }

        private IEnumerator Squash(float amount)
        {
            if (body == null || landDuration <= 0f)
            {
                yield break;
            }

            for (float t = 0f; t < landDuration; t += Time.deltaTime)
            {
                float s = Mathf.Sin(t / landDuration * Mathf.PI) * amount;
                body.localScale = new Vector3(bodyBaseScale.x * (1f + s), bodyBaseScale.y * (1f - s), bodyBaseScale.z);
                yield return null;
            }

            body.localScale = bodyBaseScale;
        }

        private static float Smooth(float k)
        {
            return k * k * (3f - 2f * k);
        }
    }
}
