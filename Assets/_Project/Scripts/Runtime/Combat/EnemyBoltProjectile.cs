using UnityEngine;

namespace GoblinRevenge.Combat
{
    // shortcut: uses Instantiate/Destroy instead of pooling; switch to pool if active projectiles exceed ~30.
    [RequireComponent(typeof(Collider2D))]
    public class EnemyBoltProjectile : MonoBehaviour
    {
        [SerializeField] private float defaultSpeed = 11f;
        [SerializeField] private float maxLifetime = 3f;

        private float damage;
        private float directionX = 1f;
        private float speed;
        private LayerMask targetLayers;
        private bool hasHit;
        private float despawnTime;

        public void Initialize(float boltDamage, float dirX, LayerMask playerLayers, float overrideSpeed = 0f)
        {
            damage = Mathf.Max(0f, boltDamage);
            directionX = dirX >= 0f ? 1f : -1f;
            targetLayers = playerLayers;
            speed = overrideSpeed > 0f ? overrideSpeed : defaultSpeed;
            hasHit = false;
            despawnTime = Time.time + maxLifetime;

            Vector3 scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x) * directionX;
            transform.localScale = scale;
        }

        private void OnEnable()
        {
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
            transform.position += new Vector3(directionX * speed * Time.deltaTime, 0f, 0f);

            if (Time.time >= despawnTime)
            {
                Destroy(gameObject);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (hasHit) return;

            if (targetLayers.value != 0)
            {
                if ((targetLayers.value & (1 << other.gameObject.layer)) == 0) return;
            }
            else if (other.GetComponentInParent<PlayerController>() == null)
            {
                return;
            }

            IDamageable target = other.GetComponentInParent<IDamageable>();
            if (target == null) return;

            hasHit = true;
            target.TakeDamage(damage, isHeavyAttack: false);
            Destroy(gameObject);
        }
    }
}
