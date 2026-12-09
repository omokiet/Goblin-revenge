using GoblinRevenge.Board;
using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.UI
{
    /// <summary>Thanh máu và bảng vàng của người chơi (đọc trực tiếp từ BoardRunState). Dùng cho HUD Bàn cờ và Túi đồ.</summary>
    public static class HudWidgets
    {
        // Vùng rãnh bên trong hp_bar_frame.png (520x84) và gold_plate.png (260x84), tính theo tỉ lệ ảnh.
        private static readonly Rect HpTrack = new Rect(0.158f, 0.25f, 0.806f, 0.49f);
        private static readonly Rect GoldText = new Rect(0.32f, 0.12f, 0.62f, 0.7f);

        /// <summary>Thanh máu người chơi theo trạng thái run (bàn cờ, túi đồ).</summary>
        public static void HpBar(Rect rect, UiThemeSO theme)
        {
            float hp = BoardRunState.HasPlayerState ? BoardRunState.PlayerCurrentHp : 0f;
            float maxHp = BoardRunState.HasPlayerState ? BoardRunState.PlayerMaxHp : 0f;
            HpBar(rect, theme, hp, maxHp);
        }

        /// <summary>
        /// Thanh máu với giá trị truyền vào. <paramref name="trailPercent"/> (0–1) vẽ phần máu vừa mất
        /// bằng hp_bar_fill_damage phía sau phần máu còn lại; để âm nếu không dùng.
        /// </summary>
        public static void HpBar(Rect rect, UiThemeSO theme, float hp, float maxHp, float trailPercent = -1f)
        {
            float pct = maxHp > 0f ? Mathf.Clamp01(hp / maxHp) : 0f;
            string label = maxHp > 0f ? $"{Mathf.CeilToInt(hp)} / {Mathf.CeilToInt(maxHp)}" : "- / -";

            if (theme == null || theme.HpBarFrame == null)
            {
                // Không có theme (vd. chạy thẳng scene phòng): vẽ thanh đơn giản.
                ImGuiKit.Tint(rect, Texture2D.whiteTexture, new Color(0.12f, 0.07f, 0.12f, 0.9f));
                var inner = new Rect(rect.x + 4f, rect.y + 4f, rect.width - 8f, rect.height - 8f);
                ImGuiKit.Tint(new Rect(inner.x, inner.y, inner.width * pct, inner.height), Texture2D.whiteTexture,
                    new Color(0.86f, 0.2f, 0.22f, 1f));
                ImGuiKit.Text(inner, $"HP {label}", Mathf.RoundToInt(rect.height * 0.42f), Color.white);
                return;
            }

            ImGuiKit.Tex(rect, theme.HpBarFrame, 1f, ScaleMode.StretchToFill);
            var track = new Rect(rect.x + rect.width * HpTrack.x, rect.y + rect.height * HpTrack.y,
                rect.width * HpTrack.width, rect.height * HpTrack.height);

            float trail = Mathf.Clamp01(trailPercent);
            if (trailPercent > pct && theme.HpBarFillDamage != null)
            {
                ImGuiKit.Tex(new Rect(track.x, track.y, track.width * trail, track.height), theme.HpBarFillDamage, 1f,
                    ScaleMode.StretchToFill);
            }

            if (pct > 0f)
            {
                var fill = new Rect(track.x, track.y, track.width * pct, track.height);
                ImGuiKit.Tex(fill, theme.HpBarFill, 1f, ScaleMode.StretchToFill);
            }

            ImGuiKit.Text(track, label, Mathf.RoundToInt(rect.height * 0.38f), Color.white);
        }

        public static void GoldPlate(Rect rect, UiThemeSO theme)
        {
            string label = BoardRunState.Gold.ToString();
            if (theme == null || theme.GoldPlate == null)
            {
                ImGuiKit.Text(rect, $"Vàng: {label}", Mathf.RoundToInt(rect.height * 0.45f), ImGuiKit.Gold, TextAnchor.MiddleLeft);
                return;
            }

            ImGuiKit.Tex(rect, theme.GoldPlate, 1f, ScaleMode.StretchToFill);
            var textRect = new Rect(rect.x + rect.width * GoldText.x, rect.y + rect.height * GoldText.y,
                rect.width * GoldText.width, rect.height * GoldText.height);
            ImGuiKit.Text(textRect, label, Mathf.RoundToInt(rect.height * 0.44f), ImGuiKit.Gold);
        }
    }

    /// <summary>Mô tả ngắn hiệu ứng Stone theo cấp (dùng trong Túi đồ và Menu thưởng).</summary>
    public static class StoneText
    {
        public static string Describe(StoneDataSO stone, int level)
        {
            if (stone == null)
            {
                return string.Empty;
            }

            StoneLevelStats s = stone.GetLevelStats(Mathf.Max(1, level));
            string detail;
            switch (stone.Type)
            {
                case StoneType.Fire:
                    detail = $"{Mathf.RoundToInt(s.TriggerChance * 100f)}% gây bỏng {s.DamagePerSecond} HP/giây trong {s.Duration:0.#}s.";
                    break;
                case StoneType.Ice:
                    detail = $"làm chậm {Mathf.RoundToInt(s.SlowPercent * 100f)}% di chuyển + tấn công trong {s.Duration:0.#}s.";
                    break;
                case StoneType.Poison:
                    detail = $"cộng dồn tối đa {s.MaxStacks} lớp độc, bỏ qua DEF.";
                    break;
                case StoneType.Lightning:
                    detail = $"nảy sang {s.ChainTargets} địch ({Mathf.RoundToInt(s.ChainDamageMultiplier * 100f)}% ST).";
                    break;
                default:
                    detail = string.Empty;
                    break;
            }

            // Số liệu theo cấp đã đủ ý; chỉ dùng Description của SO khi loại Stone chưa có mô tả riêng.
            return string.IsNullOrEmpty(detail) ? stone.Description : $"Khi đánh trúng: {detail}";
        }
    }
}
