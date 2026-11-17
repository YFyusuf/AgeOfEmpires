using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(BaseFenceController))]
public sealed class StrongholdPatrolController : MonoBehaviour
{
    [SerializeField, Min(10)] private int minimumSoldiers = 10;
    [SerializeField, Range(0.2f, 0.3f)] private float patrolFraction = 0.25f;
    [SerializeField, Min(1f)] private float routeInset = 3f;
    [SerializeField, Min(1f)] private float chaseMargin = 12f;
    private readonly Dictionary<NetworkUnitMovement, int> assigned = new();
    private readonly List<NetworkUnitMovement> soldiers = new();
    private readonly List<NetworkUnitMovement> remove = new();
    private readonly List<Vector3> route = new();
    private NetworkObject stronghold;
    private BaseExpansionController expansion;
    private BaseFenceController fences;
    private int structureRevision = -1;
    private float nextReconcile;
    private float nextStep;
    public int AssignedCount => assigned.Count;
    public IReadOnlyList<Vector3> Route => route;
    public int DesiredCount(int soldierCount) => soldierCount < minimumSoldiers ? 0 : Mathf.Clamp(Mathf.RoundToInt(soldierCount * patrolFraction), 1, soldierCount);
    private void Awake()
    {
        stronghold = GetComponent<NetworkObject>(); expansion = GetComponent<BaseExpansionController>(); fences = GetComponent<BaseFenceController>();
    }
    private void OnEnable() { if (expansion == null) expansion = GetComponent<BaseExpansionController>(); expansion.BoundariesChanged += RouteChanged; }
    private void OnDisable()
    {
        if (expansion != null) expansion.BoundariesChanged -= RouteChanged;
        foreach (NetworkUnitMovement soldier in assigned.Keys) if (soldier != null) soldier.SetPatrolHome(null, 0);
        assigned.Clear();
    }
    private void RouteChanged()
    {
        route.Clear(); nextReconcile = 0;
        foreach (NetworkUnitMovement soldier in assigned.Keys)
            if (soldier != null && !soldier.GetComponent<AttackTarget>().HasTarget) soldier.GetComponent<UnitMovement>().Stop();
    }
    private void Update()
    {
        if (stronghold == null || !stronghold.IsValid || !stronghold.HasStateAuthority || !fences.IsConfigured) return;
        if (Time.time >= nextReconcile) { nextReconcile = Time.time + 1f; Reconcile(); }
        if (Time.time < nextStep) return;
        nextStep = Time.time + 0.25f;
        foreach (NetworkUnitMovement soldier in new List<NetworkUnitMovement>(assigned.Keys))
        {
            if (soldier == null || !soldier.Object.IsValid || !soldier.IsAutoPatrolling || route.Count < 3) continue;
            AttackTarget attack = soldier.GetComponent<AttackTarget>();
            if (attack.HasTarget)
            {
                if (!soldier.CanPursue(attack.Target)) attack.CancelAttack();
                else continue;
            }
            UnitMovement movement = soldier.GetComponent<UnitMovement>();
            int index = assigned[soldier] % route.Count;
            if ((soldier.transform.position - route[index]).sqrMagnitude < 2.25f)
            { index = (index + 1) % route.Count; assigned[soldier] = index; }
            if (movement.IsMoving && !movement.IsWithinStoppingDistance()) continue;
            movement.MoveTo(route[index], 0.5f);
        }
    }
    private void Reconcile()
    {
        if (structureRevision != FogEntity.StructureRevision) { structureRevision = FogEntity.StructureRevision; RouteChanged(); }
        soldiers.Clear();
        foreach (FogEntity entity in FogEntity.Instances)
        {
            if (!entity.IsValid || entity.NetworkObject.Runner != stronghold.Runner || entity.Owner != stronghold.InputAuthority) continue;
            UnitSelection selection = entity.GetComponent<UnitSelection>();
            UnitHealth health = entity.GetComponent<UnitHealth>();
            if (selection == null || selection.Data == null || selection.Data.unitName != "Soldier" || health == null || health.CurrentHealth <= 0) continue;
            NetworkUnitMovement movement = entity.GetComponent<NetworkUnitMovement>();
            if (movement != null) soldiers.Add(movement);
        }
        soldiers.Sort((a, b) => a.Object.Id.Raw.CompareTo(b.Object.Id.Raw));
        int desired = DesiredCount(soldiers.Count);
        remove.Clear();
        foreach (NetworkUnitMovement soldier in assigned.Keys)
            if (soldier == null || !soldiers.Contains(soldier) || !soldier.IsAutoPatrolling || assigned.Count - remove.Count > desired) remove.Add(soldier);
        foreach (NetworkUnitMovement soldier in remove)
        {
            if (soldier != null)
            {
                if (soldier.IsAutoPatrolling) { soldier.GetComponent<AttackTarget>()?.CancelAttack(); soldier.GetComponent<UnitMovement>().Stop(); }
                soldier.SetPatrolHome(null, 0);
            }
            assigned.Remove(soldier);
        }
        if (desired == 0) return;
        if (route.Count < 3 && soldiers.Count > 0) BuildRoute(soldiers[0].GetComponent<NavMeshAgent>());
        if (route.Count < 3) return;
        foreach (NetworkUnitMovement soldier in soldiers)
        {
            if (assigned.Count >= desired) break;
            if (assigned.ContainsKey(soldier) || !soldier.CanAcceptAutomaticOrder) continue;
            soldier.SetPatrolHome(expansion.InnerBoundary, chaseMargin);
            assigned.Add(soldier, assigned.Count % route.Count);
        }
    }
    public void BuildRoute(NavMeshAgent agent)
    {
        route.Clear();
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
        Vector3 center = expansion.InnerBoundary.Center;
        Vector2 extents = expansion.InnerBoundary.HalfExtents - Vector2.one * routeInset;
        List<Bounds> footprints = BaseFenceController.BuildingFootprints();
        Vector2[] corners = { new(-1,-1), new(0,-1), new(1,-1), new(1,0), new(1,1), new(0,1), new(-1,1), new(-1,0) };
        foreach (Vector2 corner in corners)
        {
            Vector3 candidate = center + new Vector3(corner.x * extents.x, 0, corner.y * extents.y);
            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null) candidate.y = terrain.SampleHeight(candidate) + terrain.transform.position.y;
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, agent.areaMask) ||
                BaseFenceController.OverlapsBuilding(hit.position, Vector2.one * (agent.radius + 0.5f), footprints)) continue;
            NavMeshPath path = new NavMeshPath();
            if (agent.CalculatePath(hit.position, path) && path.status == NavMeshPathStatus.PathComplete) route.Add(hit.position);
        }
        // Validate each consecutive leg, including the wraparound.
        for (int i = 0; i < route.Count; i++)
        {
            NavMeshPath path = new NavMeshPath();
            if (!NavMesh.CalculatePath(route[i], route[(i + 1) % route.Count], agent.areaMask, path) || path.status != NavMeshPathStatus.PathComplete)
            { route.Clear(); break; }
        }
        if (route.Count < 3) Debug.LogWarning("Stronghold patrol has fewer than three reachable perimeter points; assignment postponed.", this);
    }
}
