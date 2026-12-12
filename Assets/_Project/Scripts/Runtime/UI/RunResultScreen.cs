using GoblinRevenge.Board;
using GoblinRevenge.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.UI
{
    /// <summary>
    /// Màn tổng kết cuối run (IMGUI): CHIẾN THẮNG khi hạ Boss, THẤT BẠI khi hết máu.
    /// Chết trong phòng Boss có bản THẤT BẠI riêng (lời dẫn về Nhà vua).
    /// Thống kê giống nhau ở mọi màn: Vàng, Stone, Card, Trang bị, Thời gian.
    /// Rồi cho chọn CHƠI LẠI (run mới, map mới) hoặc về MÀN HÌNH CHÍNH.
    /// Dùng: <c>GameUi.Instance.Result.Show(isVictory: true);</c> hoặc <c>ShowBossDefeat()</c>.
    /// </summary>
    public class RunResultScreen : MonoBehaviour
    {
        [SerializeField] private string startMenuSceneName = "StartMenu";
        [SerializeField] private string fallbackBoardSceneName = "Board";

        private bool victory;
        private float openedAt;
        private int gold;
        private int stones;
        private int cards;
        private int equipment;
        private float elapsed;
        private string boardScene;
        private bool bossDefeat;

        private static readonly Color StatRowColor = new Color(0.23f, 0.14f, 0.08f, 0.82f);
        private static readonly Color StatTextColor = Color.white;

        public bool IsOpen { get; private set; }

        /// <summary>Chết dưới tay Boss King: màn THẤT BẠI với lời dẫn riêng về Nhà vua.</summary>
        public void ShowBossDefeat()
        {
            Show(isVictory: false);
            bossDefeat = true;
        }

        public void Show(bool isVictory)
        {
            victory = isVictory;
            bossDefeat = false;
            openedAt = Time.unscaledTime;

            gold = BoardRunState.Gold;
            stones = BoardRunState.Inventory.StoneCount;
            cards = BoardRunState.Inventory.CardCount;
            equipment = BoardRunState.Inventory.EquippedCount;
            elapsed = BoardRunState.RunElapsedSeconds;
            boardScene = string.IsNullOrEmpty(BoardRunState.BoardSceneName) ? fallbackBoardSceneName : BoardRunState.BoardSceneName;

            if (GameUi.Instance != null)
            {
                GameUi.Instance.Inventory.Close();
            }

            IsOpen = true;
            Time.timeScale = 0f;
            Music.Stop(0.35f);
            Sfx.Play(victory ? SfxId.Victory : SfxId.Defeat, 1f, 0f);
        }

        private void PlayAgain()
        {
            string scene = boardScene;
            CloseAndEndRun();
            SceneManager.LoadScene(scene);
        }

        private void ReturnToMenu()
        {
            bool canLoadMenu = !string.IsNullOrEmpty(startMenuSceneName) && Application.CanStreamedLevelBeLoaded(startMenuSceneName);
            string scene = canLoadMenu ? startMenuSceneName : boardScene;
            CloseAndEndRun();
            SceneManager.LoadScene(scene);
        }

        private void CloseAndEndRun()
        {
            IsOpen = false;
            Time.timeScale = 1f;
            BoardRunState.EndRun();
        }

        private void Update()
        {
            if (!IsOpen || Time.unscaledTime - openedAt < 0.8f)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            {
                PlayAgain();
            }
            else if (keyboard.escapeKey.wasPressedThisFrame)
            {
                ReturnToMenu();
            }
        }

        private void OnGUI()
        {
            if (!IsOpen)
            {
                return;
            }

            GUI.depth = -40;
            UiThemeSO theme = ImGuiKit.ResolveTheme();
            float t = Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.6f);
            ImGuiKit.DimScreen(0.82f * t);

            Matrix4x4 previous = ImGuiKit.PushCentered();
            Color oldColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, t);

            float pop = Mathf.Lerp(0.85f, 1f, 1f - (1f - t) * (1f - t));
            var pivot = new Vector3(ImGuiKit.RefWidth * 0.5f, ImGuiKit.RefHeight * 0.5f, 0f);
            Matrix4x4 centered = GUI.matrix;
            GUI.matrix = centered * Matrix4x4.TRS(pivot, Quaternion.identity, new Vector3(pop, pop, 1f))
                                  * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);

            var panel = new Rect(ImGuiKit.RefWidth * 0.5f - 480f, 230f, 960f, 700f);
            if (theme != null && theme.PanelWood != null)
            {
                ImGuiKit.Panel(panel, theme.PanelWood, theme.PanelBorder, 64f);
            }
            else
            {
                GUI.Box(panel, GUIContent.none);
            }

            var banner = new Rect(panel.center.x - 400f, panel.y - 110f, 800f, 200f);
            if (theme != null)
            {
                ImGuiKit.Tex(banner, victory ? theme.BannerBlue : theme.BannerRed);
            }

            string title = victory ? "CHIẾN THẮNG!" : "THẤT BẠI";
            Color titleColor = victory ? new Color(1f, 0.88f, 0.4f, 1f) : ImGuiKit.Cream;
            ImGuiKit.OutlinedText(new Rect(banner.x, banner.y + 14f, banner.width, banner.height * 0.6f), title, 64, titleColor, 4f);

            string subtitle = victory
                ? "Nhà vua đã gục ngã. Goblin đã trả được mối thù!"
                : bossDefeat
                    ? "Goblin đã gục dưới lưỡi kiếm của Nhà vua…"
                    : "Hiệp sĩ Goblin đã ngã xuống… Run này kết thúc.";
            ImGuiKit.Text(new Rect(panel.x + 40f, panel.y + 110f, panel.width - 80f, 40f), subtitle, 28, ImGuiKit.DarkBrown,
                TextAnchor.MiddleCenter, true, false);

            float rowY = panel.y + 180f;
            int minutes = Mathf.FloorToInt(elapsed / 60f);
            int seconds = Mathf.FloorToInt(elapsed % 60f);
            DrawStat(ref rowY, panel, "Vàng", gold.ToString());
            DrawStat(ref rowY, panel, "Stone", stones.ToString());
            DrawStat(ref rowY, panel, "Card", cards.ToString());
            DrawStat(ref rowY, panel, "Trang bị", equipment.ToString());
            DrawStat(ref rowY, panel, "Thời gian", $"{minutes:00}:{seconds:00}");

            const float bw = 320f;
            const float bh = 100f;
            float by = panel.yMax - bh - 40f;
            bool interactable = Time.unscaledTime - openedAt >= 0.8f;
            bool againClicked;
            bool menuClicked;
            if (theme != null && theme.ButtonGreen != null)
            {
                againClicked = ImGuiKit.Button(new Rect(panel.center.x - bw - 20f, by, bw, bh), "CHƠI LẠI", theme.ButtonGreen,
                    theme.ButtonGreenPressed, 36, Color.white, interactable, theme.ButtonDisabled);
                menuClicked = ImGuiKit.Button(new Rect(panel.center.x + 20f, by, bw, bh), "MÀN HÌNH CHÍNH", theme.ButtonBlue,
                    theme.ButtonBluePressed, 30, Color.white, interactable, theme.ButtonDisabled);
            }
            else
            {
                againClicked = GUI.Button(new Rect(panel.center.x - bw - 20f, by, bw, bh), "CHƠI LẠI") && interactable;
                menuClicked = GUI.Button(new Rect(panel.center.x + 20f, by, bw, bh), "MÀN HÌNH CHÍNH") && interactable;
            }

            GUI.color = oldColor;
            ImGuiKit.PopMatrix(previous);
            ImGuiKit.BlockInput(new Rect(0f, 0f, Screen.width, Screen.height));

            if (againClicked)
            {
                PlayAgain();
            }
            else if (menuClicked)
            {
                ReturnToMenu();
            }
        }

        /// <summary>Hàng thông số: dải nâu đậm, chữ trắng có bóng để không chìm vào nền giấy.</summary>
        private static void DrawStat(ref float y, Rect panel, string label, string value)
        {
            var row = new Rect(panel.x + 120f, y, panel.width - 240f, 52f);
            ImGuiKit.Tint(row, Texture2D.whiteTexture, StatRowColor);
            ImGuiKit.Text(new Rect(row.x + 24f, row.y, row.width * 0.6f, row.height), label, 26, StatTextColor,
                TextAnchor.MiddleLeft, true, true);
            ImGuiKit.Text(new Rect(row.x + row.width * 0.5f, row.y, row.width * 0.5f - 24f, row.height), value, 28,
                StatTextColor, TextAnchor.MiddleRight, true, true);
            y += 62f;
        }
    }
}
