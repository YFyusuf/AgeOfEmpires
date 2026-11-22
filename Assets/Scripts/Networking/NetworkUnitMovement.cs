
using Fusion;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(UnitMovement))]
public sealed class NetworkUnitMovement : NetworkBehaviour
{
    private StrongholdDefenseZone patrolHome;
    private float patrolChaseMargin;
    private float manualOverrideUntil;
    public bool IsAutoPatrolling => patrolHome != null;
    public bool CanAcceptAutomaticOrder => Time.time >= manualOverrideUntil && patrolHome == null &&
        !(GetComponent<AttackTarget>()?.HasTarget ?? false) && movement != null &&
        !movement.IsMoving && movement.IsWithinStoppingDistance();
    public void SetPatrolHome(StrongholdDefenseZone home, float chaseMargin)
    { patrolHome = home; patrolChaseMargin = chaseMargin; }
    public bool CanPursue(UnitHealth target)
    {
        if (target == null) return false;
        if (patrolHome == null) return true;
        Vector3 delta = target.transform.position - patrolHome.Center;
        Vector2 extents = patrolHome.HalfExtents + Vector2.one * patrolChaseMargin;
        return Mathf.Abs(delta.x) <= extents.x && Mathf.Abs(delta.z) <= extents.y;
    }
    private void ManualOrder()
    {
        patrolHome = null; manualOverrideUntil = Time.time + 20f;
        ManualOrderIssued?.Invoke(this); // e.g. a garrisoned archer leaves its tower before the order runs
    }
    // Raised on the Host whenever the owner gives this unit a direct order.
    public event System.Action<NetworkUnitMovement> ManualOrderIssued;

    // Host: the unit sits inside a building (archer tower). Its NavMeshAgent is switched off while inside.
    public bool IsSheltered { get; private set; }
    public void EnterShelter(Vector3 seat)
    {
        if (Object == null || !Object.IsValid || !Object.HasStateAuthority || IsSheltered) return;
        GetComponent<AttackTarget>()?.CancelAttack();
        GetComponent<RangedCombat>()?.CancelAttack();
        movement.Stop();
        agent.enabled = false;
        Teleport(seat);
        IsSheltered = true;
    }
    public void LeaveShelter(Vector3 exit)
    {
        if (Object == null || !Object.IsValid || !Object.HasStateAuthority || !IsSheltered) return;
        IsSheltered = false;
        Vector3 ground = NavMesh.SamplePosition(exit, out NavMeshHit hit, 6f, NavMesh.AllAreas) ? hit.position : exit;
        Teleport(ground);
        agent.enabled = true;
        agent.Warp(ground);
    }
    // NetworkTransform interpolation would undo a plain transform write; Teleport networks the jump.
    private void Teleport(Vector3 position)
    {
        NetworkTransform networkTransform = GetComponent<NetworkTransform>();
        if (networkTransform != null) networkTransform.Teleport(position);
        else transform.position = position;
    }
    private UnitMovement movement;
    private NavMeshAgent agent;
    public override void Spawned()
    {
        Vector3 position = transform.position;
        agent.enabled = Object.HasStateAuthority;
        if (agent.enabled && !agent.Warp(position))
            Debug.LogError($"Cannot place network unit {Object.Id} at {position}", this);
        int visibleRenderers = 0;
        foreach (Renderer visual in GetComponentsInChildren<Renderer>())
            if (visual.enabled && visual.gameObject.activeInHierarchy) visibleRenderers++;
        if (visibleRenderers == 0) Debug.LogError($"Network unit {Object.Id} has no active renderers.", this);
        if (Object.HasStateAuthority || Object.HasInputAuthority) Debug.Log($"Unit replica {Object.Id}: owner={Object.InputAuthority}, position={position}, stateAuthority={Object.HasStateAuthority}", this);
    }
    public void RequestHouse(Vector3 position)
    {
        BuildingCatalog catalog = BuildingCatalog.Instance;
        RTSBuildingController controller = FindFirstObjectByType<RTSBuildingController>();
        int index = catalog != null && controller != null ? catalog.IndexOf(controller.NetworkHousePrefab) : -1;
        RequestBuild(Mathf.Max(0, index), position);
    }

    // Owner -> Host: place catalog building 'option' (BuildingCatalog order) at 'position'.
    public void RequestBuild(int option, Vector3 position)
    {
        if (Object == null || !Object.IsValid || !Object.HasInputAuthority || GetComponent<BuildingConstruction>() == null) return;
        RPC_RequestBuild(option, position);
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_RequestBuild(int option, Vector3 position)
    {
        string error = TryStartBuildOnHost(option, position);
        if (!string.IsNullOrEmpty(error)) RPC_BuildFailure(error);
        else ManualOrder();
    }

    // Host-side House placement used by approved AI Commander plans (same checks, same path as players).
    public string TryStartHouseOnHost(Vector3 position)
    {
        RTSBuildingController controller = FindFirstObjectByType<RTSBuildingController>();
        if (controller == null || controller.NetworkHousePrefab == null) return "Network House prefab is missing.";
        return TryStartStructureOnHost(controller.NetworkHousePrefab, position, "House");
    }

    public string TryStartBuildOnHost(int option, Vector3 position)
    {
        BuildingCatalog.Option entry = BuildingCatalog.Instance != null ? BuildingCatalog.Instance.Get(option) : null;
        if (entry == null || entry.prefab == null) return "Unknown building.";
        return TryStartStructureOnHost(entry.prefab, position, entry.displayName);
    }

    // Shared Host-side placement for every building a Builder can make: visibility, distance, free footprint,
    // reachable site, payment (refunded on any later failure), spawn, then the builder walks there.
    // Returns null on success, otherwise the failure reason.
    public string TryStartStructureOnHost(NetworkObject prefab, Vector3 position, string label)
    {
        if (Object == null || !Object.IsValid || !Object.HasStateAuthority) return "Host authority required.";
        BuildingConstruction builder = GetComponent<BuildingConstruction>();
        Building settings = prefab != null ? prefab.GetComponent<Building>() : null;
        if (builder == null || settings == null || !NetworkSpawnPosition.IsFinite(position)) return $"Invalid {label} request.";
        if (!RTSFogOfWar.CanSee(Runner, Object.InputAuthority, position))
            return $"Choose a visible {label} location.";
        if ((position - transform.position).sqrMagnitude > 1600f)
            return "Too far from the Builder. Place it closer.";
        if (!NavMesh.SamplePosition(position, out NavMeshHit hit, 1.5f, NavMesh.AllAreas) ||
            !NetworkSpawnPosition.IsClear(hit.position, prefab) ||
            BaseFenceController.OverlapsBuilding(hit.position, settings.footprintHalfSize, BaseFenceController.BuildingFootprints()))
            return $"{label} does not fit there. Choose an open spot.";
        NetworkPlayerEconomy economy = NetworkPlayerEconomy.Find(Runner, Object.InputAuthority);
        if (economy == null) return "Player economy is not ready.";
        ResourceCost cost = settings.Cost;
        if (!economy.TrySpendResources(cost))
            return $"Not enough resources! {label} costs {UiFactory.CostText(cost)}.";
        NavMeshPath path = new NavMeshPath();
        if (!NavMesh.CalculatePath(transform.position, hit.position, NavMesh.AllAreas, path) ||
            path.status != NavMeshPathStatus.PathComplete)
        {
            economy.RefundResources(cost);
            return $"Builder cannot reach the {label} location.";
        }
        NetworkObject structure = null;
        try
        {
            structure = Runner.Spawn(prefab, hit.position, Quaternion.identity, Object.InputAuthority);
            if (structure != null)
            {
                Building building = structure.GetComponent<Building>();
                building.constructionStarted = true;
                new BuildCommand(builder, building).Execute();
            }
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception, this);
            if (structure != null) Runner.Despawn(structure);
            structure = null;
        }
        if (structure == null)
        {
            economy.RefundResources(cost);
            return $"{label} spawn failed. Resources refunded.";
        }
        return null;
    }
    [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
    private void RPC_BuildFailure(string message) => ProductionWarningUI.Instance?.ShowWarning(message);


    private void Awake()
    {
        movement = GetComponent<UnitMovement>();
        agent = GetComponent<NavMeshAgent>();
        // Fusion sets the spawn transform after Awake; prevent premature snapping.
        agent.enabled = false;
    }

    // ---------------- Host-side orders (computer opponent) ----------------
    // Same effects as the owner's RPCs, issued directly on the Host.
    public void HostMove(Vector3 destination) { if (Object != null && Object.IsValid && Object.HasStateAuthority) ApplyMove(destination); }

    public bool HostAttack(UnitHealth target)
    {
        if (Object == null || !Object.IsValid || !Object.HasStateAuthority || target == null) return false;
        NetworkObject enemy = target.GetComponent<NetworkObject>();
        return enemy != null && enemy.IsValid && ApplyAttack(enemy);
    }

    public bool HostGather(ResourceNode node)
    {
        ResourceGathering gathering = GetComponent<ResourceGathering>();
        if (Object == null || !Object.IsValid || !Object.HasStateAuthority || gathering == null || node == null || !node.CanGather) return false;
        GetComponent<AttackTarget>()?.CancelAttack();
        new GatherCommand(gathering, node).Execute();
        return true;
    }

    public void RequestGather(ResourceNode target)
    {
        NetworkObject resource = target != null ? target.GetComponent<NetworkObject>() : null;
        if (Object == null || !Object.IsValid || !Object.HasInputAuthority || resource == null ||
            !resource.IsValid || resource.Runner != Runner || !RTSFogOfWar.LocallyVisible(target.gameObject)) return;
        RPC_RequestGather(resource.Id);
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_RequestGather(NetworkId resourceId)
    {
        ResourceGathering gathering = GetComponent<ResourceGathering>();
        if (!Object.HasStateAuthority || gathering == null ||
            !Runner.TryFindObject(resourceId, out NetworkObject resource)) return;
        ResourceNode node = resource.GetComponent<ResourceNode>();
        if (node == null || !node.CanGather || !RTSFogOfWar.CanSee(gameObject, node.gameObject))
        { Debug.LogWarning("Gather request rejected: invalid or exhausted resource.", this); return; }
        new GatherCommand(gathering, node).Execute();
    }

    public void RequestAttack(UnitHealth target)
    {
        NetworkObject enemy = target != null ? target.GetComponent<NetworkObject>() : null;
        if (Object == null || !Object.IsValid || !Object.HasInputAuthority || enemy == null ||
            !enemy.IsValid || enemy.Runner != Runner || !RTSFogOfWar.LocallyVisible(target.gameObject)) return;
        RPC_RequestAttack(enemy.Id);
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_RequestAttack(NetworkId targetId)
    {
        if (!Object.HasStateAuthority || !Runner.TryFindObject(targetId, out NetworkObject enemy)) return;
        ApplyAttack(enemy);
    }

    private bool ApplyAttack(NetworkObject enemy)
    {
        UnitHealth health = enemy.GetComponent<UnitHealth>();
        UnitTeam team = GetComponent<UnitTeam>();
        bool canAttack = GetComponent<UnitCombat>() != null || GetComponent<RangedCombat>() != null;
        if (health == null || health.CurrentHealth <= 0 || team == null || !canAttack ||
            !team.IsEnemy(enemy.GetComponent<UnitTeam>()) || !RTSFogOfWar.CanSee(gameObject, enemy.gameObject)) return false;
        ManualOrder();
        GetComponent<ResourceGathering>()?.CancelGathering();
        GetComponent<BuildingConstruction>()?.CancelConstruction();
        new AttackCommand(movement, health).Execute();
        return true;
    }

    public void RequestMove(Vector3 destination)
    {
        if (Object == null ||
            !Object.IsValid ||
            !Object.HasInputAuthority)
        {
            return;
        }

        // The Host moves its own units directly.
        if (Object.HasStateAuthority)
        {
            ApplyMove(destination);
            return;
        }

        // A Client sends the move request to the Host.
        RPC_RequestMove(destination);
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_RequestMove(Vector3 destination)
    {
        ApplyMove(destination);
    }

    private void ApplyMove(Vector3 destination)
    {
        if (!Object.HasStateAuthority || movement == null || !NetworkSpawnPosition.IsFinite(destination))
            return;

        // The Host checks that the destination is a valid NavMesh point.
        if (!NavMesh.SamplePosition(
                destination,
                out NavMeshHit hit,
                1.5f,
                NavMesh.AllAreas))
        {
            Debug.LogWarning("Invalid network move destination.");
            return;
        }

        ManualOrder();
        GetComponent<AttackTarget>()?.CancelAttack();
        GetComponent<RangedCombat>()?.CancelAttack();
        GetComponent<BuildingConstruction>()?.CancelConstruction();
        new MoveCommand(movement, hit.position).Execute();
    }
}
