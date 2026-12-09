using UnityEngine;

namespace GoblinRevenge.Data
{
    [CreateAssetMenu(fileName = "SO_Player_Default", menuName = "Goblin Revenge/Data/Player Data")]
    public class PlayerDataSO : ScriptableObject
    {
        [Header("Base Stats")]
        [Min(1f)] public float MaxHp = 200f;
        [Min(0f)] public float Defense = 15f;
        [Min(1f)] public float DefenseConstantK = 100f;

        [Header("Movement (2.5D)")]
        [Min(0f)] public float SpeedX = 6.5f;
        [Min(0f)] public float SpeedY = 4.2f;
        [Min(1f)] public float SprintMultiplier = 1.45f;

        [Header("Dash")]
        [Min(0f)] public float DashSpeed = 16f;
        [Min(0.01f)] public float DashDuration = 0.18f;
        [Min(1)] public int MaxDashCharges = 2;
        [Min(0f)] public float DashRechargeDuration = 1f;

        [Header("Combat & Combo")]
        public float[] LightComboDamages = { 14f, 16f, 18f, 24f };
        public float[] HeavyComboDamages = { 34f, 46f };
        [Min(0f)] public float ComboResetTime = 2f;
        [Min(0f)] public float LightFinisherRecoveryTime = 0.75f;
        [Min(0f)] public float HeavyFinisherRecoveryTime = 1.5f;
        [Min(0.01f)] public float FallbackAttackDuration = 0.28f;

        [Header("Hitstop & Lunge")]
        [Min(0f)] public float LightHitstopDuration = 0.04f;
        [Min(0f)] public float FinisherHitstopDuration = 0.08f;
        [Min(0f)] public float LightLungeDistance = 0.18f;
        [Min(0f)] public float HeavyLungeDistance = 0.28f;
        [Min(0f)] public float AttackLungeDuration = 0.08f;

        public float CalculateDamageTaken(float rawDamage)
        {
            if (rawDamage <= 0f)
            {
                return 0f;
            }

            float k = Mathf.Max(0.01f, DefenseConstantK);
            float def = Mathf.Max(0f, Defense);
            return rawDamage * (k / (k + def));
        }

        private void OnValidate()
        {
            MaxHp = Mathf.Max(1f, MaxHp);
            Defense = Mathf.Max(0f, Defense);
            DefenseConstantK = Mathf.Max(1f, DefenseConstantK);

            SpeedX = Mathf.Max(0f, SpeedX);
            SpeedY = Mathf.Max(0f, SpeedY);
            SprintMultiplier = Mathf.Max(1f, SprintMultiplier);

            DashSpeed = Mathf.Max(0f, DashSpeed);
            DashDuration = Mathf.Max(0.01f, DashDuration);
            MaxDashCharges = Mathf.Max(1, MaxDashCharges);
            DashRechargeDuration = Mathf.Max(0f, DashRechargeDuration);

            ComboResetTime = Mathf.Max(0f, ComboResetTime);
            LightFinisherRecoveryTime = Mathf.Max(0f, LightFinisherRecoveryTime);
            HeavyFinisherRecoveryTime = Mathf.Max(0f, HeavyFinisherRecoveryTime);
            FallbackAttackDuration = Mathf.Max(0.01f, FallbackAttackDuration);

            LightHitstopDuration = Mathf.Max(0f, LightHitstopDuration);
            FinisherHitstopDuration = Mathf.Max(0f, FinisherHitstopDuration);
            LightLungeDistance = Mathf.Max(0f, LightLungeDistance);
            HeavyLungeDistance = Mathf.Max(0f, HeavyLungeDistance);
            AttackLungeDuration = Mathf.Max(0f, AttackLungeDuration);

            ClampDamages(ref LightComboDamages, 4);
            ClampDamages(ref HeavyComboDamages, 2);
        }

        private static void ClampDamages(ref float[] damages, int defaultLength)
        {
            if (damages == null || damages.Length == 0)
            {
                damages = new float[defaultLength];
                return;
            }

            for (int i = 0; i < damages.Length; i++)
            {
                damages[i] = Mathf.Max(0f, damages[i]);
            }
        }
    }
}
