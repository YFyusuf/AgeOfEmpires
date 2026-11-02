
using UnityEngine;

public enum ResourceType
{
    Wood,
    Stone,
    Gold,
    Food
}

public class ResourceNode : MonoBehaviour
{
    [Header("Resource Settings")]
    public ResourceType resourceType;
    public int amount = 500;

    public int Gather(int requestedAmount)
    {
        if (amount <= 0)
            return 0;

        int collected = Mathf.Min(requestedAmount, amount);
        amount -= collected;

        if (amount <= 0)
        {
            Destroy(gameObject);
        }

        return collected;
    }
}
