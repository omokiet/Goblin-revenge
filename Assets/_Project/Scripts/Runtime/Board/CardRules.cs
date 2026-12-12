using System.Collections.Generic;
using GoblinRevenge.Data;

namespace GoblinRevenge.Board
{
    /// <summary>
    /// Luật chọn ô mục tiêu cho từng loại Card (thuần C#, có Unit Test).
    /// - Card đáp vào ô: ô phía trước trong phạm vi N bước, đúng loại chỉ định, chưa xóa, không phải Boss.
    /// - Card biến đổi (Đổi hình dạng / Dọn đường / Hoán đổi): chỉ ô phía trước, không cố định (1, 11, 21, 31), chưa xóa.
    /// - Xáo trộn: không cần chọn ô, chỉ cần có ít nhất 2 ô xáo được.
    /// </summary>
    public static class CardRules
    {
        public static bool NeedsTarget(CardDataSO card)
        {
            return card != null && card.EffectType != CardEffectType.ShuffleAhead;
        }

        /// <summary>Card hoán đổi cần chọn 2 ô.</summary>
        public static int TargetCount(CardDataSO card)
        {
            if (card == null || !NeedsTarget(card))
            {
                return 0;
            }

            return card.EffectType == CardEffectType.SwapTiles ? 2 : 1;
        }

        /// <summary>Card có dùng được ngay bây giờ không (có ít nhất 1 mục tiêu hợp lệ).</summary>
        public static bool CanUse(BoardModel model, CardDataSO card)
        {
            if (model == null || card == null || model.IsAtLastTile)
            {
                return false;
            }

            switch (card.EffectType)
            {
                case CardEffectType.ShuffleAhead:
                    return model.GetShufflableIndices().Count >= 2;
                case CardEffectType.SwapTiles:
                    return GetValidTargets(model, card).Count >= 2;
                default:
                    return GetValidTargets(model, card).Count > 0;
            }
        }

        /// <summary>Danh sách index ô hợp lệ. <paramref name="excludeIndex"/> dùng khi chọn ô thứ 2 của Card hoán đổi.</summary>
        public static List<int> GetValidTargets(BoardModel model, CardDataSO card, int excludeIndex = -1)
        {
            var result = new List<int>();
            if (model == null || card == null || !NeedsTarget(card))
            {
                return result;
            }

            for (int i = model.PawnIndex + 1; i <= model.LastIndex; i++)
            {
                if (i == excludeIndex)
                {
                    continue;
                }

                if (IsValidTarget(model, card, i))
                {
                    result.Add(i);
                }
            }

            return result;
        }

        public static bool IsValidTarget(BoardModel model, CardDataSO card, int index)
        {
            if (model == null || card == null || index <= model.PawnIndex || index > model.LastIndex)
            {
                return false;
            }

            BoardTileDataSO tile = model.GetTile(index);
            if (tile == null)
            {
                return false;
            }

            bool isFixed = model.IsFixedIndex(index);
            bool isCleared = model.IsRemoved(index);
            if (!card.CanTargetTile(tile.Type, model.StepsAhead(index), isCleared, isFixed))
            {
                return false;
            }

            // Card biến đổi bàn cờ không bao giờ chạm ô cố định, kể cả khi dữ liệu Card thiếu nhóm.
            if (card.EffectType != CardEffectType.MoveToTileType && !model.IsMutableAhead(index))
            {
                return false;
            }

            return true;
        }

        /// <summary>Các loại ô người chơi được chọn khi dùng Card "Đổi hình dạng" (bỏ Start, Boss, ô bất lợi và loại hiện tại).</summary>
        public static List<BoardTileDataSO> GetChangeOptions(IEnumerable<BoardTileDataSO> catalog, BoardTileDataSO current)
        {
            var result = new List<BoardTileDataSO>();
            var seen = new HashSet<BoardTileType>();
            if (catalog == null)
            {
                return result;
            }

            foreach (BoardTileDataSO tile in catalog)
            {
                if (tile == null
                    || tile.Type == BoardTileType.Start
                    || tile.Type == BoardTileType.Boss
                    || tile.Type == BoardTileType.MinusHP
                    || tile.Type == BoardTileType.MinusStoneOrCard)
                {
                    continue;
                }

                if (current != null && tile.Type == current.Type)
                {
                    continue;
                }

                if (seen.Add(tile.Type))
                {
                    result.Add(tile);
                }
            }

            result.Sort((a, b) => ((int)a.Type).CompareTo((int)b.Type));
            return result;
        }
    }
}
