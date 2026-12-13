using System.Collections.Generic;
using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.Core
{
    public static class SfxId
    {
        public const string UiClick = "ui_click";
        public const string GameStart = "game_start";
        public const string UiOpen = "ui_open";
        public const string UiDeny = "ui_deny";
        public const string RewardPick = "reward_pick";
        public const string Coin = "coin";
        public const string ShopBuy = "shop_buy";
        public const string ShopReroll = "shop_reroll";
        public const string Heal = "heal";
        public const string Penalty = "penalty";
        public const string EventOpen = "event_open";
        public const string Victory = "victory";
        public const string Defeat = "defeat";

        public const string DiceRoll = "dice_roll";
        public const string DiceLand = "dice_land";
        public const string PawnHop = "pawn_hop";
        public const string TileRemove = "tile_remove";
        public const string CardUse = "card_use";
        public const string CardShuffle = "card_shuffle";
        public const string TileChange = "tile_change";

        public const string SwingLight = "swing_light";
        public const string SwingHeavy = "swing_heavy";
        public const string HitLight = "hit_light";
        public const string HitHeavy = "hit_heavy";
        public const string PlayerHurt = "player_hurt";
        public const string Dash = "dash";
        public const string GuardBlock = "guard_block";
        public const string GuardBreak = "guard_break";
        public const string EnemyDie = "enemy_die";
        public const string Explosion = "explosion";
        public const string ArrowShoot = "arrow_shoot";
        public const string Fireball = "fireball";
        public const string Slam = "slam";
        public const string EquipPickup = "equip_pickup";

        public const string BossRoar = "boss_roar";
        public const string FlameWave = "flame_wave";
        public const string Leap = "leap";
        public const string Warning = "warning";
    }

    public static class Sfx
    {
        private const int PoolSize = 14;

        private static readonly HashSet<string> Missing = new HashSet<string>();
        private static readonly Dictionary<string, float> LastPlayed = new Dictionary<string, float>();
        private static AudioSource[] pool;
        private static int nextSource;
        private static SfxLibrarySO library;
        private static bool warnedNoLibrary;

        public static SfxLibrarySO Library
        {
            get => library;
            set
            {
                if (library == value)
                {
                    return;
                }

                library = value;
                Missing.Clear();
            }
        }

        public static float Volume { get; set; } = 0.8f;

        public static bool Muted { get; set; }

        public static void Play(string id, float volume = 1f, float pitchJitter = 0.05f, float minInterval = 0.03f)
        {
            if (Muted || string.IsNullOrEmpty(id) || !Application.isPlaying)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (LastPlayed.TryGetValue(id, out float last) && now - last < minInterval)
            {
                return;
            }

            AudioClip clip = Load(id);
            if (clip == null)
            {
                return;
            }

            AudioSource source = NextSource();
            if (source == null)
            {
                return;
            }

            LastPlayed[id] = now;
            source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            source.PlayOneShot(clip, Mathf.Clamp01(volume) * Volume);
        }

        private static AudioClip Load(string id)
        {
            if (library == null)
            {
                if (!warnedNoLibrary)
                {
                    warnedNoLibrary = true;
                    Debug.LogWarning("[Sfx] Chưa có SO_SfxLibrary (SO_UiTheme.SfxLibrary trống?) → không phát âm thanh. " +
                                     "Chạy menu Goblin Revenge/Audio/Refresh SFX Library.");
                }

                return null;
            }

            if (library.TryGet(id, out AudioClip clip))
            {
                return clip;
            }

            if (Missing.Add(id))
            {
                Debug.LogWarning($"[Sfx] SO_SfxLibrary chưa có clip '{id}' (Assets/_Project/Audio/SFX/{id}.wav).");
            }

            return null;
        }

        private static AudioSource NextSource()
        {
            if (pool == null || pool[0] == null)
            {
                var go = new GameObject("[Sfx]");
                Object.DontDestroyOnLoad(go);
                pool = new AudioSource[PoolSize];
                for (int i = 0; i < PoolSize; i++)
                {
                    AudioSource source = go.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.spatialBlend = 0f;
                    source.ignoreListenerPause = true;
                    pool[i] = source;
                }

                nextSource = 0;
            }

            AudioSource result = pool[nextSource];
            nextSource = (nextSource + 1) % PoolSize;
            return result;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Missing.Clear();
            LastPlayed.Clear();
            pool = null;
            nextSource = 0;
            library = null;
            warnedNoLibrary = false;
        }
    }
}
