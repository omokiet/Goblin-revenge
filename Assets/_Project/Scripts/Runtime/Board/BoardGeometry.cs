using System;
using UnityEngine;

namespace GoblinRevenge.Board
{
    public static class BoardGeometry
    {
        public const int Sides = 3;

        public static int GetStepsPerSide(int tileCount)
        {
            int steps = tileCount - 1;
            return steps > 0 && steps % Sides == 0 ? steps / Sides : 0;
        }

        public static int[] GetCornerStopIndices(int tileCount)
        {
            int stepsPerSide = GetStepsPerSide(tileCount);
            if (stepsPerSide < 2)
            {
                return Array.Empty<int>();
            }

            var corners = new int[Sides - 1];
            for (int i = 1; i < Sides; i++)
            {
                corners[i - 1] = i * stepsPerSide;
            }

            return corners;
        }

        public static int[] GetFixedIndices(int tileCount)
        {
            if (tileCount <= 0)
            {
                return Array.Empty<int>();
            }

            if (tileCount == 1)
            {
                return new[] { 0 };
            }

            int[] corners = GetCornerStopIndices(tileCount);
            var fixedIndices = new int[corners.Length + 2];
            fixedIndices[0] = 0;
            for (int i = 0; i < corners.Length; i++)
            {
                fixedIndices[i + 1] = corners[i];
            }

            fixedIndices[fixedIndices.Length - 1] = tileCount - 1;
            return fixedIndices;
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
