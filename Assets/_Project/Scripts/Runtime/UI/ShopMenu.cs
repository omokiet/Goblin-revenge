using System.Collections;
using GoblinRevenge.Board;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoblinRevenge.UI
{
    /// <summary>
    /// Cửa hàng ở ô Heal + Shop (IMGUI): 3 Stone + 3 Card ngẫu nhiên, giá theo BoardTileDataSO (mặc định 15 vàng / món),
    /// đổi hàng (reroll) lần đầu miễn phí, các lần sau tốn RerollCost (mặc định 2 vàng). Mua được nhiều món, rời shop khi xong.
    /// Dùng: <c>yield return GameUi.Instance.Shop.ShowAndWait(tile, "Đã hồi +40 HP");</c>
    /// </summary>
    public class ShopMenu : MonoBehaviour
    {
        private const float SlotW = 230f;
        private const float SlotH = 300f;
        private const float SlotGap = 22f;
        private const float SlotY = 330f;
        private const float FadeDuration = 0.18f;

        private static readonly System.Random Rng = new System.Random();

        private RewardOffer offer;
        private bool[] sold = new bool[0];
        private int selected = -1;
        private bool done;
        private float openedAt;
        private int openedFrame;
        private int price = 15;
        private int rerollCost = 2;
        private bool nextRerollFree = true;
        private int stoneSlots = 3;
        private int cardSlots = 3;
        private string note;
        private string flash;
        private float flashUntil;

        public bool IsOpen { get; private set; }
        public RewardOffer CurrentOffer => offer;
        public int CurrentRerollCost => nextRerollFree ? 0 : rerollCost;
        public int ItemPrice => price;

        public bool IsSlotSold(int index)
        {
            return index >= 0 && index < sold.Length && sold[index];
        }

        public IEnumerator ShowAndWait(BoardTileDataSO tile, string headerNote = null)
        {
            ConfigureStock(tile, headerNote);
            if (offer == null || offer.IsEmpty)
            {
                Debug.LogWarning("[ShopMenu] Bể hàng trống (chưa gán RewardPoolSO?) → bỏ qua Shop.");
                yield break;
            }

            done = false;
            openedAt = Time.unscaledTime;
            openedFrame = Time.frameCount;
            IsOpen = true;
            Sfx.Play(SfxId.UiOpen, 0.8f);

            if (GameUi.Instance != null && GameUi.Instance.Inventory != null)
            {
                GameUi.Instance.Inventory.Close();
            }

            while (!done)
            {
                yield return null;
            }

            IsOpen = false;
            offer = null;
        }

        /// <summary>Khởi tạo cấu hình Shop và quay bể hàng ban đầu theo ô bàn cờ (dùng chung cho runtime và Unit Test).</summary>
        public void ConfigureStock(BoardTileDataSO tile, string headerNote = null, RewardPoolSO poolOverride = null)
        {
            int itemCount = tile != null && tile.ShopItemCount > 0 ? tile.ShopItemCount : 6;
            stoneSlots = Mathf.Clamp(itemCount / 2, 0, 3);
            cardSlots = Mathf.Clamp(itemCount - stoneSlots, 0, 3);
            price = tile != null && tile.ShopItemPrice > 0 ? tile.ShopItemPrice : 15;
            rerollCost = tile != null ? tile.RerollCost : 2;
            nextRerollFree = tile == null || tile.FirstRerollFree;
            note = headerNote;
            flash = null;
            RollStock(poolOverride);
        }

        public void Close()
        {
            done = true;
        }

        private void RollStock(RewardPoolSO poolOverride = null)
        {
            RewardPoolSO pool = poolOverride != null
                ? poolOverride
                : (GameUi.Instance != null ? GameUi.Instance.RewardPool : null);
            offer = RewardRoller.Roll(pool, BoardRunState.Inventory, Rng, stoneSlots, cardSlots);
            sold = new bool[offer.Count];
            selected = -1;
        }

        public bool CanBuy(int index, out string reason)
        {
            reason = null;
            if (offer == null || index < 0 || index >= offer.Count)
            {
                reason = "Chọn 1 món để mua";
                return false;
            }

            if (sold[index])
            {
                reason = "Đã mua";
                return false;
            }

            if (index < offer.Stones.Count && BoardRunState.Inventory.IsStoneMaxed(offer.Stones[index]))
            {
                reason = "Stone đã đạt cấp tối đa";
                return false;
            }

            if (BoardRunState.Gold < price)
            {
                reason = $"Không đủ vàng (cần {price})";
                return false;
            }

            return true;
        }

        private void Buy()
        {
            TryBuy(selected);
        }

        public bool TryBuy(int index)
        {
            if (!CanBuy(index, out string reason))
            {
                ShowFlash(reason);
                Sfx.Play(SfxId.UiDeny);
                return false;
            }

            if (!BoardRunState.SpendGold(price))
            {
                return false;
            }

            RunInventory inventory = BoardRunState.Inventory;
            if (index < offer.Stones.Count)
            {
                StoneDataSO stone = offer.Stones[index];
                int level = inventory.AddStone(stone);
                ShowFlash($"Đã mua {stone.DisplayName} (Lv{level})");
            }
            else
            {
                CardDataSO card = offer.Cards[index - offer.Stones.Count];
                inventory.AddCard(card);
                ShowFlash($"Đã mua Card {card.DisplayName}");
            }

            sold[index] = true;
            Sfx.Play(SfxId.ShopBuy);
            selected = -1;
            return true;
        }

        private void Reroll()
        {
            TryReroll();
        }

        public bool TryReroll(RewardPoolSO poolOverride = null)
        {
            int cost = CurrentRerollCost;
            if (cost > 0 && !BoardRunState.SpendGold(cost))
            {
                ShowFlash($"Không đủ vàng để đổi hàng (cần {cost})");
                Sfx.Play(SfxId.UiDeny);
                return false;
            }

            nextRerollFree = false;
            RollStock(poolOverride);
            Sfx.Play(SfxId.ShopReroll);
            ShowFlash(cost > 0 ? $"Đã đổi hàng (-{cost} vàng)" : "Đã đổi hàng (miễn phí)");
            return true;
        }

        private void ShowFlash(string message)
        {
            flash = message;
            flashUntil = Time.unscaledTime + 1.8f;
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

            Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6 };
            for (int i = 0; i < digits.Length; i++)
            {
                if (keyboard[digits[i]].wasPressedThisFrame)
                {
                    int index = DisplayToIndex(i);
                    if (index >= 0)
                    {
                        selected = index;
                    }
                }
            }

            if (keyboard.rKey.wasPressedThisFrame)
            {
                Reroll();
            }
            else if (selected >= 0 && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            {
                Buy();
            }
        }

        private int DisplayToIndex(int displaySlot)
        {
            if (offer == null)
            {
                return -1;
            }

            if (displaySlot < 3)
            {
                return displaySlot < offer.Stones.Count ? displaySlot : -1;
            }

            int cardIndex = displaySlot - 3;
            return cardIndex < offer.Cards.Count ? offer.Stones.Count + cardIndex : -1;
        }

        // ---------------------------------------------------------------- Draw

        private void OnGUI()
        {
            if (!IsOpen || done || offer == null)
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

            float groupW = SlotW * 3f + SlotGap * 2f;
            float leftX = ImGuiKit.RefWidth * 0.5f - 50f - groupW;
            float rightX = ImGuiKit.RefWidth * 0.5f + 50f;
            DrawGroupLabel(new Rect(leftX, SlotY - 88f, groupW, 78f), theme != null ? theme.BannerPurple : null, "STONE");
            DrawGroupLabel(new Rect(rightX, SlotY - 88f, groupW, 78f), theme != null ? theme.BannerBlue : null, "CARD");

            int hovered = -1;
            for (int i = 0; i < offer.Stones.Count; i++)
            {
                var rect = new Rect(leftX + i * (SlotW + SlotGap), SlotY, SlotW, SlotH);
                if (DrawStoneSlot(rect, i, offer.Stones[i], theme, i + 1))
                {
                    hovered = i;
                }
            }

            for (int i = 0; i < offer.Cards.Count; i++)
            {
                int index = offer.Stones.Count + i;
                var rect = new Rect(rightX + i * (SlotW + SlotGap), SlotY, SlotW, SlotH);
                if (DrawCardSlot(rect, index, offer.Cards[i], theme, i + 4))
                {
                    hovered = index;
                }
            }

            DrawDetail(theme, hovered >= 0 ? hovered : selected);
            bool buyClicked;
            bool rerollClicked;
            bool leaveClicked;
            DrawButtons(theme, out buyClicked, out rerollClicked, out leaveClicked);

            GUI.color = oldColor;
            ImGuiKit.PopMatrix(previous);
            ImGuiKit.BlockInput(new Rect(0f, 0f, Screen.width, Screen.height));

            if (buyClicked)
            {
                Buy();
            }
            else if (rerollClicked)
            {
                Reroll();
            }
            else if (leaveClicked)
            {
                Close();
            }
        }

        private void DrawHeader(UiThemeSO theme)
        {
            var banner = new Rect(ImGuiKit.RefWidth * 0.5f - 360f, 30f, 720f, 160f);
            if (theme != null)
            {
                ImGuiKit.Tex(banner, theme.BannerRed);
            }

            ImGuiKit.OutlinedText(new Rect(banner.x, banner.y + 8f, banner.width, banner.height * 0.6f), "CỬA HÀNG", 50,
                ImGuiKit.Cream, 3f);
            string sub = $"Mỗi món <b>{price} vàng</b> · Mua bao nhiêu tùy thích";
            if (!string.IsNullOrEmpty(note))
            {
                sub = $"{note}   ·   {sub}";
            }

            ImGuiKit.Text(new Rect(0f, banner.yMax - 10f, ImGuiKit.RefWidth, 36f), sub, 24, ImGuiKit.Cream);

            HudWidgets.GoldPlate(new Rect(ImGuiKit.RefWidth - 330f, 50f, 240f, 76f), theme);
            HudWidgets.HpBar(new Rect(90f, 50f, 430f, 70f), theme);
        }

        private static void DrawGroupLabel(Rect rect, Texture2D banner, string label)
        {
            var bannerRect = new Rect(rect.center.x - 160f, rect.y, 320f, 76f);
            ImGuiKit.Tex(bannerRect, banner);
            ImGuiKit.OutlinedText(new Rect(bannerRect.x, bannerRect.y + 4f, bannerRect.width, bannerRect.height * 0.62f), label,
                30, Color.white, 2.5f);
        }

        private bool DrawStoneSlot(Rect rect, int index, StoneDataSO stone, UiThemeSO theme, int hotkey)
        {
            bool hover = ImGuiKit.IsHover(rect);
            bool isSelected = selected == index;
            Rect r = Lift(rect, hover, isSelected);
            if (theme == null)
            {
                GUI.Box(r, GUIContent.none);
            }
            else
            {
                ImGuiKit.Tex(r, theme.RewardSlot, 1f, ScaleMode.StretchToFill);
                if (isSelected)
                {
                    ImGuiKit.Tex(r, theme.RewardSlotSelected, 1f, ScaleMode.StretchToFill);
                }
            }

            int current = BoardRunState.Inventory.GetStoneLevel(stone);
            int next = Mathf.Min(StoneDataSO.MaxLevel, current + 1);
            float icon = r.width * 0.64f;
            ImGuiKit.Stone(new Rect(r.center.x - icon * 0.5f, r.y + 30f, icon, icon), stone, next, theme);
            ImGuiKit.Text(new Rect(r.x + 10f, r.y + 196f, r.width - 20f, 34f), stone.DisplayName, 25, ImGuiKit.DarkBrown,
                TextAnchor.MiddleCenter, true, false);
            string levelText = current >= StoneDataSO.MaxLevel ? "ĐÃ MAX" : current <= 0 ? "MỚI · Lv1" : $"Lv{current} → Lv{next}";
            ImGuiKit.Text(new Rect(r.x + 10f, r.y + 232f, r.width - 20f, 30f), levelText, 21,
                current <= 0 ? new Color(0.16f, 0.5f, 0.2f, 1f) : new Color(0.66f, 0.27f, 0.1f, 1f), TextAnchor.MiddleCenter, true,
                false);

            DrawPriceAndSold(r, index, theme);
            ImGuiKit.OutlinedText(new Rect(r.x + 6f, r.y + 4f, 34f, 34f), hotkey.ToString(), 22, ImGuiKit.Cream, 2f);
            if (ImGuiKit.HitArea(rect))
            {
                selected = index;
            }

            return hover;
        }

        private bool DrawCardSlot(Rect rect, int index, CardDataSO card, UiThemeSO theme, int hotkey)
        {
            bool hover = ImGuiKit.IsHover(rect);
            bool isSelected = selected == index;
            Rect r = Lift(rect, hover, isSelected);
            if (isSelected && theme != null)
            {
                ImGuiKit.Tex(ImGuiKit.Grow(r, 14f), theme.RewardSlotSelected, 1f, ScaleMode.StretchToFill);
            }

            ImGuiKit.Card(r, card, true, theme != null ? theme.CardBack : null);
            DrawPriceAndSold(r, index, theme);
            ImGuiKit.OutlinedText(new Rect(r.x + 6f, r.y + 4f, 34f, 34f), hotkey.ToString(), 22, ImGuiKit.Cream, 2f);
            if (ImGuiKit.HitArea(rect))
            {
                selected = index;
            }

            return hover;
        }

        private void DrawPriceAndSold(Rect r, int index, UiThemeSO theme)
        {
            var tag = new Rect(r.center.x - 70f, r.yMax + 8f, 140f, 40f);
            if (sold[index])
            {
                ImGuiKit.Tint(r, Texture2D.whiteTexture, new Color(0.05f, 0.03f, 0.05f, 0.6f));
                ImGuiKit.OutlinedText(new Rect(r.x, r.center.y - 30f, r.width, 60f), "ĐÃ MUA", 38, new Color(1f, 0.85f, 0.4f, 1f), 3f);
                return;
            }

            bool afford = BoardRunState.Gold >= price;
            ImGuiKit.Tint(tag, Texture2D.whiteTexture, new Color(0.1f, 0.06f, 0.1f, 0.85f));
            if (theme != null && theme.IconCoin != null)
            {
                ImGuiKit.Tex(new Rect(tag.x + 10f, tag.y + 4f, 32f, 32f), theme.IconCoin);
            }

            ImGuiKit.Text(new Rect(tag.x + 40f, tag.y, tag.width - 48f, tag.height), price.ToString(), 26,
                afford ? ImGuiKit.Gold : new Color(1f, 0.4f, 0.4f, 1f));
        }

        private static Rect Lift(Rect rect, bool hover, bool isSelected)
        {
            float lift = isSelected ? 12f : hover ? 6f : 0f;
            return new Rect(rect.x, rect.y - lift, rect.width, rect.height);
        }

        private void DrawDetail(UiThemeSO theme, int index)
        {
            var box = new Rect(ImGuiKit.RefWidth * 0.5f - 640f, SlotY + SlotH + 70f, 1280f, 90f);
            if (theme != null && theme.PanelDark != null)
            {
                ImGuiKit.Panel(box, theme.PanelDark, theme.PanelBorder, 24f);
            }

            if (!string.IsNullOrEmpty(flash) && Time.unscaledTime < flashUntil)
            {
                ImGuiKit.Text(box, flash, 26, ImGuiKit.Gold, TextAnchor.MiddleCenter, true, false);
                return;
            }

            if (index < 0 || index >= offer.Count)
            {
                ImGuiKit.Text(box, "Click chọn món · Phím 1–6 + ENTER để mua · R đổi hàng · ESC rời shop", 24,
                    new Color(1f, 1f, 1f, 0.65f), TextAnchor.MiddleCenter, false, false);
                return;
            }

            string name;
            string body;
            if (index < offer.Stones.Count)
            {
                StoneDataSO stone = offer.Stones[index];
                int next = Mathf.Min(StoneDataSO.MaxLevel, BoardRunState.Inventory.GetStoneLevel(stone) + 1);
                name = $"{stone.DisplayName} Lv{next}";
                body = StoneText.Describe(stone, next);
            }
            else
            {
                CardDataSO card = offer.Cards[index - offer.Stones.Count];
                name = $"Card {card.DisplayName}";
                body = card.Description;
            }

            ImGuiKit.Text(new Rect(box.x + 34f, box.y, box.width - 68f, box.height),
                $"<color=#FFD45A><b>{name}</b></color>   {body}", 23, ImGuiKit.Cream, TextAnchor.MiddleLeft, false, false, true);
        }

        private void DrawButtons(UiThemeSO theme, out bool buyClicked, out bool rerollClicked, out bool leaveClicked)
        {
            float y = SlotY + SlotH + 186f;
            const float h = 96f;
            var buyRect = new Rect(ImGuiKit.RefWidth * 0.5f - 560f, y, 340f, h);
            var rerollRect = new Rect(ImGuiKit.RefWidth * 0.5f - 170f, y, 340f, h);
            var leaveRect = new Rect(ImGuiKit.RefWidth * 0.5f + 220f, y, 340f, h);

            bool canBuy = CanBuy(selected, out _);
            int cost = CurrentRerollCost;
            bool canReroll = cost <= 0 || BoardRunState.Gold >= cost;
            string rerollLabel = cost <= 0 ? "ĐỔI HÀNG (FREE)" : $"ĐỔI HÀNG (-{cost})";
            string buyLabel = $"MUA (-{price})";

            if (theme != null && theme.ButtonGreen != null)
            {
                buyClicked = ImGuiKit.Button(buyRect, buyLabel, theme.ButtonGreen, theme.ButtonGreenPressed, 32, Color.white, canBuy,
                    theme.ButtonDisabled);
                rerollClicked = ImGuiKit.Button(rerollRect, rerollLabel, theme.ButtonGold, theme.ButtonGoldPressed, 28, Color.white,
                    canReroll, theme.ButtonDisabled);
                leaveClicked = ImGuiKit.Button(leaveRect, "RỜI SHOP", theme.ButtonRed, theme.ButtonRedPressed, 32, Color.white);
            }
            else
            {
                buyClicked = GUI.Button(buyRect, buyLabel) && canBuy;
                rerollClicked = GUI.Button(rerollRect, rerollLabel) && canReroll;
                leaveClicked = GUI.Button(leaveRect, "RỜI SHOP");
            }
        }
    }
}
