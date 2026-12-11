using System;
using System.Collections;
using GoblinRevenge.Board;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoblinRevenge.UI
{
    /// <summary>
    /// Menu thưởng (IMGUI): bên trái 3 Stone, bên phải 3 Card, chỉ được chọn đúng 1 trong 6 rồi thêm vào Túi đồ.
    /// Stone đã có thì lên cấp (tối đa Lv3); Card cộng thêm 1 lá. Không có nút bỏ qua.
    /// Dùng: <c>yield return GameUi.Instance.Reward.ShowAndWait("PHÒNG ĐÃ SẠCH!");</c>
    /// </summary>
    public class RewardMenu : MonoBehaviour
    {
        private const float SlotW = 240f;
        private const float SlotH = 320f;
        private const float SlotGap = 26f;
        private const float SlotY = 392f;
        private const float FadeDuration = 0.2f;
        private const float PickedHoldDuration = 0.35f;

        private static readonly System.Random Rng = new System.Random();

        private RewardOffer offer;
        private string title;
        private string subtitle;
        private int selected = -1;
        private int picked = -1;
        private float openedAt;

        public bool IsOpen { get; private set; }

        /// <summary>Bắn ra sau khi người chơi nhận 1 món (StoneDataSO hoặc CardDataSO).</summary>
        public event Action<ScriptableObject> RewardClaimed;

        /// <summary>Mở menu, chờ người chơi chọn 1 món, thêm vào kho rồi đóng. Bể thưởng rỗng thì bỏ qua.</summary>
        public IEnumerator ShowAndWait(string headline = "CHỌN PHẦN THƯỞNG")
        {
            return ShowAndWait(headline, null, -1, -1);
        }

        /// <summary>
        /// Mở menu với số lựa chọn tuỳ chỉnh (âm = theo RewardPoolSO). Ví dụ sự kiện đổi máu: 2 Stone + 2 Card.
        /// </summary>
        public IEnumerator ShowAndWait(string headline, string subtitleText, int stoneChoices, int cardChoices)
        {
            GameUi ui = GameUi.Instance;
            RewardPoolSO pool = ui != null ? ui.RewardPool : null;
            int stones = stoneChoices >= 0 ? stoneChoices : (pool != null ? pool.StoneChoices : 3);
            int cards = cardChoices >= 0 ? cardChoices : (pool != null ? pool.CardChoices : 3);
            offer = RewardRoller.Roll(pool, BoardRunState.Inventory, Rng, Mathf.Min(3, stones), Mathf.Min(3, cards));
            if (offer.IsEmpty)
            {
                Debug.LogWarning("[RewardMenu] Bể thưởng trống (chưa gán RewardPoolSO?) → bỏ qua Menu thưởng.");
                yield break;
            }

            title = string.IsNullOrEmpty(headline) ? "CHỌN PHẦN THƯỞNG" : headline;
            subtitle = string.IsNullOrEmpty(subtitleText)
                ? $"Chọn <b>1 trong {offer.Count}</b> phần thưởng – vật phẩm sẽ được thêm vào Túi đồ"
                : subtitleText;
            Sfx.Play(SfxId.UiOpen, 0.7f);
            selected = -1;
            picked = -1;
            openedAt = Time.unscaledTime;
            IsOpen = true;
            if (ui != null && ui.Inventory != null)
            {
                ui.Inventory.Close();
            }

            while (picked < 0)
            {
                yield return null;
            }

            ScriptableObject reward = Claim(picked);
            Sfx.Play(SfxId.RewardPick);
            Debug.Log($"[RewardMenu] Nhận: {DescribeReward(reward)}");

            // Giữ khung sáng một nhịp cho người chơi thấy món vừa chọn.
            float holdUntil = Time.unscaledTime + PickedHoldDuration;
            while (Time.unscaledTime < holdUntil)
            {
                yield return null;
            }

            IsOpen = false;
            offer = null;
            RewardClaimed?.Invoke(reward);
        }

        private ScriptableObject Claim(int index)
        {
            RunInventory inventory = BoardRunState.Inventory;
            if (index < offer.Stones.Count)
            {
                StoneDataSO stone = offer.Stones[index];
                inventory.AddStone(stone);
                return stone;
            }

            CardDataSO card = offer.Cards[index - offer.Stones.Count];
            inventory.AddCard(card);
            return card;
        }

        private static string DescribeReward(ScriptableObject reward)
        {
            switch (reward)
            {
                case StoneDataSO stone:
                    return $"{stone.DisplayName} (Lv{BoardRunState.Inventory.GetStoneLevel(stone)})";
                case CardDataSO card:
                    return $"Card {card.DisplayName}";
                default:
                    return "-";
            }
        }

        private void Update()
        {
            if (!IsOpen || picked >= 0 || offer == null)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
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

            if (selected >= 0 && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            {
                picked = selected;
            }
        }

        /// <summary>Phím 1–3 = 3 ô Stone, 4–6 = 3 ô Card (bỏ qua ô trống nếu bể ít hơn 3).</summary>
        private int DisplayToIndex(int displaySlot)
        {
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
            if (!IsOpen || offer == null)
            {
                return;
            }

            GUI.depth = -20;
            UiThemeSO theme = GameUi.Instance != null ? GameUi.Instance.Theme : null;
            float t = Mathf.Clamp01((Time.unscaledTime - openedAt) / FadeDuration);
            ImGuiKit.DimScreen(0.72f * t);

            Matrix4x4 previous = ImGuiKit.PushCentered();
            Color oldColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, t);

            DrawHeader(theme);

            float groupW = SlotW * 3f + SlotGap * 2f;
            float leftX = ImGuiKit.RefWidth * 0.5f - 64f - groupW;
            float rightX = ImGuiKit.RefWidth * 0.5f + 64f;
            DrawGroupLabel(new Rect(leftX, SlotY - 92f, groupW, 78f), theme != null ? theme.BannerPurple : null, "STONE");
            DrawGroupLabel(new Rect(rightX, SlotY - 92f, groupW, 78f), theme != null ? theme.BannerBlue : null, "CARD");
            ImGuiKit.OutlinedText(new Rect(ImGuiKit.RefWidth * 0.5f - 64f, SlotY + SlotH * 0.5f - 30f, 128f, 60f), "HOẶC", 30,
                ImGuiKit.Gold, 2.5f);

            int hovered = -1;
            for (int i = 0; i < 3; i++)
            {
                var rect = new Rect(leftX + i * (SlotW + SlotGap), SlotY, SlotW, SlotH);
                if (i < offer.Stones.Count && DrawStoneSlot(rect, i, offer.Stones[i], theme, i + 1))
                {
                    hovered = i;
                }
            }

            for (int i = 0; i < 3; i++)
            {
                var rect = new Rect(rightX + i * (SlotW + SlotGap), SlotY, SlotW, SlotH);
                int index = offer.Stones.Count + i;
                if (i < offer.Cards.Count && DrawCardSlot(rect, index, offer.Cards[i], theme, i + 4))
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

            ImGuiKit.OutlinedText(new Rect(banner.x, banner.y + 10f, banner.width, banner.height * 0.6f), title, 50,
                ImGuiKit.Cream, 3f);
            ImGuiKit.Text(new Rect(0f, banner.yMax - 6f, ImGuiKit.RefWidth, 40f), subtitle, 26, ImGuiKit.Cream);
        }

        private static void DrawGroupLabel(Rect rect, Texture2D banner, string label)
        {
            var bannerRect = new Rect(rect.center.x - 170f, rect.y, 340f, 80f);
            ImGuiKit.Tex(bannerRect, banner);
            ImGuiKit.OutlinedText(new Rect(bannerRect.x, bannerRect.y + 4f, bannerRect.width, bannerRect.height * 0.62f), label,
                32, Color.white, 2.5f);
        }

        /// <summary>Trả về true nếu chuột đang rê lên ô.</summary>
        private bool DrawStoneSlot(Rect rect, int index, StoneDataSO stone, UiThemeSO theme, int hotkey)
        {
            bool hover = picked < 0 && ImGuiKit.IsHover(rect);
            bool isSelected = selected == index || picked == index;
            Rect r = Lift(rect, hover, isSelected);
            DrawSlotFrame(r, theme, isSelected);

            int current = BoardRunState.Inventory.GetStoneLevel(stone);
            int next = Mathf.Min(StoneDataSO.MaxLevel, current + 1);
            float icon = r.width * 0.68f;
            ImGuiKit.Stone(new Rect(r.center.x - icon * 0.5f, r.y + 34f, icon, icon), stone, next, theme);

            ImGuiKit.Text(new Rect(r.x + 10f, r.y + 214f, r.width - 20f, 36f), stone.DisplayName, 26, ImGuiKit.DarkBrown,
                TextAnchor.MiddleCenter, true, false);
            string levelText = current <= 0 ? "MỚI · Lv1" : $"Lv{current}  →  Lv{next}";
            ImGuiKit.Text(new Rect(r.x + 10f, r.y + 252f, r.width - 20f, 32f), levelText, 22,
                current <= 0 ? new Color(0.16f, 0.5f, 0.2f, 1f) : new Color(0.66f, 0.27f, 0.1f, 1f), TextAnchor.MiddleCenter, true, false);

            DrawHotkey(r, hotkey);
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
            if (owned > 0)
            {
                ImGuiKit.Text(new Rect(r.x, r.yMax + 4f, r.width, 30f), $"Đang có: {owned}", 20, ImGuiKit.Cream);
            }

            DrawHotkey(r, hotkey);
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

        private static void DrawHotkey(Rect r, int hotkey)
        {
            ImGuiKit.OutlinedText(new Rect(r.x + 6f, r.y + 4f, 34f, 34f), hotkey.ToString(), 22, ImGuiKit.Cream, 2f);
        }

        private Rect Lift(Rect rect, bool hover, bool isSelected)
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
                ImGuiKit.Text(box, "Rê chuột để xem chi tiết · Click để chọn · Phím số rồi ENTER", 24,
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
                $"<color=#FFD45A><b>{name}</b></color>   {body}", 24, ImGuiKit.Cream, TextAnchor.MiddleLeft, false, false, true);
        }

        private void DrawConfirm(UiThemeSO theme)
        {
            var rect = new Rect(ImGuiKit.RefWidth * 0.5f - 170f, SlotY + SlotH + 168f, 340f, 104f);
            bool enabled = selected >= 0 && picked < 0;
            string label = picked >= 0 ? "ĐÃ NHẬN!" : "NHẬN";
            bool clicked = theme != null
                ? ImGuiKit.Button(rect, label, theme.ButtonGreen, theme.ButtonGreenPressed, 38, Color.white, enabled, theme.ButtonDisabled)
                : GUI.Button(rect, label) && enabled;
            if (clicked)
            {
                picked = selected;
            }
        }
    }
}
