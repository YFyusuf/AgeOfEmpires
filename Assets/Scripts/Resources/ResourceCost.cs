
using System;
using UnityEngine;

[Serializable]
public struct ResourceCost
{
    [Header("Resource Costs")]
    [SerializeField, Min(0)] private int wood;
    [SerializeField, Min(0)] private int stone;
    [SerializeField, Min(0)] private int gold;
    [SerializeField, Min(0)] private int food;

    public int Wood => wood;
    public int Stone => stone;
    public int Gold => gold;
    public int Food => food;

    public bool IsValid =>
        wood >= 0 &&
        stone >= 0 &&
        gold >= 0 &&
        food >= 0;

    public ResourceCost(int wood, int stone, int gold, int food)
    {
        this.wood = wood;
        this.stone = stone;
        this.gold = gold;
        this.food = food;
    }

    public ResourceCost Plus(ResourceCost other) =>
        new ResourceCost(wood + other.wood, stone + other.stone, gold + other.gold, food + other.food);

    public static ResourceCost FromSingle(
        ResourceType type,
        int amount)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount));

        return type switch
        {
            ResourceType.Wood => new ResourceCost(amount, 0, 0, 0),
            ResourceType.Stone => new ResourceCost(0, amount, 0, 0),
            ResourceType.Gold => new ResourceCost(0, 0, amount, 0),
            ResourceType.Food => new ResourceCost(0, 0, 0, amount),

            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
    }
}
