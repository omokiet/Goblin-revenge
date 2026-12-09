using System.Collections.Generic;
using GoblinRevenge.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.UI
{
    /// <summary>
    /// HUD trong scene đánh nhau (IMGUI):
    /// - Thanh máu người chơi ở góc trên bên trái (có vệt máu vừa mất chạy chậm phía sau).
    /// - Thanh máu nhỏ, dẹt, hơi trong suốt trên đầu mỗi quái (IHealthReadable) để không che tầm nhìn;
    ///   tắt khi quái chết. Có tuỳ chọn chỉ hiện khi quái đã mất máu.
    /// Tự tạo (kèm PauseMenu) khi load scene có PlayerController, không cần đặt tay vào scene.
    /// </summary>
    public class CombatHud : MonoBehaviour
    {
        private const float RefHeight = 1080f;

        [Header("Thanh máu người chơi (toạ độ khung 1920x1080, neo góc trái trên)")]
        [SerializeField] private Rect playerBarRect = new Rect(32f, 28f, 470f, 76f);
        [SerializeField] private float trailDelay = 0.35f;
        [SerializeField] private float trailSpeed = 0.6f;

        [Header("Thanh máu trên đầu quái (px ở 1080p)")]
        [SerializeField] private float enemyBarWidth = 62f;
        [SerializeField] private float enemyBarHeight = 6f;
        [Tooltip("Khoảng cách (world unit) từ đỉnh hitbox lên thanh máu.")]
        [SerializeField] private float enemyBarGap = 0.12f;
        [Tooltip("Bật để chỉ hiện thanh máu khi quái đã mất máu (gọn màn hình hơn).")]
        [SerializeField] private bool hideEnemyBarWhenFull;
        [SerializeField, Range(0.2f, 1f)] private float enemyBarOpacity = 0.9f;

        private class Tracked
        {
            public MonoBehaviour Behaviour;
            public IHealthReadable Health;
            public Collider2D Body;
            public Renderer Renderer;
            public float Trail = 1f;
            public float LastPct = 1f;
            public float TrailHoldUntil;
            public float Alpha;
        }

        private readonly List<Tracked> enemies = new List<Tracked>();
        private readonly HashSet<MonoBehaviour> known = new HashSet<MonoBehaviour>();
        private PlayerController player;
        private Camera cam;
        private float nextScan;
        private float playerTrail = -1f;
        private float playerLastPct = -1f;
        private float playerTrailHoldUntil;

        // ---------------------------------------------------------------- Bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneHook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (FindFirstObjectByType<CombatHud>() != null || FindFirstObjectByType<PlayerController>() == null)
            {
                return;
            }

            var go = new GameObject("CombatHud");
            go.AddComponent<CombatHud>();
            go.AddComponent<PauseMenu>();
        }

        // ---------------------------------------------------------------- Update

        private void Update()
        {
            if (player == null)
            {
                player = FindFirstObjectByType<PlayerController>();
            }

            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 0.4f;
                ScanEnemies();
            }

            float dt = Time.unscaledDeltaTime;
            UpdatePlayerTrail(dt);

            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                Tracked e = enemies[i];
                if (e.Behaviour == null)
                {
                    known.Remove(e.Behaviour);
                    enemies.RemoveAt(i);
                    continue;
                }

                float pct = Percent(e.Health.CurrentHp, e.Health.MaxHp);
                StepTrail(ref e.Trail, ref e.LastPct, ref e.TrailHoldUntil, pct, dt);

                bool visible = e.Health.IsAlive && e.Behaviour.isActiveAndEnabled
                               && (!hideEnemyBarWhenFull || pct < 0.999f);
                e.Alpha = Mathf.MoveTowards(e.Alpha, visible ? 1f : 0f, dt * 6f);
            }
        }

        private void UpdatePlayerTrail(float dt)
        {
            if (player == null || player.playerData == null)
            {
                return;
            }

            float pct = Percent(player.currentHP, player.playerData.MaxHp);
            if (playerTrail < 0f)
            {
                playerTrail = pct;
                playerLastPct = pct;
            }

            StepTrail(ref playerTrail, ref playerLastPct, ref playerTrailHoldUntil, pct, dt);
        }

        /// <summary>Vệt máu vừa mất: đứng yên một nhịp rồi tụt dần về máu hiện tại.</summary>
        private void StepTrail(ref float trail, ref float lastPct, ref float holdUntil, float pct, float dt)
        {
            if (pct < lastPct - 0.0001f)
            {
                holdUntil = Time.unscaledTime + trailDelay;
            }

            lastPct = pct;
            if (pct >= trail)
            {
                trail = pct; // Hồi máu: không có vệt.
            }
            else if (Time.unscaledTime >= holdUntil)
            {
                trail = Mathf.MoveTowards(trail, pct, trailSpeed * dt);
            }
        }

        private void ScanEnemies()
        {
            MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null || known.Contains(mb) || !(mb is IHealthReadable health))
                {
                    continue;
                }

                known.Add(mb);
                enemies.Add(new Tracked
                {
                    Behaviour = mb,
                    Health = health,
                    Body = FindBodyCollider(mb),
                    Renderer = mb.GetComponentInChildren<SpriteRenderer>()
                });
            }
        }

        /// <summary>Hitbox thân (collider cao nhất) cho vị trí đỉnh đầu ổn định, không rung theo frame animation.</summary>
        private static Collider2D FindBodyCollider(Component owner)
        {
            Collider2D best = null;
            float bestHeight = 0f;
            foreach (Collider2D c in owner.GetComponentsInChildren<Collider2D>(true))
            {
                float h = c.bounds.size.y;
                if (h > bestHeight)
                {
                    bestHeight = h;
                    best = c;
                }
            }

            return best;
        }

        private static float Percent(float hp, float max)
        {
            return max > 0f ? Mathf.Clamp01(hp / max) : 0f;
        }

        // ---------------------------------------------------------------- Draw

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            GUI.depth = 5;
            DrawEnemyBars();
            DrawPlayerBar();
        }

        private void DrawPlayerBar()
        {
            if (player == null || player.playerData == null)
            {
                return;
            }

            float scale = Screen.height / RefHeight;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            UiThemeSO theme = GameUi.Instance != null ? GameUi.Instance.Theme : null;
            HudWidgets.HpBar(playerBarRect, theme, player.currentHP, player.playerData.MaxHp, playerTrail);

            GUI.matrix = previous;
        }

        private void DrawEnemyBars()
        {
            if (cam == null)
            {
                cam = Camera.main;
                if (cam == null)
                {
                    return;
                }
            }

            float s = Screen.height / RefHeight;
            float w = enemyBarWidth * s;
            float h = Mathf.Max(3f, enemyBarHeight * s);
            float border = Mathf.Max(1f, 1.5f * s);

            for (int i = 0; i < enemies.Count; i++)
            {
                Tracked e = enemies[i];
                if (e.Behaviour == null || e.Alpha <= 0.01f)
                {
                    continue;
                }

                Vector3 head = GetHeadPosition(e);
                Vector3 sp = cam.WorldToScreenPoint(head);
                if (sp.z < 0f)
                {
                    continue;
                }

                float a = e.Alpha * enemyBarOpacity;
                float pct = Percent(e.Health.CurrentHp, e.Health.MaxHp);
                var bar = new Rect(sp.x - w * 0.5f, Screen.height - sp.y - h, w, h);

                Fill(new Rect(bar.x - border, bar.y - border, bar.width + border * 2f, bar.height + border * 2f),
                    new Color(0.1f, 0.05f, 0.1f, a));
                Fill(bar, new Color(0.24f, 0.14f, 0.18f, a));
                if (e.Trail > pct)
                {
                    Fill(new Rect(bar.x, bar.y, bar.width * e.Trail, bar.height), new Color(1f, 0.86f, 0.55f, a));
                }

                if (pct > 0f)
                {
                    Fill(new Rect(bar.x, bar.y, bar.width * pct, bar.height), new Color(0.9f, 0.22f, 0.24f, a));
                    // Vệt sáng mảnh phía trên cho có khối.
                    Fill(new Rect(bar.x, bar.y, bar.width * pct, Mathf.Max(1f, bar.height * 0.3f)),
                        new Color(1f, 0.55f, 0.55f, a * 0.8f));
                }
            }
        }

        private Vector3 GetHeadPosition(Tracked e)
        {
            if (e.Body != null && e.Body.enabled && e.Body.gameObject.activeInHierarchy)
            {
                Bounds b = e.Body.bounds;
                return new Vector3(b.center.x, b.max.y + enemyBarGap, b.center.z);
            }

            if (e.Renderer != null)
            {
                Bounds b = e.Renderer.bounds;
                return new Vector3(b.center.x, b.max.y + enemyBarGap, b.center.z);
            }

            return e.Behaviour.transform.position + Vector3.up * 2f;
        }

        private static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
