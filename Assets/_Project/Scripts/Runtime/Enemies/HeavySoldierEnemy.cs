using System;
using System.Collections;
using System.Collections.Generic;
using GoblinRevenge.Combat;
using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.Enemies
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class HeavySoldierEnemy : MonoBehaviour, IDamageable, IHealthReadable, IStatusTarget
    {
        // IHealthReadable: cho CombatHud vẽ thanh máu trên đầu quái.
        public float CurrentHp => currentHP;
        public float MaxHp => maxHP;
        public bool IsAlive => !isDead && currentHP > 0f;
        public float DefenseValue => defense;
        public ArcherEnemy ProtectedArcher => protectedArcher;
        public bool CanUseCharge => !HasLivingAllyArcher();

        public event Action<HeavySoldierEnemy> OnDied;

        private enum TankState
        {
            MoveOrGuard,
            Attacking,
            Charging,
            Dead
        }

        [Header("Data")]
        [SerializeField] private EnemyDataSO enemyData;

        [Header("Loot")]
        [SerializeField] private GameObject equipmentPickupPrefab;

        [Header("Animation Clips")]
        [SerializeField] private AnimationClip idleAnim;
        [SerializeField] private AnimationClip walkAnim;
        [SerializeField] private AnimationClip slamAnim;
        [SerializeField] private AnimationClip shieldBashAnim;
        [SerializeField] private AnimationClip chargeSprintAnim;
        [SerializeField] private AnimationClip chargeHitAnim;

        [Header("Targeting & Attack Ranges (2.5D)")]
        [SerializeField] private Transform targetPlayer;
        [SerializeField] private Transform attackPoint;
        [SerializeField] private LayerMask playerLayers;
        [SerializeField] private float slamRangeX = 1.9f;
        [SerializeField] private float slamRangeY = 0.75f;
        [SerializeField] private float slamHitRadius = 1.15f;
        [SerializeField] private float slamHitDelay = 0.67f;
        [SerializeField] private float attackCooldown = 1.7f;
        [SerializeField] private bool spriteFacesRight = true;

        [Header("Protect Archer & Shield Bash")]
        [SerializeField] private float guardDistanceFromArcherX = 1.85f;
        [SerializeField] private float guardDistanceFromArcherY = 0.75f;
        [SerializeField] private float guardPositionTolerance = 0.25f;
        [SerializeField] private float flankLeadDistance = 1.6f;
        [SerializeField] private float interceptSpeedMultiplier = 1.25f;
        [SerializeField] private float shieldBashRangeX = 1.7f;
        [SerializeField] private float shieldBashRangeY = 0.8f;
        [SerializeField] private float shieldBashHitRadius = 1.1f;
        [SerializeField] private float shieldBashHitDelay = 0.22f;
        [SerializeField] private float shieldBashKnockbackDistance = 2.2f;
        [SerializeField] private float shieldBashKnockbackDuration = 0.18f;
        [SerializeField] private float allyScanInterval = 0.5f;

        [Header("Special Skill: Charge")]
        [SerializeField] private float chargeMinRangeX = 1.2f;
        [SerializeField] private float chargeMaxRangeX = 7.5f;
        [SerializeField] private float chargeAlignY = 1.1f;
        [SerializeField] private float chargeWindupTime = 0.35f;
        [SerializeField] private float maxChargeDuration = 2.5f;
        [SerializeField] private float chargeSpeed = 10.5f;
        [SerializeField] private float chargeHitRangeX = 1.35f;
        [SerializeField] private float chargeHitRangeY = 0.8f;
        [SerializeField] private float chargeKnockbackDistance = 1.5f;
        [SerializeField, Range(0f, 0.2f)] private float chargeScreenEdgeMargin = 0.04f;
        [SerializeField, Range(0f, 1f)] private float chargeTriggerChance = 0.35f;
        [SerializeField] private float chargeRollInterval = 0.5f;
        [SerializeField] private float initialChargeDelay = 4f;

        [Header("Runtime")]
        [SerializeField] private float currentHP;

        private Rigidbody2D rb;
        private Animator anim;
        private PlayerController playerController;
        private IDamageable playerDamageable;
        private ArcherEnemy protectedArcher;
        private string currentAnimState;

        private static readonly Dictionary<ArcherEnemy, HeavySoldierEnemy> ArcherGuards = new Dictionary<ArcherEnemy, HeavySoldierEnemy>();
        private static readonly List<ArcherEnemy> StaleArcherKeys = new List<ArcherEnemy>();

        private float maxHP = 140f;
        private float defense = 30f;
        private float speedX = 3.0f;
        private float speedY = 2.0f;
        private float slamDamage = 25f;
        private float shieldBashDamage = 9f;
        private float chargeDamage = 22f;
        private float chargeCooldown = 15f;
        private float chargeStunDuration = 1.5f;
        private float shieldBashStunDuration = 1f;
        private bool protectsAllyArcher = true;
        private bool interruptedByHeavy = false;

        private TankState state = TankState.MoveOrGuard;
        private float facingDirection = 1f;
        private float slowMultiplier = 1f;
        private bool isDead;
        private float nextAttackTime;
        private float nextChargeTime;
        private float nextChargeRollTime;
        private float nextAllyScanTime;
        private Vector2 desiredMoveVelocity;
        private bool hitBoundaryDuringCharge;
        private float activeChargeDirX;
        private Camera mainCamera;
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
            FindNearestLivingArcher();
            nextChargeTime = Time.time + Mathf.Min(initialChargeDelay, chargeCooldown);
        }

        private void OnDisable()
        {
            ReleaseProtectedArcher();
        }

        private void OnDestroy()
        {
            ReleaseProtectedArcher();
        }

        private void Update()
        {
            if (isDead) return;

            if (targetPlayer == null)
            {
                ResolvePlayerReference();
                if (targetPlayer == null) return;
            }

            if (!protectsAllyArcher)
            {
                ReleaseProtectedArcher();
            }
            else if (protectedArcher == null || !protectedArcher.IsAlive)
            {
                ReleaseProtectedArcher();
                if (Time.time >= nextAllyScanTime)
                {
                    FindNearestLivingArcher();
                    nextAllyScanTime = Time.time + allyScanInterval;
                }
            }

            if (state != TankState.MoveOrGuard)
            {
                desiredMoveVelocity = Vector2.zero;
                return;
            }

            Vector2 deltaToPlayer = GetFootDeltaToPlayer();
            UpdateFacing(deltaToPlayer.x);

            if (TryTriggerRandomCharge(deltaToPlayer))
            {
                return;
            }

            if (HasLivingAllyArcher())
            {
                UpdateProtectArcherBehavior(deltaToPlayer);
            }
            else
            {
                UpdateIndependentBehavior(deltaToPlayer);
            }
        }

        private void FixedUpdate()
        {
            if (isDead || targetPlayer == null)
            {
                rb.linearVelocity = Vector2.zero;
                return;
            }

            if (state != TankState.MoveOrGuard)
            {
                if (state != TankState.Charging)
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
            if (isDead) return;

            if (state == TankState.Attacking && isHeavyAttack && interruptedByHeavy)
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

        private void UpdateIndependentBehavior(Vector2 deltaToPlayer)
        {
            if (IsInRange(deltaToPlayer, slamRangeX, slamRangeY))
            {
                desiredMoveVelocity = Vector2.zero;
                if (Time.time >= nextAttackTime)
                {
                    StartAction(PerformSlamAttack());
                }
                else
                {
                    PlayAnimation(idleAnim);
                }
                return;
            }

            Vector2 dir = deltaToPlayer.normalized;
            desiredMoveVelocity = new Vector2(dir.x * speedX * slowMultiplier, dir.y * speedY * slowMultiplier);
            PlayAnimation(walkAnim);
        }

        private void UpdateProtectArcherBehavior(Vector2 deltaToPlayer)
        {
            if (Time.time >= nextAttackTime)
            {
                if (IsInRange(deltaToPlayer, shieldBashRangeX, shieldBashRangeY))
                {
                    desiredMoveVelocity = Vector2.zero;
                    StartAction(UnityEngine.Random.value < 0.5f ? PerformShieldBash() : PerformSlamAttack());
                    return;
                }

                if (IsInRange(deltaToPlayer, slamRangeX, slamRangeY))
                {
                    desiredMoveVelocity = Vector2.zero;
                    StartAction(PerformSlamAttack());
                    return;
                }
            }

            Vector2 archerPos = protectedArcher.transform.position;
            Vector2 playerPos = targetPlayer.position;
            Vector2 playerInput = playerController != null ? playerController.MoveInput : Vector2.zero;

            // Đọc input của Player để dự đoán hướng vòng ra sau Archer và chặn đầu.
            Vector2 predictedPlayerPos = playerPos + playerInput * flankLeadDistance;
            Vector2 guardDir = predictedPlayerPos - archerPos;
            if (guardDir.sqrMagnitude < 0.0001f)
            {
                guardDir = new Vector2(facingDirection, 0f);
            }
            else
            {
                guardDir.Normalize();
            }

            Vector2 guardTarget = archerPos + new Vector2(
                guardDir.x * guardDistanceFromArcherX,
                guardDir.y * guardDistanceFromArcherY
            );

            // Nếu Player đứng sát hơn vị trí chắn chuẩn, Tank vẫn lùi/ép sát vào giữa Player và Archer.
            Vector2 toGuard = guardTarget - (Vector2)transform.position;
            if (toGuard.magnitude <= guardPositionTolerance)
            {
                desiredMoveVelocity = Vector2.zero;
                PlayAnimation(idleAnim);
                return;
            }

            bool playerFlanking = playerInput.sqrMagnitude > 0.01f;
            float moveMult = playerFlanking ? interceptSpeedMultiplier : 1f;
            Vector2 moveDir = toGuard.normalized;
            desiredMoveVelocity = new Vector2(moveDir.x * speedX * moveMult * slowMultiplier, moveDir.y * speedY * moveMult * slowMultiplier);
            PlayAnimation(walkAnim);
        }

        private bool TryTriggerRandomCharge(Vector2 deltaToPlayer)
        {
            if (HasLivingAllyArcher()) return false;
            if (Time.time < nextChargeTime || Time.time < nextChargeRollTime) return false;

            nextChargeRollTime = Time.time + chargeRollInterval;

            float absX = Mathf.Abs(deltaToPlayer.x);
            float absY = Mathf.Abs(deltaToPlayer.y);
            if (absX < chargeMinRangeX || absX > chargeMaxRangeX || absY > chargeAlignY)
            {
                return false;
            }

            if (UnityEngine.Random.value >= chargeTriggerChance) return false;

            StartAction(PerformCharge(deltaToPlayer.x >= 0f ? 1f : -1f));
            return true;
        }

        private IEnumerator PerformSlamAttack()
        {
            state = TankState.Attacking;
            desiredMoveVelocity = Vector2.zero;
            PlayAnimation(slamAnim, forceRestart: true);

            float delay = Mathf.Min(slamHitDelay, slamAnim != null ? slamAnim.length : slamHitDelay);
            if (delay > 0f) yield return new WaitForSeconds(delay);

            GoblinRevenge.Core.Sfx.Play(GoblinRevenge.Core.SfxId.Slam, 0.8f);
            DealMeleeHit(slamDamage, slamHitRadius, slamRangeX, slamRangeY, isHeavyHit: true);

            float total = slamAnim != null ? slamAnim.length : 0.8f;
            float remaining = Mathf.Max(0f, total - delay);
            if (remaining > 0f) yield return new WaitForSeconds(remaining);

            state = TankState.MoveOrGuard;
            nextAttackTime = Time.time + attackCooldown;
            actionCoroutine = null;
        }

        private IEnumerator PerformShieldBash()
        {
            state = TankState.Attacking;
            desiredMoveVelocity = Vector2.zero;
            PlayAnimation(shieldBashAnim != null ? shieldBashAnim : slamAnim, forceRestart: true);

            float delay = Mathf.Min(shieldBashHitDelay, shieldBashAnim != null ? shieldBashAnim.length : shieldBashHitDelay);
            if (delay > 0f) yield return new WaitForSeconds(delay);

            if (DealMeleeHit(shieldBashDamage, shieldBashHitRadius, shieldBashRangeX, shieldBashRangeY, isHeavyHit: false))
            {
                if (playerController != null && !playerController.IsInvulnerable)
                {
                    playerController.ApplyStun(shieldBashStunDuration);
                    Vector2 pushDir = GetPushDirectionAwayFromTank();
                    playerController.ApplyKnockback(pushDir, shieldBashKnockbackDistance, shieldBashKnockbackDuration);
                }
            }

            float total = shieldBashAnim != null ? shieldBashAnim.length : 0.65f;
            float remaining = Mathf.Max(0f, total - delay);
            if (remaining > 0f) yield return new WaitForSeconds(remaining);

            state = TankState.MoveOrGuard;
            nextAttackTime = Time.time + attackCooldown;
            actionCoroutine = null;
        }

        private IEnumerator PerformCharge(float dirX)
        {
            state = TankState.Charging;
            desiredMoveVelocity = Vector2.zero;
            hitBoundaryDuringCharge = false;
            activeChargeDirX = dirX;
            UpdateFacing(dirX);
            PlayAnimation(chargeSprintAnim != null ? chargeSprintAnim : walkAnim, forceRestart: true);

            if (chargeWindupTime > 0f)
            {
                yield return new WaitForSeconds(chargeWindupTime);
            }

            float elapsed = 0f;
            int stalledSteps = 0;
            Vector2 chargeDir = new Vector2(dirX, 0f);

            while (elapsed < maxChargeDuration)
            {
                if (isDead) yield break;

                float prevX = rb.position.x;
                float stepDist = chargeSpeed * Time.fixedDeltaTime;
                rb.MovePosition(rb.position + chargeDir * stepDist);

                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;

                if (targetPlayer != null)
                {
                    bool playerInvulnerable = playerController != null && playerController.IsInvulnerable;
                    Vector2 delta = GetFootDeltaToPlayer();
                    if (!playerInvulnerable && IsInRange(delta, chargeHitRangeX, chargeHitRangeY))
                    {
                        playerDamageable?.TakeDamage(chargeDamage, isHeavyAttack: true);
                        if (playerController != null)
                        {
                            playerController.ApplyStun(chargeStunDuration);
                            playerController.ApplyKnockback(chargeDir, chargeKnockbackDistance, 0.16f);
                        }

                        if (chargeHitAnim != null)
                        {
                            PlayAnimation(chargeHitAnim, forceRestart: true);
                            yield return new WaitForSeconds(chargeHitAnim.length);
                        }
                        break;
                    }
                }

                float movedX = Mathf.Abs(rb.position.x - prevX);
                stalledSteps = movedX < stepDist * 0.2f ? stalledSteps + 1 : 0;

                if (hitBoundaryDuringCharge || stalledSteps >= 2 || IsAtScreenEdge(dirX))
                {
                    break;
                }
            }

            hitBoundaryDuringCharge = false;
            state = TankState.MoveOrGuard;
            nextChargeTime = Time.time + chargeCooldown;
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + 0.4f);
            actionCoroutine = null;
        }

        private bool IsAtScreenEdge(float dirX)
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null) return false;

            float viewportX = mainCamera.WorldToViewportPoint(transform.position).x;
            return (dirX < 0f && viewportX <= chargeScreenEdgeMargin)
                || (dirX > 0f && viewportX >= 1f - chargeScreenEdgeMargin);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            CheckChargeBoundaryCollision(collision);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            CheckChargeBoundaryCollision(collision);
        }

        private void CheckChargeBoundaryCollision(Collision2D collision)
        {
            if (state != TankState.Charging) return;
            if (collision.collider.GetComponentInParent<IDamageable>() != null) return;

            for (int i = 0; i < collision.contactCount; i++)
            {
                if (collision.GetContact(i).normal.x * activeChargeDirX < -0.5f)
                {
                    hitBoundaryDuringCharge = true;
                    return;
                }
            }
        }

        private bool DealMeleeHit(float damage, float hitRadius, float fallbackRangeX, float fallbackRangeY, bool isHeavyHit)
        {
            if (targetPlayer == null) return false;

            Vector3 origin = attackPoint != null
                ? attackPoint.position
                : (Vector3)(CombatGeometry.GetFootPoint(this) + new Vector2(facingDirection * (fallbackRangeX * 0.6f), 0.4f));

            if (playerLayers.value != 0)
            {
                Collider2D hit = Physics2D.OverlapCircle(origin, hitRadius, playerLayers);
                if (hit != null)
                {
                    IDamageable target = hit.GetComponentInParent<IDamageable>();
                    if (target != null)
                    {
                        target.TakeDamage(damage, isHeavyHit);
                        return true;
                    }
                }
                return false;
            }

            Vector2 delta = GetFootDeltaToPlayer();
            if (CombatGeometry.IsTargetInFront(delta, facingDirection)
                && IsInRange(delta, fallbackRangeX, fallbackRangeY)
                && playerDamageable != null)
            {
                playerDamageable.TakeDamage(damage, isHeavyHit);
                return true;
            }

            return false;
        }

        private Vector2 GetPushDirectionAwayFromTank()
        {
            if (targetPlayer == null) return new Vector2(facingDirection, 0f);

            Vector2 away = (Vector2)(targetPlayer.position - transform.position);
            if (away.sqrMagnitude < 0.001f) return new Vector2(facingDirection, 0f);

            return away.normalized;
        }

        private bool HasLivingAllyArcher()
        {
            return protectsAllyArcher && protectedArcher != null && protectedArcher.IsAlive;
        }

        public void FindNearestLivingArcher()
        {
            CleanupStaleArcherGuards();
            ArcherEnemy[] archers = FindObjectsByType<ArcherEnemy>(FindObjectsSortMode.None);
            ArcherEnemy nearest = null;
            float bestSqrDist = float.MaxValue;

            for (int i = 0; i < archers.Length; i++)
            {
                ArcherEnemy candidate = archers[i];
                if (candidate == null || !candidate.IsAlive) continue;
                if (ArcherGuards.TryGetValue(candidate, out HeavySoldierEnemy guard) && guard != this) continue;

                float sqrDist = (candidate.transform.position - transform.position).sqrMagnitude;
                if (sqrDist < bestSqrDist)
                {
                    bestSqrDist = sqrDist;
                    nearest = candidate;
                }
            }

            AssignProtectedArcher(nearest);
        }

        private void AssignProtectedArcher(ArcherEnemy archer)
        {
            if (archer == protectedArcher)
            {
                if (archer != null)
                {
                    ArcherGuards[archer] = this;
                }

                return;
            }

            ReleaseProtectedArcher();
            if (archer != null)
            {
                protectedArcher = archer;
                ArcherGuards[archer] = this;
            }
        }

        private void ReleaseProtectedArcher()
        {
            if (protectedArcher == null) return;

            if (ArcherGuards.TryGetValue(protectedArcher, out HeavySoldierEnemy owner) && owner == this)
            {
                ArcherGuards.Remove(protectedArcher);
            }

            protectedArcher = null;
        }

        private static void CleanupStaleArcherGuards()
        {
            if (ArcherGuards.Count == 0) return;

            StaleArcherKeys.Clear();
            foreach (KeyValuePair<ArcherEnemy, HeavySoldierEnemy> pair in ArcherGuards)
            {
                if (pair.Key == null
                    || !pair.Key.IsAlive
                    || !pair.Key.gameObject.activeInHierarchy
                    || pair.Value == null
                    || !pair.Value.IsAlive
                    || !pair.Value.gameObject.activeInHierarchy)
                {
                    StaleArcherKeys.Add(pair.Key);
                }
            }

            for (int i = 0; i < StaleArcherKeys.Count; i++)
            {
                ArcherGuards.Remove(StaleArcherKeys[i]);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ArcherGuards.Clear();
            StaleArcherKeys.Clear();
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
                state = TankState.MoveOrGuard;
            }
        }

        private void Die()
        {
            if (isDead) return;

            isDead = true;
            state = TankState.Dead;
            ReleaseProtectedArcher();
            CancelActiveAction();
            desiredMoveVelocity = Vector2.zero;
            rb.linearVelocity = Vector2.zero;

            Vector3 dropPos = (Vector3)CombatGeometry.GetFootPoint(this) + Vector3.up * 0.35f;
            EquipmentPickup.TryDrop(enemyData, equipmentPickupPrefab, dropPos);
            OnDied?.Invoke(this);

            CombatGeometry.Despawn(gameObject);
        }

        public Vector2 GetFootDeltaToPlayer()
        {
            if (targetPlayer == null) return Vector2.zero;

            Vector2 playerFoot = playerController != null
                ? CombatGeometry.GetFootPoint(playerController)
                : (Vector2)targetPlayer.position;
            return playerFoot - CombatGeometry.GetFootPoint(this);
        }

        private bool IsInRange(Vector2 delta, float rangeX, float rangeY)
        {
            return Mathf.Abs(delta.x) <= rangeX && Mathf.Abs(delta.y) <= rangeY;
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
            slamDamage = enemyData.BaseDamage;
            shieldBashDamage = enemyData.MeleeFallbackDamage > 0 ? enemyData.MeleeFallbackDamage : 9f;
            chargeDamage = enemyData.SpecialDamage > 0 ? enemyData.SpecialDamage : 22f;
            chargeCooldown = enemyData.SpecialCooldown > 0f ? enemyData.SpecialCooldown : 15f;
            chargeStunDuration = enemyData.SpecialDuration > 0f ? enemyData.SpecialDuration : 1.5f;
            shieldBashStunDuration = enemyData.SecondaryDuration > 0f ? enemyData.SecondaryDuration : 1f;
            protectsAllyArcher = enemyData.ProtectsAllyArcher;
            interruptedByHeavy = enemyData.BasicAttackInterruptedByHeavy;
        }

        public void ResolvePlayerReference()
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
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(origin, slamHitRadius);
        }
    }
}
