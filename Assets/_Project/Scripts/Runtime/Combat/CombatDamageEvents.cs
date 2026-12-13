using System;
using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.Combat
{
    public static class CombatDamageEvents
    {
        public static event Action<Vector3, float, StoneType?> DamagePopped;
        public static event Action<Vector3, string, Color> TextPopped;

        public static void RaiseDamage(Vector3 worldPos, float amount, StoneType? element = null)
        {
            if (amount <= 0f)
            {
                return;
            }

            DamagePopped?.Invoke(worldPos, amount, element);
        }

        public static void RaiseStatusText(Vector3 worldPos, string text, StoneType element)
        {
            RaisePopupText(worldPos, text, GetElementColor(element));
        }

        public static void RaisePopupText(Vector3 worldPos, string text, Color color)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            TextPopped?.Invoke(worldPos, text, color);
        }

        public static Color GetElementColor(StoneType? element)
        {
            if (!element.HasValue)
            {
                return Color.white;
            }

            switch (element.Value)
            {
                case StoneType.Fire:
                    return new Color(1f, 0.28f, 0.22f);
                case StoneType.Ice:
                    return new Color(0.28f, 0.78f, 1f);
                case StoneType.Lightning:
                    return new Color(1f, 0.88f, 0.20f);
                case StoneType.Poison:
                    return new Color(0.76f, 0.35f, 1f);
                default:
                    return Color.white;
            }
        }
    }
}
