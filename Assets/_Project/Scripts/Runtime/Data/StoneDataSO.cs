using System;
using UnityEngine;

namespace GoblinRevenge.Data
{
    [Serializable]
    public struct StoneLevelStats
    {
        public Sprite Icon;
        [Range(0f, 1f)] public float TriggerChance;
        [Min(0)] public int DamagePerSecond;
        [Min(0f)] public float Duration;
        [Range(0f, 1f)] public float SlowPercent;
        [Min(0)] public int MaxStacks;
        [Min(0)] public int ChainTargets;
        [Range(0f, 2f)] public float ChainDamageMultiplier;
    }

    [CreateAssetMenu(fileName = "SO_Stone_New", menuName = "Goblin Revenge/Data/Stone Data")]
    public class StoneDataSO : ScriptableObject
    {
        public const int MaxLevel = 3;

        [Header("Identity")]
        public string StoneId;
        public string DisplayName;
        [TextArea(2, 4)]
        public string Description;
        public StoneType Type;
        public Sprite StatusIcon;
        public bool IgnoreDefense;

        [Header("Level Scaling (Lv1 - Lv3)")]
        public StoneLevelStats[] Levels = new StoneLevelStats[MaxLevel];

        public StoneLevelStats GetLevelStats(int level)
        {
            if (Levels == null || Levels.Length == 0)
            {
                return default;
            }

            int clampedIndex = Mathf.Clamp(level, 1, Levels.Length) - 1;
            return Levels[clampedIndex];
        }

        private void OnValidate()
        {
            if (Levels == null || Levels.Length != MaxLevel)
            {
                Array.Resize(ref Levels, MaxLevel);
            }

            for (int i = 0; i < Levels.Length; i++)
            {
                StoneLevelStats entry = Levels[i];
                entry.TriggerChance = Mathf.Clamp01(entry.TriggerChance);
                entry.DamagePerSecond = Mathf.Max(0, entry.DamagePerSecond);
                entry.Duration = Mathf.Max(0f, entry.Duration);
                entry.SlowPercent = Mathf.Clamp01(entry.SlowPercent);
                entry.MaxStacks = Mathf.Max(0, entry.MaxStacks);
                entry.ChainTargets = Mathf.Max(0, entry.ChainTargets);
                entry.ChainDamageMultiplier = Mathf.Max(0f, entry.ChainDamageMultiplier);
                Levels[i] = entry;
            }
        }
    }
}
