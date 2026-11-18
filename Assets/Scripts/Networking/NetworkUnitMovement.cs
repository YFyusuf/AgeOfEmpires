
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
    { patrolHome = null; manualOverrideUntil = Time.time + 20f; }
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
        if (Object == null || !Object.IsValid || !Object.HasInputAuthority || GetComponent<BuildingConstruction>() == null) return;
        RPC_RequestHouse(position);
    }
    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_RequestHouse(Vector3 position)
    {
        string error = TryHouseForPlayer(Object.InputAuthority, position);
        if (error != null) RPC_BuildFailure(error);
    }
    public string TryHouseForPlayer(PlayerRef owner, Vector3 position)
    {
        if (Object == null || !Object.IsValid || !HasStateAuthority || Object.InputAuthority != owner) return "Builder ownership denied.";
        RTSBuildingController controller = FindFirstObjectByType<RTSBuildingController>();
        BuildingConstruction builder = GetComponent<BuildingConstruction>();
        if (controller == null || builder == null || !NetworkSpawnPosition.IsFinite(position)) return "Builder is not ready.";
        NetworkObject prefab = controller.NetworkHousePrefab;
        if (prefab == null) { return "Network House prefab is missing."; }
        if (!RTSFogOfWar.CanSee(Runner, Object.InputAuthority, position))
        { return "Choose a visible House location."; }
        if ((position - transform.position).sqrMagnitude > 1600f ||
            !NavMesh.SamplePosition(position, out NavMeshHit hit, 1.5f, NavMesh.AllAreas) ||
            !NetworkSpawnPosition.IsClear(hit.position, prefab))
        { return "Invalid House location."; }
        Building settings = prefab.GetComponent<Building>();
        NetworkPlayerEconomy economy = NetworkPlayerEconomy.Find(Runner, Object.InputAuthority);
        if (settings == null || economy == null) return "Economy is not ready.";
        if (!economy.TrySpendResources(ResourceCost.FromSingle(settings.costType, settings.buildCost)))
        { return "Not enough resources!"; }
        NavMeshPath path = new NavMeshPath();
        if (!NavMesh.CalculatePath(transform.position, hit.position, NavMesh.AllAreas, path) ||
            path.status != NavMeshPathStatus.PathComplete)
        {
            economy.TryAddResource(settings.costType, settings.buildCost);
            return "Builder cannot reach the House location.";
        }
        NetworkObject house = null;
        try
        {
            house = Runner.Spawn(prefab, hit.position, Quaternion.identity, Object.InputAuthority);
            if (house != null)
            {
                Building building = house.GetComponent<Building>();
                building.constructionStarted = true;
                new BuildCommand(builder, building).Execute();
            }
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception, this);
            if (house != null) Runner.Despawn(house);
            house = null;
        }
        if (house == null)
        {
            economy.TryAddResource(settings.costType, settings.buildCost);
            return "House spawn failed. Resources refunded.";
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
        TryAttackForPlayer(Object.InputAuthority, targetId);
    }
    public bool TryAttackForPlayer(PlayerRef owner, NetworkId targetId)
    {
        if (Object == null || !Object.IsValid || Object.InputAuthority != owner) return false;
        if (!Object.HasStateAuthority || !Runner.TryFindObject(targetId, out NetworkObject enemy)) return false;
        UnitHealth health = enemy.GetComponent<UnitHealth>();
        UnitTeam team = GetComponent<UnitTeam>();
        UnitCombat combat = GetComponent<UnitCombat>();
        if (health == null || health.CurrentHealth <= 0 || team == null || combat == null ||
            !team.IsEnemy(enemy.GetComponent<UnitTeam>()) || !RTSFogOfWar.CanSee(gameObject, enemy.gameObject)) return false;
        ManualOrder();
        GetComponent<ResourceGathering>()?.CancelGathering();
        GetComponent<BuildingConstruction>()?.CancelConstruction();
        new AttackCommand(movement, combat, health).Execute();
        return true;
    }

    public bool TryMoveForPlayer(PlayerRef owner, Vector3 destination)
    {
        if (Object == null || !Object.IsValid || !HasStateAuthority || Object.InputAuthority != owner ||
            !NetworkSpawnPosition.IsFinite(destination) || !NavMesh.SamplePosition(destination, out _, 1.5f, NavMesh.AllAreas)) return false;
        ApplyMove(destination);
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

        // Host kendi birimini doğrudan hareket ettirebilir.
        if (Object.HasStateAuthority)
        {
            ApplyMove(destination);
            return;
        }

        // Client hareket isteğini Host'a gönderir.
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

        // Host hedefin geçerli bir NavMesh noktası olduğunu doğrular.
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
