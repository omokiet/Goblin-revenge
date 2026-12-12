using System;
using System.Collections;
using System.Collections.Generic;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using GoblinRevenge.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.Board
{
    /// <summary>
    /// Điều phối 1 lượt trên bàn cờ:
    /// (tuỳ chọn) dùng 1 Card → tung d4 (hoặc Card đáp vào ô đi thẳng) → quân tốt đi từng ô
    /// → đi ngang ô góc 11/21 thì tự dừng lại hồi máu + Shop, rời Shop thì đi tiếp
    /// → kích hoạt ô đáp → ô đã đi qua bị xóa → (ô phòng) chuyển cảnh → quay lại bàn cờ.
    /// Ô áp dụng ngay trên bàn cờ: +Vàng, −HP, +Stone/Card, −Stone/Card, Heal + Shop, Phòng sự kiện.
    /// </summary>
    public class BoardController : MonoBehaviour
    {
        private enum TurnState
        {
            Idle,
            Rolling,
            Moving,
            Transition,
            UsingCard,
            Finished
        }

        public const string EventTradeHpForItem = "event_trade_hp_for_item";
        public const string EventTradeItemForHp = "event_trade_item_for_hp";
        private static readonly string[] EventIds = { EventTradeHpForItem, EventTradeItemForHp };

        [Header("Dữ liệu")]
        [SerializeField] private BoardLayoutSO layout;
        [SerializeField] private PlayerDataSO playerData;

        [Header("Sinh map ngẫu nhiên")]
        [Tooltip("Bật để sinh ngẫu nhiên vị trí các ô theo từng Row cho mỗi run mới (giữ cố định ô 1, 11, 21, 31).")]
        [SerializeField] private bool randomizeMapPerRun = true;
        [Tooltip("Bật để dùng seed cố định khi kiểm thử; tắt để mỗi run sinh một map khác nhau.")]
        [SerializeField] private bool useFixedMapSeed;
        [SerializeField] private int fixedMapSeed = 12345;
        [Tooltip("Thời gian dừng tại ô góc 11/21 khi không có Shop (ví dụ thiếu GameUi) trước khi đi tiếp.")]
        [SerializeField] private float cornerStopPauseDuration = 0.45f;

        [Header("Phòng sự kiện")]
        [Tooltip("Sự kiện 'Đổi máu lấy Card/Stone': số máu bị trừ.")]
        [SerializeField, Min(1)] private int eventHpCost = 35;
        [Tooltip("Sự kiện 'Đổi Card/Stone lấy máu': số máu được hồi.")]
        [SerializeField, Min(1)] private int eventHpReward = 50;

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
        [Tooltip("Phím R: chơi lại run mới (chỉ trong Editor, hoặc khi đã tới ô cuối).")]
        [SerializeField] private bool allowRestartKey = true;

        private const string IdleHint = "Nhấn SPACE hoặc click xúc xắc để tung · C: dùng Card";

        private readonly System.Random rng = new System.Random();
        private BoardModel model;
        private TurnState state;
        private bool cardUsedThisTurn;
        private int tooltipIndex = -2;

        /// <summary>Bắn ra đúng 1 lần mỗi lượt, cho ô quân cờ đáp vào (không bắn cho ô đi ngang qua).</summary>
        public event Action<int, BoardTileDataSO> TileLanded;

        /// <summary>Bắn ra khi quân cờ dừng lại kích hoạt ô góc 11/21 (cả khi đáp trực tiếp lẫn khi đi ngang qua).</summary>
        public event Action<int, BoardTileDataSO> CornerStopTriggered;

        /// <summary>
        /// Handler bất đồng bộ tùy chọn thay cho Heal + Shop mặc định ở ô góc 11/21.
        /// Để null thì dùng luồng mặc định: hồi % Max HP rồi mở Shop.
        /// </summary>
        public Func<int, BoardTileDataSO, IEnumerator> CornerStopEventHandler { get; set; }

        public BoardModel Model => model;

        private void Start()
        {
            BoardRunState.BoardSceneName = gameObject.scene.name;
            ImGuiKit.ResolveTheme();
            Music.PlayBoard(randomStart: BoardRunState.IsInRoom);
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

            hud.CardButtonClicked = RequestUseCard;
            hud.CardButtonEnabled = CanOpenCardMenu;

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
            UpdateTileTooltip();

            // Đang mở Túi đồ / Menu thưởng / Shop... thì không nhận phím & click tung xúc xắc.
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

                if (keyboard.cKey.wasPressedThisFrame)
                {
                    RequestUseCard();
                }

                // R xóa cả run: chỉ cho dùng trong Editor (test) hoặc khi đã tới ô cuối, tránh bấm nhầm mất run.
                if (allowRestartKey && (Application.isEditor || state == TurnState.Finished)
                    && keyboard.rKey.wasPressedThisFrame)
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
            if (state == TurnState.Rolling || state == TurnState.Moving || state == TurnState.Transition
                || state == TurnState.UsingCard)
            {
                return;
            }

            BoardRunState.EndRun();
            SceneManager.LoadScene(gameObject.scene.name);
        }

        // ---------------------------------------------------------------- Thông tin ô khi rê chuột

        /// <summary>Rê chuột lên 1 ô → BoardHud vẽ khung thông tin ô đó ngay cạnh con trỏ.</summary>
        private void UpdateTileTooltip()
        {
            int index = -1;
            bool allowed = model != null && boardView != null && worldCamera != null && !GameUi.IsModalOpen
                           && (state == TurnState.Idle || state == TurnState.UsingCard || state == TurnState.Finished);
            Mouse mouse = Mouse.current;
            if (allowed && mouse != null)
            {
                Vector2 screen = mouse.position.ReadValue();
                bool insideWindow = screen.x >= 0f && screen.y >= 0f && screen.x <= Screen.width && screen.y <= Screen.height;
                if (insideWindow)
                {
                    Vector3 world = worldCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
                    index = boardView.GetTileIndexAt(world);
                }
            }

            if (index == tooltipIndex)
            {
                return;
            }

            tooltipIndex = index;
            if (index < 0 || index >= model.TileCount)
            {
                hud.ClearTileTooltip();
                return;
            }

            BoardTileDataSO tile = model.GetTile(index);
            hud.SetTileTooltip(tile, BuildTooltipTitle(index, tile), BuildTooltipBody(index, tile));
        }

        /// <summary>Buộc khung thông tin ô tính lại nội dung (sau khi bàn cờ thay đổi).</summary>
        private void RefreshTileTooltip()
        {
            tooltipIndex = -2;
        }

        private string BuildTooltipTitle(int index, BoardTileDataSO tile)
        {
            return tile != null ? $"<b>{tile.DisplayName}</b>" : "<b>Ô trống</b>";
        }

        /// <summary>Chỉ mô tả ngắn ô này làm gì.</summary>
        private string BuildTooltipBody(int index, BoardTileDataSO tile)
        {
            if (model.StepsAhead(index) > 0 && model.IsRemoved(index))
            {
                return "Đã được dọn – đáp vào không có gì xảy ra.";
            }

            return tile != null ? tile.Description : string.Empty;
        }

        // ---------------------------------------------------------------- Lượt: tung xúc xắc

        private IEnumerator TurnRoutine()
        {
            state = TurnState.Rolling;
            boardView.HighlightOnly(-1);
            hud.SetHint("Đang tung...");

            int result = 0;
            Sfx.Play(SfxId.DiceRoll);
            yield return dice.Roll(r => result = r);
            Sfx.Play(SfxId.DiceLand);
            BoardRunState.LastRoll = result;

            BoardMove move = model.Move(result);
            yield return ExecuteMove(move);
        }

        /// <summary>Quân cờ đi theo <paramref name="move"/> (từ xúc xắc hoặc Card đáp vào ô) rồi kích hoạt ô đáp.</summary>
        private IEnumerator ExecuteMove(BoardMove move)
        {
            string stopNote = move.HasIntermediateStops
                ? $" (đi ngang Ô {string.Join(", ", Array.ConvertAll(move.StopIndices, i => (i + 1).ToString()))})"
                : string.Empty;
            Debug.Log($"[Board] {move.Steps} bước: Ô {move.From + 1} → Ô {move.Landing + 1}" + stopNote);

            state = TurnState.Moving;
            hud.SetHint(string.Empty);
            UpdateStatus(move.From);

            // Mỗi bước nhảy, ô vừa rời khỏi vỡ ngay (chỉ hiệu ứng, KHÔNG kích hoạt ô).
            Action<int> onStep = stepIndex =>
            {
                Sfx.Play(SfxId.PawnHop, 0.55f, 0.1f);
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

                pawn.StepLanded += onStep;
                yield return pawn.MoveAlong(centers, segment);
                pawn.StepLanded -= onStep;

                // Đi ngang qua ô góc 11/21: dừng lại heal + shop, rời shop thì đi tiếp phần còn lại.
                if (s < segments.Count - 1)
                {
                    int stopIndex = segment[segment.Length - 1];
                    yield return OfferCornerStop(stopIndex, move.Landing - stopIndex);
                }
            }

            // Đi xong là xóa toàn bộ ô đã đi qua, không chờ chuyển cảnh.
            List<int> passed = model.RemovePassedTiles();
            boardView.PlayRemoval(passed);
            if (passed.Count > 0)
            {
                Debug.Log($"[Board] Xóa ô đã đi qua: {string.Join(", ", passed.ConvertAll(i => (i + 1).ToString()))}");
            }

            int landing = move.Landing;
            BoardTileDataSO tile = model.GetTile(landing);
            boardView.HighlightOnly(landing);
            UpdateStatus(landing);

            // Ô đã bị Card "Dọn đường" dọn: đáp vào không có gì xảy ra.
            if (model.IsRemoved(landing))
            {
                Debug.Log($"[Board] Ô {landing + 1} đã được dọn trước đó – không kích hoạt.");
                model.CompleteLandedTile();
                FinishTurn("Ô này đã được dọn – không có gì xảy ra. " + IdleHint);
                yield break;
            }

            string tileName = tile != null ? tile.DisplayName : "(trống)";
            Debug.Log($"[Board] Kích hoạt Ô {landing + 1}: {tileName}");
            TileLanded?.Invoke(landing, tile);

            if (IsRoomTile(tile))
            {
                yield return EnterRoom(landing, tile);
                yield break;
            }

            string resultHint = null;
            yield return ResolveNonRoomTile(landing, tile, h => resultHint = h);
            model.CompleteLandedTile();
            FinishTurn(string.IsNullOrEmpty(resultHint) ? null : $"{resultHint}\n{IdleHint}");
        }

        // ---------------------------------------------------------------- Ô góc 11/21: Heal + Shop

        /// <summary>
        /// Đi ngang qua ô góc 11/21: tự dừng lại hồi máu + mở Shop; người chơi rời Shop thì quân cờ đi tiếp phần bước còn lại.
        /// </summary>
        private IEnumerator OfferCornerStop(int stopIndex, int remainingSteps)
        {
            BoardTileDataSO stopTile = model.GetTile(stopIndex);
            boardView.HighlightOnly(stopIndex);
            UpdateStatus(stopIndex);
            Debug.Log($"[Board] Đi ngang Ô {stopIndex + 1}: dừng heal + shop, còn {remainingSteps} ô.");

            yield return RunCornerStop(stopIndex, stopTile);

            if (remainingSteps > 0)
            {
                hud.SetHint($"Đi tiếp {remainingSteps} ô...");
                yield return new WaitForSeconds(0.25f);
            }

            boardView.HighlightOnly(-1);
            hud.SetHint(string.Empty);
        }

        private IEnumerator RunCornerStop(int stopIndex, BoardTileDataSO stopTile)
        {
            CornerStopTriggered?.Invoke(stopIndex, stopTile);
            if (CornerStopEventHandler != null)
            {
                yield return CornerStopEventHandler(stopIndex, stopTile);
                yield break;
            }

            yield return HealAndShopRoutine(stopTile, null);
        }

        private IEnumerator HealAndShopRoutine(BoardTileDataSO tile, Action<string> report)
        {
            float healed = 0f;
            if (tile != null && tile.HealMaxHpPercent > 0f && BoardRunState.HasPlayerState)
            {
                healed = BoardRunState.Heal(BoardRunState.PlayerMaxHp * tile.HealMaxHpPercent);
            }

            string note = healed > 0.5f ? $"Đã hồi +{Mathf.RoundToInt(healed)} HP" : "Máu đang đầy";
            if (healed > 0.5f)
            {
                Sfx.Play(SfxId.Heal);
            }

            Debug.Log($"[Board] Heal + Shop: {note}");
            hud.SetHint(note);
            report?.Invoke(note);

            if (GameUi.Instance != null && GameUi.Instance.Shop != null)
            {
                yield return GameUi.Instance.Shop.ShowAndWait(tile, note);
            }
            else if (cornerStopPauseDuration > 0f)
            {
                yield return new WaitForSeconds(cornerStopPauseDuration);
            }
        }

        // ---------------------------------------------------------------- Ô áp dụng ngay trên bàn cờ

        private IEnumerator ResolveNonRoomTile(int index, BoardTileDataSO tile, Action<string> report)
        {
            if (tile == null)
            {
                yield break;
            }

            GameUi ui = GameUi.Instance;
            switch (tile.Type)
            {
                case BoardTileType.AddGold:
                    if (BoardRunState.HasPlayerState && tile.GoldReward > 0)
                    {
                        BoardRunState.AddGold(tile.GoldReward);
                        Sfx.Play(SfxId.Coin);
                        report?.Invoke($"+{tile.GoldReward} vàng");
                    }

                    break;

                case BoardTileType.MinusHP:
                    if (BoardRunState.HasPlayerState)
                    {
                        int before = Mathf.RoundToInt(BoardRunState.PlayerCurrentHp);
                        int nextHp = tile.ApplyHpPenalty(before);
                        BoardRunState.SavePlayerHp(nextHp, BoardRunState.PlayerMaxHp);
                        Sfx.Play(SfxId.PlayerHurt);
                        report?.Invoke($"-{Mathf.Max(0, before - nextHp)} HP");
                    }

                    break;

                case BoardTileType.HealAndShop:
                    if (model.IsStopTile(index))
                    {
                        yield return RunCornerStop(index, tile);
                    }
                    else
                    {
                        yield return HealAndShopRoutine(tile, report);
                    }

                    break;

                case BoardTileType.AddStoneOrCard:
                    if (ui != null)
                    {
                        hud.SetHint(string.Empty);
                        yield return ui.Reward.ShowAndWait("NHẬN STONE / CARD");
                    }

                    break;

                case BoardTileType.MinusStoneOrCard:
                    if (BoardRunState.Inventory.StoneCount == 0 && BoardRunState.Inventory.CardCount == 0)
                    {
                        report?.Invoke("Túi đồ trống – không mất gì");
                    }
                    else if (ui != null && ui.Penalty != null)
                    {
                        hud.SetHint(string.Empty);
                        yield return ui.Penalty.ShowAndWait("CHỌN 1 MÓN ĐỂ BỎ");
                    }

                    break;

                case BoardTileType.EventRoom:
                    yield return RunEventRoom(report);
                    break;
            }
        }

        // ---------------------------------------------------------------- Phòng sự kiện

        /// <summary>Danh sách sự kiện chưa xuất hiện trong run hiện tại.</summary>
        public static List<string> GetAvailableEventIds()
        {
            var available = new List<string>();
            for (int i = 0; i < EventIds.Length; i++)
            {
                if (!BoardRunState.IsEventUsed(EventIds[i]))
                {
                    available.Add(EventIds[i]);
                }
            }

            return available;
        }

        private IEnumerator RunEventRoom(Action<string> report)
        {
            GameUi ui = GameUi.Instance;
            List<string> available = GetAvailableEventIds();

            if (available.Count == 0 || ui == null || ui.Confirm == null)
            {
                report?.Invoke("Phòng sự kiện trống – các sự kiện đã xuất hiện hết trong run này");
                yield break;
            }

            // Mỗi sự kiện chỉ xuất hiện 1 lần trong run, kể cả khi người chơi từ chối.
            string eventId = available[rng.Next(available.Count)];
            BoardRunState.MarkEventUsed(eventId);
            Sfx.Play(SfxId.EventOpen);
            hud.SetHint(string.Empty);

            if (eventId == EventTradeHpForItem)
            {
                yield return EventTradeHpForItemRoutine(ui, report);
            }
            else
            {
                yield return EventTradeItemForHpRoutine(ui, report);
            }
        }

        private IEnumerator EventTradeHpForItemRoutine(GameUi ui, Action<string> report)
        {
            const string title = "THƯƠNG NHÂN MÁU";
            string message = $"Một thương nhân bí ẩn muốn mua <b>{eventHpCost} máu</b> của bạn.\n" +
                             "Đổi lại, bạn được chọn 1 trong 4 món (2 Stone + 2 Card).";

            float hp = BoardRunState.HasPlayerState ? BoardRunState.PlayerCurrentHp : 0f;
            if (hp <= eventHpCost)
            {
                yield return ui.Confirm.InfoAndWait(title,
                    message + $"\n<color=#A01818>Không đủ máu (cần trên {eventHpCost} HP).</color>", "RỜI ĐI");
                report?.Invoke("Không đủ máu để giao dịch");
                yield break;
            }

            bool accepted = false;
            yield return ui.Confirm.AskAndWait(title, message, "ĐỒNG Ý", "TỪ CHỐI", answer => accepted = answer);
            if (!accepted)
            {
                report?.Invoke("Bạn đã từ chối thương nhân");
                yield break;
            }

            BoardRunState.SavePlayerHp(hp - eventHpCost, BoardRunState.PlayerMaxHp);
            Sfx.Play(SfxId.PlayerHurt);
            yield return ui.Reward.ShowAndWait("ĐỔI MÁU LẤY VẬT PHẨM",
                $"Đã mất {eventHpCost} máu – chọn <b>1 trong 4</b> món", 2, 2);
            report?.Invoke($"-{eventHpCost} HP, nhận 1 vật phẩm");
        }

        private IEnumerator EventTradeItemForHpRoutine(GameUi ui, Action<string> report)
        {
            const string title = "BÀN THỜ HIẾN TẾ";
            string message = "Hiến tế 1 món trong túi đồ (Stone giảm 1 cấp, Card mất 1 lá)\n" +
                             $"để hồi <b>{eventHpReward} máu</b>.";

            if (BoardRunState.Inventory.StoneCount == 0 && BoardRunState.Inventory.CardCount == 0)
            {
                yield return ui.Confirm.InfoAndWait(title,
                    message + "\n<color=#A01818>Túi đồ trống – không có gì để hiến tế.</color>", "RỜI ĐI");
                report?.Invoke("Không có vật phẩm để hiến tế");
                yield break;
            }

            bool accepted = false;
            yield return ui.Confirm.AskAndWait(title, message, "HIẾN TẾ", "TỪ CHỐI", answer => accepted = answer);
            if (!accepted || ui.Penalty == null)
            {
                report?.Invoke("Bạn đã rời bàn thờ");
                yield break;
            }

            yield return ui.Penalty.ShowAndWait("HIẾN TẾ 1 MÓN",
                $"Chọn <b>1 món</b> để đổi lấy <b>+{eventHpReward} HP</b> – Stone giảm 1 cấp, Card mất 1 lá");
            if (ui.Penalty.LastPenaltyApplied)
            {
                float healed = BoardRunState.Heal(eventHpReward);
                Sfx.Play(SfxId.Heal);
                report?.Invoke($"Đã hồi +{Mathf.RoundToInt(healed)} HP");
            }
        }

        // ---------------------------------------------------------------- Card

        private bool CanOpenCardMenu()
        {
            return state == TurnState.Idle && model != null && !model.IsAtLastTile && !cardUsedThisTurn
                   && BoardRunState.Inventory.CardCount > 0 && GameUi.Instance != null && GameUi.Instance.Cards != null;
        }

        /// <summary>Mở menu Card (nút "DÙNG CARD" hoặc phím C). Mỗi lượt chỉ dùng được 1 Card.</summary>
        public void RequestUseCard()
        {
            if (state != TurnState.Idle || model == null || GameUi.IsModalOpen)
            {
                return;
            }

            if (cardUsedThisTurn)
            {
                hud.SetHint("Mỗi lượt chỉ dùng 1 Card – hãy tung xúc xắc.");
                Sfx.Play(SfxId.UiDeny);
                return;
            }

            if (BoardRunState.Inventory.CardCount == 0)
            {
                hud.SetHint("Bạn chưa có Card nào.");
                Sfx.Play(SfxId.UiDeny);
                return;
            }

            if (!CanOpenCardMenu())
            {
                return;
            }

            StartCoroutine(UseCardRoutine());
        }

        private IEnumerator UseCardRoutine()
        {
            state = TurnState.UsingCard;
            GameUi ui = GameUi.Instance;

            CardDataSO card = null;
            yield return ui.Cards.ShowAndWait(c => CardRules.CanUse(model, c), c => card = c);
            if (card == null)
            {
                ReturnToIdle(null);
                yield break;
            }

            bool used = false;
            int landingTarget = -1;
            string cardName = card.DisplayName;

            switch (card.EffectType)
            {
                case CardEffectType.ShuffleAhead:
                {
                    bool confirmed = false;
                    yield return ui.Confirm.AskAndWait($"CARD {cardName.ToUpper()}",
                        "Xáo trộn lại vị trí toàn bộ các ô phía trước?\n(Không động vào Ô 11, 21, Boss và ô đã xóa.)",
                        "XÁO TRỘN", "HỦY", answer => confirmed = answer);
                    if (confirmed)
                    {
                        List<int> changed = model.ShuffleAhead(rng);
                        boardView.RefreshTiles(model, changed);
                        Sfx.Play(SfxId.CardShuffle);
                        used = true;
                    }

                    break;
                }

                case CardEffectType.MoveToTileType:
                {
                    int target = -1;
                    yield return PickTargetTile(card, -1, $"{cardName}: chọn ô muốn đáp tới", i => target = i);
                    if (target >= 0)
                    {
                        landingTarget = target;
                        used = true;
                    }

                    break;
                }

                case CardEffectType.ChangeTileType:
                {
                    int target = -1;
                    yield return PickTargetTile(card, -1, $"{cardName}: chọn ô muốn đổi loại", i => target = i);
                    if (target < 0)
                    {
                        break;
                    }

                    BoardTileDataSO current = model.GetTile(target);
                    List<BoardTileDataSO> options = CardRules.GetChangeOptions(GetTileCatalog(), current);
                    BoardTileDataSO picked = null;
                    boardView.HighlightOnly(target);
                    yield return ui.TilePicker.ShowAndWait(options, current, t => picked = t);
                    boardView.HighlightOnly(-1);
                    if (picked != null && model.SetTile(target, picked))
                    {
                        boardView.RefreshTiles(model, new[] { target });
                        Sfx.Play(SfxId.TileChange);
                        Debug.Log($"[Board] Đổi Ô {target + 1}: {current?.DisplayName} → {picked.DisplayName}");
                        used = true;
                    }

                    break;
                }

                case CardEffectType.RemoveTile:
                {
                    int target = -1;
                    yield return PickTargetTile(card, -1, $"{cardName}: chọn ô muốn dọn", i => target = i);
                    if (target >= 0 && model.ClearTileAhead(target))
                    {
                        boardView.PlayRemoval(new[] { target });
                        Sfx.Play(SfxId.TileRemove);
                        Debug.Log($"[Board] Dọn Ô {target + 1}");
                        used = true;
                    }

                    break;
                }

                case CardEffectType.SwapTiles:
                {
                    int first = -1;
                    yield return PickTargetTile(card, -1, $"{cardName}: chọn ô thứ nhất", i => first = i);
                    if (first < 0)
                    {
                        break;
                    }

                    boardView.HighlightOnly(first);
                    int second = -1;
                    yield return PickTargetTile(card, first, $"{cardName}: chọn ô thứ hai để đổi chỗ với Ô {first + 1}",
                        i => second = i);
                    boardView.HighlightOnly(-1);
                    if (second >= 0 && model.SwapTiles(first, second))
                    {
                        boardView.RefreshTiles(model, new[] { first, second });
                        Sfx.Play(SfxId.TileChange);
                        used = true;
                    }

                    break;
                }
            }

            boardView.ClearTargetables();
            if (!used)
            {
                ReturnToIdle("Đã hủy dùng Card. " + IdleHint);
                yield break;
            }

            BoardRunState.Inventory.RemoveCard(card);
            cardUsedThisTurn = true;
            hud.CardButtonNote = "Đã dùng Card lượt này";
            Sfx.Play(SfxId.CardUse);
            Debug.Log($"[Board] Dùng Card {cardName}");

            if (landingTarget >= 0)
            {
                // Card đáp vào ô: đi thẳng, không tung xúc xắc.
                BoardRunState.LastRoll = 0;
                yield return ExecuteMove(model.MoveTo(landingTarget));
                yield break;
            }

            ReturnToIdle($"Đã dùng {cardName}. Nhấn SPACE để tung xúc xắc.");
        }

        /// <summary>
        /// Cho người chơi click chọn 1 ô hợp lệ trên bàn cờ (viền xanh). Chuột phải / ESC = hủy (trả về -1).
        /// </summary>
        private IEnumerator PickTargetTile(CardDataSO card, int excludeIndex, string prompt, Action<int> picked)
        {
            List<int> valid = CardRules.GetValidTargets(model, card, excludeIndex);
            if (valid.Count == 0)
            {
                if (GameUi.Instance != null && GameUi.Instance.Confirm != null)
                {
                    yield return GameUi.Instance.Confirm.InfoAndWait("KHÔNG CÓ Ô HỢP LỆ",
                        $"Card {card.DisplayName} không có ô mục tiêu nào phía trước.", "ĐÓNG");
                }

                picked?.Invoke(-1);
                yield break;
            }

            var validSet = new HashSet<int>(valid);
            int hovered = -2;
            int result = -1;

            // Bỏ qua frame vừa đóng menu để click đóng menu không bị tính là chọn ô.
            yield return null;

            while (true)
            {
                if (GameUi.IsModalOpen)
                {
                    yield return null;
                    continue;
                }

                Mouse mouse = Mouse.current;
                Keyboard keyboard = Keyboard.current;
                int over = -1;
                if (mouse != null && worldCamera != null)
                {
                    Vector2 screen = mouse.position.ReadValue();
                    Vector3 world = worldCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
                    int index = boardView.GetTileIndexAt(world);
                    if (validSet.Contains(index))
                    {
                        over = index;
                    }
                }

                if (over != hovered)
                {
                    hovered = over;
                    boardView.SetTargetables(validSet, hovered);
                    string hoverText = hovered >= 0
                        ? $"\n→ Ô {hovered + 1}: <b>{model.GetTile(hovered)?.DisplayName}</b>"
                        : string.Empty;
                    hud.SetHint($"{prompt}{hoverText}\n<size=20>Click ô sáng xanh · Chuột phải / ESC để hủy</size>");
                }

                bool cancel = (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                              || (mouse != null && mouse.rightButton.wasPressedThisFrame);
                if (cancel)
                {
                    result = -1;
                    break;
                }

                if (mouse != null && mouse.leftButton.wasPressedThisFrame && over >= 0)
                {
                    result = over;
                    Sfx.Play(SfxId.UiClick);
                    break;
                }

                yield return null;
            }

            boardView.ClearTargetables();
            hud.SetHint(string.Empty);
            picked?.Invoke(result);
        }

        /// <summary>Danh sách dữ liệu ô có thể dùng để đổi loại (lấy từ Board Layout + các ô đang có trên bàn).</summary>
        private List<BoardTileDataSO> GetTileCatalog()
        {
            var catalog = new List<BoardTileDataSO>();
            if (layout != null)
            {
                catalog.AddRange(layout.BuildTileList());
            }

            if (model != null)
            {
                catalog.AddRange(model.Tiles);
            }

            return catalog;
        }

        private void ReturnToIdle(string hint)
        {
            RefreshTileTooltip();
            boardView.ClearTargetables();
            boardView.HighlightOnly(-1);
            state = model.IsAtLastTile ? TurnState.Finished : TurnState.Idle;
            UpdateStatus();
            hud.SetHint(string.IsNullOrEmpty(hint) ? IdleHint : hint);
        }

        // ---------------------------------------------------------------- Run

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

        private IEnumerator EnterRoom(int index, BoardTileDataSO tile)
        {
            state = TurnState.Transition;
            string tileName = tile != null ? tile.DisplayName : "Phòng";

            // Vào ô Boss: mất toàn bộ Card chưa dùng.
            if (tile != null && tile.Type == BoardTileType.Boss && BoardRunState.Inventory.CardCount > 0)
            {
                int lost = BoardRunState.Inventory.CardCount;
                BoardRunState.Inventory.ClearCards();
                Sfx.Play(SfxId.Penalty);
                hud.SetHint($"Bước vào phòng Boss – mất {lost} Card chưa dùng!");
                Debug.Log($"[Board] Vào ô Boss: mất {lost} Card chưa dùng.");
                yield return new WaitForSeconds(1.2f);
            }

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

        private void FinishTurn(string hint = null)
        {
            RefreshTileTooltip();
            cardUsedThisTurn = false;
            hud.CardButtonNote = null;
            state = model.IsAtLastTile ? TurnState.Finished : TurnState.Idle;
            UpdateStatus();
            hud.SetHint(state == TurnState.Finished
                ? "Đã tới ô Boss. Nhấn R để chơi lại."
                : string.IsNullOrEmpty(hint) ? IdleHint : hint);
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
