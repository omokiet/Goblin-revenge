using System;
using System.Collections;
using GoblinRevenge.Combat;
using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.Enemies
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class SoldierEnemy : MonoBehaviour, IDamageable, IHealthReadable, IStatusTarget
    {
        // IHealthReadable: cho CombatHud vẽ thanh máu nhỏ trên đầu quái.
        public float CurrentHp => currentHP;
        public float MaxHp => maxHP;
        public bool IsAlive => !isDead && currentHP > 0f;
        public float DefenseValue => defense;

        public static event Action<EquipmentDataSO, Vector3> OnEquipmentDropped;
        public event Action<SoldierEnemy> OnDied;

        [Header("=== DỮ LIỆU SCRIPTABLE OBJECT ===")]
        [SerializeField] private EnemyDataSO enemyData;

        [Header("=== LOOT / RƠI ĐỒ ===")]
        [SerializeField] private GameObject equipmentPickupPrefab;

        [Header("=== ANIMATION CLIPS ===")]
        [SerializeField] private AnimationClip idleAnim;
        [SerializeField] private AnimationClip walkAnim;
        [SerializeField] private AnimationClip attackAnim;
        [SerializeField] private AnimationClip guardAnim;
        [SerializeField] private AnimationClip hurtAnim;
        [SerializeField] private AnimationClip stunAnim;

        [Header("=== MỤC TIÊU & TẦM ĐÁNH (2.5D) ===")]
        [SerializeField] private Transform targetPlayer;
        [SerializeField] private Transform attackPoint;
        [SerializeField] private float attackRangeX = 1.6f;
        [SerializeField] private float attackRangeY = 0.65f;
        [SerializeField] private float attackHitRadius = 1.0f;
        [SerializeField] private float attackHitDelay = 0.28f;
        [SerializeField] private float attackCooldown = 1.4f;
        [SerializeField] private LayerMask playerLayers;
        [SerializeField] private bool spriteFacesRight = true;

        [Header("=== GUARD & STUN ===")]
        [SerializeField, Range(0f, 1f)] private float guardTriggerChance = 0.45f;
        [SerializeField] private float guardDuration = 1.5f;
        [SerializeField] private float hurtLockTime = 0.25f;

        [Header("=== CHỈ SỐ HIỆN TẠI (RUNTIME) ===")]
        [SerializeField] private float currentHP;

        private Rigidbody2D rb;
        private Animator anim;
        private PlayerController playerController;
        private IDamageable playerDamageable;
        private string currentAnimState;

        private float maxHP = 75f;
        private float defense = 10f;
        private float speedX = 4.0f;
        private float speedY = 2.6f;
        private float baseDamage = 22f;
        private bool interruptedByHeavy = true;
        private float guardCooldown = 4f;
        private float guardBreakStunDuration = 2f;

        private const float DefenseConstantK = 100f;

        private float facingDirection = 1f;
        private float slowMultiplier = 1f;
        private bool isAttacking;
        private bool isGuarding;
        private bool isStunned;
        private bool isHurt;
        private bool isDead;
        private bool wasPlayerAttackingLastFrame;

        private float nextAttackTime;
        private float nextGuardTime;
        private Coroutine actionCoroutine;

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
            if (isDead) return;

            if (targetPlayer == null)
            {
                ResolvePlayerReference();
                if (targetPlayer == null) return;
            }

            CheckReactiveGuard();

            if (isStunned || isGuarding || isHurt || isAttacking) return;

            Vector2 delta = targetPlayer.position - transform.position;
            UpdateFacing(delta.x);

            if (IsInAttackRange(delta))
            {
                if (Time.time >= nextAttackTime)
                {
                    actionCoroutine = StartCoroutine(PerformNormalAttack());
                }
                else
                {
                    PlayAnimation(idleAnim);
                }
            }
            else
            {
                PlayAnimation(walkAnim);
            }
        }

        private void FixedUpdate()
        {
            if (isDead || isStunned || isGuarding || isHurt || isAttacking || targetPlayer == null)
            {
                rb.linearVelocity = Vector2.zero;
                return;
            }

            Vector2 delta = targetPlayer.position - transform.position;
            if (IsInAttackRange(delta))
            {
                rb.linearVelocity = Vector2.zero;
                return;
            }

            Vector2 dir = delta.normalized;
            Vector2 velocity = new Vector2(dir.x * speedX * slowMultiplier, dir.y * speedY * slowMultiplier);
            rb.MovePosition(rb.position + velocity * Time.fixedDeltaTime);
        }

        public void ApplyStatusDamage(float damage, bool ignoreDefense)
        {
            if (isDead) return;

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

        public void TakeDamage(float rawDamage, bool isHeavyAttack = false)
        {
            if (isDead) return;

            if (isGuarding)
            {
                if (isHeavyAttack)
                {
                    GoblinRevenge.Core.Sfx.Play(GoblinRevenge.Core.SfxId.GuardBreak);
                    BreakGuardAndStun();
                    ApplyHpDamage(rawDamage);
                }
                else
                {
                    // Guard chặn toàn bộ Light Attack trong chuỗi combo
                    PlayAnimation(guardAnim, forceRestart: true);
                }
                return;
            }

            // Nếu chưa vào Guard nhưng đạt đủ điều kiện khi Player tung đòn nhẹ
            if (!isHeavyAttack && !isStunned && !isAttacking && !isHurt && Time.time >= nextGuardTime)
            {
                if (UnityEngine.Random.value < guardTriggerChance)
                {
                    StartGuard();
                    return;
                }
            }

            if (isAttacking && isHeavyAttack && interruptedByHeavy)
            {
                CancelCurrentAction();
            }

            ApplyHpDamage(rawDamage);

            if (!isDead && !isStunned && !isAttacking)
            {
                CancelCurrentAction();
                actionCoroutine = StartCoroutine(PerformHurt());
            }
        }

        private void CheckReactiveGuard()
        {
            if (playerController == null) return;

            bool playerAttackingNow = playerController.IsAttacking;
            bool justStartedAttack = playerAttackingNow && !wasPlayerAttackingLastFrame;
            wasPlayerAttackingLastFrame = playerAttackingNow;

            if (!justStartedAttack) return;
            if (isStunned || isGuarding || isAttacking || isHurt) return;
            if (Time.time < nextGuardTime) return;

            Vector2 delta = targetPlayer.position - transform.position;
            if (Mathf.Abs(delta.x) <= attackRangeX * 1.5f && Mathf.Abs(delta.y) <= attackRangeY * 1.5f)
            {
                if (UnityEngine.Random.value < guardTriggerChance)
                {
                    StartGuard();
                }
            }
        }

        private void StartGuard()
        {
            CancelCurrentAction();
            nextGuardTime = Time.time + guardCooldown;
            actionCoroutine = StartCoroutine(PerformGuard());
        }

        private IEnumerator PerformGuard()
        {
            isGuarding = true;
            if (targetPlayer != null)
            {
                UpdateFacing(targetPlayer.position.x - transform.position.x);
            }

            PlayAnimation(guardAnim, forceRestart: true);
            yield return new WaitForSeconds(guardDuration);

            isGuarding = false;
            actionCoroutine = null;
        }

        private void BreakGuardAndStun()
        {
            CancelCurrentAction();
            isGuarding = false;
            actionCoroutine = StartCoroutine(PerformStun(guardBreakStunDuration));
        }

        private IEnumerator PerformStun(float duration)
        {
            isStunned = true;
            PlayAnimation(stunAnim, forceRestart: true);
            yield return new WaitForSeconds(duration);

            isStunned = false;
            actionCoroutine = null;
        }

        private IEnumerator PerformNormalAttack()
        {
            isAttacking = true;
            PlayAnimation(attackAnim, forceRestart: true);

            float hitDelay = Mathf.Min(attackHitDelay, attackAnim != null ? attackAnim.length : attackHitDelay);
            if (hitDelay > 0f)
            {
                yield return new WaitForSeconds(hitDelay);
            }

            DealDamageToPlayer();

            float totalDuration = attackAnim != null ? attackAnim.length : 0.68f;
            float remaining = Mathf.Max(0f, totalDuration - hitDelay);
            if (remaining > 0f)
            {
                yield return new WaitForSeconds(remaining);
            }

            isAttacking = false;
            nextAttackTime = Time.time + (attackCooldown / Mathf.Max(0.1f, slowMultiplier));
            actionCoroutine = null;
        }

        private IEnumerator PerformHurt()
        {
            isHurt = true;
            PlayAnimation(hurtAnim, forceRestart: true);
            yield return new WaitForSeconds(hurtLockTime);

            isHurt = false;
            actionCoroutine = null;
        }

        private void DealDamageToPlayer()
        {
            if (playerDamageable == null || targetPlayer == null) return;

            Vector3 origin = attackPoint != null
                ? attackPoint.position
                : transform.position + new Vector3(facingDirection * (attackRangeX * 0.6f), 0f, 0f);

            if (playerLayers.value != 0)
            {
                Collider2D hit = Physics2D.OverlapCircle(origin, attackHitRadius, playerLayers);
                if (hit != null)
                {
                    IDamageable target = hit.GetComponentInParent<IDamageable>();
                    target?.TakeDamage(baseDamage, false);
                }
                return;
            }

            // Fallback nếu chưa cấu hình Player LayerMask
            Vector2 delta = targetPlayer.position - transform.position;
            if (IsInAttackRange(delta))
            {
                playerDamageable.TakeDamage(baseDamage, false);
            }
        }

        private void ApplyHpDamage(float rawDamage)
        {
            float def = Mathf.Max(0f, defense);
            float actualDamage = rawDamage * (DefenseConstantK / (DefenseConstantK + def));
            currentHP = Mathf.Max(0f, currentHP - actualDamage);

            if (currentHP <= 0f)
            {
                Die();
            }
        }

        private void Die()
        {
            if (isDead) return;

            isDead = true;
            CancelCurrentAction();
            rb.linearVelocity = Vector2.zero;

            TryDropEquipment();
            OnDied?.Invoke(this);

            Destroy(gameObject);
        }

        private void TryDropEquipment()
        {
            if (enemyData == null || enemyData.DropEquipment == null || enemyData.DropChance <= 0f)
            {
                return;
            }

            if (UnityEngine.Random.value >= enemyData.DropChance)
            {
                return;
            }

            if (equipmentPickupPrefab != null)
            {
                Instantiate(equipmentPickupPrefab, transform.position, Quaternion.identity);
            }

            OnEquipmentDropped?.Invoke(enemyData.DropEquipment, transform.position);
            Debug.Log($"[SoldierEnemy] Rơi trang bị: {enemyData.DropEquipment.DisplayName}", this);
        }

        private void CancelCurrentAction()
        {
            if (actionCoroutine != null)
            {
                StopCoroutine(actionCoroutine);
                actionCoroutine = null;
            }

            isAttacking = false;
            isGuarding = false;
            isHurt = false;
            isStunned = false;
        }

        private bool IsInAttackRange(Vector2 delta)
        {
            return Mathf.Abs(delta.x) <= attackRangeX && Mathf.Abs(delta.y) <= attackRangeY;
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
            baseDamage = enemyData.BaseDamage;
            interruptedByHeavy = enemyData.BasicAttackInterruptedByHeavy;
            guardCooldown = enemyData.SpecialCooldown > 0f ? enemyData.SpecialCooldown : 4f;
            guardBreakStunDuration = enemyData.SpecialDuration > 0f ? enemyData.SpecialDuration : 2f;
        }

        private void ResolvePlayerReference()
        {
            if (targetPlayer == null)
            {
                playerController = FindFirstObjectByType<PlayerController>();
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

        private void OnDrawGizmosSelected()
        {
            Vector3 origin = attackPoint != null
                ? attackPoint.position
                : transform.position + new Vector3(facingDirection * (attackRangeX * 0.6f), 0f, 0f);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(origin, attackHitRadius);
        }
    }
}
