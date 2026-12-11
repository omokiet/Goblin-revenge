using System;
using System.Collections;
using System.Collections.Generic;
using GoblinRevenge.Board;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoblinRevenge.UI
{
    /// <summary>
    /// Menu chọn Card để dùng trên bàn cờ (IMGUI). Card không có mục tiêu hợp lệ bị làm mờ.
    /// Dùng: <c>yield return GameUi.Instance.Cards.ShowAndWait(card => CardRules.CanUse(model, card), c => chosen = c);</c>
    /// Trả về null nếu người chơi đóng menu.
    /// </summary>
    public class CardMenu : MonoBehaviour
    {
        private const float CardW = 200f;
        private const float CardH = 267f;
        private const float Gap = 26f;
        private const int PerRow = 6;
        private const float FadeDuration = 0.16f;

        private readonly List<CardStack> stacks = new List<CardStack>();
        private Func<CardDataSO, bool> isUsable;
        private int selected = -1;
        private bool done;
        private CardDataSO result;
        private float openedAt;
        private int openedFrame;

        public bool IsOpen { get; private set; }

        public IEnumerator ShowAndWait(Func<CardDataSO, bool> usableCheck, Action<CardDataSO> chosen)
        {
            stacks.Clear();
            stacks.AddRange(BoardRunState.Inventory.GetCardStacks());
            if (stacks.Count == 0)
            {
                chosen?.Invoke(null);
                yield break;
            }

            isUsable = usableCheck;
            selected = -1;
            for (int i = 0; i < stacks.Count; i++)
            {
                if (IsUsable(i))
                {
                    selected = i;
                    break;
                }
            }

            done = false;
            result = null;
            openedAt = Time.unscaledTime;
            openedFrame = Time.frameCount;
            IsOpen = true;
            Sfx.Play(SfxId.UiOpen, 0.7f);

            if (GameUi.Instance != null && GameUi.Instance.Inventory != null)
            {
                GameUi.Instance.Inventory.Close();
            }

            while (!done)
            {
                yield return null;
            }

            IsOpen = false;
            stacks.Clear();
            chosen?.Invoke(result);
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            result = null;
            done = true;
        }

        private bool IsUsable(int index)
        {
            if (index < 0 || index >= stacks.Count || stacks[index].Card == null)
            {
                return false;
            }

            return isUsable == null || isUsable(stacks[index].Card);
        }

        private void Confirm()
        {
            if (!IsUsable(selected))
            {
                Sfx.Play(SfxId.UiDeny);
                return;
            }

            result = stacks[selected].Card;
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
            for (int i = 0; i < digits.Length && i < stacks.Count; i++)
            {
                if (keyboard[digits[i]].wasPressedThisFrame)
                {
                    selected = i;
                }
            }

            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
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

            GUI.depth = -20;
            UiThemeSO theme = GameUi.Instance != null ? GameUi.Instance.Theme : null;
            float t = Mathf.Clamp01((Time.unscaledTime - openedAt) / FadeDuration);
            ImGuiKit.DimScreen(0.7f * t);

            Matrix4x4 previous = ImGuiKit.PushCentered();
            Color oldColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, t);

            var panel = new Rect(ImGuiKit.RefWidth * 0.5f - 760f, 120f, 1520f, 880f);
            if (theme != null && theme.PanelWood != null)
            {
                ImGuiKit.Panel(panel, theme.PanelWood, theme.PanelBorder, 64f);
            }
            else
            {
                GUI.Box(panel, GUIContent.none);
            }

            var banner = new Rect(panel.center.x - 320f, panel.y - 70f, 640f, 150f);
            if (theme != null)
            {
                ImGuiKit.Tex(banner, theme.BannerBlue);
            }

            ImGuiKit.OutlinedText(new Rect(banner.x, banner.y + 8f, banner.width, banner.height * 0.6f), "DÙNG CARD", 46,
                ImGuiKit.Cream, 3f);
            ImGuiKit.Text(new Rect(panel.x, panel.y + 84f, panel.width, 36f),
                "Mỗi lượt chỉ dùng <b>1 Card</b> · Card đáp vào ô: đi thẳng, không tung xúc xắc · Card biến đổi: dùng xong vẫn tung",
                22, ImGuiKit.DarkBrown, TextAnchor.MiddleCenter, true, false);

            int rows = Mathf.CeilToInt(stacks.Count / (float)PerRow);
            // 1 hàng: Card to; 2 hàng: thu nhỏ để không đè lên khung mô tả.
            float ch = rows <= 1 ? CardH : 195f;
            float cw = ch * (CardW / CardH);
            float gridTop = panel.y + (rows <= 1 ? 230f : 150f);
            int hovered = -1;
            for (int i = 0; i < stacks.Count; i++)
            {
                int row = i / PerRow;
                int col = i % PerRow;
                int inRow = Mathf.Min(PerRow, stacks.Count - row * PerRow);
                float rowW = inRow * cw + (inRow - 1) * Gap;
                float x = panel.center.x - rowW * 0.5f + col * (cw + Gap);
                float y = gridTop + row * (ch + 40f);

                if (DrawCard(new Rect(x, y, cw, ch), i, theme))
                {
                    hovered = i;
                }
            }

            DrawDetail(panel, theme, hovered >= 0 ? hovered : selected);

            const float bw = 300f;
            const float bh = 96f;
            float by = panel.yMax - bh - 34f;
            bool canUse = IsUsable(selected);
            bool useClicked = theme != null && theme.ButtonGreen != null
                ? ImGuiKit.Button(new Rect(panel.center.x - bw - 20f, by, bw, bh), "DÙNG", theme.ButtonGreen,
                    theme.ButtonGreenPressed, 36, Color.white, canUse, theme.ButtonDisabled)
                : GUI.Button(new Rect(panel.center.x - bw - 20f, by, bw, bh), "DÙNG") && canUse;
            bool closeClicked = theme != null && theme.ButtonRed != null
                ? ImGuiKit.Button(new Rect(panel.center.x + 20f, by, bw, bh), "ĐÓNG", theme.ButtonRed,
                    theme.ButtonRedPressed, 36, Color.white)
                : GUI.Button(new Rect(panel.center.x + 20f, by, bw, bh), "ĐÓNG");

            GUI.color = oldColor;
            ImGuiKit.PopMatrix(previous);
            ImGuiKit.BlockInput(new Rect(0f, 0f, Screen.width, Screen.height));

            if (useClicked)
            {
                Confirm();
            }
            else if (closeClicked)
            {
                Close();
            }
        }

        private bool DrawCard(Rect rect, int index, UiThemeSO theme)
        {
            CardStack stack = stacks[index];
            bool usable = IsUsable(index);
            bool hover = ImGuiKit.IsHover(rect);
            bool isSelected = selected == index;
            float lift = isSelected ? 14f : hover ? 7f : 0f;
            var r = new Rect(rect.x, rect.y - lift, rect.width, rect.height);

            if (isSelected && theme != null)
            {
                ImGuiKit.Tex(ImGuiKit.Grow(r, 16f), theme.RewardSlotSelected, 1f, ScaleMode.StretchToFill);
            }

            Color old = GUI.color;
            if (!usable)
            {
                GUI.color = new Color(old.r * 0.55f, old.g * 0.55f, old.b * 0.55f, old.a);
            }

            ImGuiKit.Card(r, stack.Card, true, theme != null ? theme.CardBack : null);
            GUI.color = old;

            ImGuiKit.OutlinedText(new Rect(r.x + 6f, r.y + 4f, 34f, 34f), (index + 1).ToString(), 22, ImGuiKit.Cream, 2f);
            if (stack.Count > 1)
            {
                ImGuiKit.OutlinedText(new Rect(r.xMax - 64f, r.y + 4f, 60f, 34f), $"x{stack.Count}", 24, ImGuiKit.Gold, 2f);
            }

            string footer = usable ? string.Empty : "Không có ô hợp lệ";
            ImGuiKit.Text(new Rect(r.x - 10f, r.yMax + 4f, r.width + 20f, 28f), footer, 18, new Color(0.62f, 0.12f, 0.1f, 1f),
                TextAnchor.MiddleCenter, true, false);

            if (ImGuiKit.HitArea(rect))
            {
                selected = index;
            }

            return hover;
        }

        private void DrawDetail(Rect panel, UiThemeSO theme, int index)
        {
            var box = new Rect(panel.x + 70f, panel.yMax - 250f, panel.width - 140f, 96f);
            if (theme != null && theme.PanelDark != null)
            {
                ImGuiKit.Panel(box, theme.PanelDark, theme.PanelBorder, 24f);
            }

            if (index < 0 || index >= stacks.Count)
            {
                ImGuiKit.Text(box, "Click chọn Card · Phím số rồi ENTER · ESC để đóng", 24, new Color(1f, 1f, 1f, 0.65f),
                    TextAnchor.MiddleCenter, false, false);
                return;
            }

            CardDataSO card = stacks[index].Card;
            string after = card.Group == CardGroup.Landing ? "Đi thẳng tới ô, không tung xúc xắc." : "Dùng xong vẫn được tung xúc xắc.";
            ImGuiKit.Text(new Rect(box.x + 30f, box.y, box.width - 60f, box.height),
                $"<color=#FFD45A><b>{card.DisplayName}</b></color>   {card.Description}  <i>{after}</i>", 23, ImGuiKit.Cream,
                TextAnchor.MiddleLeft, false, false, true);
        }
    }
}
