using Fusion;
using UnityEngine;

[RequireComponent(typeof(StrongholdLevelController))]
public sealed class NetworkStrongholdUpgrade : NetworkBehaviour
{
    [Networked] public int Level { get; private set; }
    private StrongholdLevelController controller;
    private int appliedLevel;
    private int requestSequence;
    private int lastRequest;
    public bool RequestPending { get; private set; }
    public event System.Action RequestChanged;
    public bool CanRequestUpgrade
    {
        get
        {
            if (Object == null || !Object.IsValid || !Object.HasInputAuthority || RequestPending ||
                Level >= controller.MaxLevel || !controller.CanApplyLevel(Level + 1) ||
                !controller.TryGetNextUpgradeCost(out ResourceCost cost)) return false;
            NetworkPlayerEconomy economy = NetworkPlayerEconomy.Find(Runner, Object.InputAuthority);
            return economy != null && economy.Wood >= cost.Wood && economy.Stone >= cost.Stone &&
                economy.Gold >= cost.Gold && economy.Food >= cost.Food;
        }
    }
    private void Awake() => controller = GetComponent<StrongholdLevelController>();
    public override void Spawned()
    {
        if (HasStateAuthority) Level = 1;
        ApplyLevel();
    }
    public override void Render() => ApplyLevel();
    private void ApplyLevel()
    {
        if (appliedLevel == Level || Level < 1) return;
        if (controller.ApplyReplicatedLevel(Level)) appliedLevel = Level;
        else Debug.LogError($"Stronghold level {Level} configuration is invalid.", this);
    }
    public bool RequestUpgrade()
    {
        if (Object == null || !Object.IsValid || !Object.HasInputAuthority || RequestPending) return false;
        RequestPending = true;
        RequestChanged?.Invoke();
        RPC_Upgrade(++requestSequence, Level);
        return true;
    }
    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_Upgrade(int sequence, int expectedLevel)
    {
        if (sequence <= lastRequest) return;
        lastRequest = sequence;
        string error = TryUpgradeOnHost(expectedLevel);
        RPC_Result(error ?? "");
    }
    // Also used by approved AI plans on the Host (same checks as the player's upgrade RPC).
    public string TryUpgradeOnHost(int expectedLevel)
    {
        if (!HasStateAuthority || Level != expectedLevel) return "Stronghold level changed. Try again.";
        if (Level >= controller.MaxLevel) return "Maximum Stronghold level reached.";
        if (!controller.CanApplyLevel(Level + 1) || !controller.TryGetNextUpgradeCost(out ResourceCost cost))
            return "Stronghold upgrade configuration is invalid.";
        NetworkPlayerEconomy economy = NetworkPlayerEconomy.Find(Runner, Object.InputAuthority);
        if (economy == null || !economy.TrySpendResources(cost)) return "Not enough resources!";
        int previous = Level;
        try
        {
            if (!controller.ApplyReplicatedLevel(previous + 1)) throw new System.InvalidOperationException("Stronghold expansion failed.");
            Level = previous + 1;
            appliedLevel = Level;
            // Gameplay effect of the progression mechanic (data-driven, see StrongholdUpgradeCosts).
            economy.IncreasePopulationCapacity(controller.GetPopulationBonusForLevel(Level));
            return null;
        }
        catch (System.Exception exception)
        {
            economy.TryAddResource(ResourceType.Wood, cost.Wood);
            economy.TryAddResource(ResourceType.Stone, cost.Stone);
            economy.TryAddResource(ResourceType.Gold, cost.Gold);
            economy.TryAddResource(ResourceType.Food, cost.Food);
            try { controller.ApplyReplicatedLevel(previous); }
            catch (System.Exception rollbackException) { Debug.LogException(rollbackException, this); }
            Debug.LogException(exception, this);
            return "Upgrade failed. Resources refunded.";
        }
    }
    [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
    private void RPC_Result(string error)
    {
        RequestPending = false;
        if (!string.IsNullOrEmpty(error)) ProductionWarningUI.Instance?.ShowWarning(error);
        RequestChanged?.Invoke();
    }
}
