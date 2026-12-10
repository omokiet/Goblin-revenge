using System.Collections;
using System.Collections.Generic;
using GoblinRevenge.Board;
using GoblinRevenge.Combat;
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
        private struct TrackedEnemy
        {
            public MonoBehaviour Behaviour;
            public IHealthReadable Health;
        }

        [Header("Dữ liệu Wave")]
        [SerializeField] private MonsterWaveTableSO waveTable;

        [Header("Vùng hành lang spawn")]
        [SerializeField] private EdgeCollider2D walkableBoundsCollider;
        [SerializeField] private float edgeInsetX = 0.7f;
        [SerializeField] private float edgeInsetY = 0.4f;
        [SerializeField] private Vector2 fallbackBoundsMin = new Vector2(-7.8f, -4.7f);
        [SerializeField] private Vector2 fallbackBoundsMax = new Vector2(7.8f, -3.4f);

        [Header("Debug / Test Mode")]
        [Tooltip("Bật để ép Row & Lần vào khi test trực tiếp trong Editor (tắt khi build thật).")]
        [SerializeField] private bool useDebugOverride;
        [SerializeField, Range(1, 3)] private int debugRow = 1;
        [SerializeField, Range(1, 3)] private int debugVisitNumber = 1;

        private readonly List<TrackedEnemy> activeEnemies = new List<TrackedEnemy>();
        private readonly List<float> yIntersections = new List<float>(8);
        private WaveEncounterController encounter;
        private PlayerController player;
        private Camera mainCamera;
        private Coroutine spawnCoroutine;
        private int spawnIndex;

        public bool IsHandlingRoom { get; private set; }
        public bool IsEncounterCompleted => encounter != null && encounter.IsCompleted;
        public bool UseDebugOverride => useDebugOverride;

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
            bool isMonsterRoom = BoardRunState.IsInRoom
                && BoardRunState.ActiveRoomTile != null
                && BoardRunState.ActiveRoomTile.Type == BoardTileType.MonsterRoom;

            if (!isMonsterRoom && !useDebugOverride)
            {
                return;
            }

            if (waveTable == null)
            {
                Debug.LogError("[WaveSpawner] Chưa gán MonsterWaveTableSO vào Inspector.", this);
                return;
            }

            int row = useDebugOverride
                ? debugRow
                : (BoardRunState.ActiveRoomRow > 0 ? BoardRunState.ActiveRoomRow : 1);
            int visit = useDebugOverride
                ? debugVisitNumber
                : (BoardRunState.ActiveMonsterVisitNumber > 0 ? BoardRunState.ActiveMonsterVisitNumber : 1);

            WaveEncounterEntry entry = waveTable.GetEncounter(row, visit);
            if (entry == null)
            {
                Debug.LogWarning($"[WaveSpawner] Không tìm thấy cấu hình Wave cho Row {row}, Lần {visit}.", this);
                return;
            }

            IsHandlingRoom = true;
            encounter = new WaveEncounterController(entry, waveTable.ActiveCap);
            player = FindAnyObjectByType<PlayerController>();

            Debug.Log($"[WaveSpawner] Bắt đầu Row {entry.Row} – Lần {entry.VisitNumber} " +
                      $"(Tổng {encounter.TotalPlanned} quái, ActiveCap {encounter.ActiveCap}).");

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

            Vector3 spawnPos = GetNextSpawnPosition();
            GameObject instance = Instantiate(prefab, spawnPos, Quaternion.identity);

            IHealthReadable health = instance.GetComponent<IHealthReadable>();
            MonoBehaviour healthMb = health as MonoBehaviour ?? instance.GetComponent<MonoBehaviour>();
            activeEnemies.Add(new TrackedEnemy
            {
                Behaviour = healthMb,
                Health = health
            });
        }

        private Vector3 GetNextSpawnPosition()
        {
            bool spawnLeft = (spawnIndex & 1) == 0;
            int laneIndex = (spawnIndex / 2) % 4;
            spawnIndex++;

            float minX = fallbackBoundsMin.x;
            float maxX = fallbackBoundsMax.x;
            bool hasPolygon = TryGetColliderHorizontalSpan(out float polyMinX, out float polyMaxX);
            if (hasPolygon)
            {
                minX = polyMinX;
                maxX = polyMaxX;
            }

            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }

            if (mainCamera != null && mainCamera.orthographic)
            {
                float halfH = mainCamera.orthographicSize;
                float halfW = halfH * mainCamera.aspect;
                float camX = mainCamera.transform.position.x;
                minX = Mathf.Max(minX, camX - halfW);
                maxX = Mathf.Min(maxX, camX + halfW);
            }

            float leftX = Mathf.Min(minX + edgeInsetX, (minX + maxX) * 0.5f);
            float rightX = Mathf.Max(maxX - edgeInsetX, (minX + maxX) * 0.5f);
            float x = spawnLeft ? leftX : rightX;

            float minY = fallbackBoundsMin.y;
            float maxY = fallbackBoundsMax.y;
            if (hasPolygon && TryGetVerticalSpanAtX(x, out float polyMinY, out float polyMaxY))
            {
                minY = polyMinY;
                maxY = polyMaxY;
            }

            float paddedMinY = minY + edgeInsetY;
            float paddedMaxY = maxY - edgeInsetY;
            if (paddedMinY > paddedMaxY)
            {
                float midY = (minY + maxY) * 0.5f;
                paddedMinY = midY;
                paddedMaxY = midY;
            }

            float t = (laneIndex + 0.5f) / 4f;
            float y = Mathf.Lerp(paddedMinY, paddedMaxY, t) + Random.Range(-0.12f, 0.12f);
            y = Mathf.Clamp(y, paddedMinY, paddedMaxY);

            return new Vector3(x, y, 0f);
        }

        private bool TryGetColliderHorizontalSpan(out float minX, out float maxX)
        {
            minX = 0f;
            maxX = 0f;
            if (walkableBoundsCollider == null || walkableBoundsCollider.pointCount < 2)
            {
                return false;
            }

            Vector2[] localPoints = walkableBoundsCollider.points;
            Transform t = walkableBoundsCollider.transform;
            minX = float.MaxValue;
            maxX = float.MinValue;

            for (int i = 0; i < localPoints.Length; i++)
            {
                float wx = t.TransformPoint(localPoints[i]).x;
                if (wx < minX) minX = wx;
                if (wx > maxX) maxX = wx;
            }

            return minX < maxX;
        }

        private bool TryGetVerticalSpanAtX(float targetX, out float minY, out float maxY)
        {
            minY = 0f;
            maxY = 0f;
            if (walkableBoundsCollider == null || walkableBoundsCollider.pointCount < 3)
            {
                return false;
            }

            Vector2[] localPoints = walkableBoundsCollider.points;
            Transform t = walkableBoundsCollider.transform;
            yIntersections.Clear();

            for (int i = 0; i < localPoints.Length; i++)
            {
                Vector3 a = t.TransformPoint(localPoints[i]);
                Vector3 b = t.TransformPoint(localPoints[(i + 1) % localPoints.Length]);

                if ((a.x <= targetX && b.x > targetX) || (b.x <= targetX && a.x > targetX))
                {
                    float ratio = (targetX - a.x) / (b.x - a.x);
                    yIntersections.Add(Mathf.Lerp(a.y, b.y, ratio));
                }
            }

            if (yIntersections.Count < 2)
            {
                return false;
            }

            minY = float.MaxValue;
            maxY = float.MinValue;
            for (int i = 0; i < yIntersections.Count; i++)
            {
                if (yIntersections[i] < minY) minY = yIntersections[i];
                if (yIntersections[i] > maxY) maxY = yIntersections[i];
            }

            return minY <= maxY;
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
