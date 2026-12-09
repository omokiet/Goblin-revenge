using System.Collections.Generic;
using GoblinRevenge.Board;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoblinRevenge.UI
{
    /// <summary>
    /// Menu Túi đồ (IMGUI): Trang bị 3 ô (Mũ / Giáp / Găng), Stone kèm cấp, Card (gom nhóm "x2"), cùng thanh máu + vàng.
    /// Mở/đóng bằng icon túi trên panel Bàn cờ (BoardHud), phím I/Tab; đóng bằng ESC hoặc nút X.
    /// </summary>
    public class InventoryMenu : MonoBehaviour
    {
        private const float PanelWidth = 1320f;
        private const float PanelHeight = 920f;
        private const float OpenAnimDuration = 0.16f;

        private Vector2 cardScroll;
        private float openedAt;
        private string hoverTitle;
        private string hoverBody;

        public bool IsOpen { get; private set; }

        public void Open()
        {
            if (IsOpen)
            {
                return;
            }

            IsOpen = true;
            openedAt = Time.unscaledTime;
            cardScroll = Vector2.zero;
        }

        public void Close()
        {
            IsOpen = false;
        }

        public void Toggle()
        {
            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Close();
            }
        }

        private void OnGUI()
        {
            if (!IsOpen)
            {
                return;
            }

            GameUi ui = GameUi.Instance;
            UiThemeSO theme = ui != null ? ui.Theme : null;
            RunInventory inventory = BoardRunState.Inventory;

            GUI.depth = -10;
            float t = Mathf.Clamp01((Time.unscaledTime - openedAt) / OpenAnimDuration);
            ImGuiKit.DimScreen(0.62f * t);

            Matrix4x4 previous = ImGuiKit.PushCentered();
            float pop = Mathf.Lerp(0.92f, 1f, 1f - (1f - t) * (1f - t));
            Matrix4x4 centered = GUI.matrix;
            var pivot = new Vector3(ImGuiKit.RefWidth * 0.5f, ImGuiKit.RefHeight * 0.5f, 0f);
            GUI.matrix = centered * Matrix4x4.TRS(pivot, Quaternion.identity, new Vector3(pop, pop, 1f))
                                  * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);

            var panel = new Rect((ImGuiKit.RefWidth - PanelWidth) * 0.5f, 90f, PanelWidth, PanelHeight);
            hoverTitle = null;
            hoverBody = null;

            DrawFrame(panel, theme);
            DrawSummary(panel, theme, inventory);
            DrawEquipment(panel, theme, inventory);
            DrawStones(panel, theme, inventory);
            DrawCards(panel, theme, inventory);
            DrawDescription(panel, theme);

            // Nút đóng.
            var closeRect = new Rect(panel.xMax - 62f, panel.y - 26f, 80f, 80f);
            bool closeClicked = theme != null && theme.RoundClose != null
                ? ImGuiKit.IconButton(closeRect, theme.RoundClose)
                : GUI.Button(closeRect, "X");
            if (closeClicked)
            {
                Close();
            }

            ImGuiKit.PopMatrix(previous);

            // Nuốt mọi click còn lại để không bấm xuyên xuống HUD / bàn cờ.
            ImGuiKit.BlockInput(new Rect(0f, 0f, Screen.width, Screen.height));
        }

        // ---------------------------------------------------------------- Sections

        private static void DrawFrame(Rect panel, UiThemeSO theme)
        {
            if (theme != null && theme.PanelWood != null)
            {
                ImGuiKit.Panel(panel, theme.PanelWood, theme.PanelBorder, 70f);
            }
            else
            {
                GUI.Box(panel, GUIContent.none);
            }

            var banner = new Rect(panel.center.x - 290f, panel.y - 62f, 580f, 136f);
            if (theme != null)
            {
                ImGuiKit.Tex(banner, theme.BannerRed);
            }

            ImGuiKit.OutlinedText(new Rect(banner.x, banner.y + 6f, banner.width, banner.height * 0.62f), "TÚI ĐỒ", 46,
                ImGuiKit.Cream, 3f);
        }

        private static void DrawSummary(Rect panel, UiThemeSO theme, RunInventory inventory)
        {
            float y = panel.y + 96f;
            float x = panel.x + 80f;
            HudWidgets.HpBar(new Rect(x, y, 380f, 61f), theme);
            HudWidgets.GoldPlate(new Rect(x + 410f, y + 2f, 182f, 59f), theme);

            string counts = $"Stone: <b>{inventory.StoneCount}</b>    Card: <b>{inventory.CardCount}</b>    Trang bị: <b>{inventory.EquippedCount}/{RunInventory.EquipmentSlots.Length}</b>";
            ImGuiKit.Text(new Rect(panel.x + 680f, y, panel.width - 760f, 61f), counts, 24, ImGuiKit.DarkBrown,
                TextAnchor.MiddleRight, false, false);
        }

        private void DrawEquipment(Rect panel, UiThemeSO theme, RunInventory inventory)
        {
            float x = panel.x + 80f;
            float y = panel.y + 190f;
            SectionHeader(new Rect(x, y, 230f, 36f), "TRANG BỊ");

            // 3 ô nhỏ xếp dọc: Mũ / Giáp / Găng (cao bằng 1 ô Stone).
            const float slotW = 230f;
            const float slotH = 82f;
            const float gap = 10f;
            EquipmentSlot[] slots = RunInventory.EquipmentSlots;
            for (int i = 0; i < slots.Length; i++)
            {
                EquipmentSlot slotType = slots[i];
                EquipmentDataSO item = inventory.GetEquipment(slotType);
                var slot = new Rect(x, y + 44f + i * (slotH + gap), slotW, slotH);
                bool hover = ImGuiKit.IsHover(slot);
                Slot(slot, theme, hover && item != null, stretch: true);

                var iconRect = new Rect(slot.x + 10f, slot.y + 9f, slotH - 18f, slotH - 18f);
                var textRect = new Rect(iconRect.xMax + 10f, slot.y + 8f, slot.xMax - iconRect.xMax - 20f, slotH - 16f);
                string slotName = SlotName(slotType);

                if (item == null)
                {
                    // Bóng mờ của loại trang bị + chữ "Trống".
                    ImGuiKit.Tex(iconRect, theme != null ? theme.GetEquipSlotIcon(i) : null, 0.25f);
                    ImGuiKit.Text(new Rect(textRect.x, textRect.y, textRect.width, textRect.height * 0.5f), slotName, 21,
                        new Color(0.45f, 0.33f, 0.22f, 1f), TextAnchor.MiddleLeft, true, false);
                    ImGuiKit.Text(new Rect(textRect.x, textRect.center.y, textRect.width, textRect.height * 0.5f), "Trống", 18,
                        new Color(0.45f, 0.33f, 0.22f, 0.8f), TextAnchor.MiddleLeft, false, false);
                    if (hover)
                    {
                        hoverTitle = $"Ô {slotName}";
                        hoverBody = "Chưa có trang bị. Trang bị rơi từ quái, mỗi ô giữ 1 món (nhặt món cùng loại sẽ thay thế).";
                    }

                    continue;
                }

                ImGuiKit.DrawSprite(iconRect, item.Icon);
                ImGuiKit.Text(new Rect(textRect.x, textRect.y, textRect.width, textRect.height * 0.5f), item.DisplayName, 21,
                    ImGuiKit.DarkBrown, TextAnchor.MiddleLeft, true, false);
                ImGuiKit.Text(new Rect(textRect.x, textRect.center.y, textRect.width, textRect.height * 0.5f), item.Description, 18,
                    new Color(0.62f, 0.25f, 0.12f, 1f), TextAnchor.MiddleLeft, true, false);

                if (hover)
                {
                    hoverTitle = $"{item.DisplayName} ({slotName})";
                    hoverBody = item.Description;
                }
            }
        }

        private static string SlotName(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Helmet:
                    return "Mũ";
                case EquipmentSlot.Armor:
                    return "Giáp";
                case EquipmentSlot.Gloves:
                    return "Găng";
                default:
                    return slot.ToString();
            }
        }

        private void DrawStones(Rect panel, UiThemeSO theme, RunInventory inventory)
        {
            float x = panel.x + 340f;
            float y = panel.y + 190f;
            float width = panel.xMax - 80f - x;
            SectionHeader(new Rect(x, y, width, 36f), $"STONE ({inventory.StoneCount})");

            IReadOnlyList<OwnedStone> stones = inventory.Stones;
            var area = new Rect(x, y + 44f, width, 266f);
            if (stones.Count == 0)
            {
                Slot(area, theme, false, stretch: true);
                ImGuiKit.Text(area, "Chưa có Stone nào.\nChọn Stone ở Menu thưởng sau khi dọn sạch phòng.", 22,
                    new Color(0.45f, 0.33f, 0.22f, 1f), TextAnchor.MiddleCenter, false, false, true);
                return;
            }

            const float gap = 18f;
            float slotW = Mathf.Min(200f, (width - gap * (stones.Count - 1)) / stones.Count);
            float slotH = Mathf.Min(266f, slotW / 0.75f);
            for (int i = 0; i < stones.Count; i++)
            {
                OwnedStone owned = stones[i];
                var slot = new Rect(x + i * (slotW + gap), area.y, slotW, slotH);
                bool hover = ImGuiKit.IsHover(slot);
                Slot(slot, theme, hover);

                float icon = slotW * 0.68f;
                ImGuiKit.Stone(new Rect(slot.center.x - icon * 0.5f, slot.y + slotH * 0.1f, icon, icon), owned.Data, owned.Level, theme);
                ImGuiKit.Text(new Rect(slot.x + 6f, slot.yMax - slotH * 0.3f, slotW - 12f, 32f), owned.Data.DisplayName,
                    Mathf.RoundToInt(slotW * 0.12f), ImGuiKit.DarkBrown, TextAnchor.MiddleCenter, true, false);
                string level = owned.IsMaxLevel ? "Lv3 (MAX)" : $"Lv{owned.Level}";
                ImGuiKit.Text(new Rect(slot.x + 6f, slot.yMax - slotH * 0.17f, slotW - 12f, 28f), level,
                    Mathf.RoundToInt(slotW * 0.105f), new Color(0.62f, 0.25f, 0.12f, 1f), TextAnchor.MiddleCenter, true, false);

                if (hover)
                {
                    hoverTitle = $"{owned.Data.DisplayName} – Lv{owned.Level}/{StoneDataSO.MaxLevel}";
                    hoverBody = StoneText.Describe(owned.Data, owned.Level);
                }
            }
        }

        private void DrawCards(Rect panel, UiThemeSO theme, RunInventory inventory)
        {
            float x = panel.x + 80f;
            float y = panel.y + 505f;
            float width = panel.width - 160f;
            SectionHeader(new Rect(x, y, width, 36f), $"CARD ({inventory.CardCount})");

            var view = new Rect(x, y + 40f, width, 220f);
            List<CardStack> stacks = inventory.GetCardStacks();
            if (stacks.Count == 0)
            {
                Slot(new Rect(view.x, view.y, view.width, 200f), theme, false, stretch: true);
                ImGuiKit.Text(new Rect(view.x, view.y, view.width, 200f), "Chưa có Card nào. Card chỉ tác động lên bàn cờ (tối đa 1 Card/lượt).", 22,
                    new Color(0.45f, 0.33f, 0.22f, 1f), TextAnchor.MiddleCenter, false, false, true);
                return;
            }

            const float cardW = 150f;
            const float cardH = 200f;
            const float gap = 16f;
            float contentW = Mathf.Max(view.width, stacks.Count * (cardW + gap) - gap);
            var content = new Rect(0f, 0f, contentW, cardH);

            // Lăn chuột dọc → cuộn ngang.
            Event e = Event.current;
            if (e.type == EventType.ScrollWheel && view.Contains(e.mousePosition))
            {
                cardScroll.x = Mathf.Clamp(cardScroll.x + e.delta.y * 40f, 0f, Mathf.Max(0f, contentW - view.width));
                e.Use();
            }

            bool mouseInView = view.Contains(e.mousePosition);
            cardScroll = GUI.BeginScrollView(view, cardScroll, content, false, false);
            for (int i = 0; i < stacks.Count; i++)
            {
                CardStack stack = stacks[i];
                var cardRect = new Rect(i * (cardW + gap), 0f, cardW, cardH);
                bool hover = mouseInView && ImGuiKit.IsHover(cardRect);
                ImGuiKit.Card(hover ? ImGuiKit.Grow(cardRect, 3f) : cardRect, stack.Card, false, theme != null ? theme.CardBack : null);

                // Số lượng đặt vào ô chữ trống phía dưới lá Card.
                var countRect = new Rect(cardRect.x + cardW * 0.14f, cardRect.y + cardH * 0.705f, cardW * 0.72f, cardH * 0.215f);
                ImGuiKit.Text(countRect, $"x{stack.Count}", 30, ImGuiKit.DarkBrown, TextAnchor.MiddleCenter, true, false);

                if (hover)
                {
                    hoverTitle = stack.Count > 1 ? $"{stack.Card.DisplayName} (x{stack.Count})" : stack.Card.DisplayName;
                    hoverBody = stack.Card.Description;
                }
            }

            GUI.EndScrollView();
        }

        private void DrawDescription(Rect panel, UiThemeSO theme)
        {
            var box = new Rect(panel.x + 80f, panel.yMax - 152f, panel.width - 160f, 76f);
            if (theme != null && theme.PanelDark != null)
            {
                ImGuiKit.Panel(box, theme.PanelDark, theme.PanelBorder, 22f);
            }

            if (string.IsNullOrEmpty(hoverTitle))
            {
                ImGuiKit.Text(box, "Rê chuột lên vật phẩm để xem mô tả", 22, new Color(1f, 1f, 1f, 0.6f),
                    TextAnchor.MiddleCenter, false, false);
                return;
            }

            ImGuiKit.Text(new Rect(box.x + 28f, box.y, box.width - 56f, box.height),
                $"<color=#FFD45A><b>{hoverTitle}</b></color>   {hoverBody}", 22, ImGuiKit.Cream, TextAnchor.MiddleLeft, false, false, true);
        }

        // ---------------------------------------------------------------- Helpers

        private static void SectionHeader(Rect rect, string label)
        {
            ImGuiKit.Text(rect, label, 26, ImGuiKit.DarkBrown, TextAnchor.MiddleLeft, true, false);
        }

        private static void Slot(Rect rect, UiThemeSO theme, bool highlight, bool stretch = false)
        {
            if (theme == null)
            {
                GUI.Box(rect, GUIContent.none);
                return;
            }

            Texture2D tex = highlight && theme.RewardSlotSelected != null ? theme.RewardSlotSelected : theme.RewardSlot;
            if (stretch)
            {
                ImGuiKit.Panel(rect, tex, 40, 26f);
            }
            else
            {
                ImGuiKit.Tex(rect, tex, 1f, ScaleMode.StretchToFill);
            }
        }
    }
}
