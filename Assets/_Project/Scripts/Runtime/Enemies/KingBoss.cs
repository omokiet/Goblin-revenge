using System;
using System.Collections;
using GoblinRevenge.Combat;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.Enemies
{
    /// <summary>
    /// Boss King (Ô 31) theo GDD mục 3.6 – không bị khựng / cắt chiêu (trừ khi bị phá thế thủ).
    /// Phase 1 (100% → 50% HP):
    ///   • Royal Cleave: giơ kiếm 0.45s rồi chém ngang tầm rộng phía trước.
    ///   • Sovereign Thrust: phát sáng mũi kiếm 0.55s rồi lướt thẳng theo trục X (né lên/xuống trục Y).
    ///   • Royal Guard &amp; Riposte (CD 10s): thủ 1.5s; Light Attack vào bị hất lùi + phản đòn, Heavy Attack phá thế → Boss choáng 2.5s.
    ///   • Flame Decree (CD 8s, khi Player ở xa): sóng lửa lướt dọc trục X, gây sát thương + Bỏng.
    /// Chuyển phase tại 50% HP: bất tử 1.2s, gầm đẩy lùi Player (không sát thương), bùng lửa.
    /// Phase 2 (&lt; 50% HP):
    ///   • Royal Cleave → Sovereign Combo: chém ngang rồi đập xuống ngay.
    ///   • Flame Decree → Triple Flame Wave: 3 sóng lửa rẻ quạt (phải Dash xuyên qua).
    ///   • Execution Leap (CD 14s): nhảy lên, vòng cảnh báo bám theo Player 0.5s, khóa 0.4s rồi giáng xuống
    ///     gây sát thương + choáng; né được thì kiếm bị cắm xuống đất 1.5s (cửa sổ trừng phạt).
    /// Hình ảnh tạm dùng lại sprite/Animator của Draconic Knight (tint giáp đen viền vàng + vương miện vẽ bằng code)
    /// cho tới khi có art riêng của King – chỉ cần đổi sprite/controller trong prefab PF_BossKing.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class KingBoss : MonoBehaviour, IDamageable, IHealthReadable, IStatusTarget
    {
        private const string DefaultIdleState = "DragonicKnight_Idle";
        private const string DefaultWalkState = "DragonicKnight_Walk";
        private const string DefaultDashState = "DragonicKnight_Dash";
        private const string DefaultSlamState = "DragonicKnight_Slam";
        private const string DefaultCastState = "DragonicKnight_Cast";

        private enum BossState
        {
            Intro,
            Chase,
            Acting,
            Guarding,
            Stunned,
            PhaseShift,
            Airborne,
            Dead
        }

        /// <summary>Boss đang có trong scene (CombatHud dùng để vẽ thanh máu Boss).</summary>
        public static KingBoss Active { get; private set; }

        public event Action<KingBoss> OnDied;

        public float CurrentHp => currentHP;
        public float MaxHp => maxHP;
        public bool IsAlive => !isDead && currentHP > 0f;
        public float DefenseValue => defense;
        public int Phase => phase;
        public bool IsGuarding => state == BossState.Guarding;
        public bool IsInvulnerable => Time.time < invulnerableUntil || state == BossState.Airborne || state == BossState.PhaseShift;
        public string DisplayName => enemyData != null && !string.IsNullOrEmpty(enemyData.DisplayName) ? enemyData.DisplayName : "King";

        [Header("Dữ liệu")]
        [SerializeField] private EnemyDataSO enemyData;

        [Header("Hiển thị")]
        [Tooltip("Object con chứa SpriteRenderer + Animator (để nhấc lên khi nhảy mà không dịch collider chân).")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private Animator animator;
        [SerializeField] private bool spriteFacesRight = true;
        [SerializeField] private Color armorTint = new Color(0.62f, 0.58f, 0.55f, 1f);
        [SerializeField] private Color phase2Tint = new Color(1f, 0.66f, 0.5f, 1f);
        [SerializeField] private bool showProceduralCrown = true;
        [Tooltip("Lệch vương miện so với đỉnh sprite (local của Visual). Chỉnh nếu vương miện lệch khỏi đầu.")]
        [SerializeField] private Vector2 crownOffset = new Vector2(0.05f, -0.45f);

        [Header("Animation Clips (tạm dùng clip của Draconic Knight)")]
        [SerializeField] private AnimationClip idleAnim;
        [SerializeField] private AnimationClip walkAnim;
        [SerializeField] private AnimationClip dashAnim;
        [SerializeField] private AnimationClip slamAnim;
        [SerializeField] private AnimationClip castAnim;

        [Header("Chỉ số mặc định (bị ghi đè bởi EnemyDataSO nếu có)")]
        [SerializeField] private float maxHP = 700f;
        [SerializeField] private float defense = 40f;
        [SerializeField] private float speedX = 4.2f;
        [SerializeField] private float speedY = 2.7f;

        [Header("Nhịp đánh")]
        [SerializeField] private float introDuration = 1.4f;
        [SerializeField] private float attackCooldownPhase1 = 1.3f;
        [SerializeField] private float attackCooldownPhase2 = 0.95f;

        [Header("Royal Cleave (Normal 1)")]
        [SerializeField] private float cleaveDamage = 36f;
        [SerializeField] private float cleaveRangeX = 2.8f;
        [SerializeField] private float cleaveRangeY = 0.9f;
        [SerializeField] private float cleaveTelegraph = 0.45f;
        [SerializeField] private float cleaveRecovery = 0.5f;

        [Header("Sovereign Combo – đập xuống (Phase 2)")]
        [SerializeField] private float comboSlamDamage = 48f;
        [SerializeField] private float comboSlamRangeX = 2.1f;
        [SerializeField] private float comboSlamRangeY = 0.6f;
        [SerializeField] private float comboSlamDelay = 0.3f;

        [Header("Sovereign Thrust (Normal 2)")]
        [SerializeField] private float thrustDamage = 40f;
        [SerializeField] private float thrustTelegraph = 0.55f;
        [SerializeField] private float thrustSpeed = 13f;
        [SerializeField] private float thrustDuration = 0.55f;
        [SerializeField] private float thrustHitHalfY = 0.55f;
        [SerializeField] private float thrustMinRangeX = 3f;
        [SerializeField] private float thrustMaxRangeX = 8.5f;
        [SerializeField] private float thrustAlignY = 0.7f;
        [SerializeField] private float thrustCooldown = 4.5f;

        [Header("Royal Guard & Riposte (Special 1)")]
        [SerializeField] private float guardDuration = 1.5f;
        [SerializeField] private float guardCooldown = 10f;
        [SerializeField] private float guardTriggerRangeX = 3.2f;
        [SerializeField] private float riposteDamage = 32f;
        [SerializeField] private float riposteKnockback = 2.4f;
        [SerializeField] private float guardBreakStun = 2.5f;

        [Header("Flame Decree (Special 2)")]
        [SerializeField] private float flameDamage = 30f;
        [SerializeField] private float flameBurnDps = 4f;
        [SerializeField] private float flameBurnDuration = 4f;
        [SerializeField] private float flameCooldown = 8f;
        [SerializeField] private float flameMinRangeX = 3.5f;
        [SerializeField] private float flameTelegraph = 0.5f;
        [SerializeField] private float flameSpeed = 8f;
        [Tooltip("Độ chếch trục Y của 2 sóng lửa bên ngoài ở Phase 2 (Triple Flame Wave).")]
        [SerializeField] private float tripleFlameSpreadY = 0.32f;

        [Header("Execution Leap (Ultimate – Phase 2)")]
        [SerializeField] private float leapDamage = 60f;
        [SerializeField] private float leapStun = 1.5f;
        [SerializeField] private float leapCooldown = 14f;
        [SerializeField] private float leapRiseTime = 0.35f;
        [SerializeField] private float leapTrackTime = 0.5f;
        [SerializeField] private float leapLockTime = 0.4f;
        [SerializeField] private float leapFallTime = 0.15f;
        [SerializeField] private float leapHeight = 9f;
        [SerializeField] private float leapRadiusX = 1.7f;
        [SerializeField] private float leapRadiusY = 0.85f;
        [SerializeField] private float leapStuckTime = 1.5f;

        [Header("Chuyển Phase")]
        [SerializeField, Range(0.1f, 0.9f)] private float phaseThreshold = 0.5f;
        [SerializeField] private float phaseShiftDuration = 1.2f;
        [SerializeField] private float roarKnockback = 2.6f;
        [SerializeField] private float roarRadius = 4.5f;
        [SerializeField] private float phase2AnimSpeed = 1.15f;

        [Header("Runtime")]
        [SerializeField] private float currentHP;

        private Rigidbody2D rb;
        private Transform targetPlayer;
        private PlayerController playerController;
        private Collider2D[] ownColliders = new Collider2D[0];
        private SpriteRenderer crownRenderer;
        private SpriteRenderer auraRenderer;
        private SpriteRenderer guardRenderer;
        private string currentAnimState;

        private BossState state = BossState.Intro;
        private int phase = 1;
        private bool isDead;
        private float facing = 1f;
        private float slowMultiplier = 1f;
        private float invulnerableUntil;
        private float nextActionTime;
        private float nextThrustTime;
        private float nextGuardTime;
        private float nextFlameTime;
        private float nextLeapTime;
        private float flashUntil;
        private Vector2 desiredVelocity;
        private Vector3 visualBaseLocalPos;
        private Vector2 footOffsetFromPivot;
        private Coroutine actionCoroutine;

        // ---------------------------------------------------------------- Unity

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            if (bodyRenderer == null)
            {
                bodyRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }

            if (visualRoot == null)
            {
                visualRoot = bodyRenderer != null ? bodyRenderer.transform : transform;
            }

            visualBaseLocalPos = visualRoot.localPosition;
            ownColliders = GetComponentsInChildren<Collider2D>(true);
            LoadStatsFromData();
            currentHP = maxHP;
            Active = this;
        }

        private void Start()
        {
            // Lưu khoảng cách tâm → chân lúc collider còn bật (khi nhảy collider bị tắt).
            footOffsetFromPivot = (Vector2)transform.position - CombatGeometry.GetFootPoint(this);
            ResolvePlayer();
            CreateEffects();
            ApplyTint();

            float now = Time.time;
            state = BossState.Intro;
            nextActionTime = now + introDuration;
            nextThrustTime = now + introDuration + 2f;
            nextGuardTime = now + introDuration + 4f;
            nextFlameTime = now + introDuration + 3f;
            nextLeapTime = now + 4f;
            invulnerableUntil = now + introDuration * 0.5f;
            PlayAnimation(idleAnim, DefaultIdleState);
            Sfx.Play(SfxId.BossRoar, 1f, 0f);
            CombatDamageEvents.RaisePopupText(transform.position + Vector3.up * 3f, DisplayName.ToUpper(), new Color(1f, 0.82f, 0.3f, 1f));
        }

        private void OnDestroy()
        {
            if (Active == this)
            {
                Active = null;
            }
        }

        private void Update()
        {
            if (isDead)
            {
                return;
            }

            UpdateFlash();
            UpdateEffects();

            if (targetPlayer == null)
            {
                ResolvePlayer();
                if (targetPlayer == null)
                {
                    return;
                }
            }

            if (state == BossState.Intro)
            {
                desiredVelocity = Vector2.zero;
                if (Time.time >= nextActionTime)
                {
                    state = BossState.Chase;
                    nextActionTime = Time.time + 0.4f;
                }

                return;
            }

            if (state != BossState.Chase)
            {
                desiredVelocity = Vector2.zero;
                return;
            }

            if (playerController != null && playerController.currentHP <= 0f)
            {
                desiredVelocity = Vector2.zero;
                PlayAnimation(idleAnim, DefaultIdleState);
                return;
            }

            Vector2 delta = DeltaToPlayer();
            UpdateFacing(delta.x);
            ChooseAction(delta);
        }

        private void FixedUpdate()
        {
            if (rb == null)
            {
                return;
            }

            if (isDead || state != BossState.Chase)
            {
                if (state != BossState.Acting)
                {
                    rb.linearVelocity = Vector2.zero;
                }

                return;
            }

            if (desiredVelocity.sqrMagnitude > 0.0001f)
            {
                rb.MovePosition(rb.position + desiredVelocity * Time.fixedDeltaTime);
            }
            else
            {
                rb.linearVelocity = Vector2.zero;
            }
        }

        // ---------------------------------------------------------------- AI

        private void ChooseAction(Vector2 delta)
        {
            float absX = Mathf.Abs(delta.x);
            float absY = Mathf.Abs(delta.y);
            float now = Time.time;
            bool playerAttacking = playerController != null && playerController.IsAttacking;

            // Thế thủ là phản xạ: bật ngay khi Player đang vung đòn ở gần (không chờ nhịp đánh).
            if (now >= nextGuardTime && playerAttacking && absX <= guardTriggerRangeX && absY <= 1.2f)
            {
                StartAction(GuardRoutine());
                return;
            }

            if (now < nextActionTime)
            {
                MoveToward(delta, absX <= cleaveRangeX * 0.8f && absY <= cleaveRangeY);
                return;
            }

            if (phase >= 2 && now >= nextLeapTime && absX <= 10f)
            {
                StartAction(ExecutionLeapRoutine());
                return;
            }

            if (now >= nextFlameTime && absX >= flameMinRangeX)
            {
                StartAction(FlameDecreeRoutine());
                return;
            }

            if (now >= nextThrustTime && absX >= thrustMinRangeX && absX <= thrustMaxRangeX && absY <= thrustAlignY)
            {
                StartAction(ThrustRoutine());
                return;
            }

            if (absX <= cleaveRangeX && absY <= cleaveRangeY)
            {
                // Đôi khi chủ động thủ để dạy người chơi dùng Heavy Attack phá thế.
                if (now >= nextGuardTime && UnityEngine.Random.value < 0.22f)
                {
                    StartAction(GuardRoutine());
                    return;
                }

                StartAction(CleaveRoutine());
                return;
            }

            MoveToward(delta, false);
        }

        private void MoveToward(Vector2 delta, bool holdPosition)
        {
            if (holdPosition)
            {
                desiredVelocity = Vector2.zero;
                PlayAnimation(idleAnim, DefaultIdleState);
                return;
            }

            Vector2 dir = delta.normalized;
            desiredVelocity = new Vector2(dir.x * speedX * slowMultiplier, dir.y * speedY * slowMultiplier);
            PlayAnimation(walkAnim, DefaultWalkState);
        }

        private float AttackCooldown => phase >= 2 ? attackCooldownPhase2 : attackCooldownPhase1;

        private void EndAction(float extraCooldown = 0f)
        {
            if (isDead)
            {
                return;
            }

            state = BossState.Chase;
            nextActionTime = Time.time + AttackCooldown + extraCooldown;
            actionCoroutine = null;
            ApplyTint();
        }

        // ---------------------------------------------------------------- Royal Cleave / Sovereign Combo

        private IEnumerator CleaveRoutine()
        {
            state = BossState.Acting;
            desiredVelocity = Vector2.zero;
            PlayAnimation(slamAnim, DefaultSlamState, true);
            SetFlash(new Color(1f, 0.92f, 0.55f, 1f), cleaveTelegraph);
            yield return WaitScaled(cleaveTelegraph);

            Sfx.Play(SfxId.SwingHeavy, 0.9f);
            if (PlayerInFront(cleaveRangeX, cleaveRangeY))
            {
                HitPlayer(cleaveDamage);
            }

            if (phase >= 2)
            {
                // Sovereign Combo: nối ngay nhát đập xuống, phản chiếu combo Heavy của Knight Goblin.
                yield return WaitScaled(0.12f);
                PlayAnimation(slamAnim, DefaultSlamState, true);
                SetFlash(new Color(1f, 0.6f, 0.3f, 1f), comboSlamDelay);
                yield return WaitScaled(comboSlamDelay);
                Sfx.Play(SfxId.Slam);
                ShakeCamera(0.12f, 0.12f);
                if (PlayerInFront(comboSlamRangeX, comboSlamRangeY))
                {
                    HitPlayer(comboSlamDamage);
                }
            }

            yield return WaitScaled(cleaveRecovery);
            EndAction();
        }

        // ---------------------------------------------------------------- Sovereign Thrust

        private IEnumerator ThrustRoutine()
        {
            state = BossState.Acting;
            desiredVelocity = Vector2.zero;
            Vector2 delta = DeltaToPlayer();
            UpdateFacing(delta.x);
            float dir = facing;

            // Telegraph: hạ kiếm, mũi kiếm phát sáng + vạch đường lướt.
            PlayAnimation(idleAnim, DefaultIdleState, true);
            SpriteRenderer line = SpawnEffect(ProceduralSprites.Beam, new Color(1f, 0.25f, 0.2f, 0.45f), -5);
            Vector2 foot = OwnFoot();
            float lineLength = thrustSpeed * thrustDuration + 1.5f;
            line.transform.position = new Vector3(foot.x, foot.y + 0.15f, 0f);
            line.transform.localScale = new Vector3(lineLength * dir, 1.2f, 1f);
            SetFlash(new Color(1f, 0.95f, 0.6f, 1f), thrustTelegraph);
            Sfx.Play(SfxId.Warning, 0.6f);
            yield return WaitScaled(thrustTelegraph);
            Destroy(line.gameObject);

            PlayAnimation(dashAnim != null ? dashAnim : walkAnim, DefaultDashState, true);
            Sfx.Play(SfxId.Dash, 1f);
            bool hit = false;
            float elapsed = 0f;
            float lastX = rb.position.x;
            int stalled = 0;
            while (elapsed < thrustDuration && !isDead)
            {
                rb.MovePosition(rb.position + new Vector2(dir * thrustSpeed * slowMultiplier * Time.fixedDeltaTime, 0f));
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;

                if (!hit && targetPlayer != null)
                {
                    Vector2 d = DeltaToPlayer();
                    if (Mathf.Abs(d.x) <= 1.3f && Mathf.Abs(d.y) <= thrustHitHalfY)
                    {
                        hit = HitPlayer(thrustDamage);
                    }
                }

                // Đụng tường thì dừng.
                stalled = Mathf.Abs(rb.position.x - lastX) < 0.01f ? stalled + 1 : 0;
                lastX = rb.position.x;
                if (stalled >= 3)
                {
                    break;
                }
            }

            rb.linearVelocity = Vector2.zero;
            PlayAnimation(idleAnim, DefaultIdleState);
            yield return WaitScaled(0.45f);
            nextThrustTime = Time.time + thrustCooldown;
            EndAction();
        }

        // ---------------------------------------------------------------- Royal Guard & Riposte

        private IEnumerator GuardRoutine()
        {
            state = BossState.Guarding;
            desiredVelocity = Vector2.zero;
            nextGuardTime = Time.time + guardCooldown;
            PlayAnimation(idleAnim, DefaultIdleState, true);
            SetGuardVisual(true);
            yield return new WaitForSeconds(guardDuration);
            SetGuardVisual(false);
            EndAction(-0.4f);
        }

        private IEnumerator RiposteRoutine()
        {
            state = BossState.Acting;
            SetGuardVisual(false);
            Sfx.Play(SfxId.GuardBlock);
            CombatDamageEvents.RaisePopupText(transform.position + Vector3.up * 2.6f, "ĐỠ!", new Color(1f, 0.85f, 0.3f, 1f));

            Vector2 delta = DeltaToPlayer();
            UpdateFacing(delta.x);
            if (playerController != null)
            {
                playerController.ApplyKnockback(new Vector2(Mathf.Sign(delta.x == 0f ? facing : delta.x), 0f), riposteKnockback);
            }

            PlayAnimation(slamAnim, DefaultSlamState, true);
            yield return WaitScaled(0.12f);
            Sfx.Play(SfxId.SwingHeavy);
            HitPlayer(riposteDamage);
            yield return WaitScaled(0.55f);
            EndAction();
        }

        private IEnumerator GuardBrokenRoutine()
        {
            state = BossState.Stunned;
            SetGuardVisual(false);
            Sfx.Play(SfxId.GuardBreak);
            CombatDamageEvents.RaisePopupText(transform.position + Vector3.up * 2.6f, "PHÁ THẾ!", new Color(1f, 0.5f, 0.2f, 1f));
            yield return StunnedRoutine(guardBreakStun);
            EndAction(-AttackCooldown * 0.5f);
        }

        private IEnumerator StunnedRoutine(float duration)
        {
            desiredVelocity = Vector2.zero;
            PlayAnimation(idleAnim, DefaultIdleState, true);
            float elapsed = 0f;
            while (elapsed < duration && !isDead)
            {
                elapsed += Time.deltaTime;
                if (visualRoot != null)
                {
                    visualRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(elapsed * 14f) * 4f);
                }

                if (bodyRenderer != null && Time.time >= flashUntil)
                {
                    bodyRenderer.color = Color.Lerp(CurrentTint, new Color(0.55f, 0.55f, 0.65f, 1f), 0.5f);
                }

                yield return null;
            }

            if (visualRoot != null)
            {
                visualRoot.localRotation = Quaternion.identity;
            }

            ApplyTint();
        }

        // ---------------------------------------------------------------- Flame Decree / Triple Flame Wave

        private IEnumerator FlameDecreeRoutine()
        {
            state = BossState.Acting;
            desiredVelocity = Vector2.zero;
            UpdateFacing(DeltaToPlayer().x);
            PlayAnimation(castAnim != null ? castAnim : slamAnim, DefaultCastState, true);
            SetFlash(new Color(1f, 0.55f, 0.25f, 1f), flameTelegraph);
            yield return WaitScaled(flameTelegraph);

            Sfx.Play(SfxId.Slam, 0.8f);
            ShakeCamera(0.1f, 0.1f);
            Vector2 foot = OwnFoot();
            Vector2 origin = new Vector2(foot.x + facing * 1.2f, foot.y);
            string layer = bodyRenderer != null ? bodyRenderer.sortingLayerName : "Characters";

            if (phase >= 2)
            {
                KingFlameWave.Spawn(origin, new Vector2(facing, tripleFlameSpreadY), flameSpeed, flameDamage, flameBurnDps, flameBurnDuration, 2.6f, layer);
                KingFlameWave.Spawn(origin, new Vector2(facing, 0f), flameSpeed, flameDamage, flameBurnDps, flameBurnDuration, 2.6f, layer);
                KingFlameWave.Spawn(origin, new Vector2(facing, -tripleFlameSpreadY), flameSpeed, flameDamage, flameBurnDps, flameBurnDuration, 2.6f, layer);
            }
            else
            {
                KingFlameWave.Spawn(origin, new Vector2(facing, 0f), flameSpeed, flameDamage, flameBurnDps, flameBurnDuration, 2.6f, layer);
            }

            yield return WaitScaled(0.6f);
            nextFlameTime = Time.time + flameCooldown;
            EndAction();
        }

        // ---------------------------------------------------------------- Execution Leap

        private IEnumerator ExecutionLeapRoutine()
        {
            state = BossState.Airborne;
            desiredVelocity = Vector2.zero;
            nextLeapTime = Time.time + leapCooldown;
            SetCollidersEnabled(false);
            Sfx.Play(SfxId.Leap);

            // Nhảy vọt lên khỏi màn hình.
            PlayAnimation(dashAnim != null ? dashAnim : idleAnim, DefaultDashState, true);
            for (float t = 0f; t < leapRiseTime; t += Time.deltaTime)
            {
                SetVisualHeight(Mathf.Lerp(0f, leapHeight, t / leapRiseTime));
                yield return null;
            }

            SetVisualHeight(leapHeight);
            SetVisualAlpha(0f);

            // Vòng cảnh báo bám theo Player rồi khóa vị trí.
            SpriteRenderer warning = SpawnEffect(ProceduralSprites.Ring, new Color(1f, 0.2f, 0.15f, 0.75f), -5);
            Vector2 target = PlayerFoot();
            warning.transform.localScale = new Vector3(leapRadiusX / 0.45f, leapRadiusY / 0.45f, 1f);
            Sfx.Play(SfxId.Warning);
            for (float t = 0f; t < leapTrackTime; t += Time.deltaTime)
            {
                target = PlayerFoot();
                warning.transform.position = target;
                yield return null;
            }

            warning.color = new Color(1f, 0.05f, 0.05f, 0.95f);
            Sfx.Play(SfxId.Warning, 1f, 0.15f);
            for (float t = 0f; t < leapLockTime; t += Time.deltaTime)
            {
                float pulse = 1f + Mathf.Sin(t * 40f) * 0.04f;
                warning.transform.localScale = new Vector3(leapRadiusX / 0.45f * pulse, leapRadiusY / 0.45f * pulse, 1f);
                yield return null;
            }

            // Dịch cả thân tới vị trí khóa (chân trùng tâm vòng), rồi giáng xuống.
            Vector2 landPos = target + footOffsetFromPivot;
            rb.position = landPos;
            transform.position = new Vector3(landPos.x, landPos.y, transform.position.z);
            UpdateFacing(DeltaToPlayer().x);
            SetVisualAlpha(1f);
            PlayAnimation(slamAnim, DefaultSlamState, true);
            for (float t = 0f; t < leapFallTime; t += Time.deltaTime)
            {
                SetVisualHeight(Mathf.Lerp(leapHeight, 0f, t / leapFallTime));
                yield return null;
            }

            SetVisualHeight(0f);
            Destroy(warning.gameObject);
            SetCollidersEnabled(true);
            Sfx.Play(SfxId.Slam, 1f, 0f);
            ShakeCamera(0.3f, 0.25f);
            SpawnShockwave(target, 2.4f, new Color(1f, 0.6f, 0.25f, 0.8f));

            Vector2 foot = PlayerFoot();
            float nx = (foot.x - target.x) / Mathf.Max(0.01f, leapRadiusX);
            float ny = (foot.y - target.y) / Mathf.Max(0.01f, leapRadiusY);
            bool hit = nx * nx + ny * ny <= 1f && HitPlayer(leapDamage);
            if (hit && playerController != null)
            {
                playerController.ApplyStun(leapStun);
            }

            // Né được: kiếm cắm chặt xuống đất – cửa sổ an toàn để trừng phạt.
            state = BossState.Stunned;
            if (!hit)
            {
                CombatDamageEvents.RaisePopupText(transform.position + Vector3.up * 2.6f, "KIẾM BỊ KẸT!", new Color(0.7f, 0.95f, 1f, 1f));
            }

            yield return StunnedRoutine(hit ? 0.6f : leapStuckTime);
            EndAction();
        }

        // ---------------------------------------------------------------- Chuyển Phase

        private IEnumerator PhaseShiftRoutine()
        {
            state = BossState.PhaseShift;
            desiredVelocity = Vector2.zero;
            invulnerableUntil = Time.time + phaseShiftDuration;
            SetGuardVisual(false);
            if (visualRoot != null)
            {
                visualRoot.localRotation = Quaternion.identity;
            }

            PlayAnimation(castAnim != null ? castAnim : idleAnim, DefaultCastState, true);
            Sfx.Play(SfxId.BossRoar, 1f, 0f);
            ShakeCamera(0.4f, 0.18f);
            SpawnShockwave(OwnFoot(), roarRadius, new Color(1f, 0.8f, 0.35f, 0.85f));
            CombatDamageEvents.RaisePopupText(transform.position + Vector3.up * 3f, "NHÀ VUA NỔI GIẬN!", new Color(1f, 0.45f, 0.2f, 1f));

            // Gầm: đẩy lùi Player ở gần (không gây sát thương).
            if (playerController != null)
            {
                Vector2 delta = DeltaToPlayer();
                if (delta.magnitude <= roarRadius)
                {
                    playerController.ApplyKnockback(new Vector2(delta.x == 0f ? facing : Mathf.Sign(delta.x), 0f), roarKnockback, 0.25f);
                }
            }

            ApplyTint();
            ApplyAnimatorSpeed();
            yield return new WaitForSeconds(phaseShiftDuration);
            nextLeapTime = Mathf.Min(nextLeapTime, Time.time + 3f);
            EndAction(-AttackCooldown * 0.5f);
        }

        // ---------------------------------------------------------------- Nhận sát thương

        public void TakeDamage(float rawDamage, bool isHeavyAttack = false)
        {
            if (isDead || IsInvulnerable || rawDamage <= 0f)
            {
                return;
            }

            if (state == BossState.Guarding)
            {
                if (!isHeavyAttack)
                {
                    // Light Attack vào thế thủ: chặn toàn bộ và phản đòn ngay.
                    StartAction(RiposteRoutine());
                    return;
                }

                // Heavy Attack: phá thế, Boss choáng 2.5s và vẫn ăn sát thương đòn này.
                StartAction(GuardBrokenRoutine());
            }

            ApplyDamage(DamageCalculator.ApplyDefense(rawDamage, defense));
        }

        public void ApplyStatusDamage(float damage, bool ignoreDefense)
        {
            if (isDead || IsInvulnerable || damage <= 0f)
            {
                return;
            }

            ApplyDamage(ignoreDefense ? damage : DamageCalculator.ApplyDefense(damage, defense), flash: false);
        }

        public void SetSlowMultiplier(float multiplier)
        {
            slowMultiplier = Mathf.Clamp(multiplier, 0.1f, 1f);
            ApplyAnimatorSpeed();
        }

        private void ApplyDamage(float actualDamage, bool flash = true)
        {
            currentHP = Mathf.Max(0f, currentHP - actualDamage);
            if (flash)
            {
                SetFlash(Color.white, 0.08f);
            }

            if (currentHP <= 0f)
            {
                Die();
                return;
            }

            if (phase == 1 && currentHP <= maxHP * phaseThreshold)
            {
                phase = 2;
                StartAction(PhaseShiftRoutine());
            }
        }

        private void Die()
        {
            if (isDead)
            {
                return;
            }

            isDead = true;
            state = BossState.Dead;
            if (actionCoroutine != null)
            {
                StopCoroutine(actionCoroutine);
                actionCoroutine = null;
            }

            desiredVelocity = Vector2.zero;
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
            }

            SetGuardVisual(false);
            SetCollidersEnabled(false);
            Sfx.Play(SfxId.BossRoar, 0.8f, 0f);
            OnDied?.Invoke(this);
            StartCoroutine(DeathRoutine());
        }

        private IEnumerator DeathRoutine()
        {
            // Quỳ xuống rồi đổ gục, vương miện rơi lăn ra.
            if (crownRenderer != null)
            {
                crownRenderer.transform.SetParent(null, true);
                StartCoroutine(CrownRollRoutine(crownRenderer.transform));
            }

            if (auraRenderer != null)
            {
                auraRenderer.enabled = false;
            }

            PlayAnimation(idleAnim, DefaultIdleState, true);
            if (animator != null)
            {
                animator.speed = 0.3f;
            }

            const float duration = 1.6f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                if (visualRoot != null)
                {
                    visualRoot.localRotation = Quaternion.Euler(0f, 0f, -facing * Mathf.Lerp(0f, 80f, k * k));
                }

                if (bodyRenderer != null)
                {
                    Color c = Color.Lerp(CurrentTint, new Color(0.25f, 0.2f, 0.2f, 1f), k);
                    c.a = 1f - Mathf.Clamp01((k - 0.6f) / 0.4f);
                    bodyRenderer.color = c;
                }

                yield return null;
            }

            Destroy(gameObject);
        }

        private static IEnumerator CrownRollRoutine(Transform crown)
        {
            if (crown == null)
            {
                yield break;
            }

            Vector3 start = crown.position;
            float dir = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            const float duration = 0.9f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                if (crown == null)
                {
                    yield break;
                }

                float k = t / duration;
                float arc = Mathf.Sin(k * Mathf.PI) * 0.8f;
                crown.position = start + new Vector3(dir * 2.2f * k, -2.6f * k + arc, 0f);
                crown.rotation = Quaternion.Euler(0f, 0f, -dir * 360f * k);
                yield return null;
            }

            yield return new WaitForSeconds(4f);
            if (crown != null)
            {
                Destroy(crown.gameObject);
            }
        }

        // ---------------------------------------------------------------- Đánh trúng Player

        private bool PlayerInFront(float rangeX, float rangeY)
        {
            if (targetPlayer == null)
            {
                return false;
            }

            Vector2 d = DeltaToPlayer();
            bool inFront = d.x * facing >= -0.5f;
            return inFront && Mathf.Abs(d.x) <= rangeX && Mathf.Abs(d.y) <= rangeY;
        }

        /// <summary>Gây sát thương lên Player (Dash i-frame vẫn né được). Trả về true nếu trúng.</summary>
        private bool HitPlayer(float damage)
        {
            if (playerController == null || playerController.currentHP <= 0f || playerController.IsInvulnerable)
            {
                return false;
            }

            float before = playerController.currentHP;
            playerController.TakeDamage(damage, isHeavyAttack: false);
            bool hit = playerController.currentHP < before;
            if (hit)
            {
                Sfx.Play(SfxId.HitHeavy);
            }

            return hit;
        }

        private Vector2 DeltaToPlayer()
        {
            if (targetPlayer == null)
            {
                return Vector2.zero;
            }

            return PlayerFoot() - OwnFoot();
        }

        private Vector2 OwnFoot()
        {
            return (Vector2)transform.position - footOffsetFromPivot;
        }

        private Vector2 PlayerFoot()
        {
            return playerController != null
                ? CombatGeometry.GetFootPoint(playerController)
                : targetPlayer != null ? (Vector2)targetPlayer.position : (Vector2)transform.position;
        }

        // ---------------------------------------------------------------- Hiển thị

        private Color CurrentTint => phase >= 2 ? phase2Tint : armorTint;

        private void ApplyTint()
        {
            if (bodyRenderer != null && !isDead)
            {
                bodyRenderer.color = CurrentTint;
            }

            if (auraRenderer != null)
            {
                auraRenderer.enabled = phase >= 2 && !isDead;
            }
        }

        private void ApplyAnimatorSpeed()
        {
            if (animator != null && !isDead)
            {
                animator.speed = slowMultiplier * (phase >= 2 ? phase2AnimSpeed : 1f);
            }
        }

        private void SetFlash(Color color, float duration)
        {
            if (bodyRenderer == null)
            {
                return;
            }

            bodyRenderer.color = color;
            flashUntil = Time.time + duration;
        }

        private void UpdateFlash()
        {
            if (bodyRenderer != null && flashUntil > 0f && Time.time >= flashUntil && state != BossState.Airborne)
            {
                flashUntil = 0f;
                if (state != BossState.Stunned)
                {
                    bodyRenderer.color = CurrentTint;
                }
            }
        }

        private void CreateEffects()
        {
            Transform parent = visualRoot != null ? visualRoot : transform;
            string layer = bodyRenderer != null ? bodyRenderer.sortingLayerName : "Characters";
            int order = bodyRenderer != null ? bodyRenderer.sortingOrder : 0;

            // Hào quang lửa Phase 2 (sau lưng).
            var auraGo = new GameObject("Phase2Aura");
            auraGo.transform.SetParent(parent, false);
            auraRenderer = auraGo.AddComponent<SpriteRenderer>();
            auraRenderer.sprite = ProceduralSprites.SoftCircle;
            auraRenderer.color = new Color(1f, 0.45f, 0.1f, 0.55f);
            auraRenderer.sortingLayerName = layer;
            auraRenderer.sortingOrder = order - 1;
            auraGo.transform.localScale = new Vector3(3.2f, 4.2f, 1f);
            auraRenderer.enabled = false;

            // Hào quang vàng khi thủ (trước mặt).
            var guardGo = new GameObject("GuardAura");
            guardGo.transform.SetParent(parent, false);
            guardRenderer = guardGo.AddComponent<SpriteRenderer>();
            guardRenderer.sprite = ProceduralSprites.SoftCircle;
            guardRenderer.color = new Color(1f, 0.85f, 0.3f, 0.6f);
            guardRenderer.sortingLayerName = layer;
            guardRenderer.sortingOrder = order + 1;
            guardGo.transform.localPosition = new Vector3(0.5f, 0.1f, 0f);
            guardGo.transform.localScale = new Vector3(1.6f, 3f, 1f);
            guardRenderer.enabled = false;

            if (showProceduralCrown && bodyRenderer != null && bodyRenderer.sprite != null)
            {
                var crownGo = new GameObject("Crown");
                crownGo.transform.SetParent(parent, false);
                crownRenderer = crownGo.AddComponent<SpriteRenderer>();
                crownRenderer.sprite = ProceduralSprites.Crown;
                crownRenderer.sortingLayerName = layer;
                crownRenderer.sortingOrder = order + 2;
                // Đặt trên đỉnh đầu theo khung sprite (local space của Visual).
                float top = bodyRenderer.sprite.bounds.max.y;
                crownGo.transform.localPosition = new Vector3(crownOffset.x, top + crownOffset.y, 0f);
            }
        }

        private void UpdateEffects()
        {
            if (auraRenderer != null && auraRenderer.enabled)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.06f;
                auraRenderer.transform.localScale = new Vector3(3.2f * pulse, 4.2f * pulse, 1f);
            }

            if (guardRenderer != null && guardRenderer.enabled)
            {
                Color c = guardRenderer.color;
                c.a = 0.45f + Mathf.Sin(Time.time * 18f) * 0.15f;
                guardRenderer.color = c;
            }
        }

        private void SetGuardVisual(bool on)
        {
            if (guardRenderer != null)
            {
                guardRenderer.enabled = on;
            }

            if (on && bodyRenderer != null)
            {
                bodyRenderer.color = Color.Lerp(CurrentTint, new Color(1f, 0.9f, 0.5f, 1f), 0.5f);
            }
            else if (!on)
            {
                ApplyTint();
            }
        }

        private void SetVisualHeight(float height)
        {
            if (visualRoot != null && visualRoot != transform)
            {
                visualRoot.localPosition = visualBaseLocalPos + Vector3.up * (height / Mathf.Max(0.01f, Mathf.Abs(transform.localScale.y)));
            }
        }

        private void SetVisualAlpha(float alpha)
        {
            SetRendererAlpha(bodyRenderer, alpha);
            SetRendererAlpha(crownRenderer, alpha);
            if (auraRenderer != null && phase >= 2)
            {
                auraRenderer.enabled = alpha > 0.5f;
            }
        }

        private static void SetRendererAlpha(SpriteRenderer renderer, float alpha)
        {
            if (renderer == null)
            {
                return;
            }

            Color c = renderer.color;
            c.a = alpha;
            renderer.color = c;
        }

        private void SetCollidersEnabled(bool value)
        {
            for (int i = 0; i < ownColliders.Length; i++)
            {
                if (ownColliders[i] != null)
                {
                    ownColliders[i].enabled = value;
                }
            }
        }

        private SpriteRenderer SpawnEffect(Sprite sprite, Color color, int orderOffset, bool destroyOnInterrupt = true)
        {
            var go = new GameObject("KingFx");
            go.AddComponent<KingFxMarker>().DestroyOnInterrupt = destroyOnInterrupt;
            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingLayerName = bodyRenderer != null ? bodyRenderer.sortingLayerName : "Characters";
            renderer.sortingOrder = (bodyRenderer != null ? bodyRenderer.sortingOrder : 0) + orderOffset;
            return renderer;
        }

        private void SpawnShockwave(Vector2 center, float radius, Color color)
        {
            SpriteRenderer ring = SpawnEffect(ProceduralSprites.Ring, color, -4, false);
            ring.transform.position = center;
            StartCoroutine(ShockwaveRoutine(ring, radius));
        }

        private static IEnumerator ShockwaveRoutine(SpriteRenderer ring, float radius)
        {
            const float duration = 0.45f;
            Color baseColor = ring.color;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                if (ring == null)
                {
                    yield break;
                }

                float k = t / duration;
                float r = Mathf.Lerp(0.3f, radius, 1f - (1f - k) * (1f - k)) / 0.45f;
                ring.transform.localScale = new Vector3(r, r * 0.5f, 1f);
                Color c = baseColor;
                c.a = baseColor.a * (1f - k);
                ring.color = c;
                yield return null;
            }

            if (ring != null)
            {
                Destroy(ring.gameObject);
            }
        }

        private void ShakeCamera(float duration, float magnitude)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                StartCoroutine(ShakeRoutine(cam.transform, duration, magnitude));
            }
        }

        private static IEnumerator ShakeRoutine(Transform cam, float duration, float magnitude)
        {
            Vector3 origin = cam.localPosition;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                if (cam == null)
                {
                    yield break;
                }

                float falloff = 1f - t / duration;
                cam.localPosition = origin + (Vector3)(UnityEngine.Random.insideUnitCircle * magnitude * falloff);
                yield return null;
            }

            if (cam != null)
            {
                cam.localPosition = origin;
            }
        }

        // ---------------------------------------------------------------- Tiện ích

        private void StartAction(IEnumerator routine)
        {
            if (isDead)
            {
                return;
            }

            if (actionCoroutine != null)
            {
                StopCoroutine(actionCoroutine);
                actionCoroutine = null;
            }

            // Dọn hiệu ứng của đòn bị ngắt (đang nhảy / đang thủ).
            SetVisualHeight(0f);
            SetVisualAlpha(1f);
            SetCollidersEnabled(true);
            if (visualRoot != null)
            {
                visualRoot.localRotation = Quaternion.identity;
            }

            CleanupFx();
            actionCoroutine = StartCoroutine(routine);
        }

        private static void CleanupFx()
        {
            KingFxMarker[] leftovers = FindObjectsByType<KingFxMarker>();
            for (int i = 0; i < leftovers.Length; i++)
            {
                if (leftovers[i] != null && leftovers[i].DestroyOnInterrupt)
                {
                    Destroy(leftovers[i].gameObject);
                }
            }
        }

        private WaitForSeconds WaitScaled(float seconds)
        {
            float scale = Mathf.Max(0.1f, slowMultiplier) * (phase >= 2 ? phase2AnimSpeed : 1f);
            return new WaitForSeconds(Mathf.Max(0f, seconds) / scale);
        }

        private void UpdateFacing(float deltaX)
        {
            if (Mathf.Abs(deltaX) < 0.05f)
            {
                return;
            }

            facing = deltaX > 0f ? 1f : -1f;
            float visualDir = spriteFacesRight ? facing : -facing;
            Vector3 scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x) * visualDir;
            transform.localScale = scale;
        }

        private void PlayAnimation(AnimationClip clip, string fallbackStateName, bool forceRestart = false)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            string stateName = clip != null ? clip.name : fallbackStateName;
            if (string.IsNullOrEmpty(stateName) || (!forceRestart && currentAnimState == stateName))
            {
                return;
            }

            animator.Play(stateName, 0, 0f);
            currentAnimState = stateName;
        }

        private void LoadStatsFromData()
        {
            if (enemyData == null)
            {
                return;
            }

            maxHP = Mathf.Max(1f, enemyData.MaxHp);
            defense = enemyData.Defense;
            speedX = enemyData.SpeedX > 0f ? enemyData.SpeedX : speedX;
            speedY = enemyData.SpeedY > 0f ? enemyData.SpeedY : speedY;
            if (enemyData.BaseDamage > 0)
            {
                cleaveDamage = enemyData.BaseDamage;
            }

            if (enemyData.SpecialDamage > 0)
            {
                flameDamage = enemyData.SpecialDamage;
            }

            if (enemyData.SpecialCooldown > 0f)
            {
                flameCooldown = enemyData.SpecialCooldown;
            }

            if (enemyData.SpecialDuration > 0f)
            {
                flameBurnDuration = enemyData.SpecialDuration;
            }

            if (enemyData.TickDamagePerSecond > 0)
            {
                flameBurnDps = enemyData.TickDamagePerSecond;
            }
        }

        private void ResolvePlayer()
        {
            playerController = FindAnyObjectByType<PlayerController>();
            targetPlayer = playerController != null ? playerController.transform : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active = null;
        }
    }

    /// <summary>Đánh dấu object hiệu ứng tạm của Boss để dọn khi đòn bị ngắt.</summary>
    public class KingFxMarker : MonoBehaviour
    {
        public bool DestroyOnInterrupt = true;
    }
}
