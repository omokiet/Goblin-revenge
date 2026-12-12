using System.Collections.Generic;
using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.Combat
{
    /// <summary>
    /// Quản lý hiệu ứng 4 hệ Stone (Lửa, Băng, Độc, Điện) trên từng quái theo đúng thông số GDD.
    /// Tự động gắn lên quái khi Player đánh trúng.
    /// </summary>
    public class EnemyStatusController : MonoBehaviour
    {
        /// <summary>Tầm nảy tối đa của Stone Điện (world unit) – chỉ nảy sang quái ở gần.</summary>
        public const float LightningChainRange = 4f;

        private static readonly Collider2D[] ChainHits = new Collider2D[32];

        private class PoisonStack
        {
            public float RemainingDuration;
            public float TickTimer;
            public int TickCount;
            public int BaseDps;
        }

        private IStatusTarget statusTarget;
        private IHealthReadable healthReadable;

        // Fire
        private float burnTimer;
        private float burnTickTimer;
        private int burnDps;
        private bool burnIgnoreDefense;

        // Ice
        private float slowTimer;
        private float slowPercent;

        // Poison
        private readonly List<PoisonStack> poisonStacks = new List<PoisonStack>();

        // Lightning (hiện badge ngắn khi bị giật)
        private float shockTimer;

        public bool IsBurning => burnTimer > 0f;
        public bool IsSlowed => slowTimer > 0f;
        public int PoisonStacksCount => poisonStacks.Count;
        public bool IsShocked => shockTimer > 0f;

        public Sprite FireIcon { get; private set; }
        public Sprite IceIcon { get; private set; }
        public Sprite PoisonIcon { get; private set; }
        public Sprite LightningIcon { get; private set; }

        public static EnemyStatusController GetOrAdd(GameObject targetObject)
        {
            if (targetObject == null) return null;
            if (!targetObject.TryGetComponent(out EnemyStatusController controller))
            {
                controller = targetObject.AddComponent<EnemyStatusController>();
            }
            return controller;
        }

        private void ResolveTargets()
        {
            statusTarget = GetComponent<IStatusTarget>();
            healthReadable = GetComponent<IHealthReadable>();
        }

        private void Awake()
        {
            ResolveTargets();
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public void Tick(float dt)
        {
            if (statusTarget == null)
            {
                ResolveTargets();
            }

            if (statusTarget == null || (healthReadable != null && !healthReadable.IsAlive))
            {
                return;
            }

            UpdateFire(dt);
            if (healthReadable != null && !healthReadable.IsAlive)
            {
                return;
            }

            UpdateIce(dt);
            UpdatePoison(dt);

            if (shockTimer > 0f)
            {
                shockTimer = Mathf.Max(0f, shockTimer - dt);
            }
        }

        public void ApplyStoneHit(StoneDataSO stone, int level, float postDefenseHitDamage)
        {
            if (statusTarget == null)
            {
                ResolveTargets();
            }

            if (stone == null || statusTarget == null)
            {
                return;
            }

            if (healthReadable != null && !healthReadable.IsAlive)
            {
                return;
            }

            StoneLevelStats stats = stone.GetLevelStats(level);
            if (stats.TriggerChance <= 0f || Random.value >= stats.TriggerChance)
            {
                return;
            }

            switch (stone.Type)
            {
                case StoneType.Fire:
                    ApplyFire(stone, stats);
                    break;
                case StoneType.Ice:
                    ApplyIce(stone, stats);
                    break;
                case StoneType.Poison:
                    ApplyPoison(stone, stats);
                    break;
                case StoneType.Lightning:
                    ApplyLightning(stone, stats, postDefenseHitDamage);
                    break;
            }
        }

        private void ApplyFire(StoneDataSO stone, StoneLevelStats stats)
        {
            FireIcon = stone.StatusIcon;
            burnDps = stats.DamagePerSecond > 0 ? stats.DamagePerSecond : 4;
            burnTimer = stats.Duration > 0f ? stats.Duration : 3f;
            burnIgnoreDefense = stone.IgnoreDefense;
            if (burnTickTimer <= 0f)
            {
                burnTickTimer = 1f;
            }
        }

        private void ApplyIce(StoneDataSO stone, StoneLevelStats stats)
        {
            IceIcon = stone.StatusIcon;
            float nextSlow = Mathf.Clamp01(stats.SlowPercent > 0f ? stats.SlowPercent : 0.30f);
            slowPercent = slowTimer > 0f ? Mathf.Max(slowPercent, nextSlow) : nextSlow;
            slowTimer = Mathf.Max(slowTimer, stats.Duration > 0f ? stats.Duration : 2f);
            statusTarget.SetSlowMultiplier(1f - slowPercent);
            CombatDamageEvents.RaiseStatusText(transform.position + Vector3.up * 1.2f, $"-{Mathf.RoundToInt(slowPercent * 100f)}%", StoneType.Ice);
        }

        private void ApplyPoison(StoneDataSO stone, StoneLevelStats stats)
        {
            PoisonIcon = stone.StatusIcon;
            int maxStacks = Mathf.Max(1, stats.MaxStacks > 0 ? stats.MaxStacks : 3);
            int baseDps = stats.DamagePerSecond > 0 ? stats.DamagePerSecond : 2;
            float duration = stats.Duration > 0f ? stats.Duration : 6f;

            if (poisonStacks.Count >= maxStacks)
            {
                // Đã đạt giới hạn stack: làm mới lớp cũ nhất
                PoisonStack oldest = poisonStacks[0];
                oldest.RemainingDuration = duration;
                oldest.TickTimer = 1f;
                oldest.TickCount = 0;
                oldest.BaseDps = baseDps;
                return;
            }

            poisonStacks.Add(new PoisonStack
            {
                RemainingDuration = duration,
                TickTimer = 1f,
                TickCount = 0,
                BaseDps = baseDps
            });
        }

        private void ApplyLightning(StoneDataSO stone, StoneLevelStats stats, float postDefenseHitDamage)
        {
            LightningIcon = stone.StatusIcon;
            int maxTargets = Mathf.Max(1, stats.ChainTargets);
            float chainDamage = postDefenseHitDamage * Mathf.Max(0f, stats.ChainDamageMultiplier);
            if (chainDamage <= 0f)
            {
                return;
            }

            // Chỉ tìm quanh quái vừa trúng đòn (collider đang bật trong tầm), không quét cả scene.
            var candidates = new List<(MonoBehaviour mb, IStatusTarget target, float sqrDist)>();
            var seen = new HashSet<MonoBehaviour>();
            Vector3 origin = transform.position;
            int hitCount = Physics2D.OverlapCircle(origin, LightningChainRange, ContactFilter2D.noFilter, ChainHits);

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D col = ChainHits[i];
                ChainHits[i] = null;
                IStatusTarget otherTarget = col != null ? col.GetComponentInParent<IStatusTarget>() : null;
                if (!(otherTarget is MonoBehaviour mb) || mb.gameObject == gameObject || !seen.Add(mb))
                {
                    continue;
                }

                if (mb is IHealthReadable otherHealth && !otherHealth.IsAlive)
                {
                    continue;
                }

                float sqrDist = (mb.transform.position - origin).sqrMagnitude;
                if (sqrDist > LightningChainRange * LightningChainRange)
                {
                    continue;
                }

                candidates.Add((mb, otherTarget, sqrDist));
            }

            if (candidates.Count == 0)
            {
                return;
            }

            candidates.Sort((a, b) => a.sqrDist.CompareTo(b.sqrDist));
            int count = Mathf.Min(maxTargets, candidates.Count);

            for (int i = 0; i < count; i++)
            {
                var entry = candidates[i];
                // Điện gây % trên sát thương thực sau DEF của đòn vừa trúng → trừ thẳng không chia DEF lần 2
                entry.target.ApplyStatusDamage(chainDamage, ignoreDefense: true);
                CombatDamageEvents.RaiseDamage(entry.mb.transform.position + Vector3.up * 1.2f, chainDamage, StoneType.Lightning);

                EnemyStatusController otherStatus = GetOrAdd(entry.mb.gameObject);
                if (otherStatus != null)
                {
                    otherStatus.ShowShockBadge(stone.StatusIcon);
                }
            }
        }

        public void ShowShockBadge(Sprite icon, float duration = 0.7f)
        {
            if (icon != null)
            {
                LightningIcon = icon;
            }
            shockTimer = Mathf.Max(shockTimer, duration);
        }

        private void UpdateFire(float dt)
        {
            if (burnTimer <= 0f)
            {
                return;
            }

            burnTimer -= dt;
            burnTickTimer -= dt;

            if (burnTickTimer <= 0f)
            {
                burnTickTimer += 1f;
                float actual = burnIgnoreDefense
                    ? burnDps
                    : DamageCalculator.ApplyDefense(burnDps, statusTarget.DefenseValue);
                statusTarget.ApplyStatusDamage(burnDps, burnIgnoreDefense);
                CombatDamageEvents.RaiseDamage(transform.position + Vector3.up * 1.2f, actual, StoneType.Fire);
            }

            if (burnTimer <= 0f)
            {
                burnTimer = 0f;
                burnTickTimer = 0f;
            }
        }

        private void UpdateIce(float dt)
        {
            if (slowTimer <= 0f)
            {
                return;
            }

            slowTimer -= dt;
            if (slowTimer <= 0f)
            {
                slowTimer = 0f;
                slowPercent = 0f;
                statusTarget.SetSlowMultiplier(1f);
            }
        }

        private void UpdatePoison(float dt)
        {
            for (int i = poisonStacks.Count - 1; i >= 0; i--)
            {
                PoisonStack stack = poisonStacks[i];
                stack.RemainingDuration -= dt;
                stack.TickTimer -= dt;

                bool killedTarget = false;
                if (stack.TickTimer <= 0f)
                {
                    stack.TickTimer += 1f;
                    // 2 -> 4 -> 6 -> 8 -> 10 -> 12 HP/giây (bỏ qua DEF)
                    float tickDamage = stack.BaseDps + stack.TickCount * 2;
                    stack.TickCount++;
                    statusTarget.ApplyStatusDamage(tickDamage, ignoreDefense: true);
                    CombatDamageEvents.RaiseDamage(transform.position + Vector3.up * 1.2f, tickDamage, StoneType.Poison);
                    killedTarget = healthReadable != null && !healthReadable.IsAlive;
                }

                if (stack.RemainingDuration <= 0f)
                {
                    poisonStacks.RemoveAt(i);
                }

                if (killedTarget)
                {
                    return;
                }
            }
        }
    }
}
