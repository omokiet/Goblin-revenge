using System;
using System.Collections;
using System.Collections.Generic;
using GoblinRevenge.Data;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.Board
{
    /// <summary>
    /// Điều phối 1 lượt trên bàn cờ: tung d4 → quân tốt đi đúng N ô → CHỈ kích hoạt ô đáp
    /// → các ô đã đi qua bị xóa ngay sau khi đi xong → (ô phòng) chuyển cảnh → quay lại bàn cờ, xóa luôn ô phòng vừa thắng.
    /// Chưa làm: luật dừng ở ô góc 11/21, Card, hiệu ứng thật của từng loại ô (các phân hệ khác).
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

        [Header("Tham chiếu scene")]
        [SerializeField] private BoardView boardView;
        [SerializeField] private PawnMover pawn;
        [SerializeField] private DiceRoller dice;
        [SerializeField] private BoardHud hud;
        [SerializeField] private Camera worldCamera;

        [Header("Chuyển cảnh")]
        [Tooltip("Scene phòng sẽ load khi đáp ô phòng. Để trống hoặc scene chưa có trong Build Settings = giả lập chuyển cảnh ngay trên bàn cờ.")]
        [SerializeField] private string roomSceneName = string.Empty;
        [Tooltip("Các loại ô dẫn vào phòng (có chuyển cảnh). Các ô còn lại áp dụng ngay trên bàn cờ.")]
        [SerializeField] private List<BoardTileType> roomTileTypes = new List<BoardTileType>
        {
            BoardTileType.MonsterRoom,
            BoardTileType.ChallengeRoom,
            BoardTileType.EventRoom,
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

                BoardRunState.StartNewRun(layout.BuildTileList());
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
            Debug.Log($"[Board] Tung d4 = {result}: Ô {move.From + 1} → Ô {move.Landing + 1}" +
                      (move.Path.Length < result ? " (dừng ở ô cuối)" : string.Empty));

            state = TurnState.Moving;
            hud.SetHint(string.Empty);
            UpdateStatus();

            var centers = new List<Vector3>(move.Path.Length);
            foreach (int index in move.Path)
            {
                centers.Add(boardView.GetTileWorldPosition(index));
            }

            // Mỗi bước nhảy, ô vừa rời khỏi vỡ ngay (chỉ hiệu ứng, KHÔNG kích hoạt ô).
            Action<int> crumbleBehind = stepIndex =>
            {
                if (stepIndex > 0)
                {
                    boardView.PlayRemoval(new[] { stepIndex - 1 });
                }
            };
            pawn.StepLanded += crumbleBehind;
            yield return pawn.MoveAlong(centers, move.Path);
            pawn.StepLanded -= crumbleBehind;

            // Đi xong là xóa toàn bộ ô đã đi qua, không chờ chuyển cảnh.
            List<int> passed = model.RemovePassedTiles();
            boardView.PlayRemoval(passed);
            if (passed.Count > 0)
            {
                Debug.Log($"[Board] Xóa ô đã đi qua: {string.Join(", ", passed.ConvertAll(i => (i + 1).ToString()))}");
            }

            // Chỉ ô đáp được kích hoạt.
            BoardTileDataSO tile = model.GetTile(move.Landing);
            boardView.HighlightOnly(move.Landing);
            ActivateLandingTile(move.Landing, tile);

            if (IsRoomTile(tile))
            {
                yield return EnterRoom(move.Landing, tile);
                yield break;
            }

            FinishTurn();
        }

        private void ActivateLandingTile(int index, BoardTileDataSO tile)
        {
            string tileName = tile != null ? tile.DisplayName : "(trống)";
            Debug.Log($"[Board] Kích hoạt Ô {index + 1}: {tileName}");
            TileLanded?.Invoke(index, tile);

            if (!IsRoomTile(tile))
            {
                // TODO (phân hệ ô bàn cờ): áp dụng hiệu ứng thật (+Vàng, -HP, Heal/Shop, ...).
                model.CompleteLandedTile();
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
            BoardRunState.IsInRoom = true;

            if (CanLoadRoomScene())
            {
                SceneManager.LoadScene(roomSceneName);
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
            return tile != null && roomTileTypes.Contains(tile.Type);
        }

        private bool CanLoadRoomScene()
        {
            return !string.IsNullOrEmpty(roomSceneName) && Application.CanStreamedLevelBeLoaded(roomSceneName);
        }

        private void UpdateStatus()
        {
            if (model == null)
            {
                return;
            }

            BoardTileDataSO tile = model.GetTile(model.PawnIndex);
            string tileName = tile != null ? tile.DisplayName : "-";
            string roll = BoardRunState.LastRoll > 0 ? BoardRunState.LastRoll.ToString() : "-";
            string text =
                $"<b>BÀN CỜ</b>\n" +
                $"Ô hiện tại: <b>{model.PawnIndex + 1}/{model.TileCount}</b> – {tileName}\n" +
                $"Xúc xắc d4: <b>{roll}</b>";

            hud.SetStatus(text);
        }
    }
}
