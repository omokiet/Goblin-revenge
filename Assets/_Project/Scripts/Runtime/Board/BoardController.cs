using System;
using System.Collections;
using System.Collections.Generic;
using GoblinRevenge.Data;
using GoblinRevenge.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.Board
{
    /// <summary>
    /// Điều phối 1 lượt trên bàn cờ: tung d4 → quân tốt đi đúng N ô (dừng kích hoạt sự kiện tại ô góc 11/21 rồi đi tiếp)
    /// → kích hoạt ô đáp → các ô đã đi qua bị xóa ngay sau khi đi xong → (ô phòng) chuyển cảnh → quay lại bàn cờ, xóa luôn ô phòng vừa thắng.
    /// Đã hỗ trợ sinh map ngẫu nhiên theo Row cho mỗi run mới và Menu thưởng cho ô +Stone/Card. Chưa làm: dùng Card, Shop, ô -Stone/Card (các phân hệ khác).
    /// </summary>
    public class BoardController : MonoBehaviour
    {
        private enum TurnState
        {
            Idle,
            Rolling,
            Moving,
            Transition,
            Finished
        }

        [Header("Dữ liệu")]
        [SerializeField] private BoardLayoutSO layout;
        [SerializeField] private PlayerDataSO playerData;

        [Header("Sinh map ngẫu nhiên")]
        [Tooltip("Bật để sinh ngẫu nhiên vị trí các ô theo từng Row cho mỗi run mới (giữ cố định ô 1, 11, 21, 31).")]
        [SerializeField] private bool randomizeMapPerRun = true;
        [Tooltip("Bật để dùng seed cố định khi kiểm thử; tắt để mỗi run sinh một map khác nhau.")]
        [SerializeField] private bool useFixedMapSeed;
        [SerializeField] private int fixedMapSeed = 12345;
        [Tooltip("Thời gian dừng tại ô góc 11/21 khi chạy sự kiện mặc định trước khi đi tiếp.")]
        [SerializeField] private float cornerStopPauseDuration = 0.45f;

        [Header("Tham chiếu scene")]
        [SerializeField] private BoardView boardView;
        [SerializeField] private PawnMover pawn;
        [SerializeField] private DiceRoller dice;
        [SerializeField] private BoardHud hud;
        [SerializeField] private Camera worldCamera;

        [Header("Chuyển cảnh")]
        [Tooltip("Scene phòng mặc định khi đáp ô phòng.")]
        [SerializeField] private string roomSceneName = "Room01";
        [Tooltip("Scene phòng dùng cho ô phòng tấn công (MonsterRoom) ở cột đầu tiên.")]
        [SerializeField] private string firstColumnCombatRoomSceneName = "Room02";
        [Tooltip("Các loại ô dẫn vào phòng (có chuyển cảnh). Các ô còn lại áp dụng ngay trên bàn cờ.")]
        [SerializeField] private List<BoardTileType> roomTileTypes = new List<BoardTileType>
        {
            BoardTileType.MonsterRoom,
            BoardTileType.ChallengeRoom,
            BoardTileType.Boss
        };
        [SerializeField] private float fadeDuration = 0.35f;
        [Tooltip("Thời gian 'ở trong phòng' khi giả lập.")]
        [SerializeField] private float simulatedRoomDuration = 0.6f;

        [Header("Debug")]
        [Tooltip("Phím R: chơi lại run mới.")]
        [SerializeField] private bool allowRestartKey = true;

        private BoardModel model;
        private TurnState state;

        /// <summary>Bắn ra đúng 1 lần mỗi lượt, cho ô quân cờ đáp vào (không bắn cho ô đi ngang qua).</summary>
        public event Action<int, BoardTileDataSO> TileLanded;

        /// <summary>Bắn ra khi quân cờ dừng tại ô góc 11/21 (cả khi đi ngang qua lẫn khi đáp trực tiếp).</summary>
        public event Action<int, BoardTileDataSO> CornerStopTriggered;

        /// <summary>
        /// Handler bất đồng bộ tùy chọn cho sự kiện ô góc 11/21 (ví dụ mở UI Heal + Shop).
        /// Nếu để null, hệ thống mặc định ghi log "đã heal" rồi cho quân cờ đi tiếp.
        /// </summary>
        public Func<int, BoardTileDataSO, IEnumerator> CornerStopEventHandler { get; set; }

        public BoardModel Model => model;

        private void Start()
        {
            BoardRunState.BoardSceneName = gameObject.scene.name;
            if (worldCamera == null)
            {
                worldCamera = Camera.main;
            }

            if (!BoardRunState.HasActiveRun)
            {
                if (layout == null || layout.TotalTiles < 2)
                {
                    Debug.LogError("[Board] Chưa gán BoardLayoutSO hợp lệ cho BoardController.");
                    enabled = false;
                    return;
                }

                StartNewBoardRun();
            }

            model = BoardRunState.Current;

            // Quay về từ phòng: ô vừa hoàn thành + mọi ô phía sau quân cờ bị xóa.
            BoardRunState.QueueRemovalVisuals(model.RemovePassedTiles());

            boardView.Build(model);
            pawn.SnapTo(boardView.GetTileWorldPosition(model.PawnIndex));

            bool returningFromRoom = BoardRunState.IsInRoom;
            BoardRunState.IsInRoom = false;
            if (returningFromRoom)
            {
                hud.SetFadeImmediate(1f);
            }

            StartCoroutine(ShowBoardAfterTransition());
        }

        private void Update()
        {
            // Đang mở Túi đồ / Menu thưởng thì không nhận phím & click tung xúc xắc.
            if (GameUi.IsModalOpen)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.spaceKey.wasPressedThisFrame)
                {
                    RequestRoll();
                }

                if (allowRestartKey && keyboard.rKey.wasPressedThisFrame)
                {
                    RestartRun();
                }
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame
                && dice.ContainsScreenPoint(mouse.position.ReadValue(), worldCamera))
            {
                RequestRoll();
            }
        }

        /// <summary>Tung xúc xắc nếu đang chờ lượt.</summary>
        public void RequestRoll()
        {
            if (state != TurnState.Idle || model == null)
            {
                return;
            }

            StartCoroutine(TurnRoutine());
        }

        public void RestartRun()
        {
            if (state == TurnState.Rolling || state == TurnState.Moving || state == TurnState.Transition)
            {
                return;
            }

            BoardRunState.EndRun();
            SceneManager.LoadScene(gameObject.scene.name);
        }

        private IEnumerator TurnRoutine()
        {
            state = TurnState.Rolling;
            boardView.HighlightOnly(-1);
            hud.SetHint("Đang tung...");

            int result = 0;
            yield return dice.Roll(r => result = r);
            BoardRunState.LastRoll = result;

            BoardMove move = model.Move(result);
            string stopNote = move.HasIntermediateStops
                ? $" (dừng qua Ô {string.Join(", ", Array.ConvertAll(move.StopIndices, i => (i + 1).ToString()))})"
                : string.Empty;
            Debug.Log($"[Board] Tung d4 = {result}: Ô {move.From + 1} → Ô {move.Landing + 1}" +
                      stopNote +
                      (move.Path.Length < result ? " (dừng ở ô cuối)" : string.Empty));

            state = TurnState.Moving;
            hud.SetHint(string.Empty);
            UpdateStatus(move.From);

            // Mỗi bước nhảy, ô vừa rời khỏi vỡ ngay (chỉ hiệu ứng, KHÔNG kích hoạt ô).
            Action<int> crumbleBehind = stepIndex =>
            {
                if (stepIndex > 0)
                {
                    boardView.PlayRemoval(new[] { stepIndex - 1 });
                }
            };

            List<int[]> segments = move.GetMoveSegments();
            for (int s = 0; s < segments.Count; s++)
            {
                int[] segment = segments[s];
                var centers = new List<Vector3>(segment.Length);
                for (int i = 0; i < segment.Length; i++)
                {
                    centers.Add(boardView.GetTileWorldPosition(segment[i]));
                }

                pawn.StepLanded += crumbleBehind;
                yield return pawn.MoveAlong(centers, segment);
                pawn.StepLanded -= crumbleBehind;

                // Đi ngang qua ô góc 11/21: dừng kích hoạt sự kiện rồi đi tiếp phần bước còn lại.
                if (s < segments.Count - 1)
                {
                    int stopIndex = segment[segment.Length - 1];
                    yield return HandleCornerStopTile(stopIndex, isPassThrough: true);
                }
            }

            // Đi xong là xóa toàn bộ ô đã đi qua, không chờ chuyển cảnh.
            List<int> passed = model.RemovePassedTiles();
            boardView.PlayRemoval(passed);
            if (passed.Count > 0)
            {
                Debug.Log($"[Board] Xóa ô đã đi qua: {string.Join(", ", passed.ConvertAll(i => (i + 1).ToString()))}");
            }

            // Kích hoạt ô đáp ở cuối lượt.
            BoardTileDataSO tile = model.GetTile(move.Landing);
            boardView.HighlightOnly(move.Landing);
            UpdateStatus(move.Landing);

            if (model.IsStopTile(move.Landing))
            {
                yield return HandleCornerStopTile(move.Landing, isPassThrough: false);
            }

            ActivateLandingTile(move.Landing, tile);

            if (IsRoomTile(tile))
            {
                yield return EnterRoom(move.Landing, tile);
                yield break;
            }

            // Ô +Stone/Card: mở Menu thưởng 6 món (3 Stone + 3 Card), chọn 1.
            if (tile != null && tile.Type == BoardTileType.AddStoneOrCard && GameUi.Instance != null)
            {
                hud.SetHint(string.Empty);
                yield return GameUi.Instance.Reward.ShowAndWait("NHẬN STONE / CARD");
            }
            // Ô -Card/Stone: hiện tối đa 2 Stone + 2 Card đang có để chọn bỏ 1 món.
            else if (tile != null && tile.Type == BoardTileType.MinusStoneOrCard && GameUi.Instance != null && GameUi.Instance.Penalty != null)
            {
                hud.SetHint(string.Empty);
                yield return GameUi.Instance.Penalty.ShowAndWait("CHỌN 1 MÓN ĐỂ BỎ");
            }

            FinishTurn();
        }

        private void StartNewBoardRun()
        {
            if (randomizeMapPerRun)
            {
                int seed;
                List<BoardTileDataSO> generatedTiles;
                if (useFixedMapSeed)
                {
                    seed = fixedMapSeed;
                    generatedTiles = BoardMapGenerator.Generate(layout, seed);
                }
                else
                {
                    generatedTiles = BoardMapGenerator.GenerateForNewRun(layout, out seed, BoardRunState.LastRunTiles);
                }

                BoardRunState.StartNewRun(generatedTiles, seed);
                BoardRunState.InitializePlayerStateIfNeeded(playerData != null ? playerData.MaxHp : 200f);
                Debug.Log($"[Board] Đã sinh map ngẫu nhiên mới theo Row (seed = {seed}).");
                return;
            }

            BoardRunState.StartNewRun(layout.BuildTileList());
            BoardRunState.InitializePlayerStateIfNeeded(playerData != null ? playerData.MaxHp : 200f);
        }

        private IEnumerator HandleCornerStopTile(int stopIndex, bool isPassThrough)
        {
            BoardTileDataSO stopTile = model.GetTile(stopIndex);
            boardView.HighlightOnly(stopIndex);
            UpdateStatus(stopIndex);
            CornerStopTriggered?.Invoke(stopIndex, stopTile);

            if (CornerStopEventHandler != null)
            {
                yield return CornerStopEventHandler(stopIndex, stopTile);
            }
            else
            {
                if (stopTile != null && stopTile.HealMaxHpPercent > 0f && BoardRunState.HasPlayerState)
                {
                    float healAmount = BoardRunState.PlayerMaxHp * stopTile.HealMaxHpPercent;
                    BoardRunState.SavePlayerHp(BoardRunState.PlayerCurrentHp + healAmount, BoardRunState.PlayerMaxHp);
                }

                Debug.Log($"[Board] Ô {stopIndex + 1}: đã heal");
                hud.SetHint($"Ô {stopIndex + 1}: đã heal");
                if (cornerStopPauseDuration > 0f)
                {
                    yield return new WaitForSeconds(cornerStopPauseDuration);
                }
            }

            if (isPassThrough)
            {
                boardView.HighlightOnly(-1);
                hud.SetHint(string.Empty);
            }
        }

        private void ActivateLandingTile(int index, BoardTileDataSO tile)
        {
            string tileName = tile != null ? tile.DisplayName : "(trống)";
            Debug.Log($"[Board] Kích hoạt Ô {index + 1}: {tileName}");
            TileLanded?.Invoke(index, tile);

            if (!IsRoomTile(tile))
            {
                ApplyNonRoomTileEffect(tile);
                model.CompleteLandedTile();
            }
        }

        private void ApplyNonRoomTileEffect(BoardTileDataSO tile)
        {
            if (tile == null || !BoardRunState.HasPlayerState)
            {
                return;
            }

            switch (tile.Type)
            {
                case BoardTileType.AddGold:
                    BoardRunState.AddGold(tile.GoldReward);
                    break;
                case BoardTileType.MinusHP:
                    int nextHp = tile.ApplyHpPenalty(Mathf.RoundToInt(BoardRunState.PlayerCurrentHp));
                    BoardRunState.SavePlayerHp(nextHp, BoardRunState.PlayerMaxHp);
                    break;
                case BoardTileType.HealAndShop:
                    if (tile.HealMaxHpPercent > 0f && !model.IsStopTile(model.PawnIndex))
                    {
                        float heal = BoardRunState.PlayerMaxHp * tile.HealMaxHpPercent;
                        BoardRunState.SavePlayerHp(BoardRunState.PlayerCurrentHp + heal, BoardRunState.PlayerMaxHp);
                    }
                    break;
            }
        }

        private IEnumerator EnterRoom(int index, BoardTileDataSO tile)
        {
            state = TurnState.Transition;
            string tileName = tile != null ? tile.DisplayName : "Phòng";
            hud.SetHint($"Vào {tileName}...");
            yield return new WaitForSeconds(0.25f);
            yield return hud.FadeTo(1f, fadeDuration);

            // Ô đã đi qua đã bị xóa lúc di chuyển; gọi lại cho chắc trước khi rời scene.
            BoardRunState.QueueRemovalVisuals(model.RemovePassedTiles());
            BoardRunState.ActiveRoomTile = tile;
            int roomRow = ResolveTileRow(index);
            BoardRunState.ActiveRoomRow = roomRow;
            if (tile != null && tile.Type == BoardTileType.MonsterRoom)
            {
                BoardRunState.RegisterMonsterRoomEntry(roomRow);
            }
            BoardRunState.IsInRoom = true;

            string targetScene = ResolveRoomSceneName(index, tile);
            if (CanLoadRoomScene(targetScene))
            {
                SceneManager.LoadScene(targetScene);
                yield break;
            }

            // Chưa có scene phòng: giả lập ở trong phòng rồi thắng phòng, quay về bàn cờ.
            Debug.Log($"[Board] (Giả lập) Đang ở {tileName} – Ô {index + 1}. Coi như thắng phòng.");
            hud.SetHint($"(Giả lập) Đang ở {tileName}");
            yield return new WaitForSeconds(simulatedRoomDuration);
            BoardRunState.MarkCurrentTileCompleted();
            BoardRunState.IsInRoom = false;
            BoardRunState.QueueRemovalVisuals(model.RemovePassedTiles());

            yield return ShowBoardAfterTransition();
        }

        private IEnumerator ShowBoardAfterTransition()
        {
            state = TurnState.Transition;
            UpdateStatus();
            hud.SetHint(string.Empty);
            yield return hud.FadeTo(0f, fadeDuration);

            List<int> removedNow = BoardRunState.TakeRemovalVisuals();
            if (removedNow.Count > 0)
            {
                Debug.Log($"[Board] Xóa {removedNow.Count} ô đã đi qua: {string.Join(", ", removedNow.ConvertAll(i => (i + 1).ToString()))}");
                boardView.PlayRemoval(removedNow);
                yield return new WaitForSeconds(0.4f);
            }

            FinishTurn();
        }

        private void FinishTurn()
        {
            state = model.IsAtLastTile ? TurnState.Finished : TurnState.Idle;
            UpdateStatus();
            hud.SetHint(state == TurnState.Finished
                ? "Đã tới ô Boss. Nhấn R để chơi lại."
                : "Nhấn SPACE hoặc click xúc xắc để tung");
        }

        private bool IsRoomTile(BoardTileDataSO tile)
        {
            return tile != null && tile.Type != BoardTileType.EventRoom && roomTileTypes.Contains(tile.Type);
        }

        private int ResolveTileRow(int index)
        {
            if (layout != null)
            {
                int layoutRow = layout.GetRowOfTile(index);
                if (layoutRow >= 0)
                {
                    return layoutRow + 1;
                }
            }

            int stepsPerSide = model != null ? BoardGeometry.GetStepsPerSide(model.TileCount) : 0;
            if (stepsPerSide > 0)
            {
                if (index < stepsPerSide)
                {
                    return 1;
                }

                if (index <= stepsPerSide * 2)
                {
                    return 2;
                }

                return 3;
            }

            return 1;
        }

        private string ResolveRoomSceneName(int index, BoardTileDataSO tile)
        {
            int stepsPerSide = BoardGeometry.GetStepsPerSide(model.TileCount);
            bool isFirstColumn = stepsPerSide > 0 && index < stepsPerSide;

            if (isFirstColumn)
            {
                return string.IsNullOrEmpty(firstColumnCombatRoomSceneName) ? "Room02" : firstColumnCombatRoomSceneName;
            }

            return string.IsNullOrEmpty(roomSceneName) ? "Room01" : roomSceneName;
        }

        private bool CanLoadRoomScene(string sceneName)
        {
            return !string.IsNullOrEmpty(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName);
        }

        private void UpdateStatus()
        {
            if (model == null)
            {
                return;
            }

            UpdateStatus(model.PawnIndex);
        }

        private void UpdateStatus(int displayIndex)
        {
            if (model == null)
            {
                return;
            }

            int safeIndex = Mathf.Clamp(displayIndex, 0, model.LastIndex);
            BoardTileDataSO tile = model.GetTile(safeIndex);
            string tileName = tile != null ? tile.DisplayName : "-";
            string roll = BoardRunState.LastRoll > 0 ? BoardRunState.LastRoll.ToString() : "-";
            // HP và vàng được BoardHud vẽ thành thanh máu / bảng vàng riêng.
            string text =
                $"<b>BÀN CỜ</b>\n" +
                $"Ô hiện tại: <b>{safeIndex + 1}/{model.TileCount}</b> – {tileName}\n" +
                $"Xúc xắc d4: <b>{roll}</b>";

            hud.SetStatus(text);
        }
    }
}
