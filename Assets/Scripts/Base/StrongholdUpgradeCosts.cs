
using UnityEngine;

[CreateAssetMenu(
    fileName = "StrongholdUpgradeCosts",
    menuName = "RTS/Stronghold Upgrade Costs"
)]
public sealed class StrongholdUpgradeCosts : ScriptableObject
{
    [Header("Level 1 to Level 2")]
    [SerializeField]
    private ResourceCost level2Cost;

    [Header("Level 2 to Level 3")]
    [SerializeField]
    private ResourceCost level3Cost;

    public bool TryGetUpgradeCost(
        int currentLevel,
        out ResourceCost cost)
    {
        cost = default;

        switch (currentLevel)
        {
            case 1:
                cost = level2Cost;
                break;

            case 2:
                cost = level3Cost;
                break;

            default:
                return false;
        }

        return cost.IsValid;
    }
}
