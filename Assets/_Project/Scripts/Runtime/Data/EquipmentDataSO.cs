using UnityEngine;

namespace GoblinRevenge.Data
{
    [CreateAssetMenu(fileName = "SO_Equip_New", menuName = "Goblin Revenge/Data/Equipment Data")]
    public class EquipmentDataSO : ScriptableObject
    {
        [Header("Identity")]
        public string EquipmentId;
        public string DisplayName;
        [TextArea(2, 4)]
        public string Description;
        public EquipmentSlot Slot;
        public Sprite Icon;

        [Header("Stat Bonuses")]
        [Min(0)] public int BonusMaxHp;
        [Min(0)] public int BonusDefense;
        [Min(0)] public int BonusAttack;

        [Header("Drop")]
        [Range(0f, 1f)] public float DropRate = 0.15f;

        private void OnValidate()
        {
            BonusMaxHp = Mathf.Max(0, BonusMaxHp);
            BonusDefense = Mathf.Max(0, BonusDefense);
            BonusAttack = Mathf.Max(0, BonusAttack);
            DropRate = Mathf.Clamp01(DropRate);
        }
    }
}
