using System.Collections.Generic;
using Fusion;
using UnityEngine;

// Host-only, lives on the Stronghold. Keeps the owner's idle archers inside archer towers around the base:
// an idle archer reserves a free tower slot (a new tower is raised when every tower is full), walks to the
// tower entrance and is admitted. More archers -> more towers (ArcherTower.Capacity archers per tower).
// Archers given a direct order by their owner are left alone (same 20 s rule as Soldier patrols).
[RequireComponent(typeof(BaseExpansionController))]
public sealed class ArcherGarrisonController : MonoBehaviour
{
    [SerializeField] private NetworkObject towerPrefab;
    [Tooltip("Units of this type are sent into towers.")]
    [SerializeField] private UnitData garrisonUnit;
    [SerializeField, Min(0.5f)] private float reconcileInterval = 1f;
    [SerializeField, Min(1f)] private float admitDistance = 2.5f;
    [SerializeField, Min(5f)] private float travelTimeout = 45f;
    [SerializeField, Min(1f)] private float towerHalfSize = 2.6f;

    private sealed class Trip
    {
        public ArcherTower Tower;
        public float Started;
    }

    private readonly Dictionary<NetworkUnitMovement, Trip> trips = new();
    private readonly List<NetworkUnitMovement> finished = new();
    private readonly List<NetworkUnitMovement> idle = new();
    private readonly List<ArcherTower> towers = new();
    private NetworkObject stronghold;
    private BaseExpansionController expansion;
    private TowerSiteLayout layout;
    private float nextReconcile;
    private float nextStep;

    private void Awake()
    {
        stronghold = GetComponent<NetworkObject>();
        expansion = GetComponent<BaseExpansionController>();
        layout = new TowerSiteLayout(towerHalfSize, 3.5f);
    }

    private void OnDisable()
    {
        foreach (KeyValuePair<NetworkUnitMovement, Trip> trip in trips)
        {
            if (trip.Key != null) trip.Key.ManualOrderIssued -= CancelTrip;
            if (trip.Value.Tower != null) trip.Value.Tower.CancelReservation(trip.Key);
        }
        trips.Clear();
    }

    private void Update()
    {
        if (towerPrefab == null || garrisonUnit == null || stronghold == null || !stronghold.IsValid ||
            !stronghold.HasStateAuthority || expansion.InnerBoundary == null) return;
        if (Time.time >= nextStep) { nextStep = Time.time + 0.25f; StepTrips(); }
        if (Time.time >= nextReconcile) { nextReconcile = Time.time + reconcileInterval; Reconcile(); }
    }

    private void Reconcile()
    {
        CollectTowers();
        // Collect first: raising a tower registers a new FogEntity, which must not happen while iterating Instances.
        idle.Clear();
        foreach (FogEntity entity in FogEntity.Instances)
            if (IsOwnedArcher(entity, out NetworkUnitMovement candidate) && !candidate.IsSheltered &&
                !trips.ContainsKey(candidate) && candidate.CanAcceptAutomaticOrder)
                idle.Add(candidate);
        idle.Sort((a, b) => a.Object.Id.Raw.CompareTo(b.Object.Id.Raw)); // deterministic order
        foreach (NetworkUnitMovement archer in idle)
        {
            ArcherTower tower = NearestFreeTower(archer.transform.position);
            if (tower == null) tower = RaiseTower();
            if (tower == null) return; // every site is taken: remaining archers stay in the field
            if (!tower.Reserve(archer)) continue;
            trips[archer] = new Trip { Tower = tower, Started = Time.time };
            archer.ManualOrderIssued += CancelTrip;
            archer.GetComponent<UnitMovement>().MoveTo(tower.Entrance, 0.5f);
        }
    }

    private void StepTrips()
    {
        finished.Clear();
        foreach (KeyValuePair<NetworkUnitMovement, Trip> pair in trips)
        {
            NetworkUnitMovement archer = pair.Key;
            ArcherTower tower = pair.Value.Tower;
            if (archer == null || archer.Object == null || !archer.Object.IsValid || archer.IsSheltered ||
                tower == null || tower.Object == null || !tower.Object.IsValid)
            {
                finished.Add(archer);
                continue;
            }
            Vector3 delta = tower.Entrance - archer.transform.position;
            delta.y = 0f;
            if (delta.magnitude <= admitDistance)
            {
                tower.TryAdmit(archer);
                finished.Add(archer);
            }
            else if (Time.time - pair.Value.Started > travelTimeout)
            {
                tower.CancelReservation(archer);
                finished.Add(archer);
            }
            else
            {
                UnitMovement movement = archer.GetComponent<UnitMovement>();
                if (!movement.IsMoving && movement.HasReachedDestination) movement.MoveTo(tower.Entrance, 0.5f);
            }
        }
        foreach (NetworkUnitMovement archer in finished)
        {
            if (archer != null) archer.ManualOrderIssued -= CancelTrip;
            if (trips.TryGetValue(archer, out Trip trip) && !archer.IsSheltered) trip.Tower?.CancelReservation(archer);
            trips.Remove(archer);
        }
    }

    private void CancelTrip(NetworkUnitMovement archer)
    {
        if (!trips.TryGetValue(archer, out Trip trip)) return;
        if (trip.Tower != null) trip.Tower.CancelReservation(archer);
        archer.ManualOrderIssued -= CancelTrip;
        trips.Remove(archer);
    }

    private bool IsOwnedArcher(FogEntity entity, out NetworkUnitMovement archer)
    {
        archer = null;
        if (!IsOwned(entity)) return false;
        UnitSelection selection = entity.GetComponent<UnitSelection>();
        UnitHealth health = entity.GetComponent<UnitHealth>();
        if (selection == null || selection.Data != garrisonUnit || health == null || health.CurrentHealth <= 0) return false;
        archer = entity.GetComponent<NetworkUnitMovement>();
        return archer != null && entity.GetComponent<RangedCombat>() != null;
    }

    private bool IsOwned(FogEntity entity) =>
        entity.IsValid && entity.NetworkObject.Runner == stronghold.Runner && entity.Owner == stronghold.InputAuthority;

    private void CollectTowers()
    {
        towers.Clear();
        foreach (FogEntity entity in FogEntity.Instances)
        {
            if (!IsOwned(entity)) continue;
            ArcherTower tower = entity.GetComponent<ArcherTower>();
            if (tower != null) towers.Add(tower);
        }
    }

    private ArcherTower NearestFreeTower(Vector3 from)
    {
        ArcherTower best = null;
        float bestDistance = float.MaxValue;
        foreach (ArcherTower tower in towers)
        {
            if (tower == null || tower.FreeSlots <= 0) continue;
            float distance = (tower.transform.position - from).sqrMagnitude;
            if (distance < bestDistance) { bestDistance = distance; best = tower; }
        }
        return best;
    }

    private ArcherTower RaiseTower()
    {
        if (!layout.TryFindSite(expansion.InnerBoundary, out Vector3 position, out Quaternion rotation)) return null;
        NetworkObject spawned = null;
        try { spawned = stronghold.Runner.Spawn(towerPrefab, position, rotation, stronghold.InputAuthority); }
        catch (System.Exception exception) { Debug.LogException(exception, this); }
        ArcherTower tower = spawned != null ? spawned.GetComponent<ArcherTower>() : null;
        if (tower != null)
        {
            towers.Add(tower);
            FogEntity.NotifyStructureChanged(); // fences make room for the new tower
            Debug.Log($"Archer tower raised for player {stronghold.InputAuthority} at {position}.", this);
        }
        return tower;
    }
}
