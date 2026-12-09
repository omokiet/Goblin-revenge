using System.Collections;
using System.Collections.Generic;
using GoblinRevenge.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour, IDamageable
{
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

    [Header("=== CHỈ SỐ CƠ BẢN (STATS) ===")]
    public float maxHP = 200f;
    public float currentHP;
    public float defense = 15f;
    public float defenseConstantK = 100f;

    [Header("=== TỐC ĐỘ DI CHUYỂN (2.5D) ===")]
    public float speedX = 6.5f;
    public float speedY = 4.2f;
    public float sprintMultiplier = 1.45f;

    [Header("=== LƯỚT (DASH) ===")]
    public float dashSpeed = 16f;
    public float dashDuration = 0.18f;
    public int maxDashCharges = 2;
    public float dashCooldown = 1f;

    [Header("=== SÁT THƯƠNG COMBO ===")]
    public float[] lightComboDamages = { 14f, 16f, 18f, 24f };
    public float[] heavyComboDamages = { 34f, 46f };
    public float comboResetTime = 2f;
    public float lightComboEndPause = 0.75f;
    public float attackLockTime = 0.28f;

    [Header("=== CẢM GIÁC ĐÁNH (HITSTOP & LUNGE) ===")]
    public float lightHitstopDuration = 0.04f;
    public float heavyHitstopDuration = 0.08f;
    public float lightLungeDistance = 0.18f;
    public float heavyLungeDistance = 0.28f;
    public float attackLungeDuration = 0.08f;

    private Rigidbody2D rb;
    private Animator anim;
    private string currentAnimState;

    private Vector2 moveInput;
    private bool isSprinting;
    private bool isDashing;
    private int currentDashCharges;
    private float dashCooldownTimer;
    private float iframeEndTime;
    private bool isAttacking;
    private bool isDead;

    private int lightStep = 0;
    private int heavyStep = 0;
    private float lastAttackTime;
    private float nextLightAttackAllowedTime;
    private bool currentAttackIsLight;
    private float facingDirection = 1f;
    private Coroutine attackCoroutine;
    private Coroutine dashCoroutine;
    private Coroutine hitstopCoroutine;
    private bool isHitstopping;
    private float stunEndTime;

    public bool IsInvulnerable => Time.time < iframeEndTime;
    public bool IsStunned => Time.time < stunEndTime;
    public bool IsAttacking => isAttacking;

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
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        anim = GetComponent<Animator>();
        currentHP = maxHP;
        currentDashCharges = maxDashCharges;
    }

    void Update()
    {
        if (isDead) return;

        UpdateDashCooldown();

        if (IsStunned) return;

        if (!isAttacking && !isDashing && Time.time - lastAttackTime > comboResetTime)
        {
            lightStep = 0;
            heavyStep = 0;
        }

        if (isDashing) return;

        HandleMovementInput();
        HandleCombatInput();
        UpdateMovementAnimation();
    }

    void FixedUpdate()
    {
        if (isDead || IsStunned)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        if (isDashing) return;

        if (isAttacking)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        float currentMult = isSprinting ? sprintMultiplier : 1f;
        Vector2 velocity = new Vector2(
            moveInput.x * speedX * currentMult,
            moveInput.y * speedY * currentMult
        );

        rb.MovePosition(rb.position + velocity * Time.fixedDeltaTime);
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

    private void UpdateDashCooldown()
    {
        if (currentDashCharges >= maxDashCharges) return;

        dashCooldownTimer -= Time.deltaTime;
        if (dashCooldownTimer <= 0f)
        {
            currentDashCharges = maxDashCharges;
            dashCooldownTimer = 0f;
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
        currentDashCharges = Mathf.Max(0, currentDashCharges - 1);
        dashCooldownTimer = dashCooldown;

        iframeEndTime = Time.time + dashDuration;

        if (dashAnim != null)
        {
            if (anim != null && dashDuration > 0f)
            {
                anim.speed = dashAnim.length / dashDuration;
            }
            PlayAnimation(dashAnim, forceRestart: true);
        }

        Vector2 dashDir = (moveInput.sqrMagnitude > 0.01f ? moveInput : new Vector2(facingDirection, 0f)).normalized;

        float elapsed = 0f;
        while (elapsed < dashDuration)
        {
            rb.linearVelocity = dashDir * dashSpeed;
            yield return new WaitForFixedUpdate();
            elapsed += Time.fixedDeltaTime;
        }

        rb.linearVelocity = Vector2.zero;
        if (anim != null) anim.speed = 1f;
        isDashing = false;
        dashCoroutine = null;
        lastAttackTime = Time.time;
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

        if (heavyPressed && (!isAttacking || currentAttackIsLight))
        {
            if (attackCoroutine != null)
            {
                StopCoroutine(attackCoroutine);
                attackCoroutine = null;
            }

            lightStep = 0;
            int stepIndex = heavyStep;
            float dmg = heavyComboDamages[stepIndex];
            AnimationClip clip = (heavyComboAnims != null && stepIndex < heavyComboAnims.Length) ? heavyComboAnims[stepIndex] : null;

            heavyStep = (stepIndex + 1) % heavyComboDamages.Length;
            attackCoroutine = StartCoroutine(ExecuteAttack(clip, dmg, isLightAttack: false, isComboFinisher: false, heavyLungeDistance, heavyHitstopDuration));
        }
        else if (lightPressed && !isAttacking && Time.time >= nextLightAttackAllowedTime)
        {
            heavyStep = 0;
            int stepIndex = lightStep;
            float dmg = lightComboDamages[stepIndex];
            AnimationClip clip = (lightComboAnims != null && stepIndex < lightComboAnims.Length) ? lightComboAnims[stepIndex] : null;

            lightStep = (stepIndex + 1) % lightComboDamages.Length;
            bool isComboFinisher = lightStep == 0;
            float hitstop = isComboFinisher ? heavyHitstopDuration : lightHitstopDuration;
            attackCoroutine = StartCoroutine(ExecuteAttack(clip, dmg, isLightAttack: true, isComboFinisher, lightLungeDistance, hitstop));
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
        lastAttackTime = Time.time;

        if (clip != null) PlayAnimation(clip, forceRestart: true);

        float lungeElapsed = 0f;
        if (lungeDistance > 0f && attackLungeDuration > 0f)
        {
            float lungeSpeed = lungeDistance / attackLungeDuration;
            while (lungeElapsed < attackLungeDuration)
            {
                float step = Mathf.Min(Time.fixedDeltaTime, attackLungeDuration - lungeElapsed);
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

        // Dùng chính độ dài của Animation Clip nếu có, nếu không thì dùng attackLockTime
        float totalWaitTime = (clip != null) ? clip.length : attackLockTime;
        float remainingWait = Mathf.Max(0f, totalWaitTime - lungeElapsed);
        if (remainingWait > 0f)
        {
            yield return new WaitForSeconds(remainingWait);
        }

        isAttacking = false;
        currentAttackIsLight = false;
        attackCoroutine = null;
        lastAttackTime = Time.time;

        if (isComboFinisher && lightComboEndPause > 0f)
        {
            nextLightAttackAllowedTime = Time.time + lightComboEndPause;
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
        if (!forceRestart && currentAnimState == clip.name) return;

        anim.Play(clip.name, 0, 0f);
        currentAnimState = clip.name;
    }

    private bool DealDamageInArea(float rawDamage, bool isHeavyAttack)
    {
        if (attackPoint == null) return false;

        bool hitAny = false;
        var hitTargets = new HashSet<IDamageable>();
        Collider2D[] hitEnemies = Physics2D.OverlapCircleAll(attackPoint.position, attackRange, enemyLayers);
        foreach (Collider2D enemy in hitEnemies)
        {
            IDamageable target = enemy.GetComponentInParent<IDamageable>();
            if (target != null && hitTargets.Add(target))
            {
                target.TakeDamage(rawDamage, isHeavyAttack);
                hitAny = true;
            }
        }

        return hitAny;
    }

    // Jester's Suicide Bomb latches onto the player for 1s before detonating,
    // so external enemies need a stun lock that interrupts mid-flight attacks and dashes cleanly.
    public void ApplyStun(float duration)
    {
        if (isDead || duration <= 0f) return;

        CancelActiveActions();
        stunEndTime = Mathf.Max(stunEndTime, Time.time + duration);
        if (hurtAnim != null) PlayAnimation(hurtAnim, forceRestart: true);
    }

    public void TakeDamage(float rawDamage, bool isHeavyAttack = false)
    {
        if (isDead || IsInvulnerable) return;

        float actualDamage = DamageCalculator.ApplyDefense(rawDamage, defense, defenseConstantK);
        currentHP = Mathf.Max(0f, currentHP - actualDamage);

        if (currentHP <= 0f)
        {
            isDead = true;
            CancelActiveActions();
            if (deathAnim != null) PlayAnimation(deathAnim);
            return;
        }

        if (hurtAnim != null) PlayAnimation(hurtAnim);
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
        if (rb != null) rb.linearVelocity = Vector2.zero;
    }

    private void OnDrawGizmosSelected()
    {
        if (attackPoint == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(attackPoint.position, attackRange);
    }
}