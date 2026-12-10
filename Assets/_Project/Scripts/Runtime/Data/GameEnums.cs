namespace GoblinRevenge.Data
{
    public enum EnemyType
    {
        Soldier,
        Archer,
        Tank,
        Jester,
        DraconicKnight,
        King
    }

    public enum StoneType
    {
        Fire,
        Ice,
        Poison,
        Lightning
    }

    public enum CardGroup
    {
        Landing,
        BoardTransform
    }

    public enum CardEffectType
    {
        MoveToTileType,
        ShuffleAhead,
        ChangeTileType,
        RemoveTile,
        SwapTiles
    }

    public enum BoardTileType
    {
        Start,
        AddGold,
        AddStoneOrCard,
        HealAndShop,
        MonsterRoom,
        ChallengeRoom,
        EventRoom,
        MinusHP,
        MinusStoneOrCard,
        Boss
    }

    public enum EquipmentSlot
    {
        Helmet,
        Armor,
        Gloves
    }

    public enum ChallengeMode
    {
        NoDamage,
        Timer
    }
}
