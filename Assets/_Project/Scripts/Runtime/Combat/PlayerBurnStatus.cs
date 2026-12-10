using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.Combat
{
    /// <summary>
    /// Quản lý hiệu ứng thiêu đốt (Burn DoT) gắn lên Player khi trúng Fireball của Draconic Knight.
    /// Mỗi giây gây sát thương một lần trong thời gian hiệu lực và tự xóa khi hết giờ hoặc mục tiêu chết.
    /// </summary>
    public class PlayerBurnStatus : MonoBehaviour
    {
        private const string BurnVisualObjectName = "BurnEffectVisual";

        private PlayerController player;
        private IStatusTarget fallbackStatusTarget;
        private IHealthReadable fallbackHealth;
        private SpriteRenderer burnVisualRenderer;

        private float remainingDuration;
        private float tickTimer;
        private float damagePerSecond;

        public bool IsBurning => remainingDuration > 0f;
        public float RemainingDuration => remainingDuration;
        public float DamagePerSecond => damagePerSecond;

        public static PlayerBurnStatus GetOrAdd(GameObject targetObject)
        {
            if (targetObject == null)
            {
                return null;
            }

            if (!targetObject.TryGetComponent(out PlayerBurnStatus status))
            {
                status = targetObject.AddComponent<PlayerBurnStatus>();
            }

            return status;
        }

        private void Awake()
        {
            ResolveTargets();
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>
        /// Kích hoạt hoặc làm mới hiệu ứng thiêu đốt (giữ mức sát thương/giây cao nhất, không cộng dồn vô hạn).
        /// </summary>
        public void ApplyBurn(float dps, float duration, Sprite effectSprite = null)
        {
            if (dps <= 0f || duration <= 0f)
            {
                return;
            }

            ResolveTargets();
            if (!IsTargetAlive())
            {
                return;
            }

            bool wasBurning = IsBurning;
            damagePerSecond = wasBurning ? Mathf.Max(damagePerSecond, dps) : dps;
            remainingDuration = Mathf.Max(remainingDuration, duration);

            if (!wasBurning || tickTimer <= 0f)
            {
                tickTimer = 1f;
            }

            UpdateBurnVisual(effectSprite, active: true);
        }

        /// <summary>Cập nhật đếm thời gian thiêu đốt theo bước thời gian dt (tách hàm riêng để Unit Test được).</summary>
        public void Tick(float dt)
        {
            if (!IsBurning || dt <= 0f)
            {
                return;
            }

            ResolveTargets();
            if (!IsTargetAlive())
            {
                ClearBurn();
                return;
            }

            remainingDuration -= dt;
            tickTimer -= dt;

            while (tickTimer <= 0f && IsTargetAlive())
            {
                tickTimer += 1f;
                float dealt = DealBurnTickDamage();
                if (dealt > 0f)
                {
                    CombatDamageEvents.RaiseDamage(transform.position + Vector3.up * 1.2f, dealt, StoneType.Fire);
                }

                if (!IsTargetAlive())
                {
                    ClearBurn();
                    return;
                }
            }

            if (remainingDuration <= 0f)
            {
                ClearBurn();
            }
        }

        public void ClearBurn()
        {
            remainingDuration = 0f;
            tickTimer = 0f;
            damagePerSecond = 0f;
            UpdateBurnVisual(null, active: false);
        }

        private float DealBurnTickDamage()
        {
            if (player != null)
            {
                return player.ApplyStatusDamage(damagePerSecond, ignoreDefense: false);
            }

            if (fallbackStatusTarget != null)
            {
                float actual = DamageCalculator.ApplyDefense(damagePerSecond, fallbackStatusTarget.DefenseValue);
                fallbackStatusTarget.ApplyStatusDamage(damagePerSecond, ignoreDefense: false);
                return actual;
            }

            return 0f;
        }

        private bool IsTargetAlive()
        {
            if (player != null)
            {
                return player.currentHP > 0f;
            }

            if (fallbackHealth != null)
            {
                return fallbackHealth.IsAlive;
            }

            return fallbackStatusTarget != null;
        }

        private void ResolveTargets()
        {
            if (player == null)
            {
                player = GetComponent<PlayerController>();
            }

            if (player == null && fallbackStatusTarget == null)
            {
                fallbackStatusTarget = GetComponent<IStatusTarget>();
                fallbackHealth = GetComponent<IHealthReadable>();
            }
        }

        private void UpdateBurnVisual(Sprite effectSprite, bool active)
        {
            if (!active)
            {
                if (burnVisualRenderer != null)
                {
                    burnVisualRenderer.enabled = false;
                }

                return;
            }

            if (effectSprite == null)
            {
                return;
            }

            if (burnVisualRenderer == null)
            {
                Transform existing = transform.Find(BurnVisualObjectName);
                GameObject visualGo = existing != null ? existing.gameObject : new GameObject(BurnVisualObjectName);
                visualGo.transform.SetParent(transform, false);
                visualGo.transform.localPosition = new Vector3(0f, 0.2f, 0f);
                burnVisualRenderer = visualGo.GetComponent<SpriteRenderer>();
                if (burnVisualRenderer == null)
                {
                    burnVisualRenderer = visualGo.AddComponent<SpriteRenderer>();
                }

                SpriteRenderer ownerRenderer = GetComponentInChildren<SpriteRenderer>();
                if (ownerRenderer != null)
                {
                    burnVisualRenderer.sortingLayerID = ownerRenderer.sortingLayerID;
                    burnVisualRenderer.sortingOrder = ownerRenderer.sortingOrder + 5;
                }
            }

            burnVisualRenderer.sprite = effectSprite;
            burnVisualRenderer.enabled = true;
        }
    }
}
