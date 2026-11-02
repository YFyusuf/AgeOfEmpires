
using UnityEngine;

public class ResourceManager : MonoBehaviour
{
    public static ResourceManager Instance;

    [Header("Player Resources")]
    public int wood = 0;
    public int stone = 0;
    public int gold = 0;
    public int food = 0;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void AddResource(ResourceType type, int amount)
    {
        switch (type)
        {
            case ResourceType.Wood:
                wood += amount;
                break;

            case ResourceType.Stone:
                stone += amount;
                break;

            case ResourceType.Gold:
                gold += amount;
                break;

            case ResourceType.Food:
                food += amount;
                break;
        }

        Debug.Log(
            $"Resources | Wood: {wood} | Stone: {stone} | Gold: {gold} | Food: {food}"
        );
    }

    public bool SpendResource(ResourceType type, int amount)
    {
        switch (type)
        {
            case ResourceType.Wood:
                if (wood < amount) return false;
                wood -= amount;
                break;

            case ResourceType.Stone:
                if (stone < amount) return false;
                stone -= amount;
                break;

            case ResourceType.Gold:
                if (gold < amount) return false;
                gold -= amount;
                break;

            case ResourceType.Food:
                if (food < amount) return false;
                food -= amount;
                break;
        }

        return true;
    }
}
