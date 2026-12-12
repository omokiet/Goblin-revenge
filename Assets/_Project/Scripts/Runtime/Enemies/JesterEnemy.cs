using System.Collections;
using GoblinRevenge.Combat;
using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.Enemies
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class JesterEnemy : MonoBehaviour, IDamageable, IHealthReadable, IStatusTarget
    {
        // IHealthReadable: cho CombatHud vẽ thanh máu nhỏ trên đầu quái.
        public float CurrentHp => currentHP;
        public float MaxHp => maxHP;
        public bool IsAlive => currentHP > 0f && state != JesterState.Flee && state != JesterState.FallExplode && state != JesterState.Dead;
        public float DefenseValue => defense;

        private enum JesterState
        {
            Chase,
            Leap,
            Latch,
            Stunned,
            Flee,
            FallExplode,
            Dead
        }

        [Header("Data")]
        [SerializeField] private EnemyDataSO enemyData;

        [Header("Animation Clips")]
        [SerializeField] private AnimationClip runAnim;
        [SerializeField] private AnimationClip leapAnim;
        [SerializeField] private AnimationClip latchAnim;
        [SerializeField] private AnimationClip stunnedAnim;
        [SerializeField] private AnimationClip fleeAnim;
        [SerializeField] private AnimationClip fallAnim;
        [SerializeField] private AnimationClip explosionAnim;

        [Header("Targeting & Behavior (2.5D)")]
        [SerializeField] private Transform targetPlayer;
        [SerializeField] private float leapTriggerRangeX = 4.2f;
        [SerializeField] private float leapTriggerRangeY = 0.85f;
        [SerializeField] private float leapSpeedMultiplier = 1.3f;
        [SerializeField] private float leapDuration = 0.65f;
        [SerializeField] private float latchRangeX = 0.9f;
        [SerializeField] private float latchRangeY = 0.65f;
        [SerializeField] private float evadeThresholdY = 0.9f;
        [SerializeField] private float fleeDuration = 2.5f;
        [SerializeField] private Vector3 latchOffset = new Vector3(0.25f, 0.3f, 0f);
        [SerializeField] private bool spriteFacesRight = true;

        [Header("Runtime")]
        [SerializeField] private float currentHP = 35f;

        private Rigidbody2D rb;
        private Animator anim;
        private PlayerController playerController;
        private IDamageable playerDamageable;
        private string currentAnimState;

        private float maxHP = 35f;
        private float defense = 0f;
        private float speedX = 7.5f;
        private float speedY = 4.9f;
        private float bombDamage = 55f;
        private float latchDuration = 1f;
        private float counterStunDuration = 2f;
        private bool selfDestructOnEvade = true;

        private JesterState state = JesterState.Chase;
        private float facingDirection = 1f;
        private float slowMultiplier = 1f;
        private float leapDirX = 1f;
        private float leapStartY;
        private float fleeDirX = 1f;
        private Coroutine stateCoroutine;

        public static bool DidPlayerEvadeOnY(float leapStartY, float currentPlayerY, float thresholdY)
        {
            return Mathf.Abs(currentPlayerY - leapStartY) >= Mathf.Max(0f, thresholdY);
        }

        /// <summary>Kiểm tra Jester có tự nổ sau khi hết nhảy (khi bị né bằng Dash I-frame hoặc né theo trục Y).</summary>
        public static bool ShouldSelfDestructAfterLeap(
            bool selfDestructOnEvade,
            bool evadedByDash,
            float leapStartY,
            float currentPlayerY,
            float thresholdY)
        {
            return selfDestructOnEvade && (evadedByDash || DidPlayerEvadeOnY(leapStartY, currentPlayerY, thresholdY));
        }

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            anim = GetComponent<Animator>();
            LoadStatsFromData();
            currentHP = maxHP;
        }

        private void Start()
        {
            ResolvePlayerReference();
        }

        private void Update()
        {
            if (state == JesterState.Dead) return;

            if (targetPlayer == null)
            {
                ResolvePlayerReference();
                if (targetPlayer == null) return;
            }

            if (state != JesterState.Chase) return;

            Vector2 delta = targetPlayer.position - transform.position;
            UpdateFacing(delta.x);
            PlayAnimation(runAnim);

            if (Mathf.Abs(delta.x) <= leapTriggerRangeX && Mathf.Abs(delta.y) <= leapTriggerRangeY)
            {
                StartLeap(delta.x);
            }
        }

        private void FixedUpdate()
        {
            if (state == JesterState.Dead || targetPlayer == null)
            {
                rb.linearVelocity = Vector2.zero;
                return;
            }

            if (state == JesterState.Chase)
            {
                Vector2 dir = ((Vector2)(targetPlayer.position - transform.position)).normalized;
                Vector2 velocity = new Vector2(dir.x * speedX * slowMultiplier, dir.y * speedY * slowMultiplier);
                rb.MovePosition(rb.position + velocity * Time.fixedDeltaTime);
            }
            else if (state == JesterState.Flee)
            {
                Vector2 velocity = new Vector2(fleeDirX * speedX * slowMultiplier, 0f);
                rb.MovePosition(rb.position + velocity * Time.fixedDeltaTime);
            }
            else if (state != JesterState.Leap)
            {
                rb.linearVelocity = Vector2.zero;
            }
        }

        public void TakeDamage(float rawDamage, bool isHeavyAttack = false)
        {
            if (state == JesterState.Dead || state == JesterState.FallExplode) return;

            float actualDamage = DamageCalculator.ApplyDefense(rawDamage, defense);
            currentHP = Mathf.Max(0f, currentHP - actualDamage);

            if (currentHP <= 0f)
            {
                Die();
                return;
            }

            if (state == JesterState.Leap)
            {
                // Countering Jester mid-leap drops the bomb harmlessly with zero damage to the player to reward timing the counter.
                StopActiveStateCoroutine();
                stateCoroutine = StartCoroutine(PerformCounterStunThenFlee());
            }
        }

        public void ApplyStatusDamage(float damage, bool ignoreDefense)
        {
            if (!IsAlive) return;

            float actualDamage = ignoreDefense
                ? Mathf.Max(0f, damage)
                : DamageCalculator.ApplyDefense(damage, defense);

            currentHP = Mathf.Max(0f, currentHP - actualDamage);
            if (currentHP <= 0f)
            {
                Die();
            }
        }

        public void SetSlowMultiplier(float multiplier)
        {
            slowMultiplier = Mathf.Clamp(multiplier, 0.1f, 1f);
            if (anim != null) anim.speed = slowMultiplier;
        }

        private void StartLeap(float deltaX)
        {
            leapDirX = deltaX >= 0f ? 1f : -1f;
            leapStartY = transform.position.y;
            UpdateFacing(leapDirX);
            state = JesterState.Leap;
            StopActiveStateCoroutine();
            stateCoroutine = StartCoroutine(PerformLeap());
        }

        private IEnumerator PerformLeap()
        {
            PlayAnimation(leapAnim, forceRestart: true);

            float elapsed = 0f;
            float leapSpeed = speedX * leapSpeedMultiplier;
            bool evadedByDash = false;

            while (elapsed < leapDuration)
            {
                if (state != JesterState.Leap || targetPlayer == null) yield break;

                rb.MovePosition(rb.position + new Vector2(leapDirX * leapSpeed * Time.fixedDeltaTime, 0f));
                elapsed += Time.fixedDeltaTime;

                Vector2 delta = targetPlayer.position - transform.position;
                bool playerDashing = playerController != null && playerController.IsInvulnerable;
                if (Mathf.Abs(delta.x) <= latchRangeX && Mathf.Abs(delta.y) <= latchRangeY)
                {
                    if (!playerDashing)
                    {
                        stateCoroutine = StartCoroutine(PerformLatch());
                        yield break;
                    }

                    evadedByDash = true;
                }

                yield return new WaitForFixedUpdate();
            }

            if (targetPlayer != null &&
                ShouldSelfDestructAfterLeap(selfDestructOnEvade, evadedByDash, leapStartY, targetPlayer.position.y, evadeThresholdY))
            {
                stateCoroutine = StartCoroutine(PerformFallAndExplode());
                yield break;
            }

            state = JesterState.Chase;
            stateCoroutine = null;
        }

        private IEnumerator PerformLatch()
        {
            state = JesterState.Latch;
            rb.linearVelocity = Vector2.zero;
            PlayAnimation(latchAnim, forceRestart: true);

            // Jester clings to the player and locks movement/attacks for 1s (ApplyStun) before the bomb detonates.
            if (playerController != null)
            {
                playerController.ApplyStun(latchDuration);
            }

            float elapsed = 0f;
            while (elapsed < latchDuration)
            {
                if (targetPlayer == null)
                {
                    Die();
                    yield break;
                }

                transform.position = targetPlayer.position + new Vector3(latchOffset.x * facingDirection, latchOffset.y, 0f);
                elapsed += Time.deltaTime;
                yield return null;
            }

            if (playerDamageable != null)
            {
                playerDamageable.TakeDamage(bombDamage, isHeavyAttack: true);
            }

            yield return PlayExplosionAndDestroy();
        }

        private IEnumerator PerformCounterStunThenFlee()
        {
            state = JesterState.Stunned;
            rb.linearVelocity = Vector2.zero;
            PlayAnimation(stunnedAnim, forceRestart: true);

            yield return new WaitForSeconds(counterStunDuration);

            state = JesterState.Flee;
            fleeDirX = targetPlayer != null && targetPlayer.position.x > transform.position.x ? -1f : 1f;
            UpdateFacing(fleeDirX);
            PlayAnimation(fleeAnim != null ? fleeAnim : runAnim, forceRestart: true);

            yield return new WaitForSeconds(fleeDuration);

            CombatGeometry.Despawn(gameObject);
        }

        private IEnumerator PerformFallAndExplode()
        {
            state = JesterState.FallExplode;
            rb.linearVelocity = Vector2.zero;
            PlayAnimation(fallAnim, forceRestart: true);

            float fallTime = fallAnim != null ? fallAnim.length : 0.35f;
            if (fallTime > 0f) yield return new WaitForSeconds(fallTime);

            yield return PlayExplosionAndDestroy();
        }

        private IEnumerator PlayExplosionAndDestroy()
        {
            state = JesterState.Dead;
            rb.linearVelocity = Vector2.zero;
            PlayAnimation(explosionAnim, forceRestart: true);
            GoblinRevenge.Core.Sfx.Play(GoblinRevenge.Core.SfxId.Explosion);

            float explodeTime = explosionAnim != null ? explosionAnim.length : 0.4f;
            if (explodeTime > 0f) yield return new WaitForSeconds(explodeTime);

            CombatGeometry.Despawn(gameObject);
        }

        private void Die()
        {
            if (state == JesterState.Dead) return;

            state = JesterState.Dead;
            StopActiveStateCoroutine();
            if (rb != null) rb.linearVelocity = Vector2.zero;
            CombatGeometry.Despawn(gameObject);
        }

        private void StopActiveStateCoroutine()
        {
            if (stateCoroutine != null)
            {
                StopCoroutine(stateCoroutine);
                stateCoroutine = null;
            }
        }

        private void UpdateFacing(float deltaX)
        {
            if (Mathf.Abs(deltaX) < 0.05f) return;

            facingDirection = deltaX > 0f ? 1f : -1f;
            float visualDir = spriteFacesRight ? facingDirection : -facingDirection;
            Vector3 scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x) * visualDir;
            transform.localScale = scale;
        }

        private void PlayAnimation(AnimationClip clip, bool forceRestart = false)
        {
            if (anim == null || clip == null) return;
            if (!forceRestart && currentAnimState == clip.name) return;

            anim.Play(clip.name, 0, 0f);
            currentAnimState = clip.name;
        }

        private void LoadStatsFromData()
        {
            if (enemyData == null) return;

            maxHP = enemyData.MaxHp;
            defense = enemyData.Defense;
            speedX = enemyData.SpeedX;
            speedY = enemyData.SpeedY;
            bombDamage = enemyData.SpecialDamage > 0 ? enemyData.SpecialDamage : 55f;
            latchDuration = enemyData.SpecialDuration > 0f ? enemyData.SpecialDuration : 1f;
            counterStunDuration = enemyData.SecondaryDuration > 0f ? enemyData.SecondaryDuration : 2f;
            selfDestructOnEvade = enemyData.SelfDestructOnEvade;
        }

        private void ResolvePlayerReference()
        {
            if (targetPlayer == null)
            {
                playerController = FindAnyObjectByType<PlayerController>();
                if (playerController != null)
                {
                    targetPlayer = playerController.transform;
                }
            }
            else
            {
                playerController = targetPlayer.GetComponent<PlayerController>();
            }

            if (targetPlayer != null)
            {
                playerDamageable = targetPlayer.GetComponent<IDamageable>();
            }
        }
    }
}
