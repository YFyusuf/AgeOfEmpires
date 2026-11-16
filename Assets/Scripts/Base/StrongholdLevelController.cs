
using System;
using UnityEngine;

public sealed class StrongholdLevelController : MonoBehaviour
{
    [Header("Dependencies")]
    [SerializeField]
    private StrongholdVisualController visualController;

    [SerializeField]
    private BaseExpansionController expansionController;

    [SerializeField]
    private ResourceManager resourceManager;

    [SerializeField]
    private StrongholdUpgradeCosts upgradeCosts;

    [Header("Level Settings")]
    [SerializeField, Range(1, 3)]
    private int maxLevel = 3;

    private int currentLevel = 1;

    public int CurrentLevel => currentLevel;
    public int MaxLevel => maxLevel;

    public event Action<int> OnLevelChanged;

    public bool TryGetNextUpgradeCost(out ResourceCost cost)
    {
        cost = default;

        if (upgradeCosts == null || currentLevel >= maxLevel)
            return false;

        return upgradeCosts.TryGetUpgradeCost(
            currentLevel,
            out cost
        );
    }

    public bool CanUpgrade()
    {
        if (visualController == null ||
            expansionController == null ||
            resourceManager == null)
        {
            return false;
        }

        if (!TryGetNextUpgradeCost(out ResourceCost cost))
            return false;

        return visualController.CanActivateLevel(currentLevel + 1)
            && resourceManager.CanAfford(cost);
    }

    public bool TryUpgrade()
    {
        if (!CanUpgrade())
        {
            Debug.LogWarning(
                "Stronghold upgrade unavailable.",
                this
            );
            return false;
        }

        int nextLevel = currentLevel + 1;

        if (!TryGetNextUpgradeCost(out ResourceCost cost))
            return false;

        // Spend all required resources atomically.
        if (!resourceManager.TrySpendResources(cost))
            return false;

        // Expand the base boundaries.
        expansionController.ExpandToLevel(nextLevel);

        if (expansionController.CurrentLevel != nextLevel)
        {
            Refund(cost);
            Debug.LogError("Base expansion failed.", this);
            return false;
        }

        // Preserve previous buildings and activate additions.
        if (!visualController.ActivateUpToLevel(nextLevel))
        {
            expansionController.ExpandToLevel(currentLevel);
            Refund(cost);

            Debug.LogError(
                "Stronghold visual upgrade failed.",
                this
            );
            return false;
        }

        currentLevel = nextLevel;

        OnLevelChanged?.Invoke(currentLevel);

        Debug.Log(
            $"Stronghold upgraded to Level {currentLevel}.",
            this
        );

        return true;
    }

    private void Refund(ResourceCost cost)
    {
        if (cost.Wood > 0)
            resourceManager.AddResource(ResourceType.Wood, cost.Wood);

        if (cost.Stone > 0)
            resourceManager.AddResource(ResourceType.Stone, cost.Stone);

        if (cost.Gold > 0)
            resourceManager.AddResource(ResourceType.Gold, cost.Gold);

        if (cost.Food > 0)
            resourceManager.AddResource(ResourceType.Food, cost.Food);
    }


    [ContextMenu("Test Stronghold Upgrade")]
    private void TestUpgrade()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("Run this test in Play Mode only.");
            return;
        }

        if (resourceManager == null)
        {
            Debug.LogError("ResourceManager reference is missing!");
            return;
        }

        Debug.Log(
            $"BEFORE | Wood: {resourceManager.wood} | " +
            $"Stone: {resourceManager.stone} | " +
            $"Gold: {resourceManager.gold}"
        );

        bool success = TryUpgrade();

        Debug.Log(
            $"AFTER | Wood: {resourceManager.wood} | " +
            $"Stone: {resourceManager.stone} | " +
            $"Gold: {resourceManager.gold} | " +
            $"Success: {success}"
        );
    }

}
