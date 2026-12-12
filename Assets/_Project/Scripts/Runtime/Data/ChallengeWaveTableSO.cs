using System;
using System.Collections.Generic;
using UnityEngine;

namespace GoblinRevenge.Data
{
    [Serializable]
    public class ChallengeWaveEntry
    {
        [Range(1, 3)] public int Row = 1;
        public ChallengeMode Mode = ChallengeMode.NoDamage;
        [Min(0f)] public float TimeLimitSeconds;
        public List<EnemySpawnGroup> Wave1 = new List<EnemySpawnGroup>();
        [Min(0)] public int Wave2KillThreshold = 2;
        public List<EnemySpawnGroup> Wave2 = new List<EnemySpawnGroup>();
        [Min(0)] public int Wave3AdditionalKills = 2;
        public List<EnemySpawnGroup> Wave3 = new List<EnemySpawnGroup>();

        public int Wave3TotalKillThreshold => Mathf.Max(0, Wave2KillThreshold) + Mathf.Max(0, Wave3AdditionalKills);
    }

    [CreateAssetMenu(fileName = "SO_ChallengeWaveTable", menuName = "Goblin Revenge/Data/Challenge Wave Table")]
    public class ChallengeWaveTableSO : ScriptableObject
    {
        public List<ChallengeWaveEntry> Entries = new List<ChallengeWaveEntry>();

        public ChallengeWaveEntry GetEntry(int row, ChallengeMode mode)
        {
            return FindEntry(Entries, row, mode);
        }

        public static ChallengeWaveEntry FindDefaultEntry(int row, ChallengeMode mode)
        {
            return FindEntry(BuildDefaultEntries(), row, mode);
        }

        public static List<ChallengeWaveEntry> BuildDefaultEntries()
        {
            return new List<ChallengeWaveEntry>
            {
                CreateEntry(1, ChallengeMode.NoDamage, 0f,
                    new[] { Group(EnemyType.Soldier, 2) },
                    2, new[] { Group(EnemyType.Archer, 1), Group(EnemyType.Jester, 2) },
                    2, new[] { Group(EnemyType.Tank, 1), Group(EnemyType.Archer, 1) }),
                CreateEntry(1, ChallengeMode.Timer, 120f,
                    new[] { Group(EnemyType.Soldier, 2) },
                    2, new[] { Group(EnemyType.Archer, 1), Group(EnemyType.Tank, 1) },
                    1, new[] { Group(EnemyType.Tank, 1), Group(EnemyType.Archer, 1) }),

                CreateEntry(2, ChallengeMode.NoDamage, 0f,
                    new[] { Group(EnemyType.Soldier, 2), Group(EnemyType.Archer, 1) },
                    2, new[] { Group(EnemyType.Archer, 2), Group(EnemyType.Jester, 2) },
                    3, new[] { Group(EnemyType.DraconicKnight, 2) }),
                CreateEntry(2, ChallengeMode.Timer, 210f,
                    new[] { Group(EnemyType.Soldier, 2), Group(EnemyType.Archer, 1) },
                    2, new[] { Group(EnemyType.Tank, 2), Group(EnemyType.Archer, 2) },
                    3, new[] { Group(EnemyType.DraconicKnight, 1) }),

                CreateEntry(3, ChallengeMode.NoDamage, 0f,
                    new[] { Group(EnemyType.Tank, 2), Group(EnemyType.Archer, 1) },
                    2, new[] { Group(EnemyType.Tank, 1), Group(EnemyType.Archer, 2), Group(EnemyType.DraconicKnight, 1) },
                    3, new[] { Group(EnemyType.DraconicKnight, 2) }),
                CreateEntry(3, ChallengeMode.Timer, 300f,
                    new[] { Group(EnemyType.Tank, 2), Group(EnemyType.Archer, 1) },
                    2, new[] { Group(EnemyType.Tank, 2), Group(EnemyType.DraconicKnight, 1) },
                    3, new[] { Group(EnemyType.DraconicKnight, 2) })
            };
        }

        private static ChallengeWaveEntry FindEntry(List<ChallengeWaveEntry> list, int row, ChallengeMode mode)
        {
            if (list == null || list.Count == 0)
            {
                return null;
            }

            int clampedRow = Mathf.Clamp(row, 1, 3);
            ChallengeWaveEntry rowFallback = null;

            for (int i = 0; i < list.Count; i++)
            {
                ChallengeWaveEntry entry = list[i];
                if (entry == null || entry.Row != clampedRow)
                {
                    continue;
                }

                if (entry.Mode == mode)
                {
                    return entry;
                }

                rowFallback ??= entry;
            }

            return rowFallback ?? list[0];
        }

        private static ChallengeWaveEntry CreateEntry(
            int row,
            ChallengeMode mode,
            float timeLimitSeconds,
            EnemySpawnGroup[] wave1,
            int wave2Kills,
            EnemySpawnGroup[] wave2,
            int wave3AdditionalKills,
            EnemySpawnGroup[] wave3)
        {
            return new ChallengeWaveEntry
            {
                Row = row,
                Mode = mode,
                TimeLimitSeconds = timeLimitSeconds,
                Wave1 = new List<EnemySpawnGroup>(wave1),
                Wave2KillThreshold = wave2Kills,
                Wave2 = new List<EnemySpawnGroup>(wave2),
                Wave3AdditionalKills = wave3AdditionalKills,
                Wave3 = new List<EnemySpawnGroup>(wave3)
            };
        }

        private static EnemySpawnGroup Group(EnemyType type, int count)
        {
            return new EnemySpawnGroup { Type = type, Count = count };
        }

        private void OnValidate()
        {
            for (int i = 0; i < Entries.Count; i++)
            {
                ChallengeWaveEntry entry = Entries[i];
                if (entry == null)
                {
                    continue;
                }

                entry.Row = Mathf.Clamp(entry.Row, 1, 3);
                entry.TimeLimitSeconds = Mathf.Max(0f, entry.TimeLimitSeconds);
                entry.Wave2KillThreshold = Mathf.Max(0, entry.Wave2KillThreshold);
                entry.Wave3AdditionalKills = Mathf.Max(0, entry.Wave3AdditionalKills);
            }
        }
    }
}
