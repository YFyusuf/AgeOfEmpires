
using System;

public sealed class ResourceWallet
{
    private int wood;
    private int stone;
    private int gold;
    private int food;

    public int Wood => wood;
    public int Stone => stone;
    public int Gold => gold;
    public int Food => food;

    public event Action OnResourcesChanged;

    public ResourceWallet(ResourceCost initialResources)
    {
        if (!initialResources.IsValid)
            throw new ArgumentException("Invalid initial resources.");

        wood = initialResources.Wood;
        stone = initialResources.Stone;
        gold = initialResources.Gold;
        food = initialResources.Food;
    }

    public bool TrySet(ResourceCost values)
    {
        if (!values.IsValid) return false;
        wood = values.Wood; stone = values.Stone; gold = values.Gold; food = values.Food;
        OnResourcesChanged?.Invoke();
        return true;
    }

    public bool TryAdd(ResourceCost values)
    {
        if (!values.IsValid || wood > int.MaxValue - values.Wood || stone > int.MaxValue - values.Stone ||
            gold > int.MaxValue - values.Gold || food > int.MaxValue - values.Food) return false;
        wood += values.Wood; stone += values.Stone; gold += values.Gold; food += values.Food;
        OnResourcesChanged?.Invoke();
        return true;
    }

    public bool CanAfford(ResourceCost cost)
    {
        if (!cost.IsValid)
            return false;

        return wood >= cost.Wood
            && stone >= cost.Stone
            && gold >= cost.Gold
            && food >= cost.Food;
    }

    public bool TrySpend(ResourceCost cost)
    {
        if (!CanAfford(cost))
            return false;

        wood -= cost.Wood;
        stone -= cost.Stone;
        gold -= cost.Gold;
        food -= cost.Food;

        OnResourcesChanged?.Invoke();

        return true;
    }

    public bool TryAdd(ResourceType type, int amount)
    {
        if (amount < 0)
            return false;

        switch (type)
        {
            case ResourceType.Wood:
                if (wood > int.MaxValue - amount) return false;
                wood += amount;
                break;

            case ResourceType.Stone:
                if (stone > int.MaxValue - amount) return false;
                stone += amount;
                break;

            case ResourceType.Gold:
                if (gold > int.MaxValue - amount) return false;
                gold += amount;
                break;

            case ResourceType.Food:
                if (food > int.MaxValue - amount) return false;
                food += amount;
                break;

            default:
                return false;
        }

        if (amount > 0)
            OnResourcesChanged?.Invoke();

        return true;
    }
}
