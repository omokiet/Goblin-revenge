using GoblinRevenge.Board;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.UI
{
    /// <summary>
    /// Tạm dừng / tiếp tục trong scene đánh nhau (IMGUI).
    /// - ESC hoặc P, hoặc nút tròn góc phải trên: dừng thời gian (Time.timeScale = 0), khoá điều khiển Player, tạm dừng âm thanh.
    /// - Menu: TIẾP TỤC, VỀ MÀN HÌNH CHÍNH (có hỏi xác nhận vì sẽ mất run).
    /// - Bản build tự dừng khi cửa sổ game mất focus (alt-tab); trong Editor thì không, cho dễ chỉnh Inspector.
    /// Được CombatHud tự gắn khi load scene có PlayerController.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        private const float RefHeight = 1080f;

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
            // Không chồng lên Menu thưởng (lúc đó thời gian đã dừng sẵn).
            if (GameUi.Instance != null && GameUi.Instance.Reward != null && GameUi.Instance.Reward.IsOpen)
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
            UiThemeSO theme = GameUi.Instance != null ? GameUi.Instance.Theme : null;

            if (!IsPaused)
            {
                DrawPauseButton(theme);
                return;
            }

            float t = Mathf.Clamp01((Time.unscaledTime - pausedAt) / 0.15f);
            ImGuiKit.DimScreen(0.6f * t);

            Matrix4x4 previous = ImGuiKit.PushCentered();
            var panel = new Rect(ImGuiKit.RefWidth * 0.5f - 330f, 280f, 660f, 500f);
            if (theme != null && theme.PanelWood != null)
            {
                ImGuiKit.Panel(panel, theme.PanelWood, theme.PanelBorder, 64f);
            }
            else
            {
                GUI.Box(panel, GUIContent.none);
            }

            var banner = new Rect(panel.center.x - 270f, panel.y - 64f, 540f, 126f);
            if (theme != null)
            {
                ImGuiKit.Tex(banner, theme.BannerRed);
            }

            ImGuiKit.OutlinedText(new Rect(banner.x, banner.y + 6f, banner.width, banner.height * 0.62f), "TẠM DỪNG", 46,
                ImGuiKit.Cream, 3f);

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

        private void DrawMainButtons(Rect panel, UiThemeSO theme)
        {
            const float w = 400f;
            const float h = 108f;
            float x = panel.center.x - w * 0.5f;

            if (Btn(new Rect(x, panel.y + 110f, w, h), "TIẾP TỤC", theme != null ? theme.ButtonGreen : null,
                    theme != null ? theme.ButtonGreenPressed : null, Color.white, theme))
            {
                Resume();
            }

            if (CanQuitToMenu && Btn(new Rect(x, panel.y + 245f, w, h - 10f), "VỀ MÀN HÌNH CHÍNH",
                    theme != null ? theme.ButtonRed : null, theme != null ? theme.ButtonRedPressed : null, Color.white, theme, 28))
            {
                confirmQuit = true;
            }

            ImGuiKit.Text(new Rect(panel.x, panel.yMax - 112f, panel.width, 36f), "Nhấn ESC hoặc P để tiếp tục", 24,
                ImGuiKit.DarkBrown, TextAnchor.MiddleCenter, false, false);
        }

        private void DrawConfirmQuit(Rect panel, UiThemeSO theme)
        {
            ImGuiKit.Text(new Rect(panel.x + 70f, panel.y + 100f, panel.width - 140f, 120f),
                "Bỏ run hiện tại và về màn hình chính?\nMáu, vàng, Stone, Card của run này sẽ mất.", 26, ImGuiKit.DarkBrown,
                TextAnchor.MiddleCenter, true, false, true);

            const float w = 250f;
            const float h = 96f;
            float y = panel.y + 260f;
            if (Btn(new Rect(panel.center.x - w - 16f, y, w, h), "BỎ RUN", theme != null ? theme.ButtonRed : null,
                    theme != null ? theme.ButtonRedPressed : null, Color.white, theme))
            {
                QuitToMenu();
            }

            if (Btn(new Rect(panel.center.x + 16f, y, w, h), "HỦY", theme != null ? theme.ButtonBlue : null,
                    theme != null ? theme.ButtonBluePressed : null, Color.white, theme))
            {
                confirmQuit = false;
            }
        }

        private static bool Btn(Rect rect, string label, Texture2D normal, Texture2D pressed, Color textColor, UiThemeSO theme,
            int fontSize = 36)
        {
            if (theme == null || normal == null)
            {
                return GUI.Button(rect, label);
            }

            return ImGuiKit.Button(rect, label, normal, pressed, fontSize, textColor);
        }
    }
}
