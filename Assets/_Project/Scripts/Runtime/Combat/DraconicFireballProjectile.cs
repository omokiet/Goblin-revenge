using UnityEngine;

namespace GoblinRevenge.Combat
{
    /// <summary>
    /// Đạn cầu lửa của Draconic Knight: bay theo hướng đã ngắm, gây sát thương va chạm
    /// và áp dụng hiệu ứng thiêu đốt (Burn DoT) lên Player khi trúng.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class DraconicFireballProjectile : MonoBehaviour
    {
        [Header("Thông số bay")]
        [SerializeField] private float defaultSpeed = 9.5f;
        [SerializeField] private float maxLifetime = 3.5f;
        [SerializeField] private bool spriteFacesRight = true;
        [SerializeField] private float screenMargin = 0.08f;

        private float impactDamage;
        private float burnDamagePerSecond;
        private float burnDuration;
        private Vector2 moveDirection = Vector2.right;
        private float speed;
        private LayerMask targetLayers;
        private Sprite burnEffectSprite;
        private Camera mainCamera;
        private bool hasHit;
        private float despawnTime;

        public void Initialize(
            float damage,
            float burnDps,
            float burnTime,
            Vector2 direction,
            LayerMask playerLayers,
            float overrideSpeed = 0f,
            Sprite burnSprite = null)
        {
            impactDamage = Mathf.Max(0f, damage);
            burnDamagePerSecond = Mathf.Max(0f, burnDps);
            burnDuration = Mathf.Max(0f, burnTime);
            moveDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            targetLayers = playerLayers;
            speed = overrideSpeed > 0f ? overrideSpeed : defaultSpeed;
            burnEffectSprite = burnSprite;
            hasHit = false;
            despawnTime = Time.time + maxLifetime;

            ApplyVisualOrientation();
        }

        private void OnEnable()
        {
            mainCamera = Camera.main;

            if (despawnTime <= 0f)
            {
                despawnTime = Time.time + maxLifetime;
            }

            if (speed <= 0f)
            {
                speed = defaultSpeed;
            }
        }

        private void Update()
        {
            transform.position += (Vector3)(moveDirection * (speed * Time.deltaTime));

            if (Time.time >= despawnTime || IsOutsideScreenBounds())
            {
                Destroy(gameObject);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (hasHit || other == null)
            {
                return;
            }

            IDamageable target = other.GetComponentInParent<IDamageable>();
            if (target == null)
            {
                return;
            }

            if (targetLayers.value != 0)
            {
                if ((targetLayers.value & (1 << other.gameObject.layer)) == 0)
                {
                    return;
                }
            }
            else
            {
                PlayerController owner = other.GetComponentInParent<PlayerController>();
                // Bỏ qua BoxCollider2D rắn ở dưới chân Player để chỉ nhận va chạm vào Hitbox thân người.
                if (owner == null || !other.isTrigger)
                {
                    return;
                }
            }

            PlayerController player = other.GetComponentInParent<PlayerController>();
            if (player != null && player.IsInvulnerable)
            {
                // Player đang có i-frame từ Dash: cầu lửa lướt qua không gây sát thương.
                return;
            }

            hasHit = true;
            target.TakeDamage(impactDamage, isHeavyAttack: false);

            if (burnDamagePerSecond > 0f && burnDuration > 0f)
            {
                GameObject targetGo = player != null ? player.gameObject : other.gameObject;
                PlayerBurnStatus burnStatus = PlayerBurnStatus.GetOrAdd(targetGo);
                if (burnStatus != null)
                {
                    burnStatus.ApplyBurn(burnDamagePerSecond, burnDuration, burnEffectSprite);
                }
            }

            Destroy(gameObject);
        }

        private bool IsOutsideScreenBounds()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }

            if (mainCamera == null)
            {
                return false;
            }

            float viewportX = mainCamera.WorldToViewportPoint(transform.position).x;
            return (moveDirection.x < 0f && viewportX < -screenMargin)
                || (moveDirection.x > 0f && viewportX > 1f + screenMargin);
        }

        private void ApplyVisualOrientation()
        {
            float horizontalSign = moveDirection.x >= 0f ? 1f : -1f;
            float visualDir = spriteFacesRight ? horizontalSign : -horizontalSign;
            Vector3 scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x) * visualDir;
            transform.localScale = scale;
        }
    }
}
