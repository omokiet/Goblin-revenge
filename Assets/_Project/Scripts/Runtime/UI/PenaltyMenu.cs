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
    /// Menu trừ đồ (IMGUI) cho ô -Card/Stone:
    /// Hiện tối đa 2 Stone + 2 Card đang sở hữu để người chơi chọn bỏ 1 món.
    /// Stone giảm 1 cấp (Lv1 sẽ mất hẳn); Card mất 1 lá. Kho trống thì bỏ qua.
    /// </summary>
    public class PenaltyMenu : MonoBehaviour
    {
        private const float SlotW = 240f;
        private const float SlotH = 320f;
        private const float SlotGap = 26f;
        private const float SlotY = 392f;
        private const float FadeDuration = 0.2f;
        private const float PickedHoldDuration = 0.35f;

        private static readonly System.Random Rng = new System.Random();

        private readonly List<StoneDataSO> offeredStones = new List<StoneDataSO>(2);
        private readonly List<CardDataSO> offeredCards = new List<CardDataSO>(2);

        private string title;
        private string subtitle;
        private int selected = -1;
        private int picked = -1;
        private float openedAt;

        public bool IsOpen { get; private set; }

        /// <summary>Lần mở gần nhất người chơi đã thực sự bỏ 1 món hay chưa (kho trống thì false).</summary>
        public bool LastPenaltyApplied { get; private set; }

        public IReadOnlyList<StoneDataSO> OfferedStones => offeredStones;
        public IReadOnlyList<CardDataSO> OfferedCards => offeredCards;

        public void ConfirmSelection(int index)
        {
            int total = offeredStones.Count + offeredCards.Count;
            if (!IsOpen || picked >= 0 || index < 0 || index >= total)
            {
                return;
            }

            selected = index;
            picked = index;
        }

        public void Close()
        {
            IsOpen = false;
            selected = -1;
            picked = -1;
            offeredStones.Clear();
            offeredCards.Clear();
        }

        public IEnumerator ShowAndWait(string headline = "CHỌN 1 MÓN ĐỂ BỎ")
        {
            return ShowAndWait(headline, null);
        }

        public IEnumerator ShowAndWait(string headline, string subtitleText)
        {
            LastPenaltyApplied = false;
            subtitle = string.IsNullOrEmpty(subtitleText)
                ? "Chọn <b>1 món</b> để bỏ – Stone giảm 1 cấp (Lv1 sẽ mất), Card mất 1 lá"
                : subtitleText;
            BuildOffers();
            if (offeredStones.Count == 0 && offeredCards.Count == 0)
            {
                Debug.Log("[PenaltyMenu] Kho đồ trống, không có Stone hoặc Card để trừ.");
                yield break;
            }

            title = string.IsNullOrEmpty(headline) ? "CHỌN 1 MÓN ĐỂ BỎ" : headline;
            selected = -1;
            picked = -1;
            openedAt = Time.unscaledTime;
            IsOpen = true;

            GameUi ui = GameUi.Instance;
            if (ui != null && ui.Inventory != null)
            {
                ui.Inventory.Close();
            }

            while (picked < 0)
            {
                yield return null;
            }

            ApplyPenalty(picked);
            LastPenaltyApplied = true;
            Sfx.Play(SfxId.Penalty);

            float holdUntil = Time.unscaledTime + PickedHoldDuration;
            while (Time.unscaledTime < holdUntil)
            {
                yield return null;
            }

            IsOpen = false;
            offeredStones.Clear();
            offeredCards.Clear();
        }

        private void BuildOffers()
        {
            offeredStones.Clear();
            offeredCards.Clear();

            RunInventory inv = BoardRunState.Inventory;

            var stonePool = new List<StoneDataSO>(inv.Stones.Count);
            for (int i = 0; i < inv.Stones.Count; i++)
            {
                if (inv.Stones[i].Data != null)
                {
                    stonePool.Add(inv.Stones[i].Data);
                }
            }
            PickRandom(stonePool, offeredStones, 2);

            List<CardStack> stacks = inv.GetCardStacks();
            var cardPool = new List<CardDataSO>(stacks.Count);
            for (int i = 0; i < stacks.Count; i++)
            {
                if (stacks[i].Card != null)
                {
                    cardPool.Add(stacks[i].Card);
                }
            }
            PickRandom(cardPool, offeredCards, 2);
        }

        private static void PickRandom<T>(List<T> source, List<T> target, int maxCount)
        {
            for (int i = source.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                (source[i], source[j]) = (source[j], source[i]);
            }

            int count = Mathf.Min(maxCount, source.Count);
            for (int i = 0; i < count; i++)
            {
                target.Add(source[i]);
            }
        }

        private void ApplyPenalty(int index)
        {
            RunInventory inv = BoardRunState.Inventory;
            if (index < offeredStones.Count)
            {
                StoneDataSO stone = offeredStones[index];
                int newLevel = inv.DowngradeStone(stone);
                Debug.Log($"[PenaltyMenu] Giảm cấp Stone {stone.DisplayName} → Lv{newLevel}");
                return;
            }

            CardDataSO card = offeredCards[index - offeredStones.Count];
            inv.RemoveCard(card);
            Debug.Log($"[PenaltyMenu] Bỏ 1 lá Card {card.DisplayName}");
        }

        private void Update()
        {
            if (!IsOpen || picked >= 0)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            int total = offeredStones.Count + offeredCards.Count;
            Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };
            for (int i = 0; i < digits.Length && i < total; i++)
            {
                if (keyboard[digits[i]].wasPressedThisFrame)
                {
                    selected = i;
                }
            }

            if (selected >= 0 && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            {
                picked = selected;
            }
        }

        private void OnGUI()
        {
            if (!IsOpen)
            {
                return;
            }

            GUI.depth = -20;
            UiThemeSO theme = GameUi.Instance != null ? GameUi.Instance.Theme : null;
            float t = Mathf.Clamp01((Time.unscaledTime - openedAt) / FadeDuration);
            ImGuiKit.DimScreen(0.74f * t);

            Matrix4x4 previous = ImGuiKit.PushCentered();
            Color oldColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, t);

            DrawHeader(theme);

            int total = offeredStones.Count + offeredCards.Count;
            float totalW = total * SlotW + Mathf.Max(0, total - 1) * SlotGap;
            float startX = ImGuiKit.RefWidth * 0.5f - totalW * 0.5f;

            int hovered = -1;
            int hotkey = 1;

            for (int i = 0; i < offeredStones.Count; i++)
            {
                var rect = new Rect(startX + i * (SlotW + SlotGap), SlotY, SlotW, SlotH);
                if (DrawStoneSlot(rect, i, offeredStones[i], theme, hotkey++))
                {
                    hovered = i;
                }
            }

            for (int i = 0; i < offeredCards.Count; i++)
            {
                int index = offeredStones.Count + i;
                var rect = new Rect(startX + index * (SlotW + SlotGap), SlotY, SlotW, SlotH);
                if (DrawCardSlot(rect, index, offeredCards[i], theme, hotkey++))
                {
                    hovered = index;
                }
            }

            DrawDetail(theme, hovered >= 0 ? hovered : selected);
            DrawConfirm(theme);

            GUI.color = oldColor;
            ImGuiKit.PopMatrix(previous);
            ImGuiKit.BlockInput(new Rect(0f, 0f, Screen.width, Screen.height));
        }

        private void DrawHeader(UiThemeSO theme)
        {
            var banner = new Rect(ImGuiKit.RefWidth * 0.5f - 380f, 62f, 760f, 178f);
            if (theme != null)
            {
                ImGuiKit.Tex(banner, theme.BannerRed);
            }

            ImGuiKit.OutlinedText(new Rect(banner.x, banner.y + 10f, banner.width, banner.height * 0.6f), title, 48,
                ImGuiKit.Cream, 3f);
            ImGuiKit.Text(new Rect(0f, banner.yMax - 6f, ImGuiKit.RefWidth, 40f), subtitle, 25, ImGuiKit.Cream);
        }

        private bool DrawStoneSlot(Rect rect, int index, StoneDataSO stone, UiThemeSO theme, int hotkey)
        {
            bool hover = picked < 0 && ImGuiKit.IsHover(rect);
            bool isSelected = selected == index || picked == index;
            Rect r = Lift(rect, hover, isSelected);
            DrawSlotFrame(r, theme, isSelected);

            int current = BoardRunState.Inventory.GetStoneLevel(stone);
            float icon = r.width * 0.68f;
            ImGuiKit.Stone(new Rect(r.center.x - icon * 0.5f, r.y + 34f, icon, icon), stone, current, theme);

            ImGuiKit.Text(new Rect(r.x + 10f, r.y + 214f, r.width - 20f, 36f), stone.DisplayName, 26, ImGuiKit.DarkBrown,
                TextAnchor.MiddleCenter, true, false);

            string levelText = current <= 1 ? "Lv1  →  MẤT" : $"Lv{current}  →  Lv{current - 1}";
            ImGuiKit.Text(new Rect(r.x + 10f, r.y + 252f, r.width - 20f, 32f), levelText, 22,
                new Color(0.72f, 0.14f, 0.14f, 1f), TextAnchor.MiddleCenter, true, false);

            ImGuiKit.OutlinedText(new Rect(r.x + 6f, r.y + 4f, 34f, 34f), hotkey.ToString(), 22, ImGuiKit.Cream, 2f);
            HandleClick(rect, index);
            return hover;
        }

        private bool DrawCardSlot(Rect rect, int index, CardDataSO card, UiThemeSO theme, int hotkey)
        {
            bool hover = picked < 0 && ImGuiKit.IsHover(rect);
            bool isSelected = selected == index || picked == index;
            Rect r = Lift(rect, hover, isSelected);
            if (isSelected && theme != null)
            {
                ImGuiKit.Tex(ImGuiKit.Grow(r, 16f), theme.RewardSlotSelected, 1f, ScaleMode.StretchToFill);
            }

            ImGuiKit.Card(r, card, true, theme != null ? theme.CardBack : null);
            int owned = BoardRunState.Inventory.CountCard(card);
            ImGuiKit.Text(new Rect(r.x, r.yMax + 4f, r.width, 30f), $"Đang có: {owned} → {Mathf.Max(0, owned - 1)}", 20, ImGuiKit.Cream);

            ImGuiKit.OutlinedText(new Rect(r.x + 6f, r.y + 4f, 34f, 34f), hotkey.ToString(), 22, ImGuiKit.Cream, 2f);
            HandleClick(rect, index);
            return hover;
        }

        private void DrawSlotFrame(Rect r, UiThemeSO theme, bool isSelected)
        {
            if (theme == null)
            {
                GUI.Box(r, GUIContent.none);
                return;
            }

            ImGuiKit.Tex(r, theme.RewardSlot, 1f, ScaleMode.StretchToFill);
            if (isSelected)
            {
                ImGuiKit.Tex(r, theme.RewardSlotSelected, 1f, ScaleMode.StretchToFill);
            }
        }

        private static Rect Lift(Rect rect, bool hover, bool isSelected)
        {
            float lift = isSelected ? 14f : hover ? 7f : 0f;
            return new Rect(rect.x, rect.y - lift, rect.width, rect.height);
        }

        private void HandleClick(Rect rect, int index)
        {
            if (picked >= 0)
            {
                return;
            }

            if (ImGuiKit.HitArea(rect))
            {
                selected = index;
            }
        }

        private void DrawDetail(UiThemeSO theme, int index)
        {
            var box = new Rect(ImGuiKit.RefWidth * 0.5f - 640f, SlotY + SlotH + 46f, 1280f, 96f);
            if (theme != null && theme.PanelDark != null)
            {
                ImGuiKit.Panel(box, theme.PanelDark, theme.PanelBorder, 24f);
            }

            if (index < 0)
            {
                ImGuiKit.Text(box, "Click để chọn món cần bỏ · Phím số rồi ENTER", 24,
                    new Color(1f, 1f, 1f, 0.65f), TextAnchor.MiddleCenter, false, false);
                return;
            }

            string name;
            string body;
            if (index < offeredStones.Count)
            {
                StoneDataSO stone = offeredStones[index];
                int current = BoardRunState.Inventory.GetStoneLevel(stone);
                name = $"{stone.DisplayName} Lv{current}";
                body = current <= 1 ? "Sẽ bị mất khỏi túi đồ." : $"Sẽ bị giảm xuống Lv{current - 1}.";
            }
            else
            {
                CardDataSO card = offeredCards[index - offeredStones.Count];
                name = $"Card {card.DisplayName}";
                body = $"Mất 1 lá ({card.Description})";
            }

            ImGuiKit.Text(new Rect(box.x + 34f, box.y, box.width - 68f, box.height),
                $"<color=#FF7070><b>{name}</b></color>   {body}", 24, ImGuiKit.Cream, TextAnchor.MiddleLeft, false, false, true);
        }

        private void DrawConfirm(UiThemeSO theme)
        {
            var rect = new Rect(ImGuiKit.RefWidth * 0.5f - 170f, SlotY + SlotH + 168f, 340f, 104f);
            bool enabled = selected >= 0 && picked < 0;
            string label = picked >= 0 ? "ĐÃ BỎ!" : "BỎ MÓN NÀY";
            bool clicked = theme != null
                ? ImGuiKit.Button(rect, label, theme.ButtonRed, theme.ButtonRedPressed, 34, Color.white, enabled, theme.ButtonDisabled)
                : GUI.Button(rect, label) && enabled;
            if (clicked)
            {
                picked = selected;
            }
        }
    }
}
