using System;
using System.Collections.Generic;
using UnityEngine;

namespace GoblinRevenge.Data
{
    [Serializable]
    public struct EnemySpawnGroup
    {
        public EnemyType Type;
        [Min(1)] public int Count;
    }

    [Serializable]
    public class WaveEncounterEntry
    {
        [Range(1, 3)] public int Row = 1;
        [Range(1, 3)] public int VisitNumber = 1;
        public List<EnemySpawnGroup> Wave1 = new List<EnemySpawnGroup>();
        [Min(0)] public int Wave2TriggerRemainingCount = 2;
        public List<EnemySpawnGroup> Wave2 = new List<EnemySpawnGroup>();
    }

    /// <summary>
    /// Cấu hình 9 trận Phòng quái theo Row (1–3) và Lần vào (1–3), kèm giãn cách spawn và Active Cap.
    /// </summary>
    [CreateAssetMenu(fileName = "SO_MonsterWaveTable", menuName = "Goblin Revenge/Data/Monster Wave Table")]
    public class MonsterWaveTableSO : ScriptableObject
    {
        [Header("Spawn Rules")]
        [Range(5, 9)] public int ActiveCap = 6;
        [Min(0.1f)] public float MinStaggerDelay = 0.5f;
        [Min(0.1f)] public float MaxStaggerDelay = 0.75f;

        [Header("Enemy Prefab Catalog")]
        public List<EnemyDataSO> EnemyCatalog = new List<EnemyDataSO>();
        public GameObject FallbackEnemyPrefab;

        [Header("Encounters (Row 1–3 × Lần 1–3)")]
        public List<WaveEncounterEntry> Encounters = new List<WaveEncounterEntry>();

        [Header("Challenge Encounters (Row 1–3 × NoDamage/Timer)")]
        public ChallengeWaveTableSO ChallengeTable;

        public WaveEncounterEntry GetEncounter(int row, int visitNumber)
        {
            int clampedRow = Mathf.Clamp(row, 1, 3);
            int clampedVisit = Mathf.Clamp(visitNumber, 1, 3);

            WaveEncounterEntry bestInRow = null;
            for (int i = 0; i < Encounters.Count; i++)
            {
                WaveEncounterEntry entry = Encounters[i];
                if (entry == null || entry.Row != clampedRow)
                {
                    continue;
                }

                if (entry.VisitNumber == clampedVisit)
                {
                    return entry;
                }

                if (bestInRow == null || entry.VisitNumber > bestInRow.VisitNumber)
                {
                    bestInRow = entry;
                }
            }

            if (bestInRow != null)
            {
                return bestInRow;
            }

            return Encounters.Count > 0 ? Encounters[0] : null;
        }

        public GameObject ResolvePrefab(EnemyType type, out bool usedFallback)
        {
            for (int i = 0; i < EnemyCatalog.Count; i++)
            {
                EnemyDataSO data = EnemyCatalog[i];
                if (data != null && data.Type == type && data.Prefab != null)
                {
                    usedFallback = false;
                    return data.Prefab;
                }
            }

            usedFallback = FallbackEnemyPrefab != null;
            return FallbackEnemyPrefab;
        }

        private void OnValidate()
        {
            ActiveCap = Mathf.Clamp(ActiveCap, 5, 9);
            MinStaggerDelay = Mathf.Max(0.1f, MinStaggerDelay);
            MaxStaggerDelay = Mathf.Max(MinStaggerDelay, MaxStaggerDelay);

            for (int i = 0; i < Encounters.Count; i++)
            {
                WaveEncounterEntry entry = Encounters[i];
                if (entry == null)
                {
                    continue;
                }

                entry.Row = Mathf.Clamp(entry.Row, 1, 3);
                entry.VisitNumber = Mathf.Clamp(entry.VisitNumber, 1, 3);
                entry.Wave2TriggerRemainingCount = Mathf.Max(0, entry.Wave2TriggerRemainingCount);
            }
        }
    }
}
