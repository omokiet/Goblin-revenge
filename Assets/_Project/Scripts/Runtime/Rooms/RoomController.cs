using System.Collections;
using System.Collections.Generic;
using GoblinRevenge.Board;
using GoblinRevenge.Combat;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using GoblinRevenge.Enemies;
using GoblinRevenge.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.Rooms
{
    /// <summary>
    /// Theo dõi quái và Player trong scene phòng chiến đấu:
    /// - Khi toàn bộ quái bị hạ: lưu HP hiện tại, cộng vàng thưởng từ ô phòng, mở Menu thưởng (chọn 1/6: 3 Stone + 3 Card),
    ///   rồi xóa ô vừa vào và quay về bàn cờ. Phòng Boss không mở Menu thưởng.
    /// - Phòng Boss: hạ Boss King → màn CHIẾN THẮNG (chơi lại / về màn hình chính).
    /// - Khi Player chết: màn THẤT BẠI rồi bắt đầu run mới (hoặc về màn hình chính).
    /// </summary>
    public class RoomController : MonoBehaviour
    {
        [Header("Hoàn thành phòng")]
        [SerializeField] private float returnDelay = 1.0f;
        [SerializeField] private int fallbackGoldReward = 10;
        [Tooltip("Mở Menu thưởng 1/6 sau khi dọn sạch phòng (trừ phòng Boss).")]
        [SerializeField] private bool showRewardMenu = true;

        [Header("Phòng Boss")]
        [Tooltip("Chờ hoạt cảnh Boss gục ngã trước khi hiện màn chiến thắng.")]
        [SerializeField] private float bossVictoryDelay = 2.2f;

        [Header("Tạm thời: Tự hoàn thành sau N giây để test (chỉ khi phòng không có quái nào)")]
        [SerializeField] private bool enableAutoCompleteTimer;
        [SerializeField] private float autoCompleteDelay = 10f;

        [Header("Phòng Thử thách")]
        [SerializeField] private float challengeFailReturnDelay = 0.9f;

        private readonly List<MonoBehaviour> trackedEnemies = new List<MonoBehaviour>();
        private PlayerController player;
        private WaveSpawner waveSpawner;
        private bool hasInitialEnemies;
        private bool isFinishing;
        private bool isActiveSession;
        private float roomTimer;
        private float entryPlayerHp;

        public bool IsChallengeActive { get; private set; }
        public ChallengeMode ActiveChallengeMode { get; private set; }
        public float RemainingChallengeTime { get; private set; }
        public bool IsChallengeFailed { get; private set; }
        public bool IsRoomCompleted { get; private set; }
        public bool IsPlayerDefeated { get; private set; }
        public string ChallengeBannerOverride { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneLoadedHook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Không spawn RoomController khi đang quay về scene Bàn cờ (BoardController.Start mới reset IsInRoom).
            if (FindAnyObjectByType<BoardController>() != null)
            {
                return;
            }

            if (!BoardRunState.IsInRoom)
            {
                WaveSpawner debugSpawner = FindAnyObjectByType<WaveSpawner>();
                if (debugSpawner == null || !debugSpawner.UseDebugOverride)
                {
                    return;
                }
            }

            if (FindAnyObjectByType<RoomController>() == null)
            {
                var go = new GameObject("RoomController");
                go.AddComponent<RoomController>();
            }
        }

        private void Start()
        {
            if (FindAnyObjectByType<BoardController>() != null)
            {
                return;
            }

            ImGuiKit.ResolveTheme();
            BoardTileDataSO activeTile = BoardRunState.ActiveRoomTile;
            if (activeTile == null
                || activeTile.Type == BoardTileType.MonsterRoom
                || activeTile.Type == BoardTileType.ChallengeRoom
                || activeTile.Type == BoardTileType.Boss)
            {
                Music.PlayCombat();
            }

            player = FindAnyObjectByType<PlayerController>();
            waveSpawner = FindAnyObjectByType<WaveSpawner>();
            if (waveSpawner != null && waveSpawner.IsHandlingRoom)
            {
                if (waveSpawner.IsChallengeRoom)
                {
                    ConfigureChallenge(player, waveSpawner, waveSpawner.ActiveChallengeMode, waveSpawner.ChallengeTimeLimit);
                }
                else
                {
                    ConfigureStandardRoom(player, waveSpawner);
                }

                return;
            }

            ConfigureStandardRoom(player, waveSpawner);
            isActiveSession = BoardRunState.IsInRoom;

            MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null || mb == player)
                {
                    continue;
                }

                if (mb is IDamageable)
                {
                    trackedEnemies.Add(mb);
                }
            }

            hasInitialEnemies = trackedEnemies.Count > 0;
        }

        public void ConfigureStandardRoom(PlayerController targetPlayer, WaveSpawner targetSpawner)
        {
            BindTargets(targetPlayer, targetSpawner);
            IsChallengeActive = false;
            ActiveChallengeMode = ChallengeMode.NoDamage;
            RemainingChallengeTime = 0f;
            isActiveSession = true;
        }

        public void ConfigureChallenge(
            PlayerController targetPlayer,
            WaveSpawner targetSpawner,
            ChallengeMode mode,
            float timeLimitSeconds)
        {
            BindTargets(targetPlayer, targetSpawner);
            IsChallengeActive = true;
            ActiveChallengeMode = mode;
            RemainingChallengeTime = mode == ChallengeMode.Timer ? Mathf.Max(0f, timeLimitSeconds) : 0f;
            isActiveSession = true;
        }

        private void BindTargets(PlayerController targetPlayer, WaveSpawner targetSpawner)
        {
            UnhookDamageInterceptor();
            player = targetPlayer;
            waveSpawner = targetSpawner;
            entryPlayerHp = player != null ? player.currentHP : BoardRunState.PlayerCurrentHp;
            if (player != null)
            {
                player.DamageInterceptor = OnPlayerBeforeDamage;
            }
        }

        private void OnDisable()
        {
            UnhookDamageInterceptor();
        }

        private void OnDestroy()
        {
            UnhookDamageInterceptor();
        }

        private void UnhookDamageInterceptor()
        {
            if (player != null && player.DamageInterceptor == OnPlayerBeforeDamage)
            {
                player.DamageInterceptor = null;
            }
        }

        private bool OnPlayerBeforeDamage(float rawDamage)
        {
            if (isFinishing)
            {
                return true;
            }

            if (IsChallengeActive && ActiveChallengeMode == ChallengeMode.NoDamage)
            {
                TriggerChallengeFailure();
                return true;
            }

            return false;
        }

        private void Update()
        {
            if (!isActiveSession)
            {
                return;
            }

            TickRoom(Time.deltaTime);
        }

        public void TickRoom(float dt)
        {
            if (isFinishing)
            {
                return;
            }

            if (player != null && player.currentHP <= 0f)
            {
                BeginPlayerDefeat();
                return;
            }

            if (waveSpawner != null && waveSpawner.IsHandlingRoom)
            {
                if (waveSpawner.IsEncounterCompleted)
                {
                    BeginRoomVictory(skipReturnDelay: false);
                    return;
                }

                if (IsChallengeActive && ActiveChallengeMode == ChallengeMode.Timer)
                {
                    RemainingChallengeTime = Mathf.Max(0f, RemainingChallengeTime - Mathf.Max(0f, dt));
                    if (RemainingChallengeTime <= 0f)
                    {
                        TriggerChallengeFailure();
                    }
                }

                return;
            }

            if (!hasInitialEnemies)
            {
                if (enableAutoCompleteTimer)
                {
                    roomTimer += Mathf.Max(0f, dt);
                    if (roomTimer >= autoCompleteDelay)
                    {
                        Debug.Log($"[RoomController] Hết {autoCompleteDelay:0.#}s test: tự động hoàn thành phòng và quay về bàn cờ.");
                        BeginRoomVictory(skipReturnDelay: true);
                    }
                }

                return;
            }

            for (int i = trackedEnemies.Count - 1; i >= 0; i--)
            {
                if (trackedEnemies[i] == null)
                {
                    trackedEnemies.RemoveAt(i);
                }
            }

            if (trackedEnemies.Count == 0)
            {
                BeginRoomVictory(skipReturnDelay: false);
            }
        }

        private void TriggerChallengeFailure()
        {
            if (isFinishing)
            {
                return;
            }

            isFinishing = true;
            IsChallengeFailed = true;
            ChallengeBannerOverride = ActiveChallengeMode == ChallengeMode.NoDamage
                ? "THẤT BẠI: ĐÃ DÍNH ĐÒN!"
                : "THẤT BẠI: HẾT THỜI GIAN!";

            if (waveSpawner != null)
            {
                waveSpawner.StopSpawning();
            }

            ClearPlayerBurn();

            if (ActiveChallengeMode == ChallengeMode.NoDamage)
            {
                if (player != null)
                {
                    player.currentHP = entryPlayerHp;
                }

                float maxHp = player != null && player.playerData != null ? player.EffectiveMaxHp : BoardRunState.PlayerMaxHp;
                if (maxHp > 0f)
                {
                    BoardRunState.SavePlayerHp(entryPlayerHp, maxHp);
                }
            }
            else if (player != null && player.playerData != null)
            {
                BoardRunState.SavePlayerHp(player.currentHP, player.EffectiveMaxHp);
            }

            BoardRunState.ActiveRoomTile = null;
            BoardRunState.MarkCurrentTileCompleted();

            if (Application.isPlaying && isActiveAndEnabled)
            {
                StartCoroutine(CompleteChallengeFailureRoutine());
            }
        }

        private IEnumerator CompleteChallengeFailureRoutine()
        {
            if (challengeFailReturnDelay > 0f)
            {
                yield return new WaitForSeconds(challengeFailReturnDelay);
            }

            if (BoardRunState.IsInRoom)
            {
                BoardRunState.ReturnToBoard(roomCleared: true);
            }
        }

        private void BeginRoomVictory(bool skipReturnDelay)
        {
            if (isFinishing)
            {
                return;
            }

            isFinishing = true;
            IsRoomCompleted = true;

            if (waveSpawner != null)
            {
                waveSpawner.StopSpawning();
            }

            ClearPlayerBurn();
            if (!Application.isPlaying)
            {
                EquipmentPickup.CollectAllInScene(player);
            }

            if (player != null && player.playerData != null)
            {
                BoardRunState.SavePlayerHp(player.currentHP, player.EffectiveMaxHp);
            }

            BoardTileDataSO roomTile = BoardRunState.ActiveRoomTile;
            int goldReward = roomTile != null ? roomTile.GoldReward : fallbackGoldReward;
            BoardRunState.AddGold(goldReward);
            BoardRunState.ActiveRoomTile = null;
            BoardRunState.MarkCurrentTileCompleted();

            bool isBossRoom = (roomTile != null && roomTile.Type == BoardTileType.Boss)
                              || (waveSpawner != null && waveSpawner.IsBossRoom);
            if (isBossRoom)
            {
                if (Application.isPlaying && isActiveAndEnabled)
                {
                    StartCoroutine(BossVictoryRoutine());
                }

                return;
            }

            BoardRunState.RegisterRoomCleared();
            bool shouldShowReward = showRewardMenu && GameUi.Instance != null;

            if (Application.isPlaying && isActiveAndEnabled)
            {
                StartCoroutine(CompleteRoomVictoryRoutine(skipReturnDelay, shouldShowReward));
            }
        }

        /// <summary>Hạ Boss King: chờ hoạt cảnh gục ngã rồi hiện màn CHIẾN THẮNG (thắng cả run).</summary>
        private IEnumerator BossVictoryRoutine()
        {
            if (player != null)
            {
                player.GrantInvulnerability(bossVictoryDelay + 1f);
            }

            yield return new WaitForSeconds(bossVictoryDelay);

            if (player != null)
            {
                player.enabled = false;
            }

            Debug.Log("[RoomController] Đã hạ Boss King – THẮNG GAME!");
            ResolveResultScreen().Show(isVictory: true);
        }

        /// <summary>
        /// Màn tổng kết của GameUi; chạy thẳng scene phòng (chưa có GameUi, vd. Test phòng Boss) thì tạo tạm 1 cái
        /// trong scene này để vẫn có màn CHIẾN THẮNG / THẤT BẠI thay vì kẹt lại.
        /// </summary>
        private static RunResultScreen ResolveResultScreen()
        {
            if (GameUi.Instance != null && GameUi.Instance.Result != null)
            {
                return GameUi.Instance.Result;
            }

            RunResultScreen existing = FindAnyObjectByType<RunResultScreen>();
            return existing != null ? existing : new GameObject("RunResultScreen").AddComponent<RunResultScreen>();
        }

        private IEnumerator CompleteRoomVictoryRoutine(bool skipReturnDelay, bool shouldShowReward)
        {
            if (EquipmentPickup.HasAnyPendingInScene())
            {
                yield return new WaitForSeconds(0.6f);
                EquipmentPickup.CollectAllInScene(player);
                if (player != null && player.playerData != null)
                {
                    BoardRunState.SavePlayerHp(player.currentHP, player.EffectiveMaxHp);
                }
            }

            if (shouldShowReward)
            {
                yield return ShowRewardMenu();
                skipReturnDelay = true;
            }

            if (!skipReturnDelay && returnDelay > 0f)
            {
                yield return new WaitForSeconds(returnDelay);
            }

            if (BoardRunState.IsInRoom)
            {
                BoardRunState.ReturnToBoard(roomCleared: true);
            }
        }

        private IEnumerator ShowRewardMenu()
        {
            bool playerWasEnabled = player != null && player.enabled;
            if (player != null)
            {
                player.enabled = false;
            }

            Time.timeScale = 0f;
            try
            {
                string title = IsChallengeActive ? "VƯỢT THỬ THÁCH!" : "PHÒNG ĐÃ SẠCH!";
                yield return GameUi.Instance.Reward.ShowAndWait(title);
            }
            finally
            {
                Time.timeScale = 1f;
                if (player != null && playerWasEnabled)
                {
                    player.enabled = true;
                }
            }
        }

        private void BeginPlayerDefeat()
        {
            if (isFinishing)
            {
                return;
            }

            isFinishing = true;
            IsPlayerDefeated = true;

            if (waveSpawner != null)
            {
                waveSpawner.StopSpawning();
            }

            ClearPlayerBurn();

            if (Application.isPlaying && isActiveAndEnabled)
            {
                StartCoroutine(HandlePlayerDefeat());
            }
            else
            {
                BoardRunState.EndRun();
            }
        }

        private void ClearPlayerBurn()
        {
            if (player != null && player.TryGetComponent(out PlayerBurnStatus burn))
            {
                burn.ClearBurn();
            }
        }

        private IEnumerator HandlePlayerDefeat()
        {
            yield return new WaitForSeconds(returnDelay);

            // Chết dưới tay Boss King: màn THẤT BẠI với lời dẫn riêng về Nhà vua.
            RunResultScreen result = ResolveResultScreen();
            KingBoss boss = KingBoss.Active;
            BoardTileDataSO tile = BoardRunState.ActiveRoomTile;
            bool isBossRoom = (tile != null && tile.Type == BoardTileType.Boss) || (waveSpawner != null && waveSpawner.IsBossRoom);
            if (isBossRoom && boss != null && boss.IsAlive)
            {
                result.ShowBossDefeat();
            }
            else
            {
                result.Show(isVictory: false);
            }
        }
    }
}
