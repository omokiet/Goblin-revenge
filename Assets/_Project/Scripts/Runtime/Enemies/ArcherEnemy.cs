using System;
using System.Collections;
using GoblinRevenge.Combat;
using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.Enemies
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class ArcherEnemy : MonoBehaviour, IDamageable, IHealthReadable, IStatusTarget
    {
        // IHealthReadable: cho CombatHud vẽ thanh máu nhỏ trên đầu quái.
        public float CurrentHp => currentHP;
        public float MaxHp => maxHP;
        public bool IsAlive => !isDead && currentHP > 0f;
        public float DefenseValue => defense;

        public static event Action<EquipmentDataSO, Vector3> OnEquipmentDropped;
        public event Action<ArcherEnemy> OnDied;

        [Header("Data")]
        [SerializeField] private EnemyDataSO enemyData;

        [Header("Loot")]
        [SerializeField] private GameObject equipmentPickupPrefab;

        [Header("Animation Clips")]
        [SerializeField] private AnimationClip idleAnim;
        [SerializeField] private AnimationClip walkAnim;
        [SerializeField] private AnimationClip shootAnim;
        [SerializeField] private AnimationClip rapidFireAnim;
        [SerializeField] private AnimationClip knifeAnim;
        [SerializeField] private AnimationClip hurtAnim;

        [Header("Targeting & Ranges (2.5D)")]
        [SerializeField] private Transform targetPlayer;
        [SerializeField] private Transform firePoint;
        [SerializeField] private Transform meleePoint;
        [SerializeField] private EnemyBoltProjectile boltPrefab;
        [SerializeField] private LayerMask playerLayers;
        [SerializeField] private float shootRangeX = 8.0f;
        [SerializeField] private float shootAlignY = 0.6f;
        [SerializeField] private float meleeRangeX = 1.4f;
        [SerializeField] private float meleeRangeY = 0.65f;
        [SerializeField] private float meleeHitRadius = 0.9f;
        [SerializeField] private bool spriteFacesRight = true;

        [Header("Timings & Cooldowns")]
        [SerializeField] private float shootReleaseDelay = 0.25f;
        [SerializeField] private float attackCooldown = 1.6f;
        [SerializeField] private float rapidFireCooldown = 5.5f;
        [SerializeField] private float rapidFireShotInterval = 0.14f;
        [SerializeField] private float meleeHitDelay = 0.22f;
        [SerializeField] private float hurtLockTime = 0.25f;
        [SerializeField] private float boltSpeed = 11f;

        [Header("Runtime")]
        [SerializeField] private float currentHP;

        private Rigidbody2D rb;
        private Animator anim;
        private IDamageable playerDamageable;
        private string currentAnimState;

        private float maxHP = 55f;
        private float defense = 5f;
        private float speedX = 4.2f;
        private float speedY = 2.7f;
        private float boltDamage = 16f;
        private float meleeDamage = 16f;
        private bool interruptedByHeavy = true;
        private float rapidFireBoltDamage = 11f;
        private int rapidFireMinShots = 4;
        private int rapidFireMaxShots = 5;

        private float facingDirection = 1f;
        private float slowMultiplier = 1f;
        private bool isAttacking;
        private bool isPerformingMelee;
        private bool isHurt;
        private bool isDead;
        private float nextAttackTime;
        private float nextRapidFireTime;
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
            nextRapidFireTime = Time.time + rapidFireCooldown * 0.5f;
        }

        private void Update()
        {
            if (isDead) return;

            if (targetPlayer == null)
            {
                ResolvePlayerReference();
                if (targetPlayer == null) return;
            }

            if (isHurt || isAttacking) return;

            Vector2 delta = targetPlayer.position - transform.position;
            UpdateFacing(delta.x);

            if (IsInMeleeRange(delta))
            {
                if (Time.time >= nextAttackTime)
                {
                    actionCoroutine = StartCoroutine(PerformKnifeAttack());
                }
                else
                {
                    PlayAnimation(idleAnim);
                }
                return;
            }

            if (IsInShootRange(delta))
            {
                if (Time.time >= nextRapidFireTime && Time.time >= nextAttackTime)
                {
                    actionCoroutine = StartCoroutine(PerformRapidFire());
                }
                else if (Time.time >= nextAttackTime)
                {
                    actionCoroutine = StartCoroutine(PerformSingleShot());
                }
                else
                {
                    PlayAnimation(idleAnim);
                }
                return;
            }

            PlayAnimation(walkAnim);
        }

        private void FixedUpdate()
        {
            if (isDead || isHurt || isAttacking || targetPlayer == null)
            {
                rb.linearVelocity = Vector2.zero;
                return;
            }

            Vector2 delta = targetPlayer.position - transform.position;
            if (IsInMeleeRange(delta) || IsInShootRange(delta))
            {
                rb.linearVelocity = Vector2.zero;
                return;
            }

            float moveX = Mathf.Abs(delta.x) > shootRangeX ? Mathf.Sign(delta.x) : 0f;
            float moveY = Mathf.Abs(delta.y) > shootAlignY ? Mathf.Sign(delta.y) : 0f;
            Vector2 dir = new Vector2(moveX, moveY).normalized;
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

            if (isAttacking && isHeavyAttack && (isPerformingMelee || interruptedByHeavy))
            {
                CancelCurrentAction();
                // Push nextAttackTime forward so interrupting melee/burst does not allow an instant retry next frame.
                nextAttackTime = Mathf.Max(nextAttackTime, Time.time + attackCooldown);
            }

            float actualDamage = DamageCalculator.ApplyDefense(rawDamage, defense);
            currentHP = Mathf.Max(0f, currentHP - actualDamage);

            if (currentHP <= 0f)
            {
                Die();
                return;
            }

            if (!isAttacking)
            {
                CancelCurrentAction();
                actionCoroutine = StartCoroutine(PerformHurt());
            }
        }

        private IEnumerator PerformSingleShot()
        {
            isAttacking = true;
            isPerformingMelee = false;
            PlayAnimation(shootAnim, forceRestart: true);

            float delay = Mathf.Min(shootReleaseDelay, shootAnim != null ? shootAnim.length : shootReleaseDelay);
            if (delay > 0f) yield return new WaitForSeconds(delay);

            SpawnBolt(boltDamage);

            float total = shootAnim != null ? shootAnim.length : 0.6f;
            float remaining = Mathf.Max(0f, total - delay);
            if (remaining > 0f) yield return new WaitForSeconds(remaining);

            isAttacking = false;
            nextAttackTime = Time.time + (attackCooldown / Mathf.Max(0.1f, slowMultiplier));
            actionCoroutine = null;
        }

        private IEnumerator PerformRapidFire()
        {
            isAttacking = true;
            isPerformingMelee = false;
            PlayAnimation(rapidFireAnim != null ? rapidFireAnim : shootAnim, forceRestart: true);

            float initialDelay = Mathf.Min(shootReleaseDelay, 0.2f);
            if (initialDelay > 0f) yield return new WaitForSeconds(initialDelay);

            int shots = UnityEngine.Random.Range(rapidFireMinShots, rapidFireMaxShots + 1);
            for (int i = 0; i < shots; i++)
            {
                if (isDead) yield break;

                if (targetPlayer != null)
                {
                    UpdateFacing(targetPlayer.position.x - transform.position.x);
                }

                SpawnBolt(rapidFireBoltDamage);

                if (i < shots - 1 && rapidFireShotInterval > 0f)
                {
                    yield return new WaitForSeconds(rapidFireShotInterval);
                }
            }

            isAttacking = false;
            nextRapidFireTime = Time.time + rapidFireCooldown;
            nextAttackTime = Time.time + (attackCooldown / Mathf.Max(0.1f, slowMultiplier));
            actionCoroutine = null;
        }

        private IEnumerator PerformKnifeAttack()
        {
            isAttacking = true;
            isPerformingMelee = true;
            PlayAnimation(knifeAnim, forceRestart: true);

            float delay = Mathf.Min(meleeHitDelay, knifeAnim != null ? knifeAnim.length : meleeHitDelay);
            if (delay > 0f) yield return new WaitForSeconds(delay);

            DealMeleeDamage();

            float total = knifeAnim != null ? knifeAnim.length : 0.55f;
            float remaining = Mathf.Max(0f, total - delay);
            if (remaining > 0f) yield return new WaitForSeconds(remaining);

            isAttacking = false;
            isPerformingMelee = false;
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

        private void SpawnBolt(float dmg)
        {
            if (boltPrefab == null) return;

            Vector3 spawnPos = firePoint != null
                ? firePoint.position
                : transform.position + new Vector3(facingDirection * 0.6f, 0.2f, 0f);

            EnemyBoltProjectile bolt = Instantiate(boltPrefab, spawnPos, Quaternion.identity);
            GoblinRevenge.Core.Sfx.Play(GoblinRevenge.Core.SfxId.ArrowShoot, 0.7f);
            bolt.Initialize(dmg, facingDirection, playerLayers, boltSpeed);
        }

        private void DealMeleeDamage()
        {
            if (targetPlayer == null) return;

            Vector3 origin = meleePoint != null
                ? meleePoint.position
                : transform.position + new Vector3(facingDirection * (meleeRangeX * 0.6f), 0f, 0f);

            if (playerLayers.value != 0)
            {
                Collider2D hit = Physics2D.OverlapCircle(origin, meleeHitRadius, playerLayers);
                if (hit != null)
                {
                    IDamageable target = hit.GetComponentInParent<IDamageable>();
                    target?.TakeDamage(meleeDamage, isHeavyAttack: false);
                }
                return;
            }

            Vector2 delta = targetPlayer.position - transform.position;
            if (IsInMeleeRange(delta))
            {
                playerDamageable?.TakeDamage(meleeDamage, isHeavyAttack: false);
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
            Debug.Log($"[ArcherEnemy] Rơi trang bị: {enemyData.DropEquipment.DisplayName}", this);
        }

        private void CancelCurrentAction()
        {
            if (actionCoroutine != null)
            {
                StopCoroutine(actionCoroutine);
                actionCoroutine = null;
            }

            isAttacking = false;
            isPerformingMelee = false;
            isHurt = false;
        }

        private bool IsInMeleeRange(Vector2 delta)
        {
            return Mathf.Abs(delta.x) <= meleeRangeX && Mathf.Abs(delta.y) <= meleeRangeY;
        }

        private bool IsInShootRange(Vector2 delta)
        {
            return Mathf.Abs(delta.x) <= shootRangeX && Mathf.Abs(delta.y) <= shootAlignY;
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
            boltDamage = enemyData.BaseDamage;
            meleeDamage = enemyData.MeleeFallbackDamage > 0 ? enemyData.MeleeFallbackDamage : enemyData.BaseDamage;
            interruptedByHeavy = enemyData.BasicAttackInterruptedByHeavy;
            rapidFireBoltDamage = enemyData.SpecialDamage > 0 ? enemyData.SpecialDamage : 11f;
            rapidFireMinShots = enemyData.SpecialMinCount > 0 ? enemyData.SpecialMinCount : 4;
            rapidFireMaxShots = enemyData.SpecialMaxCount >= rapidFireMinShots ? enemyData.SpecialMaxCount : 5;
        }

        private void ResolvePlayerReference()
        {
            if (targetPlayer == null)
            {
                PlayerController player = FindAnyObjectByType<PlayerController>();
                if (player != null)
                {
                    targetPlayer = player.transform;
                }
            }

            if (targetPlayer != null)
            {
                playerDamageable = targetPlayer.GetComponent<IDamageable>();
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 origin = meleePoint != null
                ? meleePoint.position
                : transform.position + new Vector3(facingDirection * (meleeRangeX * 0.6f), 0f, 0f);
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(origin, meleeHitRadius);
        }
    }
}
