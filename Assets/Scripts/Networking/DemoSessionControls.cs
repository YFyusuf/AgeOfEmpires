using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;

// Host-local tooling only. There is deliberately no Client -> Host demo RPC.
public sealed class DemoSessionControls : MonoBehaviour
{
    public const int MaxUnitsPerRequest = 50;
    private int lastRequestId;
    private float nextActionTime;
    private NetworkMatchSpawner spawner;
    public bool IsBusy { get; private set; }
    public NetworkRunner Runner => GetComponent<NetworkRunner>();
    public bool CanUse => DemoMode.CanMutate(Runner);
    public bool CanSubmit => CanUse && !IsBusy && Time.unscaledTime >= nextActionTime;
    public event Action<string> StatusChanged;
    private void Awake() => spawner = GetComponent<NetworkMatchSpawner>();
    public PlayerRef[] Targets => CanUse ? Runner.ActivePlayers.OrderBy(player => player.PlayerId).ToArray() : Array.Empty<PlayerRef>();
    private bool Begin(int requestId, PlayerRef target, out NetworkPlayerEconomy economy, out string status)
    {
        economy = null;
        if (!CanUse) { status = "Demo commands require an enabled development Host."; return false; }
        if (IsBusy || Time.unscaledTime < nextActionTime) { status = "Please wait for the previous action."; return false; }
        if (requestId <= lastRequestId) { status = "Duplicate request ignored."; return false; }
        lastRequestId = requestId;
        nextActionTime = Time.unscaledTime + 0.35f;
        if (!Runner.ActivePlayers.Contains(target)) { status = "Target player is no longer connected."; return false; }
        economy = NetworkPlayerEconomy.Find(Runner, target);
        if (economy == null || !economy.Object.HasStateAuthority) { status = "Target economy is not ready."; return false; }
        status = ""; return true;
    }
    public bool ApplyResources(int requestId, PlayerRef target, ResourceCost values, bool add, out string status)
    {
        if (!Begin(requestId, target, out NetworkPlayerEconomy economy, out status)) return false;
        if (!values.IsValid || !economy.TryDemoResources(values, add))
        { status = "Invalid amount or integer overflow; no balance was changed."; return false; }
        status = add ? "Resources added to the target player's wallet." : "Target player's resources updated.";
        StatusChanged?.Invoke(status); return true;
    }
    public bool ApplyCapacity(int requestId, PlayerRef target, int capacity, out string status)
    {
        if (!Begin(requestId, target, out NetworkPlayerEconomy economy, out status)) return false;
        if (!economy.TryDemoCapacity(capacity))
        { status = $"Capacity must be between the used population ({economy.Population}) and 10000."; return false; }
        status = $"Target capacity updated to {economy.PopulationCapacity}.";
        StatusChanged?.Invoke(status); return true;
    }
    public bool SpawnUnits(int requestId, PlayerRef target, int[] requestedCounts, out string status)
    {
        if (!Begin(requestId, target, out NetworkPlayerEconomy economy, out status)) return false;
        if (requestedCounts == null || requestedCounts.Length != 4 || requestedCounts.Any(count => count < 0))
        { status = "Enter four non-negative unit amounts."; return false; }
        long total = requestedCounts.Sum(count => (long)count);
        if (total < 1 || total > MaxUnitsPerRequest)
        { status = $"Spawn between 1 and {MaxUnitsPerRequest} units per action."; return false; }
        if (!economy.IsPopulationInitialized)
        { status = "Wait for the starting population to initialize."; return false; }
        if ((long)economy.Population + total > economy.PopulationCapacity)
        { status = "Not enough population capacity. Increase capacity first."; return false; }
        NetworkObject home = null;
        foreach (FogEntity entity in FogEntity.Instances)
            if (entity.IsValid && entity.NetworkObject.Runner == Runner && entity.Owner == target && entity.GetComponent<NetworkStrongholdUpgrade>() != null)
            { home = entity.NetworkObject; break; }
        if (home == null || spawner == null || Terrain.activeTerrain == null)
        { status = "Target Stronghold, spawn references or terrain are not ready."; return false; }
        for (int i = 0; i < 4; i++)
            if (requestedCounts[i] > 0 && spawner.GetUnitPrefab((RTSUnitKind)i) == null)
            { status = "A required network unit prefab is missing."; return false; }
        int[] counts = (int[])requestedCounts.Clone();
        IsBusy = true;
        status = $"Spawning {total} real units…";
        StatusChanged?.Invoke(status);
        StartCoroutine(SpawnBatch(target, economy, home, counts, (int)total));
        return true;
    }
    private IEnumerator SpawnBatch(PlayerRef target, NetworkPlayerEconomy economy, NetworkObject home, int[] counts, int total)
    {
        yield return null; // Let the UI show progress before any mutation.
        int created = 0, attempted = 0;
        List<Vector3> occupied = new();
        foreach (UnitSelection unit in UnitSelection.ActiveUnits)
            if (unit != null && unit.NetworkObject != null && unit.NetworkObject.IsValid && unit.NetworkObject.Runner == Runner)
                occupied.Add(unit.transform.position);
        List<Bounds> buildingBounds = BaseFenceController.BuildingFootprints();
        List<Bounds> fenceBounds = new();
        home.GetComponent<BaseFenceController>()?.CollectSegmentBounds(fenceBounds);
        bool stopped = false;
        SpawnClusterLayout layout = new SpawnClusterLayout(counts); // one block per unit type
        for (int type = 0; type < 4 && !stopped; type++) for (int i = 0; i < counts[type]; i++)
        {
            if (!CanUse || economy == null || !economy.Object.IsValid || home == null || !home.IsValid || Terrain.activeTerrain == null || !Runner.ActivePlayers.Contains(target))
            { stopped = true; break; }
            NetworkObject prefab = spawner.GetUnitPrefab((RTSUnitKind)type);
            Vector3 center = home.transform.position;
            Vector3 desired = layout.Position(center, type, i);
            attempted++;
            bool clear = NetworkSpawnPosition.TryFindNearBase(prefab, desired, center, Terrain.activeTerrain, occupied, out Vector3 position,
                point => !BaseFenceController.OverlapsBuilding(point, Vector2.one, buildingBounds) &&
                    !BaseFenceController.OverlapsBuilding(point, Vector2.one * 1.25f, fenceBounds));
            if (clear && economy.TryReservePopulation())
            {
                NetworkObject spawned = null;
                try { spawned = Runner.Spawn(prefab, position, home.transform.rotation, target); }
                catch (Exception exception) { Debug.LogException(exception, this); }
                if (spawned == null) economy.ReleasePopulation();
                else { created++; occupied.Add(position); }
            }
            if (attempted % 2 == 0) yield return null; // Bounded work: at most two spawn attempts per frame.
        }
        IsBusy = false;
        nextActionTime = Time.unscaledTime + 0.35f;
        StatusChanged?.Invoke($"Created {created}/{total} units. Population was charged only for successful spawns." +
            (created < total ? " Some requests could not fit or the session changed." : ""));
    }
}
