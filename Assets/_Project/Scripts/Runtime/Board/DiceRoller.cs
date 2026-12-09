using System;
using System.Collections;
using UnityEngine;

namespace GoblinRevenge.Board
{
    /// <summary>
    /// Xúc xắc d4: chạy animation tung (Animator clip Dice_Roll, hoặc lật frame bằng code nếu chưa gán Animator),
    /// tung lên – xoay – rơi xuống, rồi hiện mặt kết quả d4_result_N.
    /// </summary>
    public class DiceRoller : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private Transform shadow;
        [SerializeField] private Animator animator;
        [SerializeField] private string rollStateName = "Dice_Roll";
        [SerializeField] private Collider2D clickArea;

        [Header("Sprite")]
        [Tooltip("8 frame của d4_roll_sheet_8f, dùng khi không có Animator.")]
        [SerializeField] private Sprite[] rollFrames = new Sprite[0];
        [Tooltip("Mặt kết quả 1–4 (d4_result_1 … d4_result_4).")]
        [SerializeField] private Sprite[] resultSprites = new Sprite[4];

        [Header("Chuyển động")]
        [SerializeField] private float rollDuration = 0.9f;
        [SerializeField] private float frameRate = 14f;
        [SerializeField] private float tossHeight = 1.4f;
        [SerializeField] private float spinTurns = 1.5f;
        [SerializeField] private float resultHold = 0.35f;

        [Header("Test")]
        [SerializeField] private bool useFixedSeed;
        [SerializeField] private int seed = 12345;

        private D4Dice dice;
        private Vector3 bodyBaseLocalPos;
        private Vector3 bodyBaseScale = Vector3.one;
        private Vector3 shadowBaseScale = Vector3.one;

        public bool IsRolling { get; private set; }
        public int LastResult { get; private set; }

        private void Awake()
        {
            dice = useFixedSeed ? new D4Dice(seed) : new D4Dice();

            if (body != null)
            {
                bodyBaseLocalPos = body.transform.localPosition;
                bodyBaseScale = body.transform.localScale;
            }

            if (shadow != null)
            {
                shadowBaseScale = shadow.localScale;
            }

            if (animator != null)
            {
                animator.enabled = false;
            }

            ShowFace(D4Dice.MaxValue);
        }

        public bool ContainsScreenPoint(Vector2 screenPoint, Camera cam)
        {
            if (clickArea == null || cam == null)
            {
                return false;
            }

            Vector3 world = cam.ScreenToWorldPoint(new Vector3(screenPoint.x, screenPoint.y, -cam.transform.position.z));
            return clickArea.OverlapPoint(world);
        }

        /// <summary>Tung xúc xắc d4, trả kết quả 1–4 qua onResult khi animation kết thúc.</summary>
        public IEnumerator Roll(Action<int> onResult)
        {
            IsRolling = true;
            int result = dice.Roll();

            bool useAnimator = animator != null && animator.runtimeAnimatorController != null;
            if (useAnimator)
            {
                animator.enabled = true;
                animator.Play(rollStateName, 0, 0f);
            }

            float spinDirection = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            for (float t = 0f; t < rollDuration; t += Time.deltaTime)
            {
                float k = t / rollDuration;
                float arc = Mathf.Sin(k * Mathf.PI);

                if (!useAnimator && rollFrames != null && rollFrames.Length > 0 && body != null)
                {
                    int frame = Mathf.FloorToInt(t * frameRate) % rollFrames.Length;
                    body.sprite = rollFrames[frame];
                }

                if (body != null)
                {
                    body.transform.localPosition = bodyBaseLocalPos + Vector3.up * (arc * tossHeight);
                    body.transform.localRotation = Quaternion.Euler(0f, 0f, spinDirection * spinTurns * 360f * (1f - (1f - k) * (1f - k)));
                }

                if (shadow != null)
                {
                    shadow.localScale = shadowBaseScale * Mathf.Lerp(1f, 0.55f, arc);
                }

                yield return null;
            }

            if (useAnimator)
            {
                animator.enabled = false;
            }

            if (body != null)
            {
                body.transform.localPosition = bodyBaseLocalPos;
                body.transform.localRotation = Quaternion.identity;
            }

            if (shadow != null)
            {
                shadow.localScale = shadowBaseScale;
            }

            ShowFace(result);
            yield return Punch();

            LastResult = result;
            onResult?.Invoke(result);

            if (resultHold > 0f)
            {
                yield return new WaitForSeconds(resultHold);
            }

            IsRolling = false;
        }

        private void ShowFace(int value)
        {
            int i = value - 1;
            if (body != null && resultSprites != null && i >= 0 && i < resultSprites.Length && resultSprites[i] != null)
            {
                body.sprite = resultSprites[i];
            }
        }

        private IEnumerator Punch()
        {
            if (body == null)
            {
                yield break;
            }

            const float duration = 0.15f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float s = 1f + Mathf.Sin(t / duration * Mathf.PI) * 0.18f;
                body.transform.localScale = bodyBaseScale * s;
                yield return null;
            }

            body.transform.localScale = bodyBaseScale;
        }
    }
}
