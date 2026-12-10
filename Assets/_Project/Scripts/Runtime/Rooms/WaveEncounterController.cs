using System;
using System.Collections.Generic;
using GoblinRevenge.Data;

namespace GoblinRevenge.Rooms
{
    /// <summary>
    /// Điều phối hàng chờ quái Wave 1/Wave 2, Active Cap và điều kiện thắng phòng (thuần C# để Unit Test).
    /// </summary>
    public sealed class WaveEncounterController
    {
        private readonly Queue<EnemyType> pendingQueue = new Queue<EnemyType>();
        private readonly List<EnemySpawnGroup> wave2Groups;
        private readonly List<EnemySpawnGroup> wave3Groups;
        private readonly int wave2TriggerRemainingCount;
        private readonly int wave2KillThreshold;
        private readonly int wave3KillThreshold;
        private readonly bool isChallengeMode;
        private readonly int activeCap;

        public WaveEncounterController(WaveEncounterEntry encounter, int activeCap = 8)
        {
            if (encounter == null)
            {
                throw new ArgumentNullException(nameof(encounter));
            }

            isChallengeMode = false;
            this.activeCap = Math.Max(1, activeCap);
            wave2TriggerRemainingCount = Math.Max(0, encounter.Wave2TriggerRemainingCount);
            wave2Groups = encounter.Wave2 ?? new List<EnemySpawnGroup>();
            wave3Groups = new List<EnemySpawnGroup>();
            Wave3Triggered = true;

            EnqueueGroups(encounter.Wave1);
            TotalPlanned = CountTotal(encounter.Wave1) + CountTotal(wave2Groups);

            if (wave2Groups.Count == 0 || RemainingCount <= wave2TriggerRemainingCount)
            {
                TriggerWave2();
            }
        }

        public WaveEncounterController(ChallengeWaveEntry challenge, int activeCap = 8)
        {
            if (challenge == null)
            {
                throw new ArgumentNullException(nameof(challenge));
            }

            isChallengeMode = true;
            this.activeCap = Math.Max(1, activeCap);
            wave2KillThreshold = Math.Max(0, challenge.Wave2KillThreshold);
            wave3KillThreshold = Math.Max(wave2KillThreshold, challenge.Wave3TotalKillThreshold);
            wave2Groups = challenge.Wave2 ?? new List<EnemySpawnGroup>();
            wave3Groups = challenge.Wave3 ?? new List<EnemySpawnGroup>();

            EnqueueGroups(challenge.Wave1);
            TotalPlanned = CountTotal(challenge.Wave1) + CountTotal(wave2Groups) + CountTotal(wave3Groups);

            EvaluateChallengeThresholds();
        }

        public int ActiveCap => activeCap;
        public int AliveCount { get; private set; }
        public int PendingCount => pendingQueue.Count;
        public int RemainingCount => AliveCount + pendingQueue.Count;
        public int DefeatedCount { get; private set; }
        public int TotalSpawned { get; private set; }
        public int TotalPlanned { get; }
        public bool Wave2Triggered { get; private set; }
        public bool Wave3Triggered { get; private set; }
        public bool IsCompleted => Wave2Triggered && Wave3Triggered && pendingQueue.Count == 0 && AliveCount == 0;
        public bool CanSpawnNext => pendingQueue.Count > 0 && AliveCount < activeCap;

        public bool TryDequeueNext(out EnemyType enemyType)
        {
            if (!CanSpawnNext)
            {
                enemyType = default;
                return false;
            }

            enemyType = pendingQueue.Dequeue();
            AliveCount++;
            TotalSpawned++;
            return true;
        }

        public void NotifyEnemyDefeated()
        {
            if (AliveCount > 0)
            {
                AliveCount--;
                DefeatedCount++;
            }

            if (isChallengeMode)
            {
                EvaluateChallengeThresholds();
                return;
            }

            if (!Wave2Triggered && RemainingCount <= wave2TriggerRemainingCount)
            {
                TriggerWave2();
            }
        }

        private void EvaluateChallengeThresholds()
        {
            if (!Wave2Triggered && (wave2Groups.Count == 0 || DefeatedCount >= wave2KillThreshold))
            {
                TriggerWave2();
            }

            if (Wave2Triggered && !Wave3Triggered && (wave3Groups.Count == 0 || DefeatedCount >= wave3KillThreshold))
            {
                TriggerWave3();
            }
        }

        private void TriggerWave2()
        {
            if (Wave2Triggered)
            {
                return;
            }

            Wave2Triggered = true;
            EnqueueGroups(wave2Groups);
        }

        private void TriggerWave3()
        {
            if (Wave3Triggered)
            {
                return;
            }

            Wave3Triggered = true;
            EnqueueGroups(wave3Groups);
        }

        private void EnqueueGroups(List<EnemySpawnGroup> groups)
        {
            if (groups == null)
            {
                return;
            }

            for (int i = 0; i < groups.Count; i++)
            {
                EnemySpawnGroup group = groups[i];
                for (int c = 0; c < group.Count; c++)
                {
                    pendingQueue.Enqueue(group.Type);
                }
            }
        }

        private static int CountTotal(List<EnemySpawnGroup> groups)
        {
            if (groups == null)
            {
                return 0;
            }

            int total = 0;
            for (int i = 0; i < groups.Count; i++)
            {
                total += Math.Max(0, groups[i].Count);
            }

            return total;
        }
    }
}
