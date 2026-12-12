using System;
using System.Collections.Generic;
using System.Globalization;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoblinRevenge.UI
{
    /// <summary>
    /// Bảng "HƯỚNG DẪN" mở từ màn hình bắt đầu (IMGUI, khung tham chiếu 1920x1080 giống các menu khác).
    /// 6 mục: Câu chuyện · Phím bấm · Bàn cờ · Các ô & phòng · Stone · Card.
    /// Số liệu (vàng, máu, % Stone, mô tả Card...) đọc thẳng từ ScriptableObject nên tự đúng khi cân bằng lại:
    /// - Stone/Card lấy từ RewardPool của GameUi (GameUI có sẵn trong scene StartMenu).
    /// - Loại ô + ảnh minh hoạ lấy từ UiThemeSO (TutorialTiles, TutorialHero, TutorialDice, TutorialCrown).
    ///   Thiếu ảnh/dữ liệu thì bảng vẫn hiện chữ, chỉ bỏ hình.
    /// Phím: ← → (A/D) đổi trang, 1–6 chọn mục, ENTER sang trang tiếp, ESC đóng.
    /// </summary>
    public class TutorialPanel
    {
        private static readonly string[] TabTitles = { "CÂU CHUYỆN", "PHÍM BẤM", "BÀN CỜ", "Ô & PHÒNG", "STONE", "CARD" };
        private static readonly Key[] TabKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6 };

        // Khung (toạ độ 1920x1080).
        private static readonly Rect PanelRect = new Rect(140f, 92f, 1640f, 924f);
        private static readonly Rect ContentRect = new Rect(220f, 258f, 1480f, 590f);
        private const float TabY = 180f;
        private const float TabWidth = 225f;
        private const float TabHeight = 66f;
        private const float TabGap = 12f;
        private const float NavY = 862f;

        private const string ColGold = "#FFD35A";
        private const string ColRed = "#FF8A7A";
        private const string ColBlue = "#8FD3FF";
        private const string ColGreen = "#9BF08F";

        private static readonly Color Muted = new Color(1f, 0.95f, 0.82f, 0.6f);
        private static readonly Color StatColor = new Color(0.68f, 0.95f, 0.62f, 1f);

        private readonly GUIContent content = new GUIContent();
        private GUIStyle bodyStyle;
        private float openedAt;

        public bool IsOpen { get; private set; }
        public int Page { get; private set; }
        public static int PageCount => TabTitles.Length;

        // ---------------------------------------------------------------- Mở / đóng

        public void Open(int page = 0)
        {
            IsOpen = true;
            Page = Mathf.Clamp(page, 0, PageCount - 1);
            openedAt = Time.unscaledTime;
            Sfx.Play(SfxId.UiOpen, 0.8f);
        }

        public void Close()
        {
            IsOpen = false;
        }

        private void GoTo(int page)
        {
            page = Mathf.Clamp(page, 0, PageCount - 1);
            if (page != Page)
            {
                Page = page;
                Sfx.Play(SfxId.UiClick, 0.6f);
            }
        }

        /// <summary>Xử lý phím khi bảng đang mở (gọi trong Update). Bảng mở thì nuốt hết phím của màn hình bắt đầu.</summary>
        public void HandleKeyboard(Keyboard keyboard)
        {
            if (!IsOpen || keyboard == null)
            {
                return;
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                Sfx.Play(SfxId.UiClick, 0.8f);
                Close();
                return;
            }

            if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
            {
                GoTo(Page - 1);
            }
            else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
            {
                GoTo(Page + 1);
            }
            else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            {
                if (Page >= PageCount - 1)
                {
                    Sfx.Play(SfxId.UiClick, 0.8f);
                    Close();
                }
                else
                {
                    GoTo(Page + 1);
                }
            }

            for (int i = 0; i < TabKeys.Length; i++)
            {
                if (keyboard[TabKeys[i]].wasPressedThisFrame)
                {
                    GoTo(i);
                }
            }
        }

        // ---------------------------------------------------------------- Vẽ

        /// <summary>Gọi trong OnGUI, khi CHƯA push matrix (tự phủ tối màn hình rồi căn khung 1920x1080).</summary>
        public void Draw(UiThemeSO theme)
        {
            if (!IsOpen)
            {
                return;
            }

            EnsureStyles();
            float t = Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.15f);
            ImGuiKit.DimScreen(0.72f * t);

            Matrix4x4 previous = ImGuiKit.PushCentered();

            // Khung gỗ + banner tiêu đề.
            if (theme != null && theme.PanelWood != null)
            {
                ImGuiKit.Panel(PanelRect, theme.PanelWood, theme.PanelBorder, 56f);
            }
            else
            {
                GUI.Box(PanelRect, GUIContent.none);
            }

            var banner = new Rect(PanelRect.center.x - 300f, PanelRect.y - 62f, 600f, 128f);
            if (theme != null && theme.BannerRed != null)
            {
                ImGuiKit.Tex(banner, theme.BannerRed);
            }

            ImGuiKit.OutlinedText(new Rect(banner.x, banner.y + 8f, banner.width, banner.height * 0.6f), "HƯỚNG DẪN", 44,
                ImGuiKit.Cream, 3f);

            // Nút đóng góc phải trên.
            var closeRect = new Rect(PanelRect.xMax - 108f, PanelRect.y + 22f, 78f, 78f);
            bool closeClicked = theme != null && theme.RoundClose != null
                ? ImGuiKit.IconButton(closeRect, theme.RoundClose)
                : GUI.Button(closeRect, "X");

            DrawTabs(theme);

            // Nền tối cho phần nội dung để chữ sáng dễ đọc.
            if (theme != null && theme.PanelDark != null)
            {
                ImGuiKit.Panel(ContentRect, theme.PanelDark, theme.PanelBorder, 36f);
            }
            else
            {
                ImGuiKit.Tint(ContentRect, Texture2D.whiteTexture, new Color(0.08f, 0.05f, 0.1f, 0.92f));
            }

            switch (Page)
            {
                case 0: DrawStory(theme); break;
                case 1: DrawControls(theme); break;
                case 2: DrawBoard(theme); break;
                case 3: DrawTiles(theme); break;
                case 4: DrawStones(theme); break;
                default: DrawCards(theme); break;
            }

            DrawNavigation(theme);

            ImGuiKit.PopMatrix(previous);
            ImGuiKit.BlockInput(new Rect(0f, 0f, Screen.width, Screen.height));

            if (closeClicked)
            {
                Close();
            }
        }

        private void DrawTabs(UiThemeSO theme)
        {
            float totalWidth = PageCount * TabWidth + (PageCount - 1) * TabGap;
            float x = PanelRect.center.x - totalWidth * 0.5f;
            for (int i = 0; i < PageCount; i++)
            {
                var rect = new Rect(x + i * (TabWidth + TabGap), TabY, TabWidth, TabHeight);
                bool selected = i == Page;
                string label = $"{i + 1}. {TabTitles[i]}";
                bool clicked;
                if (theme != null)
                {
                    clicked = selected
                        ? ImGuiKit.Button(rect, label, theme.ButtonGold, theme.ButtonGoldPressed, 21, ImGuiKit.DarkBrown)
                        : ImGuiKit.Button(rect, label, theme.ButtonBlue, theme.ButtonBluePressed, 21, Color.white);
                }
                else
                {
                    clicked = GUI.Button(rect, label);
                }

                if (clicked)
                {
                    GoTo(i);
                }
            }
        }

        private void DrawNavigation(UiThemeSO theme)
        {
            const float w = 250f;
            const float h = 82f;
            var prevRect = new Rect(ContentRect.x, NavY, w, h);
            var nextRect = new Rect(ContentRect.xMax - w, NavY, w, h);
            bool last = Page >= PageCount - 1;

            bool prevClicked = theme != null
                ? ImGuiKit.Button(prevRect, "‹ TRƯỚC", theme.ButtonBlue, theme.ButtonBluePressed, 30, Color.white, Page > 0,
                    theme.ButtonDisabled)
                : GUI.Button(prevRect, "‹ TRƯỚC") && Page > 0;

            bool nextClicked;
            if (theme != null)
            {
                nextClicked = last
                    ? ImGuiKit.Button(nextRect, "ĐÃ HIỂU!", theme.ButtonGreen, theme.ButtonGreenPressed, 30, Color.white)
                    : ImGuiKit.Button(nextRect, "TIẾP ›", theme.ButtonGold, theme.ButtonGoldPressed, 30, ImGuiKit.DarkBrown);
            }
            else
            {
                nextClicked = GUI.Button(nextRect, last ? "ĐÃ HIỂU!" : "TIẾP ›");
            }

            ImGuiKit.Text(new Rect(prevRect.xMax, NavY + 4f, nextRect.x - prevRect.xMax, 40f),
                $"Trang {Page + 1} / {PageCount}", 24, ImGuiKit.DarkBrown, TextAnchor.MiddleCenter, true, false);
            ImGuiKit.Text(new Rect(prevRect.xMax, NavY + 42f, nextRect.x - prevRect.xMax, 34f),
                "← → đổi trang   ·   1–6 chọn mục   ·   ESC đóng", 19, new Color(0.23f, 0.14f, 0.08f, 0.8f),
                TextAnchor.MiddleCenter, false, false);

            if (prevClicked && Page > 0)
            {
                GoTo(Page - 1);
            }
            else if (nextClicked)
            {
                if (last)
                {
                    Close();
                }
                else
                {
                    GoTo(Page + 1);
                }
            }
        }

        // ---------------------------------------------------------------- Trang 1: Câu chuyện

        private void DrawStory(UiThemeSO theme)
        {
            float left = ContentRect.x + 40f;
            float top = ContentRect.y + 30f;

            // Minh hoạ nhân vật bên trái.
            var heroBox = new Rect(left, top, 320f, 520f);
            ImGuiKit.Tint(heroBox, Texture2D.whiteTexture, new Color(1f, 1f, 1f, 0.05f));
            if (theme != null && theme.TutorialHero != null)
            {
                DrawSpriteFrame(new Rect(heroBox.x + 30f, heroBox.y + 20f, heroBox.width - 60f, 330f), theme.TutorialHero);
            }

            ImGuiKit.Text(new Rect(heroBox.x, heroBox.y + 365f, heroBox.width, 44f), "HIỆP SĨ GOBLIN", 32, ImGuiKit.Gold);
            ImGuiKit.Text(new Rect(heroBox.x, heroBox.y + 410f, heroBox.width, 32f), "– chính là bạn –", 23, ImGuiKit.Cream,
                TextAnchor.MiddleCenter, false);
            ImGuiKit.Text(new Rect(heroBox.x + 20f, heroBox.y + 450f, heroBox.width - 40f, 60f),
                "Kẻ sống sót cuối cùng của làng Goblin", 19, Muted, TextAnchor.MiddleCenter, false, false, true);

            // Cốt truyện.
            float textX = heroBox.xMax + 45f;
            float textW = ContentRect.xMax - 40f - textX;
            string story =
                "Đêm ấy, <b>Nhà vua</b> loài người dẫn đoàn quân hoàng gia tràn vào khu rừng của tộc Goblin. " +
                "Ngôi làng bị thiêu rụi, đồng bào bạn kẻ bị bắt đi, người ngã xuống dưới lưỡi kiếm.\n\n" +
                "Bạn là <b>Hiệp sĩ Goblin</b> – người duy nhất còn đứng dậy được sau đống tro tàn. " +
                "Nắm chặt thanh kiếm cũ, bạn lên đường tiến về lâu đài để đòi lại món nợ máu. " +
                "Chắn giữa bạn và ngai vàng là cả một đạo quân: lính kiếm, cung thủ nỏ, lính giáp nặng, " +
                "gã hề ôm bom và Hiệp sĩ Rồng phun lửa.";
            float y = top + Body(new Rect(textX, top, textW, 0f), story, 25, ImGuiKit.Cream);

            // Hộp mục tiêu.
            var goal = new Rect(textX, Mathf.Max(y + 26f, top + 330f), textW, 190f);
            ImGuiKit.Tint(goal, Texture2D.whiteTexture, new Color(1f, 0.83f, 0.35f, 0.08f));
            ImGuiKit.Text(new Rect(goal.x + 24f, goal.y + 10f, 300f, 40f), "MỤC TIÊU", 30, ImGuiKit.Gold, TextAnchor.MiddleLeft);

            float iconY = goal.y + 62f;
            DrawTileIcon(theme, BoardTileType.Start, new Rect(goal.x + 24f, iconY, 86f, 86f), "Ô 1");
            ImGuiKit.Text(new Rect(goal.x + 112f, iconY, 84f, 86f), "→", 40, ImGuiKit.Gold);
            DrawTileIcon(theme, BoardTileType.Boss, new Rect(goal.x + 198f, iconY, 86f, 86f), "Ô 31");
            if (theme != null && theme.TutorialCrown != null)
            {
                ImGuiKit.Tex(new Rect(goal.x + 252f, iconY - 26f, 48f, 48f), theme.TutorialCrown);
            }

            float goalTextX = goal.x + 330f;
            Body(new Rect(goalTextX, goal.y + 58f, goal.xMax - 24f - goalTextX, 0f),
                "Đi hết <b>31 ô</b> bàn cờ từ ô Start tới ô Boss và hạ <b>Nhà vua</b> để trả thù cho cả làng.\n" +
                $"<color={ColRed}>Hết máu ở bất kỳ đâu (kể cả trong phòng đánh nhau) là thua cả run – phải chơi lại từ đầu.</color>",
                22, ImGuiKit.Cream);
        }

        // ---------------------------------------------------------------- Trang 2: Phím bấm

        private struct KeyRow
        {
            public string[] Keys;
            public string Text;

            public KeyRow(string text, params string[] keys)
            {
                Text = text;
                Keys = keys;
            }
        }

        private static readonly KeyRow[] BoardKeys =
        {
            new KeyRow("Tung xúc xắc d4 (hoặc click vào xúc xắc)", "SPACE"),
            new KeyRow("Dùng Card – tối đa 1 lá mỗi lượt", "C"),
            new KeyRow("Mở / đóng Túi đồ (Stone, Card, trang bị)", "I", "Tab"),
            new KeyRow("Rê lên ô để xem thông tin · click chọn ô khi dùng Card", "Chuột"),
            new KeyRow("Chọn phần thưởng / món hàng, ENTER để xác nhận", "1–6", "ENTER"),
            new KeyRow("Đổi món trong Shop (reroll)", "R"),
            new KeyRow("Đóng menu / hủy chọn ô", "ESC", "Chuột phải"),
        };

        private static readonly KeyRow[] CombatKeys =
        {
            new KeyRow("Di chuyển", "WASD", "↑←↓→"),
            new KeyRow("Giữ để chạy nhanh", "Ctrl"),
            new KeyRow("Lướt (Dash) – né đòn, xuyên qua quái, tối đa 2 lần liên tiếp", "Shift"),
            new KeyRow("Đánh thường – combo 4 đòn", "J", "Chuột trái"),
            new KeyRow("Đánh mạnh – combo 2 đòn, phá thế đỡ (Guard) của địch", "K", "Chuột phải"),
            new KeyRow("Tạm dừng trận đấu", "ESC", "P"),
        };

        private void DrawControls(UiThemeSO theme)
        {
            float colW = (ContentRect.width - 120f) * 0.5f;
            float leftX = ContentRect.x + 40f;
            float rightX = leftX + colW + 40f;
            float top = ContentRect.y + 26f;

            DrawKeyColumn(theme, leftX, top, colW, "TRÊN BÀN CỜ", BoardKeys);
            DrawKeyColumn(theme, rightX, top, colW, "TRONG PHÒNG CHIẾN ĐẤU", CombatKeys);

            // Đường kẻ giữa 2 cột.
            ImGuiKit.Tint(new Rect(rightX - 22f, top + 6f, 2f, ContentRect.height - 60f), Texture2D.whiteTexture,
                new Color(1f, 0.95f, 0.82f, 0.18f));
        }

        private void DrawKeyColumn(UiThemeSO theme, float x, float y, float width, string title, KeyRow[] rows)
        {
            ImGuiKit.Text(new Rect(x, y, width, 44f), title, 30, ImGuiKit.Gold, TextAnchor.MiddleLeft);
            y += 62f;

            const float rowH = 68f;
            const float keyArea = 250f;
            for (int i = 0; i < rows.Length; i++)
            {
                float kx = x;
                for (int k = 0; k < rows[i].Keys.Length; k++)
                {
                    kx += KeyCap(theme, kx, y + 8f, rows[i].Keys[k]) + 8f;
                }

                var textRect = new Rect(x + keyArea, y, width - keyArea, rowH - 6f);
                float h = Measure(rows[i].Text, 22, textRect.width);
                Body(new Rect(textRect.x, textRect.y + Mathf.Max(0f, (textRect.height - h) * 0.5f), textRect.width, 0f),
                    rows[i].Text, 22, ImGuiKit.Cream);
                y += rowH;
            }
        }

        /// <summary>Vẽ 1 phím (nền gỗ, chữ nâu). Trả về bề rộng.</summary>
        private float KeyCap(UiThemeSO theme, float x, float y, string label)
        {
            bodyStyle.fontSize = 20;
            bodyStyle.fontStyle = FontStyle.Bold;
            content.text = label;
            float w = Mathf.Max(58f, bodyStyle.CalcSize(content).x + 30f);
            bodyStyle.fontStyle = FontStyle.Normal;

            var rect = new Rect(x, y, w, 48f);
            if (theme != null && theme.PanelWood != null)
            {
                ImGuiKit.Panel(rect, theme.PanelWood, theme.PanelBorder, 14f);
            }
            else
            {
                ImGuiKit.Tint(rect, Texture2D.whiteTexture, ImGuiKit.Cream);
            }

            ImGuiKit.Text(new Rect(rect.x, rect.y - 1f, rect.width, rect.height), label, 20, ImGuiKit.DarkBrown,
                TextAnchor.MiddleCenter, true, false);
            return w;
        }

        // ---------------------------------------------------------------- Trang 3: Bàn cờ

        private void DrawBoard(UiThemeSO theme)
        {
            float left = ContentRect.x + 40f;
            float top = ContentRect.y + 28f;
            float textW = 1000f;

            string[] bullets =
            {
                "Bàn cờ có <b>31 ô</b> chia thành <b>3 hàng</b>. Mỗi run các ô được xếp ngẫu nhiên; riêng Ô <b>1</b> (Start), " +
                "Ô <b>11</b>, <b>21</b> (Heal + Shop) và Ô <b>31</b> (Boss) luôn cố định.",
                "Mỗi lượt nhấn <b>SPACE</b> (hoặc click xúc xắc) để tung <b>d4</b>: quân cờ tự đi 1–4 bước và kích hoạt ô nơi nó dừng lại.",
                "Ô đã đi qua sẽ <b>bị xóa</b> khỏi bàn cờ – không thể quay lại, hãy tính trước đường đi.",
                "Ô <b>11</b> và <b>21</b> là trạm dừng bắt buộc: đi ngang qua cũng phải dừng để hồi máu + mua đồ, sau đó đi tiếp số bước còn lại.",
                "Trước khi tung có thể dùng <b>1 Card</b> (phím C). Khi Card cần chọn ô: click vào ô " +
                $"<color={ColGreen}>sáng xanh</color>, chuột phải hoặc ESC để hủy.",
                "Rê chuột lên một ô để xem ô đó làm gì. Nhấn <b>I</b> để mở Túi đồ xem Stone, Card và trang bị đang có.",
                $"<color={ColRed}>Bước vào ô Boss sẽ mất toàn bộ Card chưa dùng – nhớ dùng hết trước khi tới đích!</color>",
            };
            Bullets(left, top, textW, bullets, 23, 12f);

            // Minh hoạ bên phải.
            float boxX = left + textW + 50f;
            float boxW = ContentRect.xMax - 40f - boxX;
            if (theme != null && theme.TutorialDice != null)
            {
                ImGuiKit.Tex(new Rect(boxX + boxW * 0.5f - 75f, top + 6f, 150f, 150f), theme.TutorialDice);
            }

            ImGuiKit.Text(new Rect(boxX, top + 162f, boxW, 34f), "Xúc xắc d4 · 1–4 bước", 22, ImGuiKit.Gold);

            DrawTileIcon(theme, BoardTileType.HealAndShop, new Rect(boxX + boxW * 0.5f - 64f, top + 236f, 128f, 128f), null);
            ImGuiKit.Text(new Rect(boxX, top + 372f, boxW, 34f), "Ô 11 & 21 · trạm dừng", 22, ImGuiKit.Gold);
            ImGuiKit.Text(new Rect(boxX, top + 406f, boxW, 30f), "hồi máu + Shop", 20, Muted, TextAnchor.MiddleCenter, false);
        }

        // ---------------------------------------------------------------- Trang 4: Các ô & phòng

        private static readonly BoardTileType[] TileOrder =
        {
            BoardTileType.Start, BoardTileType.AddGold,
            BoardTileType.AddStoneOrCard, BoardTileType.MinusHP,
            BoardTileType.MinusStoneOrCard, BoardTileType.HealAndShop,
            BoardTileType.MonsterRoom, BoardTileType.ChallengeRoom,
            BoardTileType.EventRoom, BoardTileType.Boss,
        };

        private void DrawTiles(UiThemeSO theme)
        {
            const float cellH = 110f;
            float colW = (ContentRect.width - 100f) * 0.5f;
            float top = ContentRect.y + 20f;

            for (int i = 0; i < TileOrder.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float x = ContentRect.x + 35f + col * (colW + 30f);
                float y = top + row * cellH;
                BoardTileType type = TileOrder[i];
                BoardTileDataSO tile = FindTile(theme, type);

                if (row % 2 == 0)
                {
                    ImGuiKit.Tint(new Rect(x - 10f, y - 2f, colW + 20f, cellH - 4f), Texture2D.whiteTexture,
                        new Color(1f, 1f, 1f, 0.04f));
                }

                DrawTileIcon(theme, type, new Rect(x, y + 8f, 88f, 88f), null);

                string name = tile != null && !string.IsNullOrEmpty(tile.DisplayName) ? tile.DisplayName : FallbackTileName(type);
                float textX = x + 104f;
                float textW = colW - 104f;
                ImGuiKit.Text(new Rect(textX, y + 4f, textW, 30f), name, 24, ImGuiKit.Gold, TextAnchor.MiddleLeft);
                Body(new Rect(textX, y + 36f, textW, 0f), DescribeTile(type, tile), 18, ImGuiKit.Cream);
            }
        }

        private static string DescribeTile(BoardTileType type, BoardTileDataSO tile)
        {
            switch (type)
            {
                case BoardTileType.Start:
                    return "Điểm xuất phát (Ô 1). Mỗi run bắt đầu tay trắng tại đây.";
                case BoardTileType.AddGold:
                    return $"Nhận ngay <b>+{(tile != null ? tile.GoldReward : 5)} vàng</b>.";
                case BoardTileType.AddStoneOrCard:
                    return "Chọn 1 phần thưởng: một <b>Stone</b> hoặc một <b>Card</b>.";
                case BoardTileType.MinusHP:
                {
                    int dmg = tile != null ? tile.HpPenalty : 15;
                    int floor = tile != null ? Mathf.Max(1, tile.MinHpAfterPenalty) : 1;
                    return $"Mất <b>{dmg} HP</b>. Không gây chết – còn tối thiểu {floor} HP.";
                }
                case BoardTileType.MinusStoneOrCard:
                    return "Phải bỏ 1 món: mất 1 lá Card hoặc 1 Stone bị <b>giảm 1 cấp</b>.";
                case BoardTileType.HealAndShop:
                {
                    if (tile == null)
                    {
                        return "Hồi máu và mở Shop mua Stone/Card.";
                    }

                    string reroll = tile.FirstRerollFree
                        ? $"lần đầu miễn phí, sau đó {tile.RerollCost} vàng"
                        : $"{tile.RerollCost} vàng/lần";
                    return $"Hồi <b>{Mathf.RoundToInt(tile.HealMaxHpPercent * 100f)}% Max HP</b> + Shop {tile.ShopItemCount} món, " +
                           $"{tile.ShopItemPrice} vàng/món. Đổi món: {reroll}.";
                }
                case BoardTileType.MonsterRoom:
                    return $"Đánh hết các đợt quái. Thắng: <b>+{(tile != null ? tile.GoldReward : 10)} vàng</b> " +
                           "+ chọn 1 Stone/Card. Quái có thể rơi trang bị (Mũ, Giáp, Găng).";
                case BoardTileType.ChallengeRoom:
                    return "Luật <b>No Damage</b> (không được trúng đòn) hoặc <b>Timer</b> (hạ hết quái kịp giờ). " +
                           $"Thắng: +{(tile != null ? tile.GoldReward : 30)} vàng + chọn 1 món; thua: không có thưởng.";
                case BoardTileType.EventRoom:
                    return "Gặp <b>Thương nhân máu</b> (đổi máu lấy vật phẩm) hoặc <b>Bàn thờ hiến tế</b> " +
                           "(đổi vật phẩm lấy máu). Có thể từ chối.";
                case BoardTileType.Boss:
                    return "Ô 31 – trận cuối với <b>Nhà vua</b> (2 pha). Hạ hắn để giành chiến thắng.";
                default:
                    return tile != null ? tile.Description : string.Empty;
            }
        }

        private static string FallbackTileName(BoardTileType type)
        {
            switch (type)
            {
                case BoardTileType.Start: return "Start";
                case BoardTileType.AddGold: return "+Vàng";
                case BoardTileType.AddStoneOrCard: return "+Stone/Card";
                case BoardTileType.MinusHP: return "-HP";
                case BoardTileType.MinusStoneOrCard: return "-Card/Stone";
                case BoardTileType.HealAndShop: return "Heal + Shop";
                case BoardTileType.MonsterRoom: return "Phòng quái";
                case BoardTileType.ChallengeRoom: return "Phòng thử thách";
                case BoardTileType.EventRoom: return "Phòng sự kiện";
                case BoardTileType.Boss: return "Boss";
                default: return type.ToString();
            }
        }

        // ---------------------------------------------------------------- Trang 5: Stone

        private void DrawStones(UiThemeSO theme)
        {
            float left = ContentRect.x + 40f;
            float top = ContentRect.y + 24f;
            float width = ContentRect.width - 80f;

            string[] bullets =
            {
                "Stone gắn <b>hiệu ứng nguyên tố</b> vào đòn đánh của bạn trong phòng chiến đấu. Có nhiều loại thì tất cả cùng hoạt động, độc lập với nhau.",
                "Nhặt Stone đã có → <b>lên cấp</b> (tối đa Lv3). Bị phạt mất Stone → <b>giảm 1 cấp</b> (Lv1 thì mất hẳn).",
                "Nhận Stone từ Menu thưởng sau mỗi phòng, ô +Stone/Card, Shop và Phòng sự kiện.",
            };
            float y = Bullets(left, top, width, bullets, 21, 6f) + 14f;

            StoneDataSO[] stones = GetPool()?.Stones;
            if (stones == null || stones.Length == 0)
            {
                ImGuiKit.Text(new Rect(left, y, width, 60f), "(Chưa có dữ liệu Stone – chạy Goblin Revenge/UI/Setup Start Menu + Board UI)",
                    20, Muted, TextAnchor.MiddleCenter, false);
                return;
            }

            int count = Mathf.Min(4, stones.Length);
            const float gap = 16f;
            float boxW = (width - gap * (count - 1)) / count;
            float boxH = Mathf.Min(ContentRect.yMax - 18f - y, 340f);
            for (int i = 0; i < count; i++)
            {
                StoneDataSO stone = stones[i];
                var box = new Rect(left + i * (boxW + gap), y, boxW, boxH);
                ImGuiKit.Tint(box, Texture2D.whiteTexture, new Color(1f, 1f, 1f, 0.06f));
                if (stone == null)
                {
                    continue;
                }

                // 3 cấp Lv1 → Lv3.
                const float icon = 78f;
                float iconsW = icon * 3f + 14f * 2f;
                float ix = box.center.x - iconsW * 0.5f;
                for (int lv = 1; lv <= StoneDataSO.MaxLevel; lv++)
                {
                    ImGuiKit.Stone(new Rect(ix + (lv - 1) * (icon + 14f), box.y + 12f, icon, icon), stone, lv, theme);
                }

                ImGuiKit.Text(new Rect(box.x, box.y + 98f, box.width, 36f), stone.DisplayName, 25, ImGuiKit.Gold);
                float descH = Body(new Rect(box.x + 16f, box.y + 136f, box.width - 32f, 0f), stone.Description, 18,
                    ImGuiKit.Cream, TextAnchor.UpperCenter);

                float statY = box.y + 136f + Mathf.Max(48f, descH) + 8f;
                ImGuiKit.Text(new Rect(box.x, statY, box.width, 24f), "Lv1 / Lv2 / Lv3", 16, Muted, TextAnchor.MiddleCenter, false);
                Body(new Rect(box.x + 12f, statY + 24f, box.width - 24f, 0f), DescribeStoneStats(stone), 18, StatColor,
                    TextAnchor.UpperCenter);
            }
        }

        private static string DescribeStoneStats(StoneDataSO stone)
        {
            string chance = Series(stone, s => s.TriggerChance * 100f, "%");
            switch (stone.Type)
            {
                case StoneType.Fire:
                    return $"Tỉ lệ kích hoạt: {chance}\nĐốt {Series(stone, s => s.DamagePerSecond, " HP/s")} " +
                           $"trong {Series(stone, s => s.Duration, "s")}";
                case StoneType.Ice:
                    return $"Làm chậm: {Series(stone, s => s.SlowPercent * 100f, "%")}\n" +
                           $"Trong {Series(stone, s => s.Duration, "s")}";
                case StoneType.Poison:
                    return $"Tỉ lệ kích hoạt: {chance}\n{Series(stone, s => s.DamagePerSecond, " HP/s")} × " +
                           $"{Series(stone, s => s.Duration, "s")}, cộng dồn {Series(stone, s => s.MaxStacks, " lớp")}";
                case StoneType.Lightning:
                    return $"Tỉ lệ kích hoạt: {chance}\nNảy sang {Series(stone, s => s.ChainTargets, " địch")}, " +
                           $"{Series(stone, s => s.ChainDamageMultiplier * 100f, "%")} sát thương";
                default:
                    return $"Tỉ lệ kích hoạt: {chance}";
            }
        }

        /// <summary>"20/30/40%" nếu khác nhau theo cấp, "40%" nếu giống nhau.</summary>
        private static string Series(StoneDataSO stone, Func<StoneLevelStats, float> pick, string suffix)
        {
            var values = new List<string>(StoneDataSO.MaxLevel);
            bool allSame = true;
            string first = null;
            for (int lv = 1; lv <= StoneDataSO.MaxLevel; lv++)
            {
                string v = FormatNumber(pick(stone.GetLevelStats(lv)));
                values.Add(v);
                if (first == null)
                {
                    first = v;
                }
                else if (v != first)
                {
                    allSame = false;
                }
            }

            return (allSame ? first : string.Join("/", values)) + suffix;
        }

        private static string FormatNumber(float value)
        {
            float rounded = Mathf.Round(value * 10f) / 10f;
            return Mathf.Approximately(rounded, Mathf.Round(rounded))
                ? Mathf.RoundToInt(rounded).ToString(CultureInfo.InvariantCulture)
                : rounded.ToString("0.#", CultureInfo.InvariantCulture);
        }

        // ---------------------------------------------------------------- Trang 6: Card

        private void DrawCards(UiThemeSO theme)
        {
            float left = ContentRect.x + 40f;
            float top = ContentRect.y + 22f;
            float width = ContentRect.width - 80f;

            string[] bullets =
            {
                "Card dùng trên bàn cờ, <b>trước khi tung xúc xắc</b> (phím C hoặc nút DÙNG CARD). Mỗi lượt tối đa <b>1 Card</b>.",
                $"<color={ColGold}><b>ĐÁP Ô</b></color>: đi thẳng tới ô đã chọn, lượt đó không tung xúc xắc.   " +
                $"<color={ColBlue}><b>BIẾN ĐỔI</b></color>: sửa các ô phía trước, sau đó vẫn tung xúc xắc như thường.",
                $"<color={ColRed}>Card chưa dùng sẽ mất hết khi bước vào ô Boss.</color>",
            };
            float y = Bullets(left, top, width, bullets, 21, 6f) + 12f;

            CardDataSO[] pool = GetPool()?.Cards;
            if (pool == null || pool.Length == 0)
            {
                ImGuiKit.Text(new Rect(left, y, width, 60f), "(Chưa có dữ liệu Card – chạy Goblin Revenge/UI/Setup Start Menu + Board UI)",
                    20, Muted, TextAnchor.MiddleCenter, false);
                return;
            }

            var cards = new List<CardDataSO>();
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null)
                {
                    cards.Add(pool[i]);
                }
            }

            // Nhóm Đáp ô trước, rồi theo tầm xa tăng dần.
            cards.Sort((a, b) =>
            {
                int byGroup = a.Group.CompareTo(b.Group);
                return byGroup != 0 ? byGroup : a.MaxStepRange.CompareTo(b.MaxStepRange);
            });

            const int columns = 2;
            int rows = Mathf.CeilToInt(Mathf.Min(cards.Count, 8) / (float)columns);
            float cellH = Mathf.Min(112f, (ContentRect.yMax - 14f - y) / Mathf.Max(1, rows));
            float colW = (width - 30f) / columns;
            for (int i = 0; i < cards.Count && i < 8; i++)
            {
                CardDataSO card = cards[i];
                float x = left + (i % columns) * (colW + 30f);
                float cy = y + (i / columns) * cellH;

                float thumbH = cellH - 12f;
                var thumb = new Rect(x, cy + 4f, thumbH * 0.75f, thumbH);
                if (card.CardSprite != null)
                {
                    ImGuiKit.DrawSprite(thumb, card.CardSprite);
                }
                else
                {
                    ImGuiKit.Tex(thumb, theme != null ? theme.CardBack : null);
                    ImGuiKit.DrawSprite(new Rect(thumb.x + 6f, thumb.y + thumb.height * 0.2f, thumb.width - 12f, thumb.height * 0.5f),
                        card.Artwork);
                }

                bool landing = card.Group == CardGroup.Landing;
                string tag = landing ? $"<color={ColGold}>ĐÁP Ô</color>" : $"<color={ColBlue}>BIẾN ĐỔI</color>";
                float textX = thumb.xMax + 16f;
                float textW = x + colW - textX;
                Body(new Rect(textX, cy + 2f, textW, 0f), $"<b><color={ColGold}>{card.DisplayName}</color></b>   <size=15>{tag}</size>",
                    22, ImGuiKit.Cream);
                Body(new Rect(textX, cy + 32f, textW, 0f), card.Description, 17, ImGuiKit.Cream);
            }
        }

        // ---------------------------------------------------------------- Helpers

        private static RewardPoolSO GetPool()
        {
            return GameUi.Instance != null ? GameUi.Instance.RewardPool : null;
        }

        private static BoardTileDataSO FindTile(UiThemeSO theme, BoardTileType type)
        {
            if (theme == null || theme.TutorialTiles == null)
            {
                return null;
            }

            for (int i = 0; i < theme.TutorialTiles.Length; i++)
            {
                BoardTileDataSO tile = theme.TutorialTiles[i];
                if (tile != null && tile.Type == type)
                {
                    return tile;
                }
            }

            return null;
        }

        private void DrawTileIcon(UiThemeSO theme, BoardTileType type, Rect rect, string caption)
        {
            BoardTileDataSO tile = FindTile(theme, type);
            if (tile != null && tile.TileSprite != null)
            {
                ImGuiKit.DrawSprite(rect, tile.TileSprite);
            }
            else
            {
                ImGuiKit.Tint(rect, Texture2D.whiteTexture, new Color(1f, 1f, 1f, 0.12f));
                ImGuiKit.Text(rect, FallbackTileName(type), 16, ImGuiKit.Cream, TextAnchor.MiddleCenter, true, true, true);
            }

            if (!string.IsNullOrEmpty(caption))
            {
                ImGuiKit.Text(new Rect(rect.x - 10f, rect.yMax + 2f, rect.width + 20f, 26f), caption, 19, ImGuiKit.Cream);
            }
        }

        /// <summary>Vẽ đúng 1 khung của sprite sheet (giữ tỉ lệ, căn giữa đáy) – ImGuiKit.DrawSprite vẽ cả texture.</summary>
        private static void DrawSpriteFrame(Rect area, Sprite sprite)
        {
            if (sprite == null || sprite.texture == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            Texture2D tex = sprite.texture;
            Rect r = sprite.textureRect;
            float scale = Mathf.Min(area.width / r.width, area.height / r.height);
            float w = r.width * scale;
            float h = r.height * scale;
            var dest = new Rect(area.center.x - w * 0.5f, area.yMax - h, w, h);
            var uv = new Rect(r.x / tex.width, r.y / tex.height, r.width / tex.width, r.height / tex.height);
            GUI.DrawTextureWithTexCoords(dest, tex, uv, true);
        }

        /// <summary>Danh sách gạch đầu dòng, tự xuống dòng. Trả về toạ độ y ngay dưới mục cuối.</summary>
        private float Bullets(float x, float y, float width, string[] items, int size, float gap)
        {
            for (int i = 0; i < items.Length; i++)
            {
                ImGuiKit.Text(new Rect(x, y - 1f, 26f, size * 1.3f), "•", size + 4, ImGuiKit.Gold, TextAnchor.MiddleLeft);
                y += Body(new Rect(x + 30f, y, width - 30f, 0f), items[i], size, ImGuiKit.Cream) + gap;
            }

            return y;
        }

        /// <summary>Đoạn chữ thường (rich text, tự xuống dòng) neo trên. Trả về chiều cao đã chiếm.</summary>
        private float Body(Rect rect, string text, int size, Color color, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0f;
            }

            float h = Measure(text, size, rect.width);
            if (Event.current.type == EventType.Repaint)
            {
                bodyStyle.fontSize = size;
                bodyStyle.alignment = anchor;
                bodyStyle.normal.textColor = color;
                content.text = text;
                bodyStyle.Draw(new Rect(rect.x, rect.y, rect.width, h), content, false, false, false, false);
            }

            return h;
        }

        private float Measure(string text, int size, float width)
        {
            EnsureStyles();
            bodyStyle.fontSize = size;
            content.text = text;
            return bodyStyle.CalcHeight(content, width);
        }

        private void EnsureStyles()
        {
            if (bodyStyle != null)
            {
                return;
            }

            bodyStyle = new GUIStyle(GUI.skin.label)
            {
                richText = true,
                wordWrap = true,
                clipping = TextClipping.Overflow,
                fontStyle = FontStyle.Normal,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
        }
    }
}
