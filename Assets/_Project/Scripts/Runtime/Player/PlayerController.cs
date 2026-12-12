using System;
using System.Collections;
using System.Collections.Generic;
using GoblinRevenge.Board;
using GoblinRevenge.Combat;
using GoblinRevenge.Data;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour, IDamageable
{
    [Header("=== DỮ LIỆU CHỈ SỐ (SCRIPTABLE OBJECT) ===")]
    public PlayerDataSO playerData;

    [Header("=== KÉO THẢ ANIMATION CLIPS VÀO ĐÂY ===")]
    public AnimationClip idleAnim;
    public AnimationClip walkAnim;
    public AnimationClip runAnim;
    public AnimationClip dashAnim;
    public AnimationClip[] lightComboAnims = new AnimationClip[4]; // 4 đòn đánh nhẹ
    public AnimationClip[] heavyComboAnims = new AnimationClip[2]; // 2 đòn đánh nặng
    public AnimationClip hurtAnim;
    public AnimationClip deathAnim;

    [Header("=== VÙNG ĐÁNH & KẺ ĐỊCH ===")]
    public Transform attackPoint;
    public float attackRange = 0.9f;
    public LayerMask enemyLayers;

    [Header("=== TRẠNG THÁI HIỆN TẠI (RUNTIME) ===")]
    public float currentHP;

    private Rigidbody2D rb;
    private BoxCollider2D footCollider;
    private Animator anim;
    private string currentAnimClipName;
    private Vector2[] walkablePolygon;
    private bool walkableResolved;
    private readonly RaycastHit2D[] dashCastHits = new RaycastHit2D[8];

    private Vector2 moveInput;
    private bool isSprinting;
    private bool isDashing;
    private int currentDashCharges;
    private float dashRechargeTimer;
    private float invulnerableEndTime;
    private bool isAttacking;
    private bool isDead;

    private int lightComboIndex = 0;
    private int heavyComboIndex = 0;
    private float lastCombatActionTime;
    private float nextLightAttackAllowedTime;
    private float nextHeavyAttackAllowedTime;
    private bool currentAttackIsLight;
    private float facingDirection = 1f;
    private Coroutine attackCoroutine;
    private Coroutine dashCoroutine;
    private Coroutine hitstopCoroutine;
    private bool isHitstopping;
    private float stunEndTime;
    private float knockbackEndTime;
    private Vector2 knockbackVelocity;

    public bool IsInvulnerable => Time.time < invulnerableEndTime;
    public bool IsStunned => Time.time < stunEndTime;
    public bool IsAttacking => isAttacking;
    public Vector2 MoveInput => moveInput;
    public Func<float, bool> DamageInterceptor { get; set; }

    /// <summary>Max HP thực tế sau khi cộng thêm chỉ số từ trang bị đang mặc (ví dụ Mũ +50 Max HP).</summary>
    public float EffectiveMaxHp => playerData != null
        ? Mathf.Max(1f, playerData.MaxHp + BoardRunState.Inventory.TotalBonusMaxHp)
        : 0f;

    /// <summary>DEF thực tế sau khi cộng thêm chỉ số từ trang bị đang mặc (ví dụ Giáp +20 DEF).</summary>
    public float EffectiveDefense => playerData != null
        ? Mathf.Max(0f, playerData.Defense + BoardRunState.Inventory.TotalBonusDefense)
        : 0f;

    /// <summary>ATK cộng thêm vào mỗi đòn đánh từ trang bị đang mặc (ví dụ Găng tay +7 ATK).</summary>
    public float BonusAttack => BoardRunState.Inventory.TotalBonusAttack;

    /// <summary>Tính sát thương đòn đánh sau khi cộng thêm Attack từ trang bị.</summary>
    public float CalculateAttackDamage(float baseDamage)
    {
        return Mathf.Max(0f, baseDamage + BonusAttack);
    }

    /// <summary>
    /// Cập nhật máu hiện tại và Max HP ngay lập tức khi vừa nhặt/mặc trang bị mới (tránh hồi máu khi nhặt trùng món cũ).
    /// </summary>
    public void ApplyEquipmentPickedUp(EquipmentDataSO equippedItem, EquipmentDataSO previousItem)
    {
        if (playerData == null || equippedItem == null)
        {
            return;
        }

        int oldBonusHp = previousItem != null ? previousItem.BonusMaxHp : 0;
        int deltaMaxHp = equippedItem.BonusMaxHp - oldBonusHp;
        float maxHp = EffectiveMaxHp;

        if (!isDead && deltaMaxHp > 0)
        {
            currentHP = Mathf.Clamp(currentHP + deltaMaxHp, 0f, maxHp);
        }
        else
        {
            currentHP = Mathf.Clamp(currentHP, 0f, maxHp);
        }

        BoardRunState.SavePlayerHp(currentHP, maxHp);
    }

    public void GrantInvulnerability(float duration)
    {
        invulnerableEndTime = duration > 0f ? Mathf.Max(invulnerableEndTime, Time.time + duration) : 0f;
    }

    void OnValidate()
    {
        if (lightComboAnims == null || lightComboAnims.Length != 4)
            System.Array.Resize(ref lightComboAnims, 4);
        if (heavyComboAnims == null || heavyComboAnims.Length != 2)
            System.Array.Resize(ref heavyComboAnims, 2);
    }

    void OnDisable()
    {
        ResetHitstop();
        if (anim != null) anim.speed = 1f;
        if (playerData != null && BoardRunState.HasPlayerState)
        {
            BoardRunState.SavePlayerHp(currentHP, EffectiveMaxHp);
        }
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        footCollider = GetComponent<BoxCollider2D>();
        anim = GetComponent<Animator>();

        if (playerData == null)
        {
            Debug.LogError("[PlayerController] Chưa gán PlayerDataSO (SO_Player_Default) vào Inspector!", this);
            enabled = false;
            return;
        }

        float maxHp = EffectiveMaxHp;
        if (BoardRunState.HasPlayerState)
        {
            currentHP = Mathf.Clamp(BoardRunState.PlayerCurrentHp, 0f, maxHp);
            BoardRunState.SavePlayerHp(currentHP, maxHp);
        }
        else
        {
            BoardRunState.InitializePlayerStateIfNeeded(maxHp);
            currentHP = maxHp;
        }

        currentDashCharges = playerData.MaxDashCharges;
    }

    void Update()
    {
        if (isDead || playerData == null) return;

        UpdateDashRecharge();

        if (IsStunned) return;

        if (!isAttacking && !isDashing && Time.time - lastCombatActionTime > playerData.ComboResetTime)
        {
            lightComboIndex = 0;
            heavyComboIndex = 0;
        }

        if (isDashing) return;

        HandleMovementInput();
        HandleCombatInput();
        UpdateMovementAnimation();
    }

    void FixedUpdate()
    {
        if (isDead)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        if (Time.time < knockbackEndTime)
        {
            rb.linearVelocity = Vector2.zero;
            rb.MovePosition(ClampPositionToWalkableZone(rb.position + knockbackVelocity * Time.fixedDeltaTime));
            return;
        }

        if (IsStunned)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        if (isDashing || playerData == null) return;

        if (isAttacking)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        float currentMult = isSprinting ? playerData.SprintMultiplier : 1f;
        Vector2 velocity = new Vector2(
            moveInput.x * playerData.SpeedX * currentMult,
            moveInput.y * playerData.SpeedY * currentMult
        );

        rb.MovePosition(ClampPositionToWalkableZone(rb.position + velocity * Time.fixedDeltaTime));
    }


    private void UpdateMovementAnimation()
    {
        if (isAttacking || isDashing) return;

        if (moveInput.sqrMagnitude > 0.01f)
        {
            if (isSprinting && runAnim != null) PlayAnimation(runAnim);
            else if (walkAnim != null) PlayAnimation(walkAnim);
        }
        else
        {
            if (idleAnim != null) PlayAnimation(idleAnim);
        }
    }

    private void SetFacing(float dir)
    {
        facingDirection = dir;
        Vector3 scale = transform.localScale;
        scale.x = Mathf.Abs(scale.x) * dir;
        transform.localScale = scale;
    }

    private void UpdateDashRecharge()
    {
        if (currentDashCharges >= playerData.MaxDashCharges) return;

        dashRechargeTimer -= Time.deltaTime;
        if (dashRechargeTimer <= 0f)
        {
            currentDashCharges = playerData.MaxDashCharges;
            dashRechargeTimer = 0f;
        }
    }

    private IEnumerator PerformDash()
    {
        if (attackCoroutine != null)
        {
            StopCoroutine(attackCoroutine);
            attackCoroutine = null;
        }

        isAttacking = false;
        currentAttackIsLight = false;
        isDashing = true;
        GoblinRevenge.Core.Sfx.Play(GoblinRevenge.Core.SfxId.Dash, 0.7f);
        currentDashCharges = Mathf.Max(0, currentDashCharges - 1);
        dashRechargeTimer = playerData.DashRechargeDuration;

        invulnerableEndTime = Time.time + playerData.DashDuration;

        if (dashAnim != null)
        {
            if (anim != null && playerData.DashDuration > 0f)
            {
                anim.speed = dashAnim.length / playerData.DashDuration;
            }
            PlayAnimation(dashAnim, forceRestart: true);
        }

        Vector2 dashDir = (moveInput.sqrMagnitude > 0.01f ? moveInput : new Vector2(facingDirection, 0f)).normalized;

        float elapsed = 0f;
        while (elapsed < playerData.DashDuration)
        {
            rb.linearVelocity = Vector2.zero;
            Vector2 nextPos = ComputeSafeDashPosition(rb.position, dashDir * (playerData.DashSpeed * Time.fixedDeltaTime));
            rb.MovePosition(nextPos);
            yield return new WaitForFixedUpdate();
            elapsed += Time.fixedDeltaTime;
        }

        rb.linearVelocity = Vector2.zero;
        rb.MovePosition(ClampPositionToWalkableZone(rb.position));
        if (anim != null) anim.speed = 1f;
        isDashing = false;
        dashCoroutine = null;
        lastCombatActionTime = Time.time;
    }

    private Vector2 ComputeSafeDashPosition(Vector2 startPos, Vector2 step)
    {
        if (step.sqrMagnitude <= 0.000001f)
        {
            return ClampPositionToWalkableZone(startPos);
        }

        Vector2 current = startPos;
        Vector2 remaining = step;
        const float skin = 0.02f;

        for (int pass = 0; pass < 2 && remaining.sqrMagnitude > 0.000001f; pass++)
        {
            float dist = remaining.magnitude;
            Vector2 dir = remaining / dist;
            if (!TryGetNearestWallHit(dir, dist + skin, out RaycastHit2D hit))
            {
                current += remaining;
                break;
            }

            float safeDist = Mathf.Max(0f, hit.distance - skin);
            current += dir * safeDist;

            float leftover = Mathf.Max(0f, dist - safeDist);
            Vector2 tangent = new Vector2(-hit.normal.y, hit.normal.x);
            float slide = Vector2.Dot(dir * leftover, tangent);
            remaining = tangent * slide;
        }

        return ClampPositionToWalkableZone(current);
    }

    private bool TryGetNearestWallHit(Vector2 direction, float distance, out RaycastHit2D nearestWallHit)
    {
        nearestWallHit = default;
        if (rb == null) return false;

        var filter = new ContactFilter2D { useTriggers = false };
        int count = rb.Cast(direction, filter, dashCastHits, distance);
        float minDist = float.MaxValue;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = dashCastHits[i];
            if (hit.collider == null || hit.collider.isTrigger) continue;
            // Dash vẫn lướt xuyên quái (i-frame), chỉ dừng trước tường WalkableZone / vật cản môi trường.
            if (hit.collider.GetComponentInParent<IDamageable>() != null) continue;

            if (hit.distance < minDist)
            {
                minDist = hit.distance;
                nearestWallHit = hit;
                found = true;
            }
        }

        return found;
    }

    private Vector2 ClampPositionToWalkableZone(Vector2 targetRbPos)
    {
        Vector2[] poly = ResolveWalkablePolygon();
        if (poly == null || poly.Length < 3) return targetRbPos;

        Vector2 footOffset = GetScaledFootOffset();
        Vector2 footPoint = targetRbPos + footOffset;
        if (CombatGeometry.IsPointInPolygon(poly, footPoint)) return targetRbPos;

        Vector2 clampedFoot = CombatGeometry.ClampPointToPolygon(poly, footPoint, 0.05f);
        return clampedFoot - footOffset;
    }

    private Vector2 GetScaledFootOffset()
    {
        if (footCollider == null) return Vector2.zero;

        Vector2 offset = footCollider.offset;
        Vector3 scale = transform.localScale;
        return new Vector2(offset.x * scale.x, offset.y * scale.y);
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

    private void HandleMovementInput()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        float x = 0f;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;

        float y = 0f;
        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;

        moveInput = new Vector2(x, y).normalized;

        isSprinting = (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed)
                      && moveInput.sqrMagnitude > 0.01f;

        if (!isAttacking)
        {
            if (x > 0) SetFacing(1f);
            else if (x < 0) SetFacing(-1f);
        }

        if ((kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame) && currentDashCharges > 0)
        {
            dashCoroutine = StartCoroutine(PerformDash());
        }
    }

    private void HandleCombatInput()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;

        bool lightPressed = (kb != null && kb.jKey.wasPressedThisFrame)
                            || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        bool heavyPressed = (kb != null && kb.kKey.wasPressedThisFrame)
                            || (mouse != null && mouse.rightButton.wasPressedThisFrame);

        if (heavyPressed
            && (!isAttacking || currentAttackIsLight)
            && Time.time >= nextHeavyAttackAllowedTime
            && playerData.HeavyComboDamages != null
            && playerData.HeavyComboDamages.Length > 0)
        {
            if (attackCoroutine != null)
            {
                StopCoroutine(attackCoroutine);
                attackCoroutine = null;
            }

            lightComboIndex = 0;
            int stepIndex = heavyComboIndex % playerData.HeavyComboDamages.Length;
            float dmg = CalculateAttackDamage(playerData.HeavyComboDamages[stepIndex]);
            AnimationClip clip = (heavyComboAnims != null && stepIndex < heavyComboAnims.Length) ? heavyComboAnims[stepIndex] : null;

            heavyComboIndex = (stepIndex + 1) % playerData.HeavyComboDamages.Length;
            bool isHeavyFinisher = heavyComboIndex == 0;
            attackCoroutine = StartCoroutine(ExecuteAttack(clip, dmg, isLightAttack: false, isHeavyFinisher, playerData.HeavyLungeDistance, playerData.FinisherHitstopDuration));
        }
        else if (lightPressed && !isAttacking && Time.time >= nextLightAttackAllowedTime && playerData.LightComboDamages != null && playerData.LightComboDamages.Length > 0)
        {
            heavyComboIndex = 0;
            int stepIndex = lightComboIndex % playerData.LightComboDamages.Length;
            float dmg = CalculateAttackDamage(playerData.LightComboDamages[stepIndex]);
            AnimationClip clip = (lightComboAnims != null && stepIndex < lightComboAnims.Length) ? lightComboAnims[stepIndex] : null;

            lightComboIndex = (stepIndex + 1) % playerData.LightComboDamages.Length;
            bool isComboFinisher = lightComboIndex == 0;
            float hitstop = isComboFinisher ? playerData.FinisherHitstopDuration : playerData.LightHitstopDuration;
            attackCoroutine = StartCoroutine(ExecuteAttack(clip, dmg, isLightAttack: true, isComboFinisher, playerData.LightLungeDistance, hitstop));
        }
    }

    private IEnumerator ExecuteAttack(
        AnimationClip clip,
        float rawDamage,
        bool isLightAttack,
        bool isComboFinisher,
        float lungeDistance,
        float hitstopDuration)
    {
        isAttacking = true;
        currentAttackIsLight = isLightAttack;
        lastCombatActionTime = Time.time;
        GoblinRevenge.Core.Sfx.Play(isLightAttack ? GoblinRevenge.Core.SfxId.SwingLight : GoblinRevenge.Core.SfxId.SwingHeavy);

        if (clip != null) PlayAnimation(clip, forceRestart: true);

        float lungeElapsed = 0f;
        float lungeDuration = playerData.AttackLungeDuration;
        if (lungeDistance > 0f && lungeDuration > 0f)
        {
            float lungeSpeed = lungeDistance / lungeDuration;
            while (lungeElapsed < lungeDuration)
            {
                float step = Mathf.Min(Time.fixedDeltaTime, lungeDuration - lungeElapsed);
                rb.MovePosition(rb.position + new Vector2(facingDirection * lungeSpeed * step, 0f));
                lungeElapsed += step;
                yield return new WaitForFixedUpdate();
            }
        }
        else if (lungeDistance > 0f)
        {
            rb.MovePosition(rb.position + new Vector2(facingDirection * lungeDistance, 0f));
        }

        if (DealDamageInArea(rawDamage, !isLightAttack) && hitstopDuration > 0f)
        {
            TriggerHitstop(hitstopDuration);
        }

        // Dùng chính độ dài của Animation Clip nếu có, nếu không thì dùng FallbackAttackDuration
        float totalWaitTime = (clip != null) ? clip.length : playerData.FallbackAttackDuration;
        float remainingWait = Mathf.Max(0f, totalWaitTime - lungeElapsed);
        if (remainingWait > 0f)
        {
            yield return new WaitForSeconds(remainingWait);
        }

        isAttacking = false;
        currentAttackIsLight = false;
        attackCoroutine = null;
        lastCombatActionTime = Time.time;

        if (isComboFinisher)
        {
            if (isLightAttack && playerData.LightFinisherRecoveryTime > 0f)
            {
                nextLightAttackAllowedTime = Time.time + playerData.LightFinisherRecoveryTime;
            }
            else if (!isLightAttack && playerData.HeavyFinisherRecoveryTime > 0f)
            {
                nextHeavyAttackAllowedTime = Time.time + playerData.HeavyFinisherRecoveryTime;
            }
        }
    }

    private void TriggerHitstop(float duration)
    {
        ResetHitstop();
        hitstopCoroutine = StartCoroutine(PerformHitstop(duration));
    }

    private IEnumerator PerformHitstop(float duration)
    {
        isHitstopping = true;
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(duration);
        Time.timeScale = 1f;
        isHitstopping = false;
        hitstopCoroutine = null;
    }

    private void ResetHitstop()
    {
        if (hitstopCoroutine != null)
        {
            StopCoroutine(hitstopCoroutine);
            hitstopCoroutine = null;
        }

        if (isHitstopping)
        {
            Time.timeScale = 1f;
            isHitstopping = false;
        }
    }

    private void PlayAnimation(AnimationClip clip, bool forceRestart = false)
    {
        if (anim == null || clip == null) return;
        if (!forceRestart && currentAnimClipName == clip.name) return;

        anim.Play(clip.name, 0, 0f);
        currentAnimClipName = clip.name;
    }

    private bool DealDamageInArea(float rawDamage, bool isHeavyAttack)
    {
        if (attackPoint == null) return false;

        bool hitAny = false;
        bool damagedAny = false;
        var hitTargets = new HashSet<IDamageable>();
        Collider2D[] hitEnemies = Physics2D.OverlapCircleAll(attackPoint.position, attackRange, enemyLayers);
        foreach (Collider2D enemy in hitEnemies)
        {
            IDamageable target = enemy.GetComponentInParent<IDamageable>();
            if (target != null && hitTargets.Add(target))
            {
                damagedAny |= ResolveHitOnTarget(target, rawDamage, isHeavyAttack);
                hitAny = true;
            }
        }

        if (damagedAny)
        {
            GoblinRevenge.Core.Sfx.Play(isHeavyAttack ? GoblinRevenge.Core.SfxId.HitHeavy : GoblinRevenge.Core.SfxId.HitLight);
        }
        else if (hitAny)
        {
            // Trúng nhưng không mất máu: bị khiên / thế thủ chặn.
            GoblinRevenge.Core.Sfx.Play(GoblinRevenge.Core.SfxId.GuardBlock);
        }

        return hitAny;
    }

    public static bool ResolveHitOnTarget(IDamageable target, float rawDamage, bool isHeavyAttack)
    {
        if (target == null) return false;

        Component targetComp = target as Component;
        IHealthReadable health = target as IHealthReadable
            ?? (targetComp != null ? targetComp.GetComponentInParent<IHealthReadable>() : null);
        float hpBefore = health != null ? health.CurrentHp : 0f;

        IStatusTarget statusTarget = target as IStatusTarget
            ?? (targetComp != null ? targetComp.GetComponentInParent<IStatusTarget>() : null);
        float postDefDamage = statusTarget != null
            ? DamageCalculator.ApplyDefense(rawDamage, statusTarget.DefenseValue)
            : rawDamage;

        target.TakeDamage(rawDamage, isHeavyAttack);

        // Đòn đánh nhẹ bị đỡ gây 0 sát thương HP và không được kích hoạt số sát thương hay hiệu ứng Stone xuyên khiên.
        if (health != null && health.CurrentHp >= hpBefore)
        {
            return false;
        }

        if (targetComp != null)
        {
            CombatDamageEvents.RaiseDamage(targetComp.transform.position + Vector3.up * 1.2f, postDefDamage, null);

            var stones = BoardRunState.Inventory.Stones;
            if (stones.Count > 0)
            {
                EnemyStatusController status = EnemyStatusController.GetOrAdd(targetComp.gameObject);
                for (int i = 0; i < stones.Count; i++)
                {
                    status.ApplyStoneHit(stones[i].Data, stones[i].Level, postDefDamage);
                }
            }
        }

        return true;
    }

    // Bom tự sát của Jester bám vào Player 1 giây trước khi nổ,
    // nên cần cơ chế làm choáng ngắt gọn đòn đánh và Dash đang thực hiện.
    public void ApplyStun(float duration)
    {
        if (isDead || duration <= 0f) return;

        CancelActiveActions();
        stunEndTime = Mathf.Max(stunEndTime, Time.time + duration);
        if (hurtAnim != null) PlayAnimation(hurtAnim, forceRestart: true);
    }

    public void ApplyKnockback(Vector2 direction, float distance, float duration = 0.18f)
    {
        if (isDead || distance <= 0f || duration <= 0f) return;

        Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : new Vector2(facingDirection, 0f);
        knockbackVelocity = dir * (distance / duration);
        knockbackEndTime = Time.time + duration;
    }

    public void TakeDamage(float rawDamage, bool isHeavyAttack = false)
    {
        if (isDead || IsInvulnerable || playerData == null || rawDamage <= 0f) return;
        // Chạy sau IsInvulnerable để i-frame Dash hợp lệ không làm thua thử thách No Damage, và trước SavePlayerHp.
        if (DamageInterceptor != null && DamageInterceptor(rawDamage)) return;

        float actualDamage = DamageCalculator.ApplyDefense(rawDamage, EffectiveDefense, playerData.DefenseConstantK);
        currentHP = Mathf.Max(0f, currentHP - actualDamage);
        BoardRunState.SavePlayerHp(currentHP, EffectiveMaxHp);
        GoblinRevenge.Core.Sfx.Play(GoblinRevenge.Core.SfxId.PlayerHurt);

        if (currentHP <= 0f)
        {
            isDead = true;
            CancelActiveActions();
            if (deathAnim != null) PlayAnimation(deathAnim);
            return;
        }

        if (hurtAnim != null) PlayAnimation(hurtAnim);
    }

    /// <summary>
    /// Nhận sát thương theo thời gian từ hiệu ứng trạng thái (ví dụ Burn của Draconic Knight)
    /// mà không bị chặn bởi i-frame Dash và không làm gián đoạn animation hành động hiện tại.
    /// </summary>
    public float ApplyStatusDamage(float rawDamage, bool ignoreDefense = false)
    {
        if (isDead || playerData == null || rawDamage <= 0f) return 0f;
        if (DamageInterceptor != null && DamageInterceptor(rawDamage)) return 0f;

        float actualDamage = ignoreDefense
            ? rawDamage
            : DamageCalculator.ApplyDefense(rawDamage, EffectiveDefense, playerData.DefenseConstantK);
        currentHP = Mathf.Max(0f, currentHP - actualDamage);
        BoardRunState.SavePlayerHp(currentHP, EffectiveMaxHp);

        if (currentHP <= 0f)
        {
            isDead = true;
            CancelActiveActions();
            if (deathAnim != null) PlayAnimation(deathAnim);
        }

        return actualDamage;
    }

    private void CancelActiveActions()
    {
        if (attackCoroutine != null)
        {
            StopCoroutine(attackCoroutine);
            attackCoroutine = null;
        }

        if (dashCoroutine != null)
        {
            StopCoroutine(dashCoroutine);
            dashCoroutine = null;
        }

        isAttacking = false;
        currentAttackIsLight = false;
        isDashing = false;
        ResetHitstop();
        if (anim != null) anim.speed = 1f;

        moveInput = Vector2.zero;
        isSprinting = false;
        if (isDead) knockbackEndTime = 0f;
        if (rb != null) rb.linearVelocity = Vector2.zero;
    }

    private void OnDrawGizmosSelected()
    {
        if (attackPoint == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(attackPoint.position, attackRange);
    }
}