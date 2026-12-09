using System.Collections;
using UnityEngine;

namespace GoblinRevenge.Board
{
    /// <summary>
    /// HUD tạm cho bàn cờ (IMGUI, không cần Canvas/asmdef UI): trạng thái lượt, hướng dẫn phím và màn đen khi chuyển cảnh.
    /// HUD chính thức (Ngày 8) sẽ thay thế script này.
    /// </summary>
    public class BoardHud : MonoBehaviour
    {
        [SerializeField] private bool showPanel = true;
        [SerializeField] private Rect panelRect = new Rect(1330f, 40f, 550f, 300f);
        [SerializeField] private Vector2 hintCenter = new Vector2(1550f, 760f);
        [SerializeField] private int fontSize = 26;

        private const float ReferenceHeight = 1080f;

        private string status = string.Empty;
        private string hint = string.Empty;
        private float fadeAlpha;
        private GUIStyle panelStyle;
        private GUIStyle hintStyle;

        public void SetStatus(string value)
        {
            status = value ?? string.Empty;
        }

        public void SetHint(string value)
        {
            hint = value ?? string.Empty;
        }

        public void SetFadeImmediate(float alpha)
        {
            fadeAlpha = Mathf.Clamp01(alpha);
        }

        public IEnumerator FadeTo(float target, float duration)
        {
            float start = fadeAlpha;
            target = Mathf.Clamp01(target);
            if (duration <= 0f)
            {
                fadeAlpha = target;
                yield break;
            }

            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                fadeAlpha = Mathf.Lerp(start, target, t / duration);
                yield return null;
            }

            fadeAlpha = target;
        }

        private void OnGUI()
        {
            EnsureStyles();

            float scale = Screen.height / ReferenceHeight;
            Matrix4x4 previous = GUI.matrix;
            // Căn theo mép phải màn hình 1920x1080 tham chiếu.
            float referenceWidth = Screen.width / scale;
            float offsetX = referenceWidth - 1920f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            if (showPanel)
            {
                Rect r = panelRect;
                r.x += offsetX;
                GUI.Box(r, status, panelStyle);

                if (!string.IsNullOrEmpty(hint))
                {
                    var hintRect = new Rect(hintCenter.x + offsetX - 300f, hintCenter.y - 40f, 600f, 80f);
                    GUI.Label(hintRect, hint, hintStyle);
                }
            }

            GUI.matrix = previous;

            if (fadeAlpha > 0.001f)
            {
                Color old = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, fadeAlpha);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = old;
            }
        }

        private void EnsureStyles()
        {
            if (panelStyle != null)
            {
                return;
            }

            panelStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = fontSize,
                alignment = TextAnchor.UpperLeft,
                wordWrap = true,
                richText = true,
                padding = new RectOffset(20, 20, 16, 16)
            };
            panelStyle.normal.textColor = Color.white;

            hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize - 2,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                richText = true
            };
            hintStyle.normal.textColor = new Color(1f, 0.93f, 0.75f);
        }
    }
}
