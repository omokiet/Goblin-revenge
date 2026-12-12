using System.Collections;
using GoblinRevenge.Board;
using GoblinRevenge.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.UI
{
    /// <summary>
    /// Màn hình bắt đầu game (scene Boot/StartMenu): nền + logo, nút "BẮT ĐẦU" → vào scene Bàn cờ với run mới,
    /// nút "HƯỚNG DẪN" (phím H) mở bảng TutorialPanel, nút "THOÁT".
    /// Vẽ bằng IMGUI giống BoardHud nên không cần Canvas.
    /// </summary>
    public class StartMenuScreen : MonoBehaviour
    {
        [SerializeField] private UiThemeSO theme;
        [Tooltip("Tên scene bàn cờ trong Build Settings.")]
        [SerializeField] private string boardSceneName = "Board";
        [SerializeField] private float fadeDuration = 0.45f;
        [SerializeField] private string versionLabel = "Đồ án cuối kỳ · Unity 2D";

        private float fade = 1f;
        private bool starting;
        private bool quitting;
        private float startTime;
        private readonly TutorialPanel tutorial = new TutorialPanel();

        /// <summary>True khi đang mở bảng Hướng dẫn.</summary>
        public bool IsTutorialOpen => tutorial.IsOpen;

        private UiThemeSO Theme => theme != null ? theme : GameUi.Instance != null ? GameUi.Instance.Theme : null;

        private IEnumerator Start()
        {
            Time.timeScale = 1f;

            // Scene StartMenu có thể chưa có GameUI: tự gán thư viện SFX/Music từ theme để nút bấm có tiếng.
            UiThemeSO uiTheme = Theme;
            if (uiTheme != null)
            {
                if (Sfx.Library == null && uiTheme.SfxLibrary != null)
                {
                    Sfx.Library = uiTheme.SfxLibrary;
                }

                Music.SetLibrary(uiTheme.BoardMusic, uiTheme.CombatMusic, uiTheme.MainMenuMusic);
            }

            Music.PlayMainMenu();

            startTime = Time.unscaledTime;
            // Fade-in từ đen.
            for (float t = 0f; t < fadeDuration; t += Time.unscaledDeltaTime)
            {
                fade = 1f - t / fadeDuration;
                yield return null;
            }

            fade = 0f;
        }

        private void Update()
        {
            if (starting)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            // Bảng Hướng dẫn đang mở: nuốt hết phím (ENTER/ESC không được bắt đầu/thoát game).
            if (tutorial.IsOpen)
            {
                tutorial.HandleKeyboard(keyboard);
                return;
            }

            if (keyboard.hKey.wasPressedThisFrame)
            {
                OpenTutorial();
            }
            else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame
                || keyboard.spaceKey.wasPressedThisFrame)
            {
                StartGame();
            }
            else if (keyboard.escapeKey.wasPressedThisFrame)
            {
                Sfx.Play(SfxId.UiClick);
                QuitGame();
            }
        }

        public void OpenTutorial()
        {
            if (starting || quitting)
            {
                return;
            }

            tutorial.Open();
        }

        public void StartGame()
        {
            if (starting || tutorial.IsOpen)
            {
                return;
            }

            starting = true;
            Sfx.Play(SfxId.GameStart, 1f, 0f);
            StartCoroutine(StartGameRoutine());
        }

        private IEnumerator StartGameRoutine()
        {
            float from = fade;
            for (float t = 0f; t < fadeDuration; t += Time.unscaledDeltaTime)
            {
                fade = Mathf.Lerp(from, 1f, t / fadeDuration);
                yield return null;
            }

            fade = 1f;

            // Luôn vào bằng 1 run mới tinh (tay trắng, map sinh lại).
            BoardRunState.EndRun();
            if (Application.CanStreamedLevelBeLoaded(boardSceneName))
            {
                SceneManager.LoadScene(boardSceneName);
            }
            else
            {
                Debug.LogError($"[StartMenu] Không load được scene '{boardSceneName}'. Kiểm tra Build Settings.");
                starting = false;
                fade = 0f;
            }
        }

        public void QuitGame()
        {
            if (quitting)
            {
                return;
            }

            StartCoroutine(QuitRoutine());
        }

        /// <summary>Chờ tiếng click kêu xong một nhịp rồi mới thoát (không thì tiếng bị cắt ngay).</summary>
        private IEnumerator QuitRoutine()
        {
            quitting = true;
            yield return new WaitForSecondsRealtime(0.15f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnGUI()
        {
            UiThemeSO t = Theme;
            GUI.depth = 10;

            // Nền phủ kín màn hình (cắt mép nếu khác 16:9).
            if (t != null && t.StartBackground != null)
            {
                ImGuiKit.Tex(new Rect(0f, 0f, Screen.width, Screen.height), t.StartBackground, 1f, ScaleMode.ScaleAndCrop);
            }
            else if (Event.current.type == EventType.Repaint)
            {
                Color old = GUI.color;
                GUI.color = new Color(0.1f, 0.05f, 0.14f, 1f);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = old;
            }

            Matrix4x4 previous = ImGuiKit.PushCentered();
            float time = Time.unscaledTime - startTime;

            // Logo nhún nhẹ.
            float bob = Mathf.Sin(time * 1.6f) * 6f;
            if (t != null && t.StartTitleLogo != null)
            {
                float logoW = 860f;
                float logoH = logoW * t.StartTitleLogo.height / Mathf.Max(1f, t.StartTitleLogo.width);
                ImGuiKit.Tex(new Rect(ImGuiKit.RefWidth * 0.5f - logoW * 0.5f, 70f + bob, logoW, logoH), t.StartTitleLogo);
            }
            else
            {
                ImGuiKit.OutlinedText(new Rect(0f, 120f + bob, ImGuiKit.RefWidth, 160f), "GOBLIN REVENGE", 110, ImGuiKit.Gold, 5f);
            }

            // Nút (ẩn khi đang mở Hướng dẫn để không bấm xuyên qua bảng).
            if (!tutorial.IsOpen)
            {
                DrawMenuButtons(t, time);
            }

            ImGuiKit.Text(new Rect(30f, 1030f, 800f, 36f), versionLabel, 20, new Color(1f, 1f, 1f, 0.55f),
                TextAnchor.MiddleLeft, false);

            ImGuiKit.PopMatrix(previous);

            tutorial.Draw(t);

            if (fade > 0.001f && Event.current.type == EventType.Repaint)
            {
                Color old = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, fade);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = old;
            }
        }

        private void DrawMenuButtons(UiThemeSO t, float time)
        {
            const float buttonW = 380f;
            const float buttonH = 120f;
            float center = ImGuiKit.RefWidth * 0.5f;
            var startRect = new Rect(center - buttonW * 0.5f, 560f, buttonW, buttonH);
            var guideRect = new Rect(center - 170f, 700f, 340f, 100f);
            var quitRect = new Rect(center - 140f, 818f, 280f, 92f);
            bool enabled = !starting && !quitting;

            bool startClicked = t != null
                ? ImGuiKit.Button(startRect, "BẮT ĐẦU", t.ButtonGold, t.ButtonGoldPressed, 44, ImGuiKit.DarkBrown, enabled)
                : GUI.Button(startRect, "BẮT ĐẦU");
            bool guideClicked = t != null
                ? ImGuiKit.Button(guideRect, "HƯỚNG DẪN", t.ButtonBlue != null ? t.ButtonBlue : t.ButtonGreen,
                    t.ButtonBlue != null ? t.ButtonBluePressed : t.ButtonGreenPressed, 36, Color.white, enabled)
                : GUI.Button(guideRect, "HƯỚNG DẪN");
            bool quitClicked = t != null
                ? ImGuiKit.Button(quitRect, "THOÁT", t.ButtonRed, t.ButtonRedPressed, 34, Color.white, enabled)
                : GUI.Button(quitRect, "THOÁT");

            if (startClicked)
            {
                StartGame();
            }
            else if (guideClicked && enabled)
            {
                OpenTutorial();
            }
            else if (quitClicked && enabled)
            {
                QuitGame();
            }

            // Gợi ý phím nhấp nháy.
            float blink = 0.55f + 0.45f * Mathf.Sin(time * 3f);
            ImGuiKit.Text(new Rect(0f, 935f, ImGuiKit.RefWidth, 40f), "ENTER: bắt đầu   ·   H: hướng dẫn", 26,
                new Color(1f, 0.95f, 0.82f, blink));
        }
    }
}
