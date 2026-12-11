using GoblinRevenge.Board;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.UI
{
    /// <summary>
    /// Tạm dừng / tiếp tục trong scene đánh nhau (IMGUI).
    /// - ESC hoặc P, hoặc nút tròn góc phải trên: dừng thời gian (Time.timeScale = 0), khoá điều khiển Player, tạm dừng âm thanh.
    /// - Menu: TIẾP TỤC, MÀN HÌNH CHÍNH (có hỏi xác nhận vì sẽ mất run).
    /// - Giao diện dùng chung số đo với ConfirmDialog (khung gỗ 680x420, banner đỏ, nút 250x96 đặt cạnh nhau)
    ///   để đồng nhất với các hộp thoại khác của game.
    /// - Bản build tự dừng khi cửa sổ game mất focus (alt-tab); trong Editor thì không, cho dễ chỉnh Inspector.
    /// Được CombatHud tự gắn khi load scene có PlayerController.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        private const float RefHeight = 1080f;

        // Cùng số đo với ConfirmDialog.
        private const float PanelWidth = 680f;
        private const float PanelHeight = 420f;
        private const float PanelTop = 330f;
        private const float ButtonWidth = 250f;
        private const float ButtonHeight = 96f;
        private const float ButtonGap = 16f;
        private const int TitleSize = 40;
        private const int MessageSize = 26;
        private const int ButtonFontSize = 32;
        private const int LongLabelFontSize = 26;

        [SerializeField] private string startMenuSceneName = "StartMenu";
        [SerializeField] private bool pauseOnFocusLost = true;
        [Tooltip("Nút tạm dừng ở góc phải trên (toạ độ khung cao 1080, tính từ mép phải).")]
        [SerializeField] private float pauseButtonSize = 84f;
        [SerializeField] private Vector2 pauseButtonMargin = new Vector2(28f, 24f);

        private PlayerController player;
        private bool playerWasEnabled;
        private bool confirmQuit;
        private float pausedAt;

        /// <summary>True khi game đang tạm dừng (script khác có thể kiểm tra để bỏ qua input).</summary>
        public static bool IsPaused { get; private set; }

        // ---------------------------------------------------------------- Pause / Resume

        public void Pause()
        {
            if (IsPaused || !CanPause())
            {
                return;
            }

            player = FindFirstObjectByType<PlayerController>();
            playerWasEnabled = player != null && player.enabled;
            if (player != null)
            {
                // OnDisable của Player tự huỷ hitstop (vốn cũng chỉnh timeScale), nên tắt Player TRƯỚC khi đặt timeScale.
                player.enabled = false;
            }

            Time.timeScale = 0f;
            AudioListener.pause = true;
            IsPaused = true;
            confirmQuit = false;
            pausedAt = Time.unscaledTime;
        }

        public void Resume()
        {
            if (!IsPaused)
            {
                return;
            }

            IsPaused = false;
            confirmQuit = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (player != null && playerWasEnabled)
            {
                player.enabled = true;
            }
        }

        private bool CanPause()
        {
            // Không chồng lên Menu thưởng / màn tổng kết (lúc đó thời gian đã dừng sẵn).
            if (GameUi.IsModalOpen)
            {
                return false;
            }

            // Màn tổng kết tạm (chạy thẳng scene phòng, chưa có GameUi) cũng là modal.
            RunResultScreen result = FindFirstObjectByType<RunResultScreen>();
            if (result != null && result.IsOpen)
            {
                return false;
            }

            PlayerController p = FindFirstObjectByType<PlayerController>();
            return p == null || p.currentHP > 0f;
        }

        private bool CanQuitToMenu => !string.IsNullOrEmpty(startMenuSceneName)
                                      && Application.CanStreamedLevelBeLoaded(startMenuSceneName);

        private void QuitToMenu()
        {
            Resume();
            BoardRunState.EndRun();
            SceneManager.LoadScene(startMenuSceneName);
        }

        // ---------------------------------------------------------------- Unity

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.escapeKey.wasPressedThisFrame || keyboard.pKey.wasPressedThisFrame)
            {
                if (!IsPaused)
                {
                    Pause();
                }
                else if (confirmQuit)
                {
                    confirmQuit = false;
                }
                else
                {
                    Resume();
                }
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && pauseOnFocusLost && !Application.isEditor)
            {
                Pause();
            }
        }

        private void OnDestroy()
        {
            // Rời scene khi đang dừng: trả lại thời gian/âm thanh bình thường.
            if (IsPaused)
            {
                IsPaused = false;
                Time.timeScale = 1f;
                AudioListener.pause = false;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsPaused = false;
        }

        // ---------------------------------------------------------------- Draw

        private void OnGUI()
        {
            GUI.depth = 0;
            UiThemeSO theme = ImGuiKit.ResolveTheme();

            if (!IsPaused)
            {
                DrawPauseButton(theme);
                return;
            }

            float t = Mathf.Clamp01((Time.unscaledTime - pausedAt) / 0.15f);
            ImGuiKit.DimScreen(0.6f * t);

            Matrix4x4 previous = ImGuiKit.PushCentered();
            var panel = new Rect(ImGuiKit.RefWidth * 0.5f - PanelWidth * 0.5f, PanelTop, PanelWidth, PanelHeight);
            if (theme != null && theme.PanelWood != null)
            {
                ImGuiKit.Panel(panel, theme.PanelWood, theme.PanelBorder, 64f);
            }
            else
            {
                GUI.Box(panel, GUIContent.none);
            }

            var banner = new Rect(panel.center.x - 280f, panel.y - 62f, 560f, 126f);
            if (theme != null && theme.BannerRed != null)
            {
                ImGuiKit.Tex(banner, theme.BannerRed);
            }

            string title = confirmQuit ? "BỎ RUN?" : "TẠM DỪNG";
            ImGuiKit.OutlinedText(new Rect(banner.x, banner.y + 6f, banner.width, banner.height * 0.62f), title, TitleSize,
                ImGuiKit.Cream, 3f);

            string message = confirmQuit
                ? "Bỏ run hiện tại và về màn hình chính?\nMáu, vàng, Stone, Card của run này sẽ mất."
                : "Trận đấu đang tạm dừng.\nNhấn ESC hoặc P để tiếp tục.";
            ImGuiKit.Text(new Rect(panel.x + 70f, panel.y + 90f, panel.width - 140f, 130f), message, MessageSize,
                ImGuiKit.DarkBrown, TextAnchor.MiddleCenter, true, false, true);

            if (confirmQuit)
            {
                DrawConfirmQuit(panel, theme);
            }
            else
            {
                DrawMainButtons(panel, theme);
            }

            ImGuiKit.PopMatrix(previous);
            ImGuiKit.BlockInput(new Rect(0f, 0f, Screen.width, Screen.height));
        }

        private void DrawPauseButton(UiThemeSO theme)
        {
            // Ẩn khi đang mở Menu thưởng.
            if (GameUi.Instance != null && GameUi.Instance.Reward != null && GameUi.Instance.Reward.IsOpen)
            {
                return;
            }

            float scale = Screen.height / RefHeight;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float refWidth = Screen.width / scale;

            var rect = new Rect(refWidth - pauseButtonMargin.x - pauseButtonSize, pauseButtonMargin.y, pauseButtonSize, pauseButtonSize);
            bool clicked = theme != null && theme.RoundPause != null
                ? ImGuiKit.IconButton(rect, theme.RoundPause)
                : GUI.Button(rect, "II");
            ImGuiKit.Text(new Rect(rect.x - 20f, rect.yMax, rect.width + 40f, 24f), "ESC", 16, new Color(1f, 0.93f, 0.75f, 0.7f));

            GUI.matrix = previous;
            if (clicked)
            {
                Pause();
            }
        }

        private Rect LeftButton(Rect panel)
        {
            return new Rect(panel.center.x - ButtonWidth - ButtonGap, panel.y + 250f, ButtonWidth, ButtonHeight);
        }

        private Rect RightButton(Rect panel)
        {
            return new Rect(panel.center.x + ButtonGap, panel.y + 250f, ButtonWidth, ButtonHeight);
        }

        private void DrawMainButtons(Rect panel, UiThemeSO theme)
        {
            if (Btn(LeftButton(panel), "TIẾP TỤC", theme != null ? theme.ButtonGreen : null,
                    theme != null ? theme.ButtonGreenPressed : null, theme, ButtonFontSize))
            {
                Resume();
            }

            bool canQuit = CanQuitToMenu;
            if (Btn(RightButton(panel), "MÀN HÌNH CHÍNH", theme != null ? theme.ButtonRed : null,
                    theme != null ? theme.ButtonRedPressed : null, theme, LongLabelFontSize, canQuit))
            {
                confirmQuit = true;
            }
        }

        private void DrawConfirmQuit(Rect panel, UiThemeSO theme)
        {
            if (Btn(LeftButton(panel), "BỎ RUN", theme != null ? theme.ButtonRed : null,
                    theme != null ? theme.ButtonRedPressed : null, theme, ButtonFontSize))
            {
                QuitToMenu();
            }

            Texture2D cancel = theme != null ? (theme.ButtonBlue != null ? theme.ButtonBlue : theme.ButtonGold) : null;
            if (Btn(RightButton(panel), "HỦY", cancel, theme != null ? theme.ButtonBluePressed : null, theme, ButtonFontSize))
            {
                confirmQuit = false;
            }
        }

        private static bool Btn(Rect rect, string label, Texture2D normal, Texture2D pressed, UiThemeSO theme, int fontSize,
            bool enabled = true)
        {
            if (theme == null || normal == null)
            {
                bool wasEnabled = GUI.enabled;
                GUI.enabled = enabled;
                bool clicked = GUI.Button(rect, label);
                GUI.enabled = wasEnabled;
                return clicked && enabled;
            }

            return ImGuiKit.Button(rect, label, normal, pressed, fontSize, Color.white, enabled, theme.ButtonDisabled);
        }
    }
}
