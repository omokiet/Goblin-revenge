using System;
using System.Collections;
using GoblinRevenge.Combat;
using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.Enemies
{
    /// <summary>
    /// Quái tinh anh Draconic Knight:
    /// - Đòn đánh thường: bổ rìu sát thương cao, không thể đỡ (Unblockable) và không bị Heavy Attack cắt chiêu.
    /// - Kỹ năng đặc biệt: tung cầu lửa (Fireball, CD 8s) gây sát thương va chạm + thiêu đốt (Burn 4 HP/giây trong 5 giây).
    /// - Áp sát nhanh: Dash lướt tới gần Player khi ở tầm trung–xa để ép cận chiến.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class DraconicKnightEnemy : MonoBehaviour, IDamageable, IHealthReadable, IStatusTarget
    {
        // IHealthReadable: cho CombatHud vẽ thanh máu trên đầu quái và WaveSpawner theo dõi sống/chết.
        public float CurrentHp => currentHP;
        public float MaxHp => maxHP;
        public bool IsAlive => !isDead && currentHP > 0f;
        public float DefenseValue => defense;
        public float SlowMultiplier => slowMultiplier;
        public bool UnblockableBasicAttack => unblockableBasicAttack;
        public bool BasicAttackInterruptedByHeavy => interruptedByHeavy;

        public static event Action<EquipmentDataSO, Vector3> OnEquipmentDropped;
        public event Action<DraconicKnightEnemy> OnDied;

        private const string DefaultIdleState = "DragonicKnight_Idle";
        private const string DefaultWalkState = "DragonicKnight_Walk";
        private const string DefaultDashState = "DragonicKnight_Dash";
        private const string DefaultSlamState = "DragonicKnight_Slam";
        private const string DefaultCastState = "DragonicKnight_Cast";

        private enum DraconicState
        {
            Chase,
            Dashing,
            AxeSlam,
            CastingFireball,
            Dead
        }

        [Header("Dữ liệu")]
        [SerializeField] private EnemyDataSO enemyData;

        [Header("Rơi đồ")]
        [SerializeField] private GameObject equipmentPickupPrefab;

        [Header("Animation Clips")]
        [SerializeField] private AnimationClip idleAnim;
        [SerializeField] private AnimationClip walkAnim;
        [SerializeField] private AnimationClip dashAnim;
        [SerializeField] private AnimationClip slamAnim;
        [SerializeField] private AnimationClip castAnim;

        [Header("Mục tiêu & Cận chiến (Bổ rìu Unblockable)")]
        [SerializeField] private Transform targetPlayer;
        [SerializeField] private Transform attackPoint;
        [SerializeField] private LayerMask playerLayers;
        [SerializeField] private float slamRangeX = 2.2f;
        [SerializeField] private float slamRangeY = 0.85f;
        [SerializeField] private float slamHitRadius = 1.25f;
        [SerializeField] private float slamHitDelay = 0.48f;
        [SerializeField] private float attackCooldown = 1.55f;
        [SerializeField] private bool spriteFacesRight = true;

        [Header("Kỹ năng đặc biệt: Fireball")]
        [SerializeField] private Transform firePoint;
        [SerializeField] private DraconicFireballProjectile fireballPrefab;
        [SerializeField] private Sprite burnEffectSprite;
        [SerializeField] private float fireballMinRangeX = 2.4f;
        [SerializeField] private float fireballMaxRangeX = 9.5f;
        [SerializeField] private float fireballAlignY = 1.25f;
        [SerializeField] private float fireballReleaseDelay = 0.45f;
        [SerializeField] private float fireballSpeed = 9.5f;
        [SerializeField] private float initialFireballDelay = 2.5f;

        [Header("Áp sát: Dash")]
        [SerializeField] private float dashMinRangeX = 3.2f;
        [SerializeField] private float dashMaxRangeX = 8.5f;
        [SerializeField] private float dashAlignY = 1.25f;
        [SerializeField] private float dashSpeed = 11.5f;
        [SerializeField] private float maxDashDuration = 0.6f;
        [SerializeField] private float dashStopDistanceX = 1.65f;
        [SerializeField] private float dashCooldown = 5.0f;
        [SerializeField] private float initialDashDelay = 2.0f;
        [SerializeField, Range(0f, 0.2f)] private float dashScreenEdgeMargin = 0.04f;
        [SerializeField] private bool chainSlamAfterDash = true;

        [Header("Runtime")]
        [SerializeField] private float currentHP;

        private Rigidbody2D rb;
        private Animator anim;
        private Camera mainCamera;
        private PlayerController playerController;
        private IDamageable playerDamageable;
        private string currentAnimState;

        private float maxHP = 260f;
        private float defense = 30f;
        private float speedX = 5.0f;
        private float speedY = 3.2f;
        private float slamDamage = 45f;
        private bool unblockableBasicAttack = true;
        private bool interruptedByHeavy = false;
        private float fireballDamage = 30f;
        private float fireballCooldown = 8f;
        private float burnDuration = 5f;
        private float burnDamagePerSecond = 4f;

        private DraconicState state = DraconicState.Chase;
        private float facingDirection = 1f;
        private float slowMultiplier = 1f;
        private bool isDead;
        private float nextAttackTime;
        private float nextFireballTime;
        private float nextDashTime;
        private Vector2 desiredMoveVelocity;
        private bool hitBoundaryDuringDash;
        private float activeDashDirX;
        private Coroutine actionCoroutine;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            anim = GetComponent<Animator>();
            mainCamera = Camera.main;
            LoadStatsFromData();
            currentHP = maxHP;
        }

        private void Start()
        {
            ResolvePlayerReference();
            nextFireballTime = Time.time + Mathf.Min(initialFireballDelay, fireballCooldown);
            nextDashTime = Time.time + Mathf.Min(initialDashDelay, dashCooldown);
        }

        private void Update()
        {
            if (isDead)
            {
                return;
            }

            if (targetPlayer == null)
            {
                ResolvePlayerReference();
                if (targetPlayer == null)
                {
                    return;
                }
            }

            if (state != DraconicState.Chase)
            {
                desiredMoveVelocity = Vector2.zero;
                return;
            }

            Vector2 deltaToPlayer = targetPlayer.position - transform.position;
            UpdateFacing(deltaToPlayer.x);

            if (IsInRange(deltaToPlayer, slamRangeX, slamRangeY))
            {
                desiredMoveVelocity = Vector2.zero;
                if (Time.time >= nextAttackTime)
                {
                    StartAction(PerformAxeSlam());
                }
                else
                {
                    PlayAnimation(idleAnim, DefaultIdleState);
                }

                return;
            }

            if (CanCastFireball(
                    deltaToPlayer,
                    fireballMinRangeX,
                    fireballMaxRangeX,
                    fireballAlignY,
                    Time.time >= nextFireballTime,
                    fireballPrefab != null))
            {
                desiredMoveVelocity = Vector2.zero;
                StartAction(PerformFireballCast());
                return;
            }

            if (CanDashToTarget(
                    deltaToPlayer,
                    dashMinRangeX,
                    dashMaxRangeX,
                    dashAlignY,
                    Time.time >= nextDashTime))
            {
                desiredMoveVelocity = Vector2.zero;
                StartAction(PerformGapCloserDash(deltaToPlayer.x >= 0f ? 1f : -1f));
                return;
            }

            Vector2 dir = deltaToPlayer.normalized;
            desiredMoveVelocity = new Vector2(dir.x * speedX * slowMultiplier, dir.y * speedY * slowMultiplier);
            PlayAnimation(walkAnim, DefaultWalkState);
        }

        private void FixedUpdate()
        {
            if (isDead || targetPlayer == null)
            {
                if (rb != null) rb.linearVelocity = Vector2.zero;
                return;
            }

            if (state != DraconicState.Chase)
            {
                if (state != DraconicState.Dashing && rb != null)
                {
                    rb.linearVelocity = Vector2.zero;
                }

                return;
            }

            if (desiredMoveVelocity.sqrMagnitude > 0.0001f)
            {
                rb.MovePosition(rb.position + desiredMoveVelocity * Time.fixedDeltaTime);
            }
            else
            {
                rb.linearVelocity = Vector2.zero;
            }
        }

        public void TakeDamage(float rawDamage, bool isHeavyAttack = false)
        {
            if (isDead)
            {
                return;
            }

            if (ShouldCancelAttackOnHeavyHit(state == DraconicState.AxeSlam, isHeavyAttack, interruptedByHeavy))
            {
                CancelActiveAction();
                nextAttackTime = Mathf.Max(nextAttackTime, Time.time + attackCooldown);
            }

            float actualDamage = DamageCalculator.ApplyDefense(rawDamage, defense);
            currentHP = Mathf.Max(0f, currentHP - actualDamage);

            if (currentHP <= 0f)
            {
                Die();
            }
        }

        public void ApplyStatusDamage(float damage, bool ignoreDefense)
        {
            if (isDead)
            {
                return;
            }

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
            if (anim != null)
            {
                anim.speed = slowMultiplier;
            }
        }

        /// <summary>Kiểm tra điều kiện thi triển cầu lửa (thuần C# để Unit Test).</summary>
        public static bool CanCastFireball(
            Vector2 deltaToPlayer,
            float minRangeX,
            float maxRangeX,
            float maxAlignY,
            bool isCooldownReady,
            bool hasPrefab)
        {
            if (!isCooldownReady || !hasPrefab)
            {
                return false;
            }

            float absX = Mathf.Abs(deltaToPlayer.x);
            float absY = Mathf.Abs(deltaToPlayer.y);
            return absX >= minRangeX && absX <= maxRangeX && absY <= maxAlignY;
        }

        /// <summary>Kiểm tra điều kiện Dash áp sát mục tiêu (thuần C# để Unit Test).</summary>
        public static bool CanDashToTarget(
            Vector2 deltaToPlayer,
            float minRangeX,
            float maxRangeX,
            float maxAlignY,
            bool isCooldownReady)
        {
            if (!isCooldownReady)
            {
                return false;
            }

            float absX = Mathf.Abs(deltaToPlayer.x);
            float absY = Mathf.Abs(deltaToPlayer.y);
            return absX >= minRangeX && absX <= maxRangeX && absY <= maxAlignY;
        }

        /// <summary>Xác định đòn bổ rìu có bị cắt khi dính Heavy Attack hay không.</summary>
        public static bool ShouldCancelAttackOnHeavyHit(
            bool isBasicAttacking,
            bool isHeavyAttack,
            bool canBeInterruptedByHeavy)
        {
            return isBasicAttacking && isHeavyAttack && canBeInterruptedByHeavy;
        }

        /// <summary>Tính vector bay ngang thẳng cho cầu lửa theo hướng mặt đã khóa lúc niệm (không đuổi theo Player).</summary>
        public static Vector2 ComputeFireballDirection(float facingX)
        {
            return new Vector2(facingX >= 0f ? 1f : -1f, 0f);
        }

        /// <summary>Gán dữ liệu EnemyDataSO bằng code (hỗ trợ Unit Test hoặc khởi tạo động).</summary>
        public void ApplyEnemyData(EnemyDataSO data)
        {
            enemyData = data;
            LoadStatsFromData();
            currentHP = maxHP;
        }

        private IEnumerator PerformAxeSlam()
        {
            state = DraconicState.AxeSlam;
            desiredMoveVelocity = Vector2.zero;
            PlayAnimation(slamAnim, DefaultSlamState, forceRestart: true);

            float speedScale = Mathf.Max(0.1f, slowMultiplier);
            float clipLength = slamAnim != null ? slamAnim.length : 0.75f;
            float hitDelay = Mathf.Min(slamHitDelay, clipLength) / speedScale;
            if (hitDelay > 0f)
            {
                yield return new WaitForSeconds(hitDelay);
            }

            GoblinRevenge.Core.Sfx.Play(GoblinRevenge.Core.SfxId.Slam, 0.7f);
            DealAxeSlamHit();

            float totalTime = clipLength / speedScale;
            float remaining = Mathf.Max(0f, totalTime - hitDelay);
            if (remaining > 0f)
            {
                yield return new WaitForSeconds(remaining);
            }

            state = DraconicState.Chase;
            nextAttackTime = Time.time + (attackCooldown / speedScale);
            actionCoroutine = null;
        }

        private IEnumerator PerformFireballCast()
        {
            state = DraconicState.CastingFireball;
            desiredMoveVelocity = Vector2.zero;
            PlayAnimation(castAnim, DefaultCastState, forceRestart: true);

            float speedScale = Mathf.Max(0.1f, slowMultiplier);
            float clipLength = castAnim != null ? castAnim.length : 0.683f;
            float releaseDelay = Mathf.Min(fireballReleaseDelay, clipLength) / speedScale;
            if (releaseDelay > 0f)
            {
                yield return new WaitForSeconds(releaseDelay);
            }

            SpawnFireball();

            float totalTime = clipLength / speedScale;
            float remaining = Mathf.Max(0f, totalTime - releaseDelay);
            if (remaining > 0f)
            {
                yield return new WaitForSeconds(remaining);
            }

            state = DraconicState.Chase;
            nextFireballTime = Time.time + fireballCooldown;
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + 0.35f);
            actionCoroutine = null;
        }

        private IEnumerator PerformGapCloserDash(float dirX)
        {
            state = DraconicState.Dashing;
            desiredMoveVelocity = Vector2.zero;
            hitBoundaryDuringDash = false;
            activeDashDirX = dirX;
            UpdateFacing(dirX);
            PlayAnimation(dashAnim != null ? dashAnim : walkAnim, DefaultDashState, forceRestart: true);

            bool closedInToTarget = false;
            float elapsed = 0f;
            int stalledSteps = 0;

            while (elapsed < maxDashDuration)
            {
                if (isDead)
                {
                    yield break;
                }

                Vector2 prevPos = rb.position;
                Vector2 moveDir = new Vector2(dirX, 0f);
                if (targetPlayer != null)
                {
                    float dy = targetPlayer.position.y - transform.position.y;
                    if (Mathf.Abs(dy) > 0.15f)
                    {
                        moveDir.y = Mathf.Clamp(dy, -0.35f, 0.35f);
                        moveDir.Normalize();
                    }
                }

                float stepDist = dashSpeed * slowMultiplier * Time.fixedDeltaTime;
                rb.MovePosition(rb.position + moveDir * stepDist);

                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;

                if (targetPlayer != null)
                {
                    Vector2 delta = targetPlayer.position - transform.position;
                    if (Mathf.Abs(delta.x) <= dashStopDistanceX && Mathf.Abs(delta.y) <= slamRangeY)
                    {
                        closedInToTarget = true;
                        break;
                    }
                }

                float moved = Vector2.Distance(rb.position, prevPos);
                stalledSteps = moved < stepDist * 0.2f ? stalledSteps + 1 : 0;

                if (hitBoundaryDuringDash || stalledSteps >= 2 || IsAtScreenEdge(dirX))
                {
                    break;
                }
            }

            hitBoundaryDuringDash = false;
            nextDashTime = Time.time + dashCooldown;

            if (chainSlamAfterDash && closedInToTarget && !isDead && targetPlayer != null)
            {
                UpdateFacing(targetPlayer.position.x - transform.position.x);
                yield return PerformAxeSlam();
                yield break;
            }

            state = DraconicState.Chase;
            actionCoroutine = null;
        }

        private void SpawnFireball()
        {
            if (fireballPrefab == null)
            {
                return;
            }

            Vector3 spawnPos = firePoint != null
                ? firePoint.position
                : transform.position + new Vector3(facingDirection * 0.9f, 0.3f, 0f);

            Vector2 dir = ComputeFireballDirection(facingDirection);
            DraconicFireballProjectile projectile = Instantiate(fireballPrefab, spawnPos, Quaternion.identity);
            GoblinRevenge.Core.Sfx.Play(GoblinRevenge.Core.SfxId.Fireball);
            projectile.Initialize(
                fireballDamage,
                burnDamagePerSecond,
                burnDuration,
                dir,
                playerLayers,
                fireballSpeed,
                burnEffectSprite);
        }

        private void DealAxeSlamHit()
        {
            if (targetPlayer == null)
            {
                return;
            }

            Vector3 origin = attackPoint != null
                ? attackPoint.position
                : transform.position + new Vector3(facingDirection * (slamRangeX * 0.6f), 0f, 0f);

            if (playerLayers.value != 0)
            {
                Collider2D hit = Physics2D.OverlapCircle(origin, slamHitRadius, playerLayers);
                if (hit != null)
                {
                    IDamageable target = hit.GetComponentInParent<IDamageable>();
                    // UnblockableBasicAttack là cờ riêng của quái; đòn thường không phải Heavy Attack của Player.
                    target?.TakeDamage(slamDamage, isHeavyAttack: false);
                }

                return;
            }

            Vector2 delta = targetPlayer.position - transform.position;
            if (IsInRange(delta, slamRangeX, slamRangeY) && playerDamageable != null)
            {
                playerDamageable.TakeDamage(slamDamage, isHeavyAttack: false);
            }
        }

        private bool IsAtScreenEdge(float dirX)
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null) return false;

            float viewportX = mainCamera.WorldToViewportPoint(transform.position).x;
            return (dirX < 0f && viewportX <= dashScreenEdgeMargin)
                || (dirX > 0f && viewportX >= 1f - dashScreenEdgeMargin);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            CheckDashBoundaryCollision(collision);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            CheckDashBoundaryCollision(collision);
        }

        private void CheckDashBoundaryCollision(Collision2D collision)
        {
            if (state != DraconicState.Dashing)
            {
                return;
            }

            if (collision.collider.GetComponentInParent<IDamageable>() != null)
            {
                return;
            }

            for (int i = 0; i < collision.contactCount; i++)
            {
                if (collision.GetContact(i).normal.x * activeDashDirX < -0.5f)
                {
                    hitBoundaryDuringDash = true;
                    return;
                }
            }
        }

        private void StartAction(IEnumerator routine)
        {
            CancelActiveAction();
            actionCoroutine = StartCoroutine(routine);
        }

        private void CancelActiveAction()
        {
            if (actionCoroutine != null)
            {
                StopCoroutine(actionCoroutine);
                actionCoroutine = null;
            }

            if (!isDead)
            {
                state = DraconicState.Chase;
            }
        }

        private void Die()
        {
            if (isDead)
            {
                return;
            }

            isDead = true;
            state = DraconicState.Dead;
            CancelActiveAction();
            desiredMoveVelocity = Vector2.zero;
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
            }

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
            Debug.Log($"[DraconicKnightEnemy] Rơi trang bị: {enemyData.DropEquipment.DisplayName}", this);
        }

        private bool IsInRange(Vector2 delta, float rangeX, float rangeY)
        {
            return Mathf.Abs(delta.x) <= rangeX && Mathf.Abs(delta.y) <= rangeY;
        }

        private void UpdateFacing(float deltaX)
        {
            if (Mathf.Abs(deltaX) < 0.05f)
            {
                return;
            }

            facingDirection = deltaX > 0f ? 1f : -1f;
            float visualDir = spriteFacesRight ? facingDirection : -facingDirection;
            Vector3 scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x) * visualDir;
            transform.localScale = scale;
        }

        private void PlayAnimation(AnimationClip clip, string fallbackStateName, bool forceRestart = false)
        {
            if (anim == null)
            {
                return;
            }

            string stateName = clip != null ? clip.name : fallbackStateName;
            if (string.IsNullOrEmpty(stateName))
            {
                return;
            }

            if (!forceRestart && currentAnimState == stateName)
            {
                return;
            }

            anim.Play(stateName, 0, 0f);
            currentAnimState = stateName;
        }

        private void LoadStatsFromData()
        {
            if (enemyData == null)
            {
                return;
            }

            maxHP = enemyData.MaxHp;
            defense = enemyData.Defense;
            speedX = enemyData.SpeedX;
            speedY = enemyData.SpeedY;
            slamDamage = enemyData.BaseDamage > 0 ? enemyData.BaseDamage : 45f;
            unblockableBasicAttack = enemyData.UnblockableBasicAttack;
            interruptedByHeavy = enemyData.BasicAttackInterruptedByHeavy;
            fireballDamage = enemyData.SpecialDamage > 0 ? enemyData.SpecialDamage : 30f;
            fireballCooldown = enemyData.SpecialCooldown > 0f ? enemyData.SpecialCooldown : 8f;
            burnDuration = enemyData.SpecialDuration > 0f ? enemyData.SpecialDuration : 5f;
            burnDamagePerSecond = enemyData.TickDamagePerSecond > 0 ? enemyData.TickDamagePerSecond : 4f;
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

        private void OnDrawGizmosSelected()
        {
            Vector3 origin = attackPoint != null
                ? attackPoint.position
                : transform.position + new Vector3(facingDirection * (slamRangeX * 0.6f), 0f, 0f);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(origin, slamHitRadius);
        }
    }
}
