using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NetworkObject))]
public sealed class NetworkBuildingProduction : NetworkBehaviour
{
    [System.Serializable]
    private struct ProductionOption
    {
        public UnitData unitData;
        public NetworkObject networkPrefab;
    }
    private struct ProductionOrder
    {
        public ProductionOption option;
        public Vector3 position;
    }
    [SerializeField] private List<ProductionOption> options = new();
    [SerializeField, Min(1f)] private float maxSpawnDistance = 40f;
    private readonly Queue<ProductionOrder> orders = new();
    private TickTimer completion;
    private PlayerRef productionOwner;
    public override void Spawned() { productionOwner = Object.InputAuthority; }
    private int nextRequestId;
    private int lastRequestId;

    public bool RequestProduction(UnitData unit, Vector3 position)
    {
        if (Object == null || !Object.IsValid || !Object.HasInputAuthority) return false;
        int index = options.FindIndex(option => option.unitData == unit);
        if (index < 0) { ShowFailure("Unit network prefab is not configured."); return false; }
        if (Object.HasStateAuthority)
        {
            string error = QueueProduction(index, position);
            if (error != null) ShowFailure(error);
            return error == null;
        }
        RPC_RequestProduction(++nextRequestId, index, position);
        return true; // Submitted; only the Host response determines acceptance.
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_RequestProduction(int requestId, int index, Vector3 position)
    {
        if (requestId <= lastRequestId) return;
        lastRequestId = requestId;
        RPC_ProductionResult(QueueProduction(index, position) ?? "");
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
    private void RPC_ProductionResult(string error)
    {
        if (!string.IsNullOrEmpty(error)) ShowFailure(error);
    }

    private static void ShowFailure(string error)
    {
        Debug.LogWarning(error);
        ProductionWarningUI.Instance?.ShowWarning(error);
    }

    private string QueueProduction(int index, Vector3 position)
    {
        if (!Object.HasStateAuthority || index < 0 || index >= options.Count)
            return "Invalid production request.";
        ProductionOption option = options[index];
        UnitProduction production = GetComponent<UnitProduction>();
        if (option.unitData == null || option.networkPrefab == null || production == null)
            return "Unit network prefab is not configured.";
        bool allowed = false;
        foreach (UnitData unit in production.AvailableUnits)
            if (unit == option.unitData) allowed = true;
        if (!allowed) return "Unit is not available at this building.";
        Building building = GetComponent<Building>();
        if (building != null && !building.isBuilt) return "This building is still under construction.";
        if (!NetworkSpawnPosition.IsFinite(position)) return "Invalid spawn location.";
        if (!RTSFogOfWar.CanSee(Runner, Object.InputAuthority, position)) return "Choose a visible production location.";
        Vector3 delta = position - transform.position;
        delta.y = 0f;
        if (delta.sqrMagnitude > maxSpawnDistance * maxSpawnDistance)
            return "Spawn location is too far.";
        if (!NavMesh.SamplePosition(position, out NavMeshHit hit, 1.5f, NavMesh.AllAreas) ||
            !NetworkSpawnPosition.IsClear(hit.position, option.networkPrefab))
            return "Spawn location is blocked or outside the NavMesh.";
        NetworkPlayerEconomy economy = NetworkPlayerEconomy.Find(Runner, Object.InputAuthority);
        if (economy == null) return "Player economy is not ready.";
        if (!economy.TryReservePopulation()) return "Population limit reached! Build a House.";
        if (!economy.TrySpendResources(ResourceCost.FromSingle(option.unitData.costType, option.unitData.costAmount)))
        {
            economy.ReleasePopulation();
            return "Not enough resources!";
        }
        orders.Enqueue(new ProductionOrder { option = option, position = hit.position });
        if (orders.Count == 1) StartNext();
        return null;
    }

    // AI plan execution on the Host: exactly the same validation path as a player's request (QueueProduction).
    public string TryQueueOnHost(UnitData unit, Vector3 position)
    {
        if (Object == null || !Object.IsValid || !Object.HasStateAuthority) return "Host authority required.";
        int index = options.FindIndex(option => option.unitData == unit);
        return index < 0 ? "Unit network prefab is not configured." : QueueProduction(index, position);
    }

    // Read-only queue view (Host) for the AI snapshot; resources/population of queued orders are already paid.
    public int QueueLength => orders.Count;

    public int QueuedCount(UnitData unit)
    {
        int count = 0;
        foreach (ProductionOrder order in orders)
            if (order.option.unitData == unit) count++;
        return count;
    }

    private void StartNext()
    {
        completion = TickTimer.CreateFromSeconds(Runner, Mathf.Max(0f, orders.Peek().option.unitData.productionTime));
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || orders.Count == 0 || !completion.Expired(Runner)) return;
        ProductionOrder order = orders.Peek();
        NetworkObject spawned = null;
        try
        {
            if (NavMesh.SamplePosition(order.position, out NavMeshHit hit, 1f, NavMesh.AllAreas) &&
                NetworkSpawnPosition.IsClear(hit.position, order.option.networkPrefab))
                spawned = Runner.Spawn(order.option.networkPrefab, hit.position, transform.rotation, Object.InputAuthority);
        }
        catch (System.Exception exception) { Debug.LogException(exception, this); }
        orders.Dequeue();
        if (spawned == null)
        {
            Refund(Runner, Object.InputAuthority, order);
            RPC_ProductionResult("Unit spawn failed. Resources and population refunded.");
        }
        else
            Debug.Log($"Produced {order.option.unitData.unitName}: id={spawned.Id}, owner={spawned.InputAuthority}, position={spawned.transform.position}", spawned);
        if (orders.Count > 0) StartNext();
    }

    private static void Refund(NetworkRunner runner, PlayerRef owner, ProductionOrder order)
    {
        NetworkPlayerEconomy economy = NetworkPlayerEconomy.Find(runner, owner);
        if (economy == null) return;
        economy.ReleasePopulation();
        economy.TryAddResource(order.option.unitData.costType, order.option.unitData.costAmount);
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (runner.IsServer)
            while (orders.Count > 0) Refund(runner, productionOwner, orders.Dequeue());
        orders.Clear();
    }
}
