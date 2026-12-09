using UnityEngine;

namespace GoblinRevenge.Board
{
    /// <summary>
    /// Vị trí các ô trên bàn cờ hình chữ U ngược (khớp board_background.png):
    /// Row 1 đi lên cạnh trái (Ô 1 góc dưới-trái → Ô 11 góc trên-trái),
    /// Row 2 đi ngang cạnh trên (Ô 11 → Ô 21 góc trên-phải),
    /// Row 3 đi xuống cạnh phải (Ô 21 → Ô 31 góc dưới-phải).
    /// </summary>
    public static class BoardGeometry
    {
        public const int Sides = 3;

        /// <summary>Số bước trên mỗi cạnh để có đủ tileCount ô (31 ô → 10). Trả 0 nếu không chia đều.</summary>
        public static int GetStepsPerSide(int tileCount)
        {
            int steps = tileCount - 1;
            return steps > 0 && steps % Sides == 0 ? steps / Sides : 0;
        }

        public static Vector2 GetTilePosition(int index, int stepsPerSide, float halfExtent)
        {
            if (stepsPerSide <= 0)
            {
                return Vector2.zero;
            }

            float step = 2f * halfExtent / stepsPerSide;
            int side = index / stepsPerSide;
            int offset = index % stepsPerSide;
            if (side >= Sides)
            {
                side = Sides - 1;
                offset = stepsPerSide + (index - Sides * stepsPerSide);
            }

            switch (side)
            {
                case 0:
                    return new Vector2(-halfExtent, -halfExtent + offset * step);
                case 1:
                    return new Vector2(-halfExtent + offset * step, halfExtent);
                default:
                    return new Vector2(halfExtent, halfExtent - offset * step);
            }
        }
    }
}
