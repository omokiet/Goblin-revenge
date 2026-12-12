using System;
using System.Collections;
using GoblinRevenge.Data;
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
        [SerializeField] private Vector2 hintCenter = new Vector2(1605f, 760f);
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

        [Header("Thông tin ô khi rê chuột")]
        [SerializeField] private float tooltipWidth = 360f;
        [SerializeField] private float tooltipIconSize = 56f;
        [SerializeField] private Vector2 tooltipCursorOffset = new Vector2(26f, 26f);

        private BoardTileDataSO tooltipTile;
        private string tooltipTitle;
        private string tooltipBody;
        private GUIStyle tooltipTitleStyle;
        private GUIStyle tooltipBodyStyle;
        private readonly GUIContent tooltipContent = new GUIContent();

        /// <summary>Nút "DÙNG CARD" trên panel có bấm được không (BoardController gán).</summary>
        public Func<bool> CardButtonEnabled { get; set; }

        /// <summary>Gọi khi bấm nút "DÙNG CARD".</summary>
        public Action CardButtonClicked { get; set; }

        /// <summary>Ghi chú nhỏ dưới nút Card (ví dụ "Đã dùng Card lượt này").</summary>
        public string CardButtonNote { get; set; }

        private UiThemeSO Theme => theme != null ? theme : GameUi.Instance != null ? GameUi.Instance.Theme : null;

        public void SetStatus(string value)
        {
            status = value ?? string.Empty;
        }

        public void SetHint(string value)
        {
            hint = value ?? string.Empty;
        }

        /// <summary>Hiện khung thông tin ô ngay cạnh con trỏ chuột (BoardController gọi khi rê lên ô).</summary>
        public void SetTileTooltip(BoardTileDataSO tile, string title, string body)
        {
            tooltipTile = tile;
            tooltipTitle = title;
            tooltipBody = body ?? string.Empty;
        }

        public void ClearTileTooltip()
        {
            tooltipTile = null;
            tooltipTitle = null;
            tooltipBody = null;
        }

        public void SetFadeImmediate(float alpha)
        {
            fadeAlpha = Mathf.Clamp01(alpha);
        }

        private void Update()
        {
            if (!allowInventoryHotkey || GameUi.Instance == null || fadeAlpha > 0.01f)
            {
                return;
            }

            // Đang mở menu khác (thưởng, shop, card...) thì không bật Túi đồ chồng lên.
            if (GameUi.IsModalOpen && !GameUi.Instance.Inventory.IsOpen)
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
                    var hintRect = new Rect(hintCenter.x + offsetX - 260f, hintCenter.y - 60f, 520f, 120f);
                    GUI.Label(hintRect, hint, hintStyle);
                }
            }

            DrawTileTooltip(scale, referenceWidth);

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

            DrawCardButton(new Rect(r.x + 222f, r.y + 220f, 306f, 64f), t);
        }

        private void DrawCardButton(Rect rect, UiThemeSO t)
        {
            if (CardButtonClicked == null)
            {
                return;
            }

            int count = BoardRunState.Inventory.CardCount;
            bool enabled = fadeAlpha < 0.01f && !GameUi.IsModalOpen && (CardButtonEnabled == null || CardButtonEnabled());
            string label = $"DÙNG CARD ({count})";
            bool clicked = t != null && t.ButtonGold != null
                ? ImGuiKit.Button(rect, label, t.ButtonGold, t.ButtonGoldPressed, 22, Color.white, enabled, t.ButtonDisabled)
                : GUI.Button(rect, label) && enabled;

            string note = !string.IsNullOrEmpty(CardButtonNote) ? CardButtonNote : "Phím C";
            ImGuiKit.Text(new Rect(rect.x, rect.yMax - 2f, rect.width, 24f), note, 17, new Color(1f, 0.93f, 0.75f, 0.75f));

            if (clicked)
            {
                CardButtonClicked.Invoke();
            }
        }

        /// <summary>
        /// Khung thông tin ô (cùng kiểu panel trạng thái góc phải) đặt ngay cạnh con trỏ,
        /// tự lật sang trái / lên trên khi sát mép màn hình.
        /// </summary>
        private void DrawTileTooltip(float scale, float referenceWidth)
        {
            if (string.IsNullOrEmpty(tooltipTitle) || fadeAlpha > 0.01f || GameUi.IsModalOpen || scale <= 0f)
            {
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            // Toạ độ chuột (gốc dưới-trái, pixel) → toạ độ GUI tham chiếu cao 1080 (gốc trên-trái).
            Vector2 screen = mouse.position.ReadValue();
            var cursor = new Vector2(screen.x / scale, (Screen.height - screen.y) / scale);

            const float pad = 20f;
            const float gap = 14f;
            float width = tooltipWidth;
            float titleWidth = width - pad * 2f - tooltipIconSize - gap;

            tooltipContent.text = tooltipTitle;
            float titleHeight = Mathf.Max(tooltipIconSize, tooltipTitleStyle.CalcHeight(tooltipContent, titleWidth));
            tooltipContent.text = tooltipBody;
            float bodyHeight = string.IsNullOrEmpty(tooltipBody) ? 0f : tooltipBodyStyle.CalcHeight(tooltipContent, width - pad * 2f);
            float height = pad + titleHeight + (bodyHeight > 0f ? 10f + bodyHeight : 0f) + pad;

            float x = cursor.x + tooltipCursorOffset.x;
            float y = cursor.y + tooltipCursorOffset.y;
            if (x + width > referenceWidth - 8f)
            {
                x = cursor.x - tooltipCursorOffset.x - width;
            }

            if (y + height > ReferenceHeight - 8f)
            {
                y = cursor.y - tooltipCursorOffset.y - height;
            }

            x = Mathf.Max(8f, x);
            y = Mathf.Max(8f, y);
            var rect = new Rect(x, y, width, height);

            UiThemeSO t = Theme;
            if (t != null && t.PanelDark != null)
            {
                ImGuiKit.Panel(rect, t.PanelDark, t.PanelBorder, 22f);
            }
            else
            {
                GUI.Box(rect, GUIContent.none, panelStyle);
            }

            var iconRect = new Rect(rect.x + pad, rect.y + pad, tooltipIconSize, tooltipIconSize);
            if (tooltipTile != null && tooltipTile.TileSprite != null)
            {
                ImGuiKit.DrawSprite(iconRect, tooltipTile.TileSprite);
            }

            GUI.Label(new Rect(iconRect.xMax + gap, rect.y + pad, titleWidth, titleHeight), tooltipTitle, tooltipTitleStyle);
            if (bodyHeight > 0f)
            {
                GUI.Label(new Rect(rect.x + pad, rect.y + pad + titleHeight + 10f, width - pad * 2f, bodyHeight), tooltipBody,
                    tooltipBodyStyle);
            }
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

            tooltipTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize - 1,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true,
                richText = true
            };
            tooltipTitleStyle.normal.textColor = new Color(1f, 0.83f, 0.35f);

            tooltipBodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize - 5,
                alignment = TextAnchor.UpperLeft,
                wordWrap = true,
                richText = true
            };
            tooltipBodyStyle.normal.textColor = Color.white;
        }
    }
}
