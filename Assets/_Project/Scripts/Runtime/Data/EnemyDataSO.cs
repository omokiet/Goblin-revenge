using UnityEngine;

namespace GoblinRevenge.Data
{
    [CreateAssetMenu(fileName = "SO_Enemy_New", menuName = "Goblin Revenge/Data/Enemy Data")]
    public class EnemyDataSO : ScriptableObject
    {
        [Header("Identity")]
        public string EnemyId;
        public string DisplayName;
        public EnemyType Type;
        public bool IsBoss;
        public Sprite Icon;
        public GameObject Prefab;

        [Header("Base Stats")]
        [Min(1)] public int MaxHp = 50;
        [Min(0)] public int Defense;
        [Min(0f)] public float SpeedX = 4f;
        [Min(0f)] public float SpeedY = 2.5f;

        [Header("Basic Attack")]
        [Min(0)] public int BaseDamage;
        [Min(0)] public int MeleeFallbackDamage;
        public bool UnblockableBasicAttack;
        public bool BasicAttackInterruptedByHeavy = true;

        [Header("Special Skill / Mechanics")]
        [Min(0)] public int SpecialDamage;
        [Min(0f)] public float SpecialCooldown;
        [Min(0f)] public float SpecialDuration;
        [Min(0f)] public float SecondaryDuration;
        [Min(0)] public int SpecialMinCount;
        [Min(0)] public int SpecialMaxCount;
        [Min(0)] public int TickDamagePerSecond;
        public bool ProtectsAllyArcher;
        public bool SelfDestructOnEvade;

        [Header("Boss")]
        [Range(1, 2)] public int PhaseCount = 1;

        [Header("Loot")]
        public EquipmentDataSO DropEquipment;
        [Range(0f, 1f)] public float DropChance;

        private void OnValidate()
        {
            MaxHp = Mathf.Max(1, MaxHp);
            Defense = Mathf.Max(0, Defense);
            SpeedX = Mathf.Max(0f, SpeedX);
            SpeedY = Mathf.Max(0f, SpeedY);
            BaseDamage = Mathf.Max(0, BaseDamage);
            MeleeFallbackDamage = Mathf.Max(0, MeleeFallbackDamage);
            SpecialDamage = Mathf.Max(0, SpecialDamage);
            SpecialCooldown = Mathf.Max(0f, SpecialCooldown);
            SpecialDuration = Mathf.Max(0f, SpecialDuration);
            SecondaryDuration = Mathf.Max(0f, SecondaryDuration);
            SpecialMinCount = Mathf.Max(0, SpecialMinCount);
            SpecialMaxCount = Mathf.Max(SpecialMinCount, SpecialMaxCount);
            TickDamagePerSecond = Mathf.Max(0, TickDamagePerSecond);
            PhaseCount = Mathf.Clamp(PhaseCount, 1, 2);
            DropChance = Mathf.Clamp01(DropChance);
        }
    }
}
