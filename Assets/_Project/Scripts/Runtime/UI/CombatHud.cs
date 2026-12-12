using System.Collections.Generic;
using GoblinRevenge.Board;
using GoblinRevenge.Combat;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using GoblinRevenge.Enemies;
using GoblinRevenge.Rooms;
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
            public EnemyStatusController Status;
            public Collider2D Body;
            public Renderer Renderer;
            public float Trail = 1f;
            public float LastPct = 1f;
            public float TrailHoldUntil;
            public float Alpha;
        }

        private class DamagePopup
        {
            public Vector3 WorldPos;
            public string Text;
            public Color Color;
            public float Age;
            public float Duration;
            public float OffsetX;
        }

        private readonly List<Tracked> enemies = new List<Tracked>();
        private readonly List<DamagePopup> popups = new List<DamagePopup>();
        private readonly HashSet<MonoBehaviour> known = new HashSet<MonoBehaviour>();
        private GUIStyle popupStyle;
        private PlayerController player;
        private RoomController roomController;
        private Camera cam;
        private float nextScan;
        private float playerTrail = -1f;
        private float playerLastPct = -1f;
        private float playerTrailHoldUntil;
        private float bossTrail = -1f;
        private float bossLastPct = -1f;
        private float bossTrailHoldUntil;

        // ---------------------------------------------------------------- Bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneHook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (FindAnyObjectByType<CombatHud>() != null || FindAnyObjectByType<PlayerController>() == null)
            {
                return;
            }

            var go = new GameObject("CombatHud");
            go.AddComponent<CombatHud>();
            go.AddComponent<PauseMenu>();
        }

        private void Start()
        {
            if (FindAnyObjectByType<BoardController>() != null)
            {
                return;
            }

            ImGuiKit.ResolveTheme();
            Music.PlayCombat();
        }

        private void OnEnable()
        {
            CombatDamageEvents.DamagePopped += HandleDamagePopped;
            CombatDamageEvents.TextPopped += HandleTextPopped;
        }

        private void OnDisable()
        {
            CombatDamageEvents.DamagePopped -= HandleDamagePopped;
            CombatDamageEvents.TextPopped -= HandleTextPopped;
        }

        private void HandleDamagePopped(Vector3 worldPos, float amount, StoneType? element)
        {
            string label = Mathf.Max(1, Mathf.RoundToInt(amount)).ToString();
            SpawnPopup(worldPos, label, CombatDamageEvents.GetElementColor(element));
        }

        private void HandleTextPopped(Vector3 worldPos, string text, Color color)
        {
            SpawnPopup(worldPos, text, color, 1.5f);
        }

        private void SpawnPopup(Vector3 worldPos, string text, Color color, float duration = 0.75f)
        {
            popups.Add(new DamagePopup
            {
                WorldPos = worldPos,
                Text = text,
                Color = color,
                Age = 0f,
                Duration = duration,
                OffsetX = Random.Range(-0.25f, 0.25f)
            });
        }

        // ---------------------------------------------------------------- Update

        private void Update()
        {
            if (player == null)
            {
                player = FindAnyObjectByType<PlayerController>();
            }

            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 0.4f;
                ScanEnemies();
                if (roomController == null)
                {
                    roomController = FindAnyObjectByType<RoomController>();
                }
            }

            float dt = Time.unscaledDeltaTime;
            UpdatePlayerTrail(dt);
            UpdateBossTrail(dt);
            UpdatePopups(dt);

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
                if (e.Status == null)
                {
                    e.Status = e.Behaviour.GetComponent<EnemyStatusController>();
                }
            }
        }

        private void UpdatePopups(float dt)
        {
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                popups[i].Age += dt;
                if (popups[i].Age >= popups[i].Duration)
                {
                    popups.RemoveAt(i);
                }
            }
        }

        private void UpdatePlayerTrail(float dt)
        {
            if (player == null || player.playerData == null)
            {
                return;
            }

            float pct = Percent(player.currentHP, player.EffectiveMaxHp);
            if (playerTrail < 0f)
            {
                playerTrail = pct;
                playerLastPct = pct;
            }

            StepTrail(ref playerTrail, ref playerLastPct, ref playerTrailHoldUntil, pct, dt);
        }

        private void UpdateBossTrail(float dt)
        {
            KingBoss boss = KingBoss.Active;
            if (boss == null)
            {
                bossTrail = -1f;
                return;
            }

            float pct = Percent(boss.CurrentHp, boss.MaxHp);
            if (bossTrail < 0f)
            {
                bossTrail = pct;
                bossLastPct = pct;
            }

            StepTrail(ref bossTrail, ref bossLastPct, ref bossTrailHoldUntil, pct, dt);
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
            MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null || known.Contains(mb) || !(mb is IHealthReadable health))
                {
                    continue;
                }

                // Boss có thanh máu lớn riêng ở cuối màn hình.
                if (mb is KingBoss)
                {
                    known.Add(mb);
                    continue;
                }

                known.Add(mb);
                enemies.Add(new Tracked
                {
                    Behaviour = mb,
                    Health = health,
                    Status = mb.GetComponent<EnemyStatusController>(),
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
            DrawDamagePopups();
            DrawPlayerBar();
            DrawChallengeHud();
            DrawBossBar();
        }

        /// <summary>Thanh máu Boss King ở cuối màn hình: tên, phase, vệt máu vừa mất, vạch 50% chuyển phase.</summary>
        private void DrawBossBar()
        {
            KingBoss boss = KingBoss.Active;
            if (boss == null || !boss.IsAlive)
            {
                return;
            }

            Matrix4x4 previous = ImGuiKit.PushCentered();
            var frame = new Rect(ImGuiKit.RefWidth * 0.5f - 520f, ImGuiKit.RefHeight - 96f, 1040f, 42f);
            Fill(ImGuiKit.Grow(frame, 4f), new Color(0.08f, 0.04f, 0.06f, 0.9f));
            Fill(frame, new Color(0.22f, 0.08f, 0.08f, 0.95f));

            float pct = Percent(boss.CurrentHp, boss.MaxHp);
            float trail = Mathf.Max(pct, bossTrail);
            Fill(new Rect(frame.x, frame.y, frame.width * trail, frame.height), new Color(1f, 0.85f, 0.55f, 0.9f));
            Color fillColor = boss.Phase >= 2 ? new Color(0.95f, 0.38f, 0.1f, 1f) : new Color(0.78f, 0.12f, 0.16f, 1f);
            Fill(new Rect(frame.x, frame.y, frame.width * pct, frame.height), fillColor);
            Fill(new Rect(frame.x, frame.y, frame.width * pct, frame.height * 0.3f), new Color(1f, 1f, 1f, 0.18f));

            // Vạch 50%: mốc chuyển Phase 2.
            Fill(new Rect(frame.x + frame.width * 0.5f - 1.5f, frame.y - 4f, 3f, frame.height + 8f), new Color(1f, 0.85f, 0.35f, 0.9f));

            string phaseText = boss.Phase >= 2 ? "PHASE 2" : "PHASE 1";
            ImGuiKit.OutlinedText(new Rect(frame.x, frame.y - 48f, frame.width, 44f), $"{boss.DisplayName.ToUpper()}  ·  {phaseText}", 30,
                new Color(1f, 0.85f, 0.4f, 1f), 2.5f);
            ImGuiKit.Text(frame, $"{Mathf.CeilToInt(boss.CurrentHp)} / {Mathf.CeilToInt(boss.MaxHp)}", 22, Color.white);
            ImGuiKit.PopMatrix(previous);
        }

        public static string FormatCountdown(float remainingSeconds)
        {
            int totalSeconds = Mathf.CeilToInt(Mathf.Max(0f, remainingSeconds));
            return $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
        }

        private void DrawChallengeHud()
        {
            if (roomController == null || !roomController.IsChallengeActive)
            {
                return;
            }

            UiThemeSO theme = GameUi.Instance != null ? GameUi.Instance.Theme : null;
            Matrix4x4 previous = ImGuiKit.PushCentered();

            var box = new Rect(ImGuiKit.RefWidth * 0.5f - 230f, 24f, 460f, 74f);
            if (theme != null && theme.PanelWood != null)
            {
                ImGuiKit.Panel(box, theme.PanelWood, theme.PanelBorder, 32f);
            }
            else
            {
                ImGuiKit.Tint(box, Texture2D.whiteTexture, new Color(0.12f, 0.07f, 0.12f, 0.85f));
            }

            if (roomController.ActiveChallengeMode == ChallengeMode.NoDamage)
            {
                ImGuiKit.OutlinedText(box, "THỬ THÁCH: KHÔNG MẤT MÁU", 28, ImGuiKit.Gold, 2f);
            }
            else
            {
                Color timerColor = roomController.RemainingChallengeTime <= 15f
                    ? new Color(1f, 0.35f, 0.35f, 1f)
                    : ImGuiKit.Cream;
                string label = $"THỬ THÁCH THỜI GIAN  {FormatCountdown(roomController.RemainingChallengeTime)}";
                ImGuiKit.OutlinedText(box, label, 28, timerColor, 2f);
            }

            if (!string.IsNullOrEmpty(roomController.ChallengeBannerOverride))
            {
                var banner = new Rect(ImGuiKit.RefWidth * 0.5f - 320f, 190f, 640f, 104f);
                if (theme != null && theme.BannerRed != null)
                {
                    ImGuiKit.Tex(banner, theme.BannerRed);
                }
                else
                {
                    ImGuiKit.Tint(banner, Texture2D.whiteTexture, new Color(0.45f, 0.08f, 0.08f, 0.92f));
                }

                ImGuiKit.OutlinedText(banner, roomController.ChallengeBannerOverride, 34, ImGuiKit.Cream, 3f);
            }

            ImGuiKit.PopMatrix(previous);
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
            HudWidgets.HpBar(playerBarRect, theme, player.currentHP, player.EffectiveMaxHp, playerTrail);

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

                if (e.Status != null)
                {
                    DrawEnemyStatusBadges(bar, e.Status, a, s);
                }
            }
        }

        private void DrawEnemyStatusBadges(Rect bar, EnemyStatusController status, float alpha, float s)
        {
            var badges = new List<(Sprite icon, Color color, string text)>(4);
            if (status.IsBurning) badges.Add((status.FireIcon, CombatDamageEvents.GetElementColor(StoneType.Fire), string.Empty));
            if (status.IsSlowed) badges.Add((status.IceIcon, CombatDamageEvents.GetElementColor(StoneType.Ice), string.Empty));
            if (status.PoisonStacksCount > 0) badges.Add((status.PoisonIcon, CombatDamageEvents.GetElementColor(StoneType.Poison), $"x{status.PoisonStacksCount}"));
            if (status.IsShocked) badges.Add((status.LightningIcon, CombatDamageEvents.GetElementColor(StoneType.Lightning), string.Empty));

            if (badges.Count == 0)
            {
                return;
            }

            float size = Mathf.Max(12f, 18f * s);
            float gap = Mathf.Max(2f, 4f * s);
            float totalW = badges.Count * size + (badges.Count - 1) * gap;
            float startX = bar.center.x - totalW * 0.5f;
            float y = bar.y - size - Mathf.Max(3f, 4f * s);

            for (int i = 0; i < badges.Count; i++)
            {
                var b = badges[i];
                var r = new Rect(startX + i * (size + gap), y, size, size);
                Fill(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), new Color(0f, 0f, 0f, alpha * 0.7f));
                if (b.icon != null && b.icon.texture != null)
                {
                    DrawSprite(r, b.icon, new Color(1f, 1f, 1f, alpha));
                }
                else
                {
                    Color c = b.color;
                    c.a = alpha;
                    Fill(r, c);
                }

                if (!string.IsNullOrEmpty(b.text))
                {
                    EnsurePopupStyle(s);
                    popupStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(11f * s));
                    popupStyle.normal.textColor = new Color(1f, 1f, 1f, alpha);
                    GUI.Label(new Rect(r.x, r.y - size * 0.45f, size + 12f, size), b.text, popupStyle);
                }
            }
        }

        private void DrawDamagePopups()
        {
            if (popups.Count == 0)
            {
                return;
            }

            if (cam == null)
            {
                cam = Camera.main;
                if (cam == null) return;
            }

            float s = Screen.height / RefHeight;
            EnsurePopupStyle(s);

            for (int i = 0; i < popups.Count; i++)
            {
                DamagePopup p = popups[i];
                float t = Mathf.Clamp01(p.Age / p.Duration);
                Vector3 world = p.WorldPos + new Vector3(p.OffsetX, t * 0.9f, 0f);
                Vector3 sp = cam.WorldToScreenPoint(world);
                if (sp.z < 0f) continue;

                float alpha = 1f - t * t;
                var rect = new Rect(sp.x - 45f * s, Screen.height - sp.y - 16f * s, 90f * s, 32f * s);

                popupStyle.normal.textColor = new Color(0f, 0f, 0f, alpha * 0.85f);
                GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), p.Text, popupStyle);

                Color c = p.Color;
                c.a = alpha;
                popupStyle.normal.textColor = c;
                GUI.Label(rect, p.Text, popupStyle);
            }
        }

        private void EnsurePopupStyle(float s)
        {
            if (popupStyle == null)
            {
                popupStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold
                };
            }

            popupStyle.fontSize = Mathf.Max(14, Mathf.RoundToInt(22f * s));
        }

        private static void DrawSprite(Rect rect, Sprite sprite, Color tint)
        {
            Texture2D tex = sprite.texture;
            Rect tr = sprite.textureRect;
            var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(rect, tex, uv);
            GUI.color = old;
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
