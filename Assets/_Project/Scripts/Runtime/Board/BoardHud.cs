using System.Collections;
using GoblinRevenge.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.Board
{
    /// <summary>
    /// HUD cho bàn cờ (IMGUI, không cần Canvas/asmdef UI): trạng thái lượt, thanh máu + vàng, nút Túi đồ,
    /// hướng dẫn phím và màn đen khi chuyển cảnh.
    /// </summary>
    public class BoardHud : MonoBehaviour
    {
        [SerializeField] private bool showPanel = true;
        [SerializeField] private Rect panelRect = new Rect(1330f, 40f, 550f, 300f);
        [SerializeField] private Vector2 hintCenter = new Vector2(1550f, 760f);
        [SerializeField] private int fontSize = 26;
        [Tooltip("Để trống sẽ dùng theme của GameUi.")]
        [SerializeField] private UiThemeSO theme;
        [Tooltip("Phím mở/đóng Túi đồ (ngoài icon túi trên panel).")]
        [SerializeField] private bool allowInventoryHotkey = true;
        [Tooltip("Scene màn hình bắt đầu cho nút \"MÀN HÌNH CHÍNH\" (ẩn nút nếu scene chưa có trong Build Settings).")]
        [SerializeField] private string startMenuSceneName = "StartMenu";
        [Tooltip("Vị trí nút \"MÀN HÌNH CHÍNH\" (khung cao 1080, neo góc trái trên, nằm ở khoảng trống bên trái bàn cờ).")]
        [SerializeField] private Rect homeButtonRect = new Rect(24f, 24f, 250f, 78f);

        private const float ReferenceHeight = 1080f;

        private string status = string.Empty;
        private string hint = string.Empty;
        private float fadeAlpha;
        private GUIStyle panelStyle;
        private GUIStyle statusStyle;
        private GUIStyle hintStyle;

        private UiThemeSO Theme => theme != null ? theme : GameUi.Instance != null ? GameUi.Instance.Theme : null;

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

        private void Update()
        {
            if (!allowInventoryHotkey || GameUi.Instance == null || GameUi.Instance.Reward.IsOpen
                || (GameUi.Instance.Confirm != null && GameUi.Instance.Confirm.IsOpen) || fadeAlpha > 0.01f)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.iKey.wasPressedThisFrame || keyboard.tabKey.wasPressedThisFrame))
            {
                GameUi.Instance.Inventory.Toggle();
            }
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
                DrawStatusPanel(r);
                DrawHomeButton(Theme);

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

        private void DrawStatusPanel(Rect r)
        {
            UiThemeSO t = Theme;
            if (t != null && t.PanelDark != null)
            {
                ImGuiKit.Panel(r, t.PanelDark, t.PanelBorder, 26f);
            }
            else
            {
                GUI.Box(r, GUIContent.none, panelStyle);
            }

            // Trạng thái lượt (BÀN CỜ / Ô hiện tại / Xúc xắc).
            GUI.Label(new Rect(r.x + 22f, r.y + 16f, r.width - 140f, 130f), status, statusStyle);

            // Nút Túi đồ ở góc phải trên.
            var bagRect = new Rect(r.xMax - 108f, r.y + 14f, 86f, 86f);
            bool canOpen = GameUi.Instance != null && !GameUi.Instance.Reward.IsOpen && fadeAlpha < 0.01f;
            bool bagClicked = t != null && t.IconBag != null
                ? ImGuiKit.IconButton(bagRect, t.IconBag)
                : GUI.Button(bagRect, "Túi đồ");
            ImGuiKit.Text(new Rect(bagRect.x - 20f, bagRect.yMax - 2f, bagRect.width + 40f, 26f), "Túi đồ (I)", 18,
                new Color(1f, 0.93f, 0.75f, ImGuiKit.IsHover(bagRect) ? 1f : 0.75f));
            if (bagClicked && canOpen)
            {
                GameUi.Instance.Inventory.Toggle();
            }

            // Thanh máu + vàng.
            HudWidgets.HpBar(new Rect(r.x + 20f, r.y + 152f, 400f, 64f), t);
            HudWidgets.GoldPlate(new Rect(r.x + 20f, r.y + 222f, 186f, 60f), t);
        }

        /// <summary>Nút về màn hình bắt đầu ở góc trên bên trái (hỏi xác nhận vì sẽ bỏ run hiện tại).</summary>
        private void DrawHomeButton(UiThemeSO t)
        {
            if (fadeAlpha > 0.01f || string.IsNullOrEmpty(startMenuSceneName)
                || !Application.CanStreamedLevelBeLoaded(startMenuSceneName))
            {
                return;
            }

            Rect rect = homeButtonRect;
            bool clicked = t != null && t.ButtonBlue != null
                ? ImGuiKit.Button(rect, "MÀN HÌNH CHÍNH", t.ButtonBlue, t.ButtonBluePressed, 24, Color.white)
                : GUI.Button(rect, "MÀN HÌNH CHÍNH");
            if (clicked)
            {
                RequestReturnToStartMenu();
            }
        }

        public void RequestReturnToStartMenu()
        {
            if (GameUi.Instance == null || GameUi.Instance.Confirm == null)
            {
                ReturnToStartMenu();
                return;
            }

            if (GameUi.IsModalOpen)
            {
                return;
            }

            GameUi.Instance.Confirm.Show("VỀ MÀN HÌNH CHÍNH?",
                "Run hiện tại sẽ bị bỏ.\nMáu, vàng, Stone, Card và trang bị của run này sẽ mất.",
                "BỎ RUN", ReturnToStartMenu);
        }

        private void ReturnToStartMenu()
        {
            if (GameUi.Instance != null)
            {
                GameUi.Instance.Inventory.Close();
            }

            BoardRunState.EndRun();
            SceneManager.LoadScene(startMenuSceneName);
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

            statusStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                alignment = TextAnchor.UpperLeft,
                wordWrap = true,
                richText = true
            };
            statusStyle.normal.textColor = Color.white;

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
