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
    /// Hình ảnh: art riêng của King (Art/Characters/BossKing). Mỗi phase một bộ clip (King_P1_* / King_P2_*),
    /// Phase 2 có sẵn lửa trên kiếm/mắt trong sprite. Nhịp khung của clip khớp mốc ra đòn bên dưới
    /// (BossKingPrefabBuilder tạo clip + Animator + prefab).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class KingBoss : MonoBehaviour, IDamageable, IHealthReadable, IStatusTarget
    {
        /// <summary>Bộ clip của 1 phase. Clip để trống ở Phase 2 sẽ dùng clip Phase 1 (vd. PhaseRoar).</summary>
        [Serializable]
        public class KingAnimationSet
        {
            public AnimationClip idle;
            public AnimationClip walk;
            public AnimationClip cleave;
            public AnimationClip slam;
            public AnimationClip thrust;
            public AnimationClip castFlame;
            public AnimationClip guardLoop;
            public AnimationClip guardRiposte;
            public AnimationClip stunned;
            public AnimationClip stunnedLoop;
            public AnimationClip leapUp;
            public AnimationClip leapFall;
            public AnimationClip swordStuck;
            public AnimationClip hurt;
            public AnimationClip death;
            public AnimationClip phaseRoar;
        }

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

        /// <summary>Đòn có thể ép Boss ra khi test (BossTestHarness, F4–F8).</summary>
        public enum DebugAction
        {
            Cleave,
            Thrust,
            Guard,
            FlameDecree,
            ExecutionLeap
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
        /// <summary>Test: dừng AI (Boss đứng yên, chỉ ra đòn khi bị ép qua DebugForceAction).</summary>
        public bool DebugAiPaused { get; set; }
        public string DebugStateLabel => state.ToString();
        public string DisplayName => enemyData != null && !string.IsNullOrEmpty(enemyData.DisplayName) ? enemyData.DisplayName : "King";

        [Header("Dữ liệu")]
        [SerializeField] private EnemyDataSO enemyData;

        [Header("Hiển thị")]
        [Tooltip("Object con chứa SpriteRenderer + Animator (để nhấc lên khi nhảy mà không dịch collider chân).")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private Animator animator;
        [SerializeField] private bool spriteFacesRight = true;
        [SerializeField] private Color bodyTint = Color.white;
        [Tooltip("Màu nháy khi trúng đòn (nhân với sprite).")]
        [SerializeField] private Color hitFlashColor = new Color(1f, 0.55f, 0.55f, 1f);

        [Header("Animation Clips")]
        [SerializeField] private KingAnimationSet phase1Anims = new KingAnimationSet();
        [SerializeField] private KingAnimationSet phase2Anims = new KingAnimationSet();

        [Header("FX Sprites (Art/Characters/BossKing/Fx)")]
        [Tooltip("4 khung sóng lửa (king_fx_flame_wave). Trống → dùng sprite vẽ bằng code.")]
        [SerializeField] private Sprite[] flameWaveSprites = new Sprite[0];
        [Tooltip("4 khung vòng cảnh báo (king_fx_leap_warning): 0-1 vàng khi bám theo, 2-3 đỏ khi khóa.")]
        [SerializeField] private Sprite[] leapWarningSprites = new Sprite[0];
        [Tooltip("Kích thước hình elip bên trong 1 khung cảnh báo (unit, PPU 100) để scale khớp bán kính vùng nổ.")]
        [SerializeField] private Vector2 leapWarningEllipseSize = new Vector2(3.05f, 1.01f);

        [Header("Chỉ số mặc định (bị ghi đè bởi EnemyDataSO nếu có)")]
        [SerializeField] private float maxHP = 950f;
        [SerializeField] private float defense = 50f;
        [SerializeField] private float speedX = 4.8f;
        [SerializeField] private float speedY = 3.1f;

        [Header("Nhịp đánh")]
        [SerializeField] private float introDuration = 1.4f;
        [SerializeField] private float attackCooldownPhase1 = 0.95f;
        [SerializeField] private float attackCooldownPhase2 = 0.65f;

        [Header("Royal Cleave (Normal 1)")]
        [SerializeField] private float cleaveDamage = 44f;
        [SerializeField] private float cleaveRangeX = 3.6f;
        [SerializeField] private float cleaveRangeY = 0.9f;
        [SerializeField] private float cleaveTelegraph = 0.45f;
        [SerializeField] private float cleaveRecovery = 0.35f;

        [Header("Sovereign Combo – đập xuống (Phase 2)")]
        [SerializeField] private float comboSlamDamage = 58f;
        [SerializeField] private float comboSlamRangeX = 3.4f;
        [SerializeField] private float comboSlamRangeY = 0.6f;
        [SerializeField] private float comboSlamDelay = 0.3f;

        [Header("Sovereign Thrust (Normal 2)")]
        [SerializeField] private float thrustDamage = 48f;
        [SerializeField] private float thrustTelegraph = 0.55f;
        [SerializeField] private float thrustSpeed = 15f;
        [SerializeField] private float thrustDuration = 0.55f;
        [SerializeField] private float thrustHitHalfY = 0.55f;
        [Tooltip("Tầm mũi kiếm phía trước thân khi lướt đâm.")]
        [SerializeField] private float thrustReach = 3.2f;
        [SerializeField] private float thrustMinRangeX = 3.8f;
        [SerializeField] private float thrustMaxRangeX = 10f;
        [SerializeField] private float thrustAlignY = 0.7f;
        [SerializeField] private float thrustCooldown = 3.5f;

        [Header("Royal Guard & Riposte (Special 1)")]
        [SerializeField] private float guardDuration = 1.5f;
        [SerializeField] private float guardCooldown = 7f;
        [SerializeField] private float guardTriggerRangeX = 3.5f;
        [SerializeField] private float riposteDamage = 42f;
        [SerializeField] private float riposteKnockback = 2.4f;
        [SerializeField] private float guardBreakStun = 2.0f;

        [Header("Flame Decree (Special 2)")]
        [SerializeField] private float flameDamage = 38f;
        [SerializeField] private float flameBurnDps = 5f;
        [SerializeField] private float flameBurnDuration = 4f;
        [SerializeField] private float flameCooldown = 6f;
        [SerializeField] private float flameMinRangeX = 4.5f;
        [Tooltip("Sóng lửa xuất hiện cách chân Boss bao xa (khớp chỗ lửa bùng trong clip CastFlame).")]
        [SerializeField] private float flameSpawnOffsetX = 3.6f;
        [SerializeField] private float flameTelegraph = 0.5f;
        [SerializeField] private float flameSpeed = 10f;
        [Tooltip("Độ chếch trục Y của 2 sóng lửa bên ngoài ở Phase 2 (Triple Flame Wave).")]
        [SerializeField] private float tripleFlameSpreadY = 0.32f;

        [Header("Execution Leap (Ultimate – Phase 2)")]
        [SerializeField] private float leapDamage = 72f;
        [SerializeField] private float leapStun = 1.5f;
        [SerializeField] private float leapCooldown = 10f;
        [SerializeField] private float leapCrouchTime = 0.18f;
        [SerializeField] private float leapRiseTime = 0.35f;
        [SerializeField] private float leapTrackTime = 0.5f;
        [SerializeField] private float leapLockTime = 0.32f;
        [SerializeField] private float leapFallTime = 0.15f;
        [SerializeField] private float leapHeight = 9f;
        [SerializeField] private float leapRadiusX = 1.7f;
        [SerializeField] private float leapRadiusY = 0.85f;
        [SerializeField] private float leapStuckTime = 1.2f;
        [Tooltip("Mốc khung đập đất trong clip Slam (giây) – dùng khi Boss giáng xuống trúng Player.")]
        [SerializeField] private float slamImpactTime = 0.3f;

        [Header("Chuyển Phase")]
        [SerializeField, Range(0.1f, 0.9f)] private float phaseThreshold = 0.5f;
        [SerializeField] private float phaseShiftDuration = 1.2f;
        [SerializeField] private float roarKnockback = 2.6f;
        [SerializeField] private float roarRadius = 4.5f;
        [SerializeField] private float phase2AnimSpeed = 1.25f;

        [Header("Runtime")]
        [SerializeField] private float currentHP;

        private Rigidbody2D rb;
        private Transform targetPlayer;
        private PlayerController playerController;
        private Collider2D[] ownColliders = new Collider2D[0];
        private string currentAnimState;
        private float hurtAnimUntil;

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
        private Vector2[] walkablePolygon;
        private bool walkableResolved;
        private Coroutine actionCoroutine;
        private Coroutine shakeCoroutine;
        private Transform shakenCamera;
        private Vector3 shakenCameraOrigin;
        private bool hasShakenCameraOrigin;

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
            ApplyTint();

            float now = Time.time;
            state = BossState.Intro;
            nextActionTime = now + introDuration;
            nextThrustTime = now + introDuration + 2f;
            nextGuardTime = now + introDuration + 4f;
            nextFlameTime = now + introDuration + 3f;
            nextLeapTime = now + 4f;
            invulnerableUntil = now + introDuration * 0.5f;
            PlayAnimation(Anim(s => s.idle));
            Sfx.Play(SfxId.BossRoar, 1f, 0f);
            CombatDamageEvents.RaisePopupText(transform.position + Vector3.up * 3f, DisplayName.ToUpper(), new Color(1f, 0.82f, 0.3f, 1f));
        }

        private void OnDestroy()
        {
            ResetCameraShake();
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

            if (DebugAiPaused)
            {
                desiredVelocity = Vector2.zero;
                PlayLocomotion(Anim(s => s.idle));
                return;
            }

            if (playerController != null && playerController.currentHP <= 0f)
            {
                desiredVelocity = Vector2.zero;
                PlayLocomotion(Anim(s => s.idle));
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
                rb.MovePosition(ClampPositionToWalkableZone(rb.position + desiredVelocity * Time.fixedDeltaTime));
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
                if (now >= nextGuardTime && UnityEngine.Random.value < 0.30f)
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
                PlayLocomotion(Anim(s => s.idle));
                return;
            }

            Vector2 dir = delta.normalized;
            desiredVelocity = new Vector2(dir.x * speedX * slowMultiplier, dir.y * speedY * slowMultiplier);
            PlayLocomotion(Anim(s => s.walk));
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
            PlayAnimation(Anim(s => s.cleave), true);
            SetFlash(new Color(1f, 0.92f, 0.7f, 1f), cleaveTelegraph);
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
                PlayAnimation(Anim(s => s.slam), true);
                SetFlash(new Color(1f, 0.75f, 0.55f, 1f), comboSlamDelay);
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

            // Telegraph: hạ kiếm, mũi kiếm phát sáng + vạch đường lướt (clip Thrust: khung 0-1 gồng, 2-3 lướt).
            PlayAnimation(Anim(s => s.thrust), true);
            SpriteRenderer line = SpawnEffect(ProceduralSprites.Beam, new Color(1f, 0.25f, 0.2f, 0.45f), -5);
            Vector2 foot = OwnFoot();
            float lineLength = thrustSpeed * thrustDuration + 1.5f;
            line.transform.position = new Vector3(foot.x, foot.y + 0.15f, 0f);
            line.transform.localScale = new Vector3(lineLength * dir, 1.2f, 1f);
            SetFlash(new Color(1f, 0.95f, 0.75f, 1f), thrustTelegraph);
            Sfx.Play(SfxId.Warning, 0.6f);
            yield return WaitScaled(thrustTelegraph);
            Destroy(line.gameObject);

            Sfx.Play(SfxId.Dash, 1f);
            bool hit = false;
            float elapsed = 0f;
            float lastX = rb.position.x;
            int stalled = 0;
            while (elapsed < thrustDuration && !isDead)
            {
                Vector2 nextPos = ClampPositionToWalkableZone(rb.position + new Vector2(dir * thrustSpeed * slowMultiplier * Time.fixedDeltaTime, 0f));
                rb.MovePosition(nextPos);
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;

                if (!hit && targetPlayer != null)
                {
                    Vector2 d = DeltaToPlayer();
                    float ahead = d.x * dir;
                    if (ahead >= -0.8f && ahead <= thrustReach && Mathf.Abs(d.y) <= thrustHitHalfY)
                    {
                        hit = HitPlayer(thrustDamage);
                    }
                }

                // Đụng tường thì dừng.
                stalled = Mathf.Abs(nextPos.x - lastX) < 0.01f ? stalled + 1 : 0;
                lastX = nextPos.x;
                if (stalled >= 3)
                {
                    break;
                }
            }

            rb.linearVelocity = Vector2.zero;
            yield return WaitScaled(0.3f);
            PlayAnimation(Anim(s => s.idle));
            yield return WaitScaled(0.15f);
            nextThrustTime = Time.time + thrustCooldown;
            EndAction();
        }

        // ---------------------------------------------------------------- Royal Guard & Riposte

        private IEnumerator GuardRoutine()
        {
            state = BossState.Guarding;
            desiredVelocity = Vector2.zero;
            nextGuardTime = Time.time + guardCooldown;
            PlayAnimation(Anim(s => s.guardLoop), true);
            yield return new WaitForSeconds(guardDuration);
            EndAction(-0.4f);
        }

        private IEnumerator RiposteRoutine()
        {
            state = BossState.Acting;
            Sfx.Play(SfxId.GuardBlock);
            CombatDamageEvents.RaisePopupText(transform.position + Vector3.up * 3f, "ĐỠ!", new Color(1f, 0.85f, 0.3f, 1f));

            Vector2 delta = DeltaToPlayer();
            UpdateFacing(delta.x);
            if (playerController != null)
            {
                playerController.ApplyKnockback(new Vector2(Mathf.Sign(delta.x == 0f ? facing : delta.x), 0f), riposteKnockback);
            }

            PlayAnimation(Anim(s => s.guardRiposte), true);
            yield return WaitScaled(0.12f);
            Sfx.Play(SfxId.SwingHeavy);
            HitPlayer(riposteDamage);
            yield return WaitScaled(0.55f);
            EndAction();
        }

        private IEnumerator GuardBrokenRoutine()
        {
            state = BossState.Stunned;
            Sfx.Play(SfxId.GuardBreak);
            CombatDamageEvents.RaisePopupText(transform.position + Vector3.up * 3f, "PHÁ THẾ!", new Color(1f, 0.5f, 0.2f, 1f));
            yield return StunnedRoutine(guardBreakStun);
            EndAction(-AttackCooldown * 0.5f);
        }

        /// <summary>Choáng tại chỗ: Stunned (bật kiếm) → StunnedLoop (khụy gối); swordStuck = kiếm cắm đất sau Execution Leap.</summary>
        private IEnumerator StunnedRoutine(float duration, bool swordStuck = false)
        {
            desiredVelocity = Vector2.zero;
            AnimationClip intro = swordStuck ? Anim(s => s.swordStuck) : Anim(s => s.stunned);
            PlayAnimation(intro, true);
            bool looping = swordStuck;
            float introLength = intro != null ? intro.length : 0f;
            float elapsed = 0f;
            while (elapsed < duration && !isDead)
            {
                elapsed += Time.deltaTime;
                if (!looping && elapsed >= introLength)
                {
                    looping = true;
                    PlayAnimation(Anim(s => s.stunnedLoop), true);
                }

                yield return null;
            }

            ApplyTint();
        }

        // ---------------------------------------------------------------- Flame Decree / Triple Flame Wave

        private IEnumerator FlameDecreeRoutine()
        {
            state = BossState.Acting;
            desiredVelocity = Vector2.zero;
            UpdateFacing(DeltaToPlayer().x);
            PlayAnimation(Anim(s => s.castFlame), true);
            SetFlash(new Color(1f, 0.8f, 0.6f, 1f), flameTelegraph);
            yield return WaitScaled(flameTelegraph);

            Sfx.Play(SfxId.Slam, 0.8f);
            ShakeCamera(0.1f, 0.1f);
            Vector2 foot = OwnFoot();
            Vector2 origin = new Vector2(foot.x + facing * flameSpawnOffsetX, foot.y);
            string layer = bodyRenderer != null ? bodyRenderer.sortingLayerName : "Characters";

            if (phase >= 2)
            {
                KingFlameWave.Spawn(origin, new Vector2(facing, tripleFlameSpreadY), flameSpeed, flameDamage, flameBurnDps, flameBurnDuration, 2.6f, layer, flameWaveSprites);
                KingFlameWave.Spawn(origin, new Vector2(facing, 0f), flameSpeed, flameDamage, flameBurnDps, flameBurnDuration, 2.6f, layer, flameWaveSprites);
                KingFlameWave.Spawn(origin, new Vector2(facing, -tripleFlameSpreadY), flameSpeed, flameDamage, flameBurnDps, flameBurnDuration, 2.6f, layer, flameWaveSprites);
            }
            else
            {
                KingFlameWave.Spawn(origin, new Vector2(facing, 0f), flameSpeed, flameDamage, flameBurnDps, flameBurnDuration, 2.6f, layer, flameWaveSprites);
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

            // Khom người lấy đà rồi nhảy vọt lên khỏi màn hình (clip LeapUp: khung 0 khom, khung 1 bật lên).
            PlayAnimation(Anim(s => s.leapUp), true);
            yield return WaitScaled(leapCrouchTime);
            for (float t = 0f; t < leapRiseTime; t += Time.deltaTime)
            {
                SetVisualHeight(Mathf.Lerp(0f, leapHeight, t / leapRiseTime));
                yield return null;
            }

            SetVisualHeight(leapHeight);
            SetVisualAlpha(0f);

            // Vòng cảnh báo bám theo Player rồi khóa vị trí.
            bool hasWarningArt = leapWarningSprites != null && leapWarningSprites.Length >= 4;
            SpriteRenderer warning = hasWarningArt
                ? SpawnEffect(leapWarningSprites[0], Color.white, -5)
                : SpawnEffect(ProceduralSprites.Ring, new Color(1f, 0.2f, 0.15f, 0.75f), -5);
            Vector3 warningScale = hasWarningArt
                ? new Vector3(2f * leapRadiusX / Mathf.Max(0.01f, leapWarningEllipseSize.x), 2f * leapRadiusY / Mathf.Max(0.01f, leapWarningEllipseSize.y), 1f)
                : new Vector3(leapRadiusX / 0.45f, leapRadiusY / 0.45f, 1f);
            Vector2 target = ClampFootToWalkableZone(PlayerFoot());
            warning.transform.localScale = warningScale;
            Sfx.Play(SfxId.Warning);
            for (float t = 0f; t < leapTrackTime; t += Time.deltaTime)
            {
                target = ClampFootToWalkableZone(PlayerFoot());
                warning.transform.position = target;
                if (hasWarningArt)
                {
                    warning.sprite = leapWarningSprites[(int)(t * 8f) % 2];
                }

                yield return null;
            }

            if (!hasWarningArt)
            {
                warning.color = new Color(1f, 0.05f, 0.05f, 0.95f);
            }

            Sfx.Play(SfxId.Warning, 1f, 0.15f);
            for (float t = 0f; t < leapLockTime; t += Time.deltaTime)
            {
                float pulse = 1f + Mathf.Sin(t * 40f) * 0.04f;
                warning.transform.localScale = new Vector3(warningScale.x * pulse, warningScale.y * pulse, 1f);
                if (hasWarningArt)
                {
                    warning.sprite = leapWarningSprites[2 + (int)(t * 10f) % 2];
                }

                yield return null;
            }

            // Dịch cả thân tới vị trí khóa (chân trùng tâm vòng), rồi giáng xuống.
            Vector2 landPos = target + footOffsetFromPivot;
            rb.position = landPos;
            transform.position = new Vector3(landPos.x, landPos.y, transform.position.z);
            UpdateFacing(DeltaToPlayer().x);
            SetVisualAlpha(1f);
            PlayAnimation(Anim(s => s.leapFall), true);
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
            if (hit)
            {
                PlayAnimation(Anim(s => s.slam), true, slamImpactTime);
                yield return WaitScaled(0.6f);
            }
            else
            {
                CombatDamageEvents.RaisePopupText(transform.position + Vector3.up * 3f, "KIẾM BỊ KẸT!", new Color(0.7f, 0.95f, 1f, 1f));
                yield return StunnedRoutine(leapStuckTime, swordStuck: true);
            }

            EndAction();
        }

        // ---------------------------------------------------------------- Chuyển Phase

        private IEnumerator PhaseShiftRoutine()
        {
            state = BossState.PhaseShift;
            desiredVelocity = Vector2.zero;
            invulnerableUntil = Time.time + phaseShiftDuration;
            if (visualRoot != null)
            {
                visualRoot.localRotation = Quaternion.identity;
            }

            // Gầm chuyển phase (clip Phase 1: giơ kiếm lên trời, áo choàng bốc cháy); xong thì các clip chuyển sang bộ Phase 2.
            ApplyAnimatorSpeed(1f);
            PlayAnimation(Anim(s => s.phaseRoar), true);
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
            yield return new WaitForSeconds(phaseShiftDuration);
            ApplyAnimatorSpeed();
            PlayAnimation(Anim(s => s.idle), true);
            nextLeapTime = Mathf.Min(nextLeapTime, Time.time + 3f);
            EndAction(-AttackCooldown * 0.5f);
        }

        // ---------------------------------------------------------------- Lệnh test (BossTestHarness)

        /// <summary>Test: hạ HP về mốc chuyển phase và chạy hoạt cảnh gầm sang Phase 2.</summary>
        public void DebugEnterPhase2()
        {
            if (isDead || phase >= 2)
            {
                return;
            }

            currentHP = Mathf.Min(currentHP, maxHP * phaseThreshold);
            phase = 2;
            StartAction(PhaseShiftRoutine());
        }

        /// <summary>Test: ép Boss ra 1 đòn ngay (bỏ qua hồi chiêu). Trả về false nếu Boss đang chuyển phase / đang nhảy.</summary>
        public bool DebugForceAction(DebugAction action)
        {
            if (isDead || targetPlayer == null || state == BossState.PhaseShift || state == BossState.Airborne)
            {
                return false;
            }

            UpdateFacing(DeltaToPlayer().x);
            switch (action)
            {
                case DebugAction.Cleave:
                    StartAction(CleaveRoutine());
                    break;
                case DebugAction.Thrust:
                    StartAction(ThrustRoutine());
                    break;
                case DebugAction.Guard:
                    StartAction(GuardRoutine());
                    break;
                case DebugAction.FlameDecree:
                    StartAction(FlameDecreeRoutine());
                    break;
                case DebugAction.ExecutionLeap:
                    StartAction(ExecutionLeapRoutine());
                    break;
            }

            return true;
        }

        /// <summary>Test: hạ Boss ngay (chạy hoạt cảnh chết + màn chiến thắng như bình thường).</summary>
        public void DebugKill()
        {
            if (isDead)
            {
                return;
            }

            currentHP = 0f;
            Die();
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
                SetFlash(hitFlashColor, 0.08f);

                // Không bị khựng: chỉ giật nhẹ clip Hurt khi đang đi/đứng, AI vẫn chạy tiếp.
                AnimationClip hurt = Anim(s => s.hurt);
                if (state == BossState.Chase && hurt != null && currentHP > 0f)
                {
                    PlayAnimation(hurt, true);
                    hurtAnimUntil = Time.time + hurt.length;
                }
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

            SetCollidersEnabled(false);
            CleanupFx();
            ResetCameraShake();
            Sfx.Play(SfxId.BossRoar, 0.8f, 0f);
            OnDied?.Invoke(this);
            StartCoroutine(DeathRoutine());
        }

        private IEnumerator DeathRoutine()
        {
            // Clip Death: quỳ chống kiếm → đổ gục → vương miện rơi lăn ra. Giữ khung cuối rồi mờ dần.
            SetVisualHeight(0f);
            if (visualRoot != null)
            {
                visualRoot.localRotation = Quaternion.identity;
            }

            if (bodyRenderer != null)
            {
                bodyRenderer.color = bodyTint;
            }

            if (animator != null)
            {
                animator.speed = 1f;
            }

            AnimationClip death = Anim(s => s.death);
            PlayAnimation(death, true);
            yield return new WaitForSeconds((death != null ? death.length : 1f) + 0.5f);

            const float fade = 0.6f;
            for (float t = 0f; t < fade; t += Time.deltaTime)
            {
                SetVisualAlpha(1f - t / fade);
                yield return null;
            }

            CombatGeometry.Despawn(gameObject);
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

        private Vector2 ClampPositionToWalkableZone(Vector2 targetRbPos)
        {
            Vector2[] poly = ResolveWalkablePolygon();
            if (poly == null || poly.Length < 3) return targetRbPos;

            Vector2 footPoint = targetRbPos - footOffsetFromPivot;
            if (CombatGeometry.IsPointInPolygon(poly, footPoint)) return targetRbPos;

            return CombatGeometry.ClampPointToPolygon(poly, footPoint, 0.12f) + footOffsetFromPivot;
        }

        private Vector2 ClampFootToWalkableZone(Vector2 footPoint)
        {
            Vector2[] poly = ResolveWalkablePolygon();
            if (poly == null || poly.Length < 3) return footPoint;

            return CombatGeometry.ClampPointToPolygon(poly, footPoint, 0.12f);
        }

        private Vector2[] ResolveWalkablePolygon()
        {
            if (!walkableResolved)
            {
                walkableResolved = true;
                walkablePolygon = CombatGeometry.ResolveWalkablePolygon();
            }

            return walkablePolygon;
        }

        // ---------------------------------------------------------------- Hiển thị

        private Color CurrentTint => bodyTint;

        private void ApplyTint()
        {
            if (bodyRenderer != null && !isDead)
            {
                Color c = CurrentTint;
                c.a = bodyRenderer.color.a;
                bodyRenderer.color = c;
            }
        }

        private void ApplyAnimatorSpeed(float overrideSpeed = -1f)
        {
            if (animator != null && !isDead)
            {
                animator.speed = overrideSpeed > 0f
                    ? overrideSpeed
                    : slowMultiplier * (phase >= 2 ? phase2AnimSpeed : 1f);
            }
        }

        private void SetFlash(Color color, float duration)
        {
            if (bodyRenderer == null)
            {
                return;
            }

            color.a = bodyRenderer.color.a;
            bodyRenderer.color = color;
            flashUntil = Time.time + duration;
        }

        private void UpdateFlash()
        {
            if (bodyRenderer != null && flashUntil > 0f && Time.time >= flashUntil && state != BossState.Airborne)
            {
                flashUntil = 0f;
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
            if (cam == null)
            {
                return;
            }

            if (shakenCamera != cam.transform)
            {
                ResetCameraShake();
                shakenCamera = cam.transform;
                shakenCameraOrigin = shakenCamera.localPosition;
                hasShakenCameraOrigin = true;
            }
            else if (shakeCoroutine != null)
            {
                StopCoroutine(shakeCoroutine);
                shakeCoroutine = null;
                if (hasShakenCameraOrigin)
                {
                    shakenCamera.localPosition = shakenCameraOrigin;
                }
            }
            else if (!hasShakenCameraOrigin)
            {
                shakenCameraOrigin = shakenCamera.localPosition;
                hasShakenCameraOrigin = true;
            }

            shakeCoroutine = StartCoroutine(ShakeRoutine(shakenCamera, duration, magnitude));
        }

        private void ResetCameraShake()
        {
            if (shakeCoroutine != null)
            {
                StopCoroutine(shakeCoroutine);
                shakeCoroutine = null;
            }

            if (shakenCamera != null && hasShakenCameraOrigin)
            {
                shakenCamera.localPosition = shakenCameraOrigin;
            }

            shakenCamera = null;
            hasShakenCameraOrigin = false;
        }

        private IEnumerator ShakeRoutine(Transform cam, float duration, float magnitude)
        {
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                if (cam == null)
                {
                    shakeCoroutine = null;
                    hasShakenCameraOrigin = false;
                    yield break;
                }

                float falloff = 1f - t / duration;
                cam.localPosition = shakenCameraOrigin + (Vector3)(UnityEngine.Random.insideUnitCircle * magnitude * falloff);
                yield return null;
            }

            if (cam != null && hasShakenCameraOrigin)
            {
                cam.localPosition = shakenCameraOrigin;
            }

            shakeCoroutine = null;
            hasShakenCameraOrigin = false;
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

        /// <summary>Clip của phase hiện tại; Phase 2 thiếu clip thì dùng của Phase 1, cuối cùng là Idle.</summary>
        private AnimationClip Anim(Func<KingAnimationSet, AnimationClip> pick)
        {
            KingAnimationSet current = phase >= 2 ? phase2Anims : phase1Anims;
            AnimationClip clip = current != null ? pick(current) : null;
            if (clip == null && phase1Anims != null)
            {
                clip = pick(phase1Anims);
            }

            if (clip == null)
            {
                clip = current != null && current.idle != null ? current.idle : phase1Anims?.idle;
            }

            return clip;
        }

        /// <summary>Đi/đứng: không đè lên clip Hurt đang giật.</summary>
        private void PlayLocomotion(AnimationClip clip)
        {
            if (Time.time < hurtAnimUntil)
            {
                return;
            }

            PlayAnimation(clip);
        }

        private void PlayAnimation(AnimationClip clip, bool forceRestart = false, float startTime = 0f)
        {
            if (clip == null || animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            string stateName = clip.name;
            if (!forceRestart && currentAnimState == stateName)
            {
                return;
            }

            int hash = Animator.StringToHash(stateName);
            if (!animator.HasState(0, hash))
            {
                Debug.LogWarning($"[KingBoss] Animator thiếu state '{stateName}'. Chạy lại Goblin Revenge/Enemies/Build Boss King Prefab.", this);
                return;
            }

            if (forceRestart)
            {
                hurtAnimUntil = 0f;
            }

            float normalized = clip.length > 0f ? Mathf.Clamp01(startTime / clip.length) : 0f;
            animator.Play(hash, 0, normalized);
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
