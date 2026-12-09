using UnityEngine;

namespace GoblinRevenge.Combat
{
    public static class DamageCalculator
    {
        public const float DefaultDefenseConstantK = 100f;

        public static float ApplyDefense(float rawDamage, float defense, float constantK = DefaultDefenseConstantK)
        {
            float clampedDamage = Mathf.Max(0f, rawDamage);
            float k = Mathf.Max(0.01f, constantK);
            float def = Mathf.Max(0f, defense);
            return clampedDamage * (k / (k + def));
        }
    }
}
