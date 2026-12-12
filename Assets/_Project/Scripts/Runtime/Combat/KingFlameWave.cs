using GoblinRevenge.Core;
using UnityEngine;

namespace GoblinRevenge.Combat
{
    /// <summary>Hàm tiện ích vị trí chân nhân vật (đáy collider rắn) để so làn đi giữa các nhân vật khác kích thước.</summary>
    public static class CombatGeometry
    {
        /// <summary>Điểm giữa đáy collider rắn (không trigger) trên chính object; không có thì lấy transform.position.</summary>
        public static Vector2 GetFootPoint(Component owner)
        {
            if (owner == null)
            {
                return Vector2.zero;
            }

            Collider2D[] colliders = owner.GetComponents<Collider2D>();
            Collider2D fallbackTrigger = null;
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider2D c = colliders[i];
                if (c == null || !c.enabled)
                {
                    continue;
                }

                if (!c.isTrigger)
                {
                    Bounds b = c.bounds;
                    return new Vector2(b.center.x, b.min.y);
                }

                fallbackTrigger ??= c;
            }

            if (fallbackTrigger != null)
            {
                Bounds b = fallbackTrigger.bounds;
                return new Vector2(b.center.x, b.min.y);
            }

            return owner.transform.position;
        }

        /// <summary>Kiểm tra mục tiêu có đang ở phía trước hướng mặt hiện tại (chừa một khoảng lệch nhỏ cho vùng cận chiến).</summary>
        public static bool IsTargetInFront(Vector2 deltaToTarget, float facingDirection, float backTolerance = 0.4f)
        {
            float dir = facingDirection >= 0f ? 1f : -1f;
            return deltaToTarget.x * dir >= -Mathf.Max(0f, backTolerance);
        }

        /// <summary>Hủy object an toàn trong cả PlayMode (Destroy) lẫn EditMode test (SetActive(false)).</summary>
        public static void Despawn(GameObject target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Object.Destroy(target);
            }
            else
            {
                target.SetActive(false);
            }
        }

        /// <summary>Kiểm tra điểm nằm trong đa giác khép kín (ray casting).</summary>
        public static bool IsPointInPolygon(Vector2[] polygon, Vector2 point)
        {
            if (polygon == null || polygon.Length < 3)
            {
                return true;
            }

            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[j];
                bool crossesY = (a.y > point.y) != (b.y > point.y);
                if (!crossesY)
                {
                    continue;
                }

                float intersectX = (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x;
                if (point.x < intersectX)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        /// <summary>Kéo điểm bên ngoài đa giác về điểm gần nhất trên cạnh cộng thêm khoảng đệm vào trong.</summary>
        public static Vector2 ClampPointToPolygon(Vector2[] polygon, Vector2 point, float inwardMargin = 0.04f)
        {
            if (IsPointInPolygon(polygon, point))
            {
                return point;
            }

            Vector2 closest = point;
            float bestSqrDist = float.MaxValue;
            for (int i = 0; i < polygon.Length; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % polygon.Length];
                Vector2 ab = b - a;
                float lenSqr = ab.sqrMagnitude;
                float t = lenSqr > 0.000001f
                    ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / lenSqr)
                    : 0f;
                Vector2 projection = a + ab * t;
                float sqrDist = (projection - point).sqrMagnitude;
                if (sqrDist < bestSqrDist)
                {
                    bestSqrDist = sqrDist;
                    closest = projection;
                }
            }

            Vector2 inward = closest - point;
            if (inward.sqrMagnitude > 0.000001f && inwardMargin > 0f)
            {
                Vector2 nudged = closest + inward.normalized * inwardMargin;
                if (IsPointInPolygon(polygon, nudged))
                {
                    return nudged;
                }
            }

            return closest;
        }

        /// <summary>Tìm và chuyển đổi đa giác EdgeCollider2D của vùng sàn (Walkable/Wallablezone) sang tọa độ world.</summary>
        public static Vector2[] ResolveWalkablePolygon()
        {
            EdgeCollider2D[] edges = Object.FindObjectsByType<EdgeCollider2D>(FindObjectsSortMode.None);
            EdgeCollider2D chosen = null;
            for (int i = 0; i < edges.Length; i++)
            {
                EdgeCollider2D edge = edges[i];
                if (edge == null || edge.pointCount < 3) continue;

                string objName = edge.gameObject.name;
                if (objName.IndexOf("Walkable", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || objName.IndexOf("Wallable", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    chosen = edge;
                    break;
                }

                if (chosen == null) chosen = edge;
            }

            if (chosen == null) return null;

            Vector2[] localPoints = chosen.points;
            Transform t = chosen.transform;
            var worldPolygon = new Vector2[localPoints.Length];
            for (int i = 0; i < localPoints.Length; i++)
            {
                worldPolygon[i] = t.TransformPoint(localPoints[i]);
            }

            return worldPolygon;
        }
    }

    /// <summary>
    /// Sóng lửa của Boss King (Flame Decree): lướt trên mặt đất theo hướng cho trước, chạm Player gây sát thương + Bỏng.
    /// Dash (i-frame) lướt xuyên qua được. Tự tạo bằng code, không cần prefab.
    /// </summary>
    public class KingFlameWave : MonoBehaviour
    {
        private Vector2 direction;
        private float speed;
        private float damage;
        private float burnDps;
        private float burnDuration;
        private float lifetime;
        private float age;
        private float hitHalfWidth = 0.7f;
        private float hitHalfHeight = 0.45f;
        private bool hasHit;
        private PlayerController player;
        private SpriteRenderer spriteRenderer;
        private Vector3 baseScale;
        private Sprite[] frames;
        private const float FrameRate = 12f;

        public static KingFlameWave Spawn(
            Vector2 footPosition,
            Vector2 moveDirection,
            float moveSpeed,
            float hitDamage,
            float burnDamagePerSecond,
            float burnTime,
            float maxLifetime = 2.6f,
            string sortingLayer = "Characters",
            Sprite[] animationFrames = null)
        {
            var go = new GameObject("KingFlameWave");
            go.transform.position = new Vector3(footPosition.x, footPosition.y, 0f);

            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            bool hasArt = animationFrames != null && animationFrames.Length > 0 && animationFrames[0] != null;
            renderer.sprite = hasArt ? animationFrames[0] : ProceduralSprites.FlameWave;
            renderer.sortingLayerName = sortingLayer;
            renderer.sortingOrder = 40;

            KingFlameWave wave = go.AddComponent<KingFlameWave>();
            wave.spriteRenderer = renderer;
            wave.direction = moveDirection.sqrMagnitude > 0.0001f ? moveDirection.normalized : Vector2.right;
            wave.speed = Mathf.Max(0.5f, moveSpeed);
            wave.damage = Mathf.Max(0f, hitDamage);
            wave.burnDps = Mathf.Max(0f, burnDamagePerSecond);
            wave.burnDuration = Mathf.Max(0f, burnTime);
            wave.lifetime = Mathf.Max(0.2f, maxLifetime);
            if (hasArt)
            {
                // Sprite sóng lửa của King (king_fx_flame_wave) rộng hơn bản vẽ bằng code.
                wave.frames = animationFrames;
                wave.hitHalfWidth = 0.9f;
            }

            // Lưỡi lửa hướng về phía trước.
            float flip = wave.direction.x >= 0f ? 1f : -1f;
            wave.baseScale = new Vector3(flip, 1f, 1f);
            go.transform.localScale = wave.baseScale;
            return wave;
        }

        private void Start()
        {
            player = FindAnyObjectByType<PlayerController>();
            Sfx.Play(SfxId.FlameWave, 0.8f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            transform.position += (Vector3)(direction * (speed * dt));

            // Lửa bập bùng (đổi khung nếu có art) + mờ dần cuối đời.
            if (frames != null && spriteRenderer != null)
            {
                spriteRenderer.sprite = frames[(int)(age * FrameRate) % frames.Length];
            }

            float flicker = frames != null ? 1f : 1f + Mathf.Sin(age * 28f) * 0.08f;
            transform.localScale = new Vector3(baseScale.x, baseScale.y * flicker, 1f);
            if (spriteRenderer != null)
            {
                float fade = Mathf.Clamp01((lifetime - age) / 0.35f);
                Color c = spriteRenderer.color;
                c.a = fade;
                spriteRenderer.color = c;
            }

            if (!hasHit)
            {
                TryHitPlayer();
            }

            if (age >= lifetime)
            {
                Destroy(gameObject);
            }
        }

        private void TryHitPlayer()
        {
            if (player == null || player.currentHP <= 0f)
            {
                return;
            }

            Vector2 foot = CombatGeometry.GetFootPoint(player);
            Vector2 pos = transform.position;
            if (Mathf.Abs(foot.x - pos.x) > hitHalfWidth || Mathf.Abs(foot.y - pos.y) > hitHalfHeight)
            {
                return;
            }

            if (player.IsInvulnerable)
            {
                // Dash i-frame: lửa lướt qua không gây sát thương.
                return;
            }

            hasHit = true;
            player.TakeDamage(damage, isHeavyAttack: false);
            if (burnDps > 0f && burnDuration > 0f)
            {
                PlayerBurnStatus burn = PlayerBurnStatus.GetOrAdd(player.gameObject);
                if (burn != null)
                {
                    burn.ApplyBurn(burnDps, burnDuration);
                }
            }
        }
    }
}
