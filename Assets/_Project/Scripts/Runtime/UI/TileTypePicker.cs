using System;
using System.Collections;
using System.Collections.Generic;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoblinRevenge.UI
{
    /// <summary>
    /// Bảng chọn loại ô mới cho Card "Đổi hình dạng" (IMGUI).
    /// Dùng: <c>yield return GameUi.Instance.TilePicker.ShowAndWait(options, current, picked => ...);</c>
    /// Trả về null nếu người chơi hủy.
    /// </summary>
    public class TileTypePicker : MonoBehaviour
    {
        private const float SlotSize = 170f;
        private const float Gap = 30f;
        private const int PerRow = 4;
        private const float FadeDuration = 0.15f;

        private readonly List<BoardTileDataSO> options = new List<BoardTileDataSO>();
        private BoardTileDataSO current;
        private int selected = -1;
        private bool done;
        private BoardTileDataSO result;
        private float openedAt;
        private int openedFrame;

        public bool IsOpen { get; private set; }

        public IEnumerator ShowAndWait(IList<BoardTileDataSO> choices, BoardTileDataSO currentTile, Action<BoardTileDataSO> picked)
        {
            options.Clear();
            if (choices != null)
            {
                for (int i = 0; i < choices.Count; i++)
                {
                    if (choices[i] != null)
                    {
                        options.Add(choices[i]);
                    }
                }
            }

            if (options.Count == 0)
            {
                picked?.Invoke(null);
                yield break;
            }

            current = currentTile;
            selected = -1;
            done = false;
            result = null;
            openedAt = Time.unscaledTime;
            openedFrame = Time.frameCount;
            IsOpen = true;
            Sfx.Play(SfxId.UiOpen, 0.7f);

            while (!done)
            {
                yield return null;
            }

            IsOpen = false;
            options.Clear();
            picked?.Invoke(result);
        }

        public void Close()
        {
            if (IsOpen)
            {
                result = null;
                done = true;
            }
        }

        private void Confirm()
        {
            if (selected < 0 || selected >= options.Count)
            {
                Sfx.Play(SfxId.UiDeny);
                return;
            }

            result = options[selected];
            done = true;
        }

        private void Update()
        {
            if (!IsOpen || done || Time.frameCount == openedFrame)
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
                Close();
                return;
            }

            Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
            for (int i = 0; i < digits.Length && i < options.Count; i++)
            {
                if (keyboard[digits[i]].wasPressedThisFrame)
                {
                    selected = i;
                }
            }

            if (selected >= 0 && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            {
                Confirm();
            }
        }

        private void OnGUI()
        {
            if (!IsOpen || done)
            {
                return;
            }

            GUI.depth = -25;
            UiThemeSO theme = GameUi.Instance != null ? GameUi.Instance.Theme : null;
            float t = Mathf.Clamp01((Time.unscaledTime - openedAt) / FadeDuration);
            ImGuiKit.DimScreen(0.66f * t);

            Matrix4x4 previous = ImGuiKit.PushCentered();
            Color oldColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, t);

            int rows = Mathf.CeilToInt(options.Count / (float)PerRow);
            float gridH = rows * (SlotSize + 60f);
            float panelH = 300f + gridH;
            var panel = new Rect(ImGuiKit.RefWidth * 0.5f - 470f, (ImGuiKit.RefHeight - panelH) * 0.5f + 20f, 940f, panelH);
            if (theme != null && theme.PanelWood != null)
            {
                ImGuiKit.Panel(panel, theme.PanelWood, theme.PanelBorder, 60f);
            }
            else
            {
                GUI.Box(panel, GUIContent.none);
            }

            var banner = new Rect(panel.center.x - 300f, panel.y - 66f, 600f, 140f);
            if (theme != null)
            {
                ImGuiKit.Tex(banner, theme.BannerPurple);
            }

            ImGuiKit.OutlinedText(new Rect(banner.x, banner.y + 6f, banner.width, banner.height * 0.6f), "ĐỔI HÌNH DẠNG", 42,
                ImGuiKit.Cream, 3f);
            string currentName = current != null ? current.DisplayName : "-";
            ImGuiKit.Text(new Rect(panel.x, panel.y + 80f, panel.width, 34f), $"Ô hiện tại: <b>{currentName}</b> → chọn loại ô mới",
                24, ImGuiKit.DarkBrown, TextAnchor.MiddleCenter, true, false);

            float top = panel.y + 132f;
            for (int i = 0; i < options.Count; i++)
            {
                int row = i / PerRow;
                int col = i % PerRow;
                int inRow = Mathf.Min(PerRow, options.Count - row * PerRow);
                float rowW = inRow * SlotSize + (inRow - 1) * Gap;
                float x = panel.center.x - rowW * 0.5f + col * (SlotSize + Gap);
                float y = top + row * (SlotSize + 60f);
                DrawOption(new Rect(x, y, SlotSize, SlotSize), i, theme);
            }

            const float bw = 250f;
            const float bh = 90f;
            float by = panel.yMax - bh - 30f;
            bool ok = selected >= 0;
            bool confirmClicked = theme != null && theme.ButtonGreen != null
                ? ImGuiKit.Button(new Rect(panel.center.x - bw - 16f, by, bw, bh), "ĐỔI", theme.ButtonGreen, theme.ButtonGreenPressed,
                    34, Color.white, ok, theme.ButtonDisabled)
                : GUI.Button(new Rect(panel.center.x - bw - 16f, by, bw, bh), "ĐỔI") && ok;
            bool cancelClicked = theme != null && theme.ButtonRed != null
                ? ImGuiKit.Button(new Rect(panel.center.x + 16f, by, bw, bh), "HỦY", theme.ButtonRed, theme.ButtonRedPressed, 34,
                    Color.white)
                : GUI.Button(new Rect(panel.center.x + 16f, by, bw, bh), "HỦY");

            GUI.color = oldColor;
            ImGuiKit.PopMatrix(previous);
            ImGuiKit.BlockInput(new Rect(0f, 0f, Screen.width, Screen.height));

            if (confirmClicked)
            {
                Confirm();
            }
            else if (cancelClicked)
            {
                Close();
            }
        }

        private void DrawOption(Rect rect, int index, UiThemeSO theme)
        {
            BoardTileDataSO tile = options[index];
            bool hover = ImGuiKit.IsHover(rect);
            bool isSelected = selected == index;
            Rect r = isSelected || hover ? ImGuiKit.Grow(rect, isSelected ? 8f : 4f) : rect;

            if (theme != null)
            {
                ImGuiKit.Tex(r, isSelected ? theme.RewardSlotSelected : theme.RewardSlot, 1f, ScaleMode.StretchToFill);
            }

            ImGuiKit.DrawSprite(new Rect(r.x + 18f, r.y + 18f, r.width - 36f, r.height - 36f), tile.TileSprite);
            ImGuiKit.OutlinedText(new Rect(r.x + 6f, r.y + 2f, 34f, 34f), (index + 1).ToString(), 22, ImGuiKit.Cream, 2f);
            ImGuiKit.Text(new Rect(rect.x - 20f, rect.yMax + 6f, rect.width + 40f, 40f), tile.DisplayName, 22, ImGuiKit.DarkBrown,
                TextAnchor.MiddleCenter, true, false, true);

            if (ImGuiKit.HitArea(rect))
            {
                selected = index;
            }
        }
    }
}
