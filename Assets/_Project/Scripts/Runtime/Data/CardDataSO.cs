using System;
using UnityEngine;

namespace GoblinRevenge.Data
{
    [CreateAssetMenu(fileName = "SO_Card_New", menuName = "Goblin Revenge/Data/Card Data")]
    public class CardDataSO : ScriptableObject
    {
        [Header("Identity")]
        public string CardId;
        public string DisplayName;
        [TextArea(2, 4)]
        public string Description;
        public Sprite CardSprite;
        public Sprite Artwork;

        [Header("Behavior")]
        public CardGroup Group;
        public CardEffectType EffectType;
        public bool IsExtendedCard;
        public bool RollsDiceAfterUse;
        [Min(0)] public int MaxStepRange;
        public BoardTileType[] TargetTileTypes = Array.Empty<BoardTileType>();

        public bool CanTargetTile(
            BoardTileType tileType,
            int stepsAhead,
            bool isCleared,
            bool isFixedPosition)
        {
            if (isCleared || stepsAhead <= 0)
            {
                return false;
            }

            if (MaxStepRange > 0 && stepsAhead > MaxStepRange)
            {
                return false;
            }

            if (tileType == BoardTileType.Start || tileType == BoardTileType.Boss)
            {
                return false;
            }

            if (Group == CardGroup.BoardTransform && isFixedPosition)
            {
                return false;
            }

            if (EffectType == CardEffectType.ShuffleAhead)
            {
                return !isFixedPosition;
            }

            if (TargetTileTypes == null || TargetTileTypes.Length == 0)
            {
                return true;
            }

            for (int i = 0; i < TargetTileTypes.Length; i++)
            {
                if (TargetTileTypes[i] == tileType)
                {
                    return true;
                }
            }

            return false;
        }

        private void OnValidate()
        {
            MaxStepRange = Mathf.Max(0, MaxStepRange);
            RollsDiceAfterUse = Group == CardGroup.BoardTransform;
        }
    }
}
