using System;
using System.Collections;
using GoblinRevenge.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoblinRevenge.UI
{
    /// <summary>
    /// Hộp thoại xác nhận dùng chung (IMGUI), nằm trên GameUi:
    /// <c>GameUi.Instance.Confirm.Show("Tiêu đề", "Nội dung", "ĐỒNG Ý", () => ...);</c>
    /// ENTER = đồng ý, ESC = huỷ.
    /// </summary>
    public class ConfirmDialog : MonoBehaviour
    {
        private string title;
        private string message;
        private string confirmLabel;
        private string cancelLabel;
        private Action onConfirm;
        private Action onCancel;
        private float openedAt;
        private int openedFrame;
        private bool singleButton;

        public bool IsOpen { get; private set; }

        public void Show(string dialogTitle, string dialogMessage, string confirmText, Action confirm,
            string cancelText = "HỦY", Action cancel = null)
        {
            title = dialogTitle;
            message = dialogMessage;
            confirmLabel = string.IsNullOrEmpty(confirmText) ? "ĐỒNG Ý" : confirmText;
            cancelLabel = string.IsNullOrEmpty(cancelText) ? "HỦY" : cancelText;
            onConfirm = confirm;
            onCancel = cancel;
            openedAt = Time.unscaledTime;
            openedFrame = Time.frameCount;
            singleButton = false;
            IsOpen = true;
            Sfx.Play(SfxId.UiOpen, 0.6f);
        }

        /// <summary>Hộp thông báo 1 nút (ENTER / ESC đều đóng).</summary>
        public void ShowInfo(string dialogTitle, string dialogMessage, string okText = "OK", Action closed = null)
        {
            Show(dialogTitle, dialogMessage, okText, closed, okText, closed);
            singleButton = true;
        }

        /// <summary>
        /// Hỏi Có/Không rồi chờ người chơi trả lời (dùng trong coroutine).
        /// <c>yield return ui.Confirm.AskAndWait("Tiêu đề", "Nội dung", "CÓ", "KHÔNG", yes => ...);</c>
        /// Hộp thoại bị đóng ngang (đổi scene) được tính là "Không".
        /// </summary>
        public IEnumerator AskAndWait(string dialogTitle, string dialogMessage, string yesText, string noText, Action<bool> answered)
        {
            bool? answer = null;
            Show(dialogTitle, dialogMessage, yesText, () => answer = true, noText, () => answer = false);
            while (answer == null)
            {
                if (!IsOpen)
                {
                    answer = false;
                    break;
                }

                yield return null;
            }

            answered?.Invoke(answer.Value);
        }

        /// <summary>Hiện thông báo 1 nút rồi chờ đóng (dùng trong coroutine).</summary>
        public IEnumerator InfoAndWait(string dialogTitle, string dialogMessage, string okText = "OK")
        {
            ShowInfo(dialogTitle, dialogMessage, okText);
            while (IsOpen)
            {
                yield return null;
            }
        }

        public void Close()
        {
            IsOpen = false;
            singleButton = false;
            onConfirm = null;
            onCancel = null;
        }

        private void Confirm()
        {
            Action action = onConfirm;
            Close();
            action?.Invoke();
        }

        private void Cancel()
        {
            Action action = onCancel;
            Close();
            action?.Invoke();
        }

        private void Update()
        {
            // Bỏ qua frame vừa mở để phím vừa bấm mở hộp thoại không tự đóng luôn.
            if (!IsOpen || Time.frameCount == openedFrame)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                Cancel();
            }
            else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            {
                Confirm();
            }
        }

        private void OnGUI()
        {
            if (!IsOpen)
            {
                return;
            }

            GUI.depth = -30;
            UiThemeSO theme = GameUi.Instance != null ? GameUi.Instance.Theme : null;
            float t = Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.15f);
            ImGuiKit.DimScreen(0.6f * t);

            Matrix4x4 previous = ImGuiKit.PushCentered();
            var panel = new Rect(ImGuiKit.RefWidth * 0.5f - 340f, 330f, 680f, 420f);
            if (theme != null && theme.PanelWood != null)
            {
                ImGuiKit.Panel(panel, theme.PanelWood, theme.PanelBorder, 64f);
            }
            else
            {
                GUI.Box(panel, GUIContent.none);
            }

            var banner = new Rect(panel.center.x - 280f, panel.y - 62f, 560f, 126f);
            if (theme != null)
            {
                ImGuiKit.Tex(banner, theme.BannerRed);
            }

            ImGuiKit.OutlinedText(new Rect(banner.x + 56f, banner.y + 6f, banner.width - 112f, banner.height * 0.62f), title, 40,
                ImGuiKit.Cream, 3f);
            ImGuiKit.Text(new Rect(panel.x + 70f, panel.y + 90f, panel.width - 140f, 130f), message, 26, ImGuiKit.DarkBrown,
                TextAnchor.MiddleCenter, true, false, true);

            const float w = 250f;
            const float h = 96f;
            float y = panel.y + 250f;
            bool confirmClicked;
            bool cancelClicked;
            if (singleButton)
            {
                var okRect = new Rect(panel.center.x - w * 0.5f, y, w, h);
                confirmClicked = theme != null && theme.ButtonGreen != null
                    ? ImGuiKit.Button(okRect, confirmLabel, theme.ButtonGreen, theme.ButtonGreenPressed, 32, Color.white)
                    : GUI.Button(okRect, confirmLabel);
                cancelClicked = false;
            }
            else if (theme != null && theme.ButtonRed != null)
            {
                confirmClicked = ImGuiKit.Button(new Rect(panel.center.x - w - 16f, y, w, h), confirmLabel, theme.ButtonRed,
                    theme.ButtonRedPressed, 32, Color.white);
                cancelClicked = ImGuiKit.Button(new Rect(panel.center.x + 16f, y, w, h), cancelLabel,
                    theme.ButtonBlue != null ? theme.ButtonBlue : theme.ButtonGold, theme.ButtonBluePressed, 32, Color.white);
            }
            else
            {
                confirmClicked = GUI.Button(new Rect(panel.center.x - w - 16f, y, w, h), confirmLabel);
                cancelClicked = GUI.Button(new Rect(panel.center.x + 16f, y, w, h), cancelLabel);
            }

            ImGuiKit.PopMatrix(previous);
            ImGuiKit.BlockInput(new Rect(0f, 0f, Screen.width, Screen.height));

            if (confirmClicked)
            {
                Confirm();
            }
            else if (cancelClicked)
            {
                Cancel();
            }
        }
    }
}
