using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [Header("=== KÉO THẢ ANIMATION CLIPS VÀO ĐÂY ===")]
    public AnimationClip idleAnim;
    public AnimationClip walkAnim;
    public AnimationClip runAnim;
    public AnimationClip dashAnim;
    public AnimationClip[] lightComboAnims; // Nhập size = 4 rồi kéo 4 đòn đánh nhẹ vào
    public AnimationClip[] heavyComboAnims; // Nhập size = 2 rồi kéo 2 đòn đánh nặng vào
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
    public float defenseConstantK = 50f;

    [Header("=== TỐC ĐỘ DI CHUYỂN (2.5D) ===")]
    public float speedX = 6.5f;
    public float speedY = 4.2f;
    public float sprintMultiplier = 1.45f;

    [Header("=== LƯỚT (DASH) ===")]
    public float dashSpeed = 16f;
    public float dashDuration = 0.18f;
    public float dashCooldown = 0.6f;

    [Header("=== SÁT THƯƠNG COMBO ===")]
    public float[] lightComboDamages = { 14f, 16f, 18f, 24f };
    public float[] heavyComboDamages = { 34f, 46f };
    public float comboResetTime = 0.85f;
    public float attackLockTime = 0.28f;

    private Rigidbody2D rb;
    private Animator anim;
    private string currentAnimState;

    private Vector2 moveInput;
    private bool isSprinting;
    private bool isDashing;
    private bool canDash = true;
    private bool isAttacking;
    private bool isDead;

    private int lightStep = 0;
    private int heavyStep = 0;
    private float lastAttackTime;
    private float facingDirection = 1f;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        currentHP = maxHP;
    }

    void Update()
    {
        if (isDead) return;

        if (Time.time - lastAttackTime > comboResetTime)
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
        if (isDead || isDashing) return;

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

    private IEnumerator PerformDash()
    {
        canDash = false;
        isDashing = true;
        isAttacking = false;

        if (dashAnim != null) PlayAnimation(dashAnim);

        Vector2 dashDir = moveInput.sqrMagnitude > 0.01f ? moveInput : new Vector2(facingDirection, 0f);

        float startTime = Time.time;
        while (Time.time < startTime + dashDuration)
        {
            rb.MovePosition(rb.position + dashDir * dashSpeed * Time.fixedDeltaTime);
            yield return new WaitForFixedUpdate();
        }

        isDashing = false;
        yield return new WaitForSeconds(dashCooldown);
        canDash = true;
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

        if ((kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame) && canDash)
        {
            StartCoroutine(PerformDash());
        }
    }

    private void HandleCombatInput()
    {
        var kb = Keyboard.current;
        if (kb == null || isAttacking) return;

        if (kb.jKey.wasPressedThisFrame)
        {
            heavyStep = 0;
            float dmg = lightComboDamages[lightStep];
            AnimationClip clip = (lightComboAnims != null && lightStep < lightComboAnims.Length) ? lightComboAnims[lightStep] : null;

            StartCoroutine(ExecuteAttack(clip, dmg));
            lightStep = (lightStep + 1) % lightComboDamages.Length;
        }
        else if (kb.kKey.wasPressedThisFrame)
        {
            lightStep = 0;
            float dmg = heavyComboDamages[heavyStep];
            AnimationClip clip = (heavyComboAnims != null && heavyStep < heavyComboAnims.Length) ? heavyComboAnims[heavyStep] : null;

            StartCoroutine(ExecuteAttack(clip, dmg));
            heavyStep = (heavyStep + 1) % heavyComboDamages.Length;
        }
    }

    private IEnumerator ExecuteAttack(AnimationClip clip, float rawDamage)
    {
        isAttacking = true;
        lastAttackTime = Time.time;

        if (clip != null) PlayAnimation(clip);

        DealDamageInArea(rawDamage);

        // Dùng chính độ dài của Animation Clip nếu có, nếu không thì dùng attackLockTime
        float waitTime = (clip != null) ? clip.length : attackLockTime;
        yield return new WaitForSeconds(waitTime);

        isAttacking = false;
    }

    private void PlayAnimation(AnimationClip clip)
    {
        if (anim == null || clip == null) return;
        if (currentAnimState == clip.name) return;

        anim.Play(clip.name);
        currentAnimState = clip.name;
    }

    private void DealDamageInArea(float rawDamage)
    {
        if (attackPoint == null) return;

        Collider2D[] hitEnemies = Physics2D.OverlapCircleAll(attackPoint.position, attackRange, enemyLayers);
        foreach (Collider2D enemy in hitEnemies)
        {
            IDamageable target = enemy.GetComponent<IDamageable>();
            if (target != null) target.TakeDamage(rawDamage);
        }
    }

    public void TakeDamage(float rawDamage)
    {
        if (isDead || isDashing) return;

        float k = Mathf.Max(0.01f, defenseConstantK);
        float def = Mathf.Max(0f, defense);
        float actualDamage = rawDamage * (k / (k + def));

        currentHP = Mathf.Max(0f, currentHP - actualDamage);

        if (hurtAnim != null) PlayAnimation(hurtAnim);

        if (currentHP <= 0f)
        {
            isDead = true;
            rb.linearVelocity = Vector2.zero;
            if (deathAnim != null) PlayAnimation(deathAnim);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (attackPoint == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(attackPoint.position, attackRange);
    }
}

public interface IDamageable
{
    void TakeDamage(float rawDamage);
}