using System;

namespace GoblinRevenge.Board
{
    public sealed class D4Dice
    {
        public const int MinValue = 1;
        public const int MaxValue = 4;

        private readonly Random random;

        public D4Dice() : this(Environment.TickCount)
        {
        }

        public D4Dice(int seed)
        {
            random = new Random(seed);
        }

        public int Roll()
        {
            return random.Next(MinValue, MaxValue + 1);
        }
    }
}
