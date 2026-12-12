using System.Collections;
using System.Collections.Generic;
using GoblinRevenge.Board;
using GoblinRevenge.Combat;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.Rooms
{
    /// <summary>
    /// Spawn quái theo bảng Wave (Row 1–3 × Lần vào 1–3) ở 2 mép trái/phải hành lang,
    /// giãn cách 0.35s–0.5s và giữ tối đa 7–9 quái sống đồng thời.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class WaveSpawner : MonoBehaviour
    {
        public readonly struct FootColliderInfo
        {
            public readonly Vector2 Offset;
            public readonly Vector2 HalfSize;
            public readonly float MaxHorizontalReach;

            public FootColliderInfo(Vector2 offset, Vector2 size)
            {
                Offset = offset;
                HalfSize = new Vector2(Mathf.Max(0f, size.x * 0.5f), Mathf.Max(0f, size.y * 0.5f));
                MaxHorizontalReach = Mathf.Abs(offset.x) + HalfSize.x;
            }
        }

        private struct TrackedEnemy
        {
            public MonoBehaviour Behaviour;
            public IHealthReadable Health;
        }

        public enum DebugRoomKind
        {
            MonsterRoom,
            ChallengeNoDamage,
            ChallengeTimer,
            Boss
        }

        [Header("Dữ liệu Wave")]
        [SerializeField] private MonsterWaveTableSO waveTable;
        [SerializeField] private ChallengeWaveTableSO challengeWaveTable;

        [Header("Vùng hành lang spawn")]
        [SerializeField] private EdgeCollider2D walkableBoundsCollider;
        [SerializeField] private float edgeInsetX = 0.7f;
        [SerializeField] private float edgeInsetY = 0.4f;
        [SerializeField] private Vector2 fallbackBoundsMin = new Vector2(-7.8f, -4.7f);
        [SerializeField] private Vector2 fallbackBoundsMax = new Vector2(7.8f, -3.4f);

        [Header("Debug / Test Mode")]
        [Tooltip("Bật để ép Row & Lần vào khi test trực tiếp trong Editor (tắt khi build thật).")]
        [SerializeField] private bool useDebugOverride;
        [SerializeField] private DebugRoomKind debugRoomKind = DebugRoomKind.MonsterRoom;
        [SerializeField, Range(1, 3)] private int debugRow = 1;
        [SerializeField, Range(1, 3)] private int debugVisitNumber = 1;

        private readonly List<TrackedEnemy> activeEnemies = new List<TrackedEnemy>();
        private WaveEncounterController encounter;
        private PlayerController player;
        private Camera mainCamera;
        private Coroutine spawnCoroutine;
        private int spawnIndex;

        public bool IsHandlingRoom { get; private set; }
        public bool IsChallengeRoom { get; private set; }
        public bool IsBossRoom { get; private set; }
        public ChallengeMode ActiveChallengeMode { get; private set; }
        public float ChallengeTimeLimit { get; private set; }
        public WaveEncounterController Encounter => encounter;
        public bool IsEncounterCompleted => encounter != null && encounter.IsCompleted;
        public bool UseDebugOverride => useDebugOverride || RoomTestSession.BossTest;

        private void Awake()
        {
            mainCamera = Camera.main;
            if (walkableBoundsCollider == null)
            {
                GameObject zone = GameObject.Find("Wallablezone");
                if (zone != null)
                {
                    walkableBoundsCollider = zone.GetComponent<EdgeCollider2D>();
                }
            }
        }

        private void Start()
        {
            bool fromBoard = BoardRunState.IsInRoom && BoardRunState.ActiveRoomTile != null;
            // Ignore scene debug overrides during board runs so leftover Inspector toggles cannot hijack Row 2-3 rooms.
            // Test phòng Boss từ Editor (Goblin Revenge/Test) được ưu tiên hơn cài đặt debug trong scene.
            bool allowDebug = (useDebugOverride || RoomTestSession.BossTest) && !BoardRunState.IsInRoom;
            DebugRoomKind roomKind = RoomTestSession.BossTest ? DebugRoomKind.Boss : debugRoomKind;

            if (fromBoard)
            {
                int row = BoardRunState.ActiveRoomRow > 0 ? BoardRunState.ActiveRoomRow : 1;
                if (BoardRunState.ActiveRoomTile.Type == BoardTileType.MonsterRoom)
                {
                    int visit = BoardRunState.ActiveMonsterVisitNumber > 0 ? BoardRunState.ActiveMonsterVisitNumber : 1;
                    StartMonsterEncounter(row, visit);
                }
                else if (BoardRunState.ActiveRoomTile.Type == BoardTileType.ChallengeRoom)
                {
                    ChallengeMode mode = Random.value < 0.5f ? ChallengeMode.NoDamage : ChallengeMode.Timer;
                    ConfigureChallengeEncounter(row, mode, startSpawnLoop: true);
                }
                else if (BoardRunState.ActiveRoomTile.Type == BoardTileType.Boss)
                {
                    StartBossEncounter();
                }

                return;
            }

            if (!allowDebug)
            {
                return;
            }

            if (roomKind == DebugRoomKind.MonsterRoom)
            {
                StartMonsterEncounter(debugRow, debugVisitNumber);
            }
            else if (roomKind == DebugRoomKind.Boss)
            {
                StartBossEncounter();
            }
            else
            {
                ChallengeMode mode = roomKind == DebugRoomKind.ChallengeTimer
                    ? ChallengeMode.Timer
                    : ChallengeMode.NoDamage;
                ConfigureChallengeEncounter(debugRow, mode, startSpawnLoop: true);
            }
        }

        public bool ConfigureChallengeEncounter(int row, ChallengeMode mode, bool startSpawnLoop = false)
        {
            ChallengeWaveTableSO table = challengeWaveTable != null
                ? challengeWaveTable
                : (waveTable != null ? waveTable.ChallengeTable : null);
            ChallengeWaveEntry entry = table != null
                ? table.GetEntry(row, mode)
                : ChallengeWaveTableSO.FindDefaultEntry(row, mode);

            if (entry == null)
            {
                Debug.LogWarning($"[WaveSpawner] Không tìm thấy cấu hình Thử thách cho Row {row}, Mode {mode}.", this);
                return false;
            }

            if (startSpawnLoop && waveTable == null)
            {
                Debug.LogError("[WaveSpawner] Chưa gán MonsterWaveTableSO vào Inspector.", this);
                return false;
            }

            int cap = waveTable != null ? waveTable.ActiveCap : 8;
            IsHandlingRoom = true;
            IsChallengeRoom = true;
            ActiveChallengeMode = entry.Mode;
            ChallengeTimeLimit = entry.Mode == ChallengeMode.Timer ? entry.TimeLimitSeconds : 0f;
            encounter = new WaveEncounterController(entry, cap);
            player = FindAnyObjectByType<PlayerController>();

            if (startSpawnLoop)
            {
                StopSpawning();
                spawnCoroutine = StartCoroutine(SpawnLoop());
            }

            return true;
        }

        public void StopSpawning()
        {
            if (spawnCoroutine != null)
            {
                StopCoroutine(spawnCoroutine);
                spawnCoroutine = null;
            }
        }

        /// <summary>Phòng Boss (Ô 31): chỉ 1 Boss King, spawn ở mép phải hành lang.</summary>
        public bool StartBossEncounter()
        {
            if (waveTable == null)
            {
                Debug.LogError("[WaveSpawner] Chưa gán MonsterWaveTableSO vào Inspector.", this);
                return false;
            }

            var entry = new WaveEncounterEntry
            {
                Row = 3,
                VisitNumber = 1,
                Wave1 = new List<EnemySpawnGroup> { new EnemySpawnGroup { Type = EnemyType.King, Count = 1 } },
                Wave2TriggerRemainingCount = 0,
                Wave2 = new List<EnemySpawnGroup>()
            };

            IsHandlingRoom = true;
            IsChallengeRoom = false;
            IsBossRoom = true;
            ActiveChallengeMode = ChallengeMode.NoDamage;
            ChallengeTimeLimit = 0f;
            encounter = new WaveEncounterController(entry, waveTable.ActiveCap);
            player = FindAnyObjectByType<PlayerController>();
            spawnIndex = 1; // Bắt đầu từ mép phải, đối diện người chơi.

            Debug.Log("[WaveSpawner] Bắt đầu trận Boss King.");
            StopSpawning();
            spawnCoroutine = StartCoroutine(SpawnLoop());
            return true;
        }

        private void StartMonsterEncounter(int row, int visit)
        {
            if (waveTable == null)
            {
                Debug.LogError("[WaveSpawner] Chưa gán MonsterWaveTableSO vào Inspector.", this);
                return;
            }

            WaveEncounterEntry entry = waveTable.GetEncounter(row, visit);
            if (entry == null)
            {
                Debug.LogWarning($"[WaveSpawner] Không tìm thấy cấu hình Wave cho Row {row}, Lần {visit}.", this);
                return;
            }

            IsHandlingRoom = true;
            IsChallengeRoom = false;
            ActiveChallengeMode = ChallengeMode.NoDamage;
            ChallengeTimeLimit = 0f;
            encounter = new WaveEncounterController(entry, waveTable.ActiveCap);
            player = FindAnyObjectByType<PlayerController>();

            Debug.Log($"[WaveSpawner] Bắt đầu Row {entry.Row} – Lần {entry.VisitNumber} " +
                      $"(Tổng {encounter.TotalPlanned} quái, ActiveCap {encounter.ActiveCap}).");

            StopSpawning();
            spawnCoroutine = StartCoroutine(SpawnLoop());
        }

        private void Update()
        {
            if (!IsHandlingRoom || encounter == null)
            {
                return;
            }

            for (int i = activeEnemies.Count - 1; i >= 0; i--)
            {
                TrackedEnemy tracked = activeEnemies[i];
                bool deadOrGone = tracked.Behaviour == null
                    || (tracked.Health != null && !tracked.Health.IsAlive);

                if (!deadOrGone)
                {
                    continue;
                }

                activeEnemies.RemoveAt(i);
                encounter.NotifyEnemyDefeated();
                Sfx.Play(SfxId.EnemyDie, 0.8f);
            }
        }

        private IEnumerator SpawnLoop()
        {
            while (!encounter.IsCompleted)
            {
                if (player != null && player.currentHP <= 0f)
                {
                    yield break;
                }

                if (encounter.CanSpawnNext && encounter.TryDequeueNext(out EnemyType nextType))
                {
                    SpawnEnemy(nextType);
                    float delay = Random.Range(waveTable.MinStaggerDelay, waveTable.MaxStaggerDelay);
                    if (delay > 0f)
                    {
                        yield return new WaitForSeconds(delay);
                    }

                    continue;
                }

                yield return null;
            }

            spawnCoroutine = null;
        }

        private void SpawnEnemy(EnemyType enemyType)
        {
            GameObject prefab = waveTable.ResolvePrefab(enemyType, out bool usedFallback);
            if (prefab == null)
            {
                Debug.LogError($"[WaveSpawner] Không có Prefab cho {enemyType} và cũng không có FallbackEnemyPrefab.", this);
                encounter.NotifyEnemyDefeated();
                return;
            }

            if (usedFallback)
            {
                Debug.LogWarning($"[WaveSpawner] {enemyType} chưa có Prefab riêng, dùng tạm {prefab.name}.", this);
            }

            Vector3 spawnPos = GetNextSpawnPosition(prefab);
            GameObject instance = Instantiate(prefab, spawnPos, Quaternion.identity);

            IHealthReadable health = instance.GetComponent<IHealthReadable>();
            MonoBehaviour healthMb = health as MonoBehaviour ?? instance.GetComponent<MonoBehaviour>();
            activeEnemies.Add(new TrackedEnemy
            {
                Behaviour = healthMb,
                Health = health
            });
        }

        private Vector3 GetNextSpawnPosition(GameObject prefab)
        {
            bool spawnLeft = (spawnIndex & 1) == 0;
            int laneIndex = (spawnIndex / 2) % 4;
            spawnIndex++;

            FootColliderInfo foot = ExtractFootColliderInfo(prefab);
            Vector2[] worldPolygon = GetWorldPolygon();

            bool hasCameraBounds = false;
            float camMinX = 0f;
            float camMaxX = 0f;
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }

            if (mainCamera != null && mainCamera.orthographic)
            {
                hasCameraBounds = true;
                float halfW = mainCamera.orthographicSize * mainCamera.aspect;
                float camX = mainCamera.transform.position.x;
                camMinX = camX - halfW;
                camMaxX = camX + halfW;
            }

            float laneJitter = Random.Range(-0.12f, 0.12f);
            return ComputeSpawnPosition(
                worldPolygon,
                foot,
                spawnLeft,
                laneIndex,
                laneJitter,
                edgeInsetX,
                edgeInsetY,
                fallbackBoundsMin,
                fallbackBoundsMax,
                hasCameraBounds,
                camMinX,
                camMaxX);
        }

        public static FootColliderInfo ExtractFootColliderInfo(GameObject prefab)
        {
            if (prefab == null)
            {
                return default;
            }

            BoxCollider2D[] colliders = prefab.GetComponents<BoxCollider2D>();
            BoxCollider2D chosen = null;
            for (int i = 0; i < colliders.Length; i++)
            {
                BoxCollider2D candidate = colliders[i];
                if (candidate == null || !candidate.enabled)
                {
                    continue;
                }

                if (!candidate.isTrigger)
                {
                    chosen = candidate;
                    break;
                }

                chosen ??= candidate;
            }

            if (chosen == null)
            {
                return default;
            }

            Vector3 localScale = prefab.transform.localScale;
            Vector2 scale = new Vector2(Mathf.Abs(localScale.x), Mathf.Abs(localScale.y));
            return new FootColliderInfo(
                Vector2.Scale(chosen.offset, scale),
                Vector2.Scale(chosen.size, scale));
        }

        public static Vector3 ComputeSpawnPosition(
            Vector2[] worldPolygon,
            FootColliderInfo foot,
            bool spawnLeft,
            int laneIndex,
            float laneJitter,
            float edgeInsetX,
            float edgeInsetY,
            Vector2 fallbackMin,
            Vector2 fallbackMax,
            bool hasCameraBounds = false,
            float camMinX = 0f,
            float camMaxX = 0f)
        {
            float minX = fallbackMin.x;
            float maxX = fallbackMax.x;
            bool hasPolygon = TryGetHorizontalSpan(worldPolygon, out float polyMinX, out float polyMaxX);
            if (hasPolygon)
            {
                minX = polyMinX;
                maxX = polyMaxX;
            }

            if (hasCameraBounds)
            {
                minX = Mathf.Max(minX, camMinX);
                maxX = Mathf.Min(maxX, camMaxX);
            }

            float marginX = Mathf.Max(edgeInsetX, foot.MaxHorizontalReach + 0.15f);
            float centerX = (minX + maxX) * 0.5f;
            float leftX = Mathf.Min(minX + marginX, centerX);
            float rightX = Mathf.Max(maxX - marginX, centerX);
            float x = spawnLeft ? leftX : rightX;

            float minY = fallbackMin.y;
            float maxY = fallbackMax.y;
            if (hasPolygon)
            {
                // Dịch dần vào tâm nếu mép dốc quá hẹp so với chiều cao collider chân.
                const int maxStepCount = 8;
                float minRequiredSpan = foot.HalfSize.y * 2f + 0.24f;
                for (int step = 0; step <= maxStepCount; step++)
                {
                    float candidateX = Mathf.Lerp(x, centerX, step / (float)maxStepCount);
                    if (TryGetVerticalSpanForWidth(worldPolygon, candidateX, foot.MaxHorizontalReach, out float spanMinY, out float spanMaxY))
                    {
                        minY = spanMinY;
                        maxY = spanMaxY;
                        x = candidateX;
                        if (spanMaxY - spanMinY >= minRequiredSpan)
                        {
                            break;
                        }
                    }
                }
            }

            float padY = foot.HalfSize.y + edgeInsetY;
            if (minY + padY > maxY - padY)
            {
                padY = foot.HalfSize.y + 0.12f;
            }

            float paddedMinY = minY + padY;
            float paddedMaxY = maxY - padY;
            if (paddedMinY > paddedMaxY)
            {
                float midY = (minY + maxY) * 0.5f;
                paddedMinY = midY;
                paddedMaxY = midY;
            }

            float t = (Mathf.Abs(laneIndex) % 4 + 0.5f) / 4f;
            float footCenterY = Mathf.Lerp(paddedMinY, paddedMaxY, t) + laneJitter;
            footCenterY = Mathf.Clamp(footCenterY, paddedMinY, paddedMaxY);

            return new Vector3(x, footCenterY - foot.Offset.y, 0f);
        }

        private Vector2[] GetWorldPolygon()
        {
            if (walkableBoundsCollider == null || walkableBoundsCollider.pointCount < 2)
            {
                return null;
            }

            Vector2[] localPoints = walkableBoundsCollider.points;
            Transform t = walkableBoundsCollider.transform;
            var worldPoints = new Vector2[localPoints.Length];
            for (int i = 0; i < localPoints.Length; i++)
            {
                worldPoints[i] = t.TransformPoint(localPoints[i]);
            }

            return worldPoints;
        }

        private static bool TryGetHorizontalSpan(Vector2[] worldPolygon, out float minX, out float maxX)
        {
            minX = 0f;
            maxX = 0f;
            if (worldPolygon == null || worldPolygon.Length < 2)
            {
                return false;
            }

            minX = float.MaxValue;
            maxX = float.MinValue;
            for (int i = 0; i < worldPolygon.Length; i++)
            {
                float wx = worldPolygon[i].x;
                if (wx < minX) minX = wx;
                if (wx > maxX) maxX = wx;
            }

            return minX < maxX;
        }

        private static bool TryGetVerticalSpanForWidth(
            Vector2[] worldPolygon,
            float centerX,
            float horizontalReach,
            out float minY,
            out float maxY)
        {
            if (!TryGetVerticalSpanAtX(worldPolygon, centerX, out minY, out maxY))
            {
                return false;
            }

            if (horizontalReach <= 0.001f)
            {
                return true;
            }

            if (!TryGetVerticalSpanAtX(worldPolygon, centerX - horizontalReach, out float leftMinY, out float leftMaxY))
            {
                return false;
            }

            minY = Mathf.Max(minY, leftMinY);
            maxY = Mathf.Min(maxY, leftMaxY);

            if (!TryGetVerticalSpanAtX(worldPolygon, centerX + horizontalReach, out float rightMinY, out float rightMaxY))
            {
                return false;
            }

            minY = Mathf.Max(minY, rightMinY);
            maxY = Mathf.Min(maxY, rightMaxY);

            return minY <= maxY;
        }

        public static bool TryGetVerticalSpanAtX(Vector2[] worldPolygon, float targetX, out float minY, out float maxY)
        {
            minY = 0f;
            maxY = 0f;
            if (worldPolygon == null || worldPolygon.Length < 3)
            {
                return false;
            }

            float foundMin = float.MaxValue;
            float foundMax = float.MinValue;
            int hits = 0;

            for (int i = 0; i < worldPolygon.Length; i++)
            {
                Vector2 a = worldPolygon[i];
                Vector2 b = worldPolygon[(i + 1) % worldPolygon.Length];

                if ((a.x <= targetX && b.x > targetX) || (b.x <= targetX && a.x > targetX))
                {
                    float ratio = (targetX - a.x) / (b.x - a.x);
                    float y = Mathf.Lerp(a.y, b.y, ratio);
                    if (y < foundMin) foundMin = y;
                    if (y > foundMax) foundMax = y;
                    hits++;
                }
            }

            if (hits < 2 || foundMin > foundMax)
            {
                return false;
            }

            minY = foundMin;
            maxY = foundMax;
            return true;
        }

        private void OnDisable()
        {
            if (spawnCoroutine != null)
            {
                StopCoroutine(spawnCoroutine);
                spawnCoroutine = null;
            }
        }
    }
}
