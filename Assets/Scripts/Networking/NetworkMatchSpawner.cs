
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.AI;

public sealed class NetworkMatchSpawner : MonoBehaviour
{
    [Header("Player Spawn Points")]
    [SerializeField] private Transform player1BaseSpawn;
    [SerializeField] private Transform player2BaseSpawn;

    [Header("Network Buildings")]
    [SerializeField] private NetworkObject strongholdPrefab;
    [SerializeField] private NetworkObject townCenterPrefab;
    [SerializeField] private NetworkObject barracksPrefab;

    [Header("Network Units")]
    [SerializeField] private NetworkObject workerPrefab;
    [SerializeField] private NetworkObject builderPrefab;
    [SerializeField] private NetworkObject soldierPrefab;
    [SerializeField] private NetworkObject archerPrefab;

    [Header("Terrain")]
    [SerializeField] private Terrain terrain;

    private readonly List<Vector3> occupiedSpawns = new();
    private NetworkRunner runner;
    private bool matchSpawned;

    // Count successfully spawned starting units for each player.
    private readonly Dictionary<PlayerRef, int> spawnedUnitCounts = new();

    // Prevent initializing the same economy more than once.
    private readonly HashSet<PlayerRef> initializedEconomies = new();

    private void Update()
    {
        if (runner == null)
            runner = GetComponent<NetworkRunner>();

        if (runner == null ||
            !runner.IsRunning ||
            !runner.IsServer)
            return;

        if (!matchSpawned)
        {
            TrySpawnMatch();
        }

        if (matchSpawned)
        {
            InitializePlayerPopulations();
        }
    }

    private void TrySpawnMatch()
    {
        if (!HasRequiredReferences())
            return;

        PlayerRef hostPlayer = runner.LocalPlayer;
        PlayerRef clientPlayer = PlayerRef.None;

        // The second participant is the connected Client, or the computer opponent in a vs-AI game.
        foreach (PlayerRef player in MatchPlayers.All(runner))
        {
            if (player != hostPlayer)
            {
                clientPlayer = player;
                break;
            }
        }

        if (clientPlayer == PlayerRef.None)
            return;

        // Initialize counters before creating units.
        spawnedUnitCounts[hostPlayer] = 0;
        spawnedUnitCounts[clientPlayer] = 0;

        matchSpawned = true;

        SpawnPlayerBase(hostPlayer, player1BaseSpawn);
        SpawnPlayerBase(clientPlayer, player2BaseSpawn);

        Debug.Log(
            "Both player bases spawned. " +
            $"Host units: {spawnedUnitCounts[hostPlayer]}, " +
            $"Client units: {spawnedUnitCounts[clientPlayer]}"
        );
    }

    private bool HasRequiredReferences()
    {
        return player1BaseSpawn != null &&
               player2BaseSpawn != null &&
               strongholdPrefab != null &&
               townCenterPrefab != null &&
               barracksPrefab != null &&
               workerPrefab != null &&
               builderPrefab != null &&
               soldierPrefab != null &&
               archerPrefab != null &&
               terrain != null;
    }

    private void SpawnPlayerBase(
        PlayerRef player,
        Transform spawnPoint)
    {
        // Buildings
        SpawnBuilding(
            strongholdPrefab,
            spawnPoint,
            Vector3.zero,
            player
        );

        SpawnBuilding(
            townCenterPrefab,
            spawnPoint,
            new Vector3(12f, 0f, 8f),
            player
        );

        SpawnBuilding(
            barracksPrefab,
            spawnPoint,
            new Vector3(-12f, 0f, 8f),
            player
        );

        // Three Workers
        SpawnUnit(workerPrefab, spawnPoint,
            new Vector3(-5f, 0f, -12f), player);

        SpawnUnit(workerPrefab, spawnPoint,
            new Vector3(-2.5f, 0f, -12f), player);

        SpawnUnit(workerPrefab, spawnPoint,
            new Vector3(0f, 0f, -12f), player);

        // Two Builders
        SpawnUnit(builderPrefab, spawnPoint,
            new Vector3(2.5f, 0f, -12f), player);

        SpawnUnit(builderPrefab, spawnPoint,
            new Vector3(5f, 0f, -12f), player);

        // Soldier and Archer
        SpawnUnit(soldierPrefab, spawnPoint,
            new Vector3(-2f, 0f, -16f), player);

        SpawnUnit(archerPrefab, spawnPoint,
            new Vector3(2f, 0f, -16f), player);
    }

    private void SpawnBuilding(
        NetworkObject prefab,
        Transform spawnPoint,
        Vector3 localOffset,
        PlayerRef owner)
    {
        Vector3 position =
            spawnPoint.position + spawnPoint.rotation * localOffset;

        float terrainHeight =
            terrain.SampleHeight(position) +
            terrain.transform.position.y;

        position.y = terrainHeight;

        runner.Spawn(
            prefab,
            position,
            spawnPoint.rotation,
            owner,
            (networkRunner, networkObject) =>
            {
                Renderer[] renderers =
                    networkObject.GetComponentsInChildren<Renderer>();

                float lowestPoint = float.MaxValue;

                foreach (Renderer renderer in renderers)
                {
                    if (!renderer.enabled)
                        continue;

                    lowestPoint = Mathf.Min(
                        lowestPoint,
                        renderer.bounds.min.y
                    );
                }

                if (lowestPoint == float.MaxValue)
                    return;

                float difference = terrainHeight - lowestPoint;

                networkObject.transform.position +=
                    Vector3.up * difference;
            }
        );
    }

    private void SpawnUnit(
        NetworkObject prefab,
        Transform spawnPoint,
        Vector3 localOffset,
        PlayerRef owner)
    {
        Vector3 desiredPosition =
            spawnPoint.position + spawnPoint.rotation * localOffset;

        if (!TryFindUnitPosition(prefab, desiredPosition, spawnPoint.position, out Vector3 position))
        {
            Debug.LogError(
                $"No NavMesh spawn point for {prefab.name} " +
                $"owned by {owner}."
            );
            return;
        }

        NetworkObject spawned = runner.Spawn(
            prefab,
            position,
            spawnPoint.rotation,
            owner
        );

        if (spawned == null)
        {
            Debug.LogError(
                $"Network unit spawn failed: {prefab.name}"
            );
            return;
        }

        occupiedSpawns.Add(position);
        // Count only successfully spawned units.
        spawnedUnitCounts[owner]++;
    }

    public NetworkObject GetUnitPrefab(RTSUnitKind kind) => kind switch
    {
        RTSUnitKind.Worker => workerPrefab, RTSUnitKind.Builder => builderPrefab,
        RTSUnitKind.Soldier => soldierPrefab, RTSUnitKind.Archer => archerPrefab, _ => null
    };

    private bool TryFindUnitPosition(NetworkObject prefab, Vector3 desired, Vector3 basePosition, out Vector3 position)
        => NetworkSpawnPosition.TryFindNearBase(prefab, desired, basePosition, terrain, occupiedSpawns, out position);

    private void InitializePlayerPopulations()
    {
        if (initializedEconomies.Count >= spawnedUnitCounts.Count)
            return;

        NetworkPlayerEconomy[] economies =
            FindObjectsByType<NetworkPlayerEconomy>(
                FindObjectsSortMode.None
            );

        foreach (NetworkPlayerEconomy economy in economies)
        {
            if (economy == null ||
                economy.Object == null ||
                !economy.Object.IsValid)
                continue;

            PlayerRef owner = economy.Owner;

            if (initializedEconomies.Contains(owner))
                continue;

            if (!spawnedUnitCounts.TryGetValue(
                owner,
                out int unitCount))
                continue;

            if (economy.InitializeStartingPopulation(unitCount))
            {
                initializedEconomies.Add(owner);

                Debug.Log(
                    $"Player {owner} starting population: " +
                    $"{unitCount}/{economy.PopulationCapacity}"
                );
            }
        }
    }
}
