using UnityEngine;

namespace GoblinRevenge.UI
{
    /// <summary>
    /// Bộ texture dùng chung cho UI (màn hình bắt đầu, Hướng dẫn, HUD bàn cờ, Túi đồ, Menu thưởng).
    /// Tạo/cập nhật tự động bằng menu "Goblin Revenge/UI/Setup Start Menu + Board UI".
    /// </summary>
    [CreateAssetMenu(fileName = "SO_UiTheme", menuName = "Goblin Revenge/UI/Ui Theme")]
    public class UiThemeSO : ScriptableObject
    {
        [Header("Màn hình bắt đầu")]
        public Texture2D StartBackground;
        public Texture2D StartTitleLogo;

        [Header("Panel")]
        public Texture2D PanelDark;
        public Texture2D PanelWood;
        [Tooltip("Viền 9-slice (pixel trên texture gốc 512px) của PanelDark/PanelWood.")]
        public int PanelBorder = 60;
        public Texture2D RewardSlot;
        public Texture2D RewardSlotSelected;
        public Texture2D BannerRed;
        public Texture2D BannerBlue;
        public Texture2D BannerPurple;

        [Header("Nút")]
        public Texture2D ButtonGold;
        public Texture2D ButtonGoldPressed;
        public Texture2D ButtonGreen;
        public Texture2D ButtonGreenPressed;
        public Texture2D ButtonRed;
        public Texture2D ButtonRedPressed;
        public Texture2D ButtonBlue;
        public Texture2D ButtonBluePressed;
        public Texture2D ButtonDisabled;
        public Texture2D RoundClose;
        public Texture2D RoundPause;

        [Header("HUD")]
        public Texture2D HpBarFrame;
        public Texture2D HpBarFill;
        public Texture2D HpBarFillDamage;
        public Texture2D GoldPlate;
        public Texture2D[] StoneLevelBadges = new Texture2D[3];

        [Header("Icon")]
        public Texture2D IconBag;
        public Texture2D IconCoin;
        public Texture2D IconHeart;
        public Texture2D CardBack;
        [Tooltip("Bóng mờ cho ô trang bị trống, theo thứ tự Mũ / Giáp / Găng.")]
        public Texture2D[] EquipSlotIcons = new Texture2D[3];

        [Header("Âm thanh")]
        [Tooltip("Thư viện SFX (tự tạo bằng menu Goblin Revenge/Audio/Refresh SFX Library).")]
        public GoblinRevenge.Data.SfxLibrarySO SfxLibrary;
        [Tooltip("Nhạc nền khi ở màn hình chính (Assets/_Project/Audio/Music/MainMenuTheme.mp3).")]
        public AudioClip MainMenuMusic;
        [Tooltip("Nhạc nền khi ở Bàn cờ (Assets/_Project/Audio/Music/BoardTheme.mp3).")]
        public AudioClip BoardMusic;
        [Tooltip("Nhạc nền khi vào phòng Quái, Thử thách và Boss (Assets/_Project/Audio/Music/CombatTheme.mp3).")]
        public AudioClip CombatMusic;

        [Header("Hướng dẫn (màn hình bắt đầu)")]
        [Tooltip("Các loại ô bàn cờ hiển thị trong bảng Hướng dẫn (ảnh + số liệu đọc từ asset).")]
        public GoblinRevenge.Data.BoardTileDataSO[] TutorialTiles;
        [Tooltip("Ảnh Hiệp sĩ Goblin ở trang Câu chuyện (khung player_idle_0 trong Art/Characters/Player/player_idle.png).")]
        public Sprite TutorialHero;
        [Tooltip("Ảnh xúc xắc ở trang Bàn cờ (Art/Board/Dice/d4_result_4.png).")]
        public Texture2D TutorialDice;
        [Tooltip("Icon vương miện cạnh ô Boss (Art/UI/Icons/icon_crown.png).")]
        public Texture2D TutorialCrown;

        public Texture2D GetEquipSlotIcon(int index)
        {
            return EquipSlotIcons != null && index >= 0 && index < EquipSlotIcons.Length ? EquipSlotIcons[index] : null;
        }

        public Texture2D GetStoneBadge(int level)
        {
            if (StoneLevelBadges == null || StoneLevelBadges.Length == 0 || level <= 0)
            {
                return null;
            }

            return StoneLevelBadges[Mathf.Clamp(level, 1, StoneLevelBadges.Length) - 1];
        }
    }
}
