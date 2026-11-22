
using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public sealed class NetworkMapSpawner : MonoBehaviour
{
    [Header("Existing Systems")]
    [SerializeField] private TreeSpawner treeSpawner;
    [SerializeField] private RockSpawner rockSpawner;
    [SerializeField] private Terrain terrain;
    [SerializeField]
    private BaseResourcePlacementValidator placementValidator;

    [Header("Network Prefabs")]
    [SerializeField] private NetworkObject networkTreePrefab;
    [SerializeField] private NetworkObject networkRockPrefab;

    [Header("Gold & Food (optional variants of rock/tree placements)")]
    [SerializeField] private NetworkObject networkGoldPrefab;
    [SerializeField] private NetworkObject networkFoodPrefab;
    [SerializeField, Range(0f, 1f)] private float goldShareOfRocks = 0.35f;
    [SerializeField, Range(0f, 1f)] private float foodShareOfTrees = 0.2f;

    [Header("Amount")]
    [Tooltip("Multiplies the TreeSpawner/RockSpawner counts for network matches. Resources never spawn inside a base.")]
    [SerializeField, Range(1f, 3f)] private float resourceAmountMultiplier = 1.5f;

    [Header("Performance")]
    [SerializeField, Min(1)]
    private int spawnsPerFrame = 10;

    private NetworkRunner runner;
    private bool initialized;
    private int nextSpawnIndex;

    private readonly List<ResourcePlacement> placements = new();

    private struct ResourcePlacement
    {
        public NetworkObject Prefab;
        public Vector3 Position;
        public Quaternion Rotation;
        public float MinimumDistance;
    }

    private void Start()
    {
        // Hide previously generated scene resources.
        // The new match uses network-spawned resources instead.
        if (treeSpawner != null)
            DisableExistingChildren(treeSpawner.transform);

        if (rockSpawner != null)
            DisableExistingChildren(rockSpawner.transform);
    }

    private void Update()
    {
        if (runner == null)
            runner = GetComponent<NetworkRunner>();

        if (runner == null ||
            !runner.IsRunning ||
            !runner.IsServer)
        {
            return;
        }

        if (!initialized)
        {
            int playerCount = 0;

            playerCount = MatchPlayers.Count(runner);

            if (playerCount < 2)
                return;

            if (!HasRequiredReferences())
            {
                Debug.LogError(
                    "NetworkMapSpawner: Missing references.",
                    this
                );

                enabled = false;
                return;
            }

            PrepareMap();
            initialized = true;
        }

        // Avoid spawning hundreds of network objects
        // in a single frame.
        int spawnedThisFrame = 0;

        while (nextSpawnIndex < placements.Count &&
               spawnedThisFrame < spawnsPerFrame)
        {
            ResourcePlacement placement =
                placements[nextSpawnIndex];

            NetworkObject spawned = runner.Spawn(
                placement.Prefab,
                placement.Position,
                placement.Rotation
            );

            if (spawned == null)
            {
                Debug.LogError(
                    $"Resource spawn failed: {placement.Prefab.name}"
                );
            }

            nextSpawnIndex++;
            spawnedThisFrame++;
        }

        if (nextSpawnIndex == placements.Count)
        {
            Debug.Log(
                $"Network map generation finished: " +
                $"{placements.Count} resource positions."
            );

            enabled = false;
        }
    }

    private bool HasRequiredReferences()
    {
        return treeSpawner != null &&
               rockSpawner != null &&
               terrain != null &&
               placementValidator != null &&
               networkTreePrefab != null &&
               networkRockPrefab != null;
    }

    private void PrepareMap()
    {
        placements.Clear();
        nextSpawnIndex = 0;

        int seed = Guid.NewGuid().GetHashCode();
        System.Random random = new System.Random(seed);

        int treeCountBefore = placements.Count;

        GenerateTrees(random);

        int generatedTrees =
            placements.Count - treeCountBefore;

        GenerateRocks(random);

        int generatedRocks =
            placements.Count - generatedTrees;

        Debug.Log(
            $"Network Map | Seed: {seed} | " +
            $"Trees: {generatedTrees} | " +
            $"Rocks: {generatedRocks}"
        );
    }

    private void GenerateTrees(System.Random random)
    {
        int count = Mathf.Max(0, Mathf.RoundToInt(treeSpawner.treeCount * resourceAmountMultiplier));
        int attempts = 0;
        int maxAttempts = Mathf.Max(200, count * 40);
        int placed = 0;

        Vector3 center = treeSpawner.transform.position;
        float areaSize = treeSpawner.areaSize;

        while (placed < count && attempts < maxAttempts)
        {
            attempts++;

            float x = center.x +
                ((float)random.NextDouble() - 0.5f) * areaSize;

            float z = center.z +
                ((float)random.NextDouble() - 0.5f) * areaSize;

            Vector3 position = new Vector3(x, 0f, z);

            float rotationY =
                (float)random.NextDouble() * 360f;

            if (TryAddPlacement(
                PickVariant(random, networkTreePrefab, networkFoodPrefab, foodShareOfTrees),
                position,
                rotationY,
                treeSpawner.minDistance))
            {
                placed++;
            }
        }

        if (placed < count)
        {
            Debug.LogWarning(
                $"Only {placed}/{count} trees could be placed."
            );
        }
    }

    private void GenerateRocks(System.Random random)
    {
        int count = Mathf.Max(0, Mathf.RoundToInt(rockSpawner.rockCount * resourceAmountMultiplier));
        int attempts = 0;
        int maxAttempts = Mathf.Max(500, count * 40);
        int placed = 0;

        Vector3 origin = terrain.transform.position;
        Vector3 terrainSize = terrain.terrainData.size;

        while (placed < count && attempts < maxAttempts)
        {
            attempts++;

            float x = Mathf.Lerp(
                origin.x + 5f,
                origin.x + terrainSize.x - 5f,
                (float)random.NextDouble()
            );

            float z = Mathf.Lerp(
                origin.z + 5f,
                origin.z + terrainSize.z - 5f,
                (float)random.NextDouble()
            );

            Vector3 position = new Vector3(x, 0f, z);

            float rotationY =
                (float)random.NextDouble() * 360f;

            if (TryAddPlacement(
                PickVariant(random, networkRockPrefab, networkGoldPrefab, goldShareOfRocks),
                position,
                rotationY,
                rockSpawner.minDistance))
            {
                placed++;
            }
        }

        if (placed < count)
        {
            Debug.LogWarning(
                $"Only {placed}/{count} rocks could be placed."
            );
        }
    }

    // Gold/Food reuse the rock/tree placement rules; a missing variant keeps the original resource.
    private static NetworkObject PickVariant(System.Random random, NetworkObject primary, NetworkObject variant, float share)
    {
        return variant != null && random.NextDouble() < share ? variant : primary;
    }

    private bool TryAddPlacement(
        NetworkObject prefab,
        Vector3 position,
        float rotationY,
        float minimumDistance)
    {
        Vector3 terrainOrigin = terrain.transform.position;
        Vector3 terrainSize = terrain.terrainData.size;

        if (position.x < terrainOrigin.x ||
            position.x > terrainOrigin.x + terrainSize.x ||
            position.z < terrainOrigin.z ||
            position.z > terrainOrigin.z + terrainSize.z)
        {
            return false;
        }

        position.y =
            terrain.SampleHeight(position) +
            terrainOrigin.y;

        // Protect both players' base areas.
        if (!placementValidator.CanPlace(position))
            return false;

        // Prevent resources overlapping each other.
        foreach (ResourcePlacement existing in placements)
        {
            Vector3 difference =
                position - existing.Position;

            difference.y = 0f;

            float requiredDistance = Mathf.Max(
                minimumDistance,
                existing.MinimumDistance
            );

            if (difference.sqrMagnitude <
                requiredDistance * requiredDistance)
            {
                return false;
            }
        }

        placements.Add(new ResourcePlacement
        {
            Prefab = prefab,
            Position = position,
            Rotation = Quaternion.Euler(0f, rotationY, 0f),
            MinimumDistance = minimumDistance
        });

        return true;
    }

    private void DisableExistingChildren(Transform parent)
    {
        foreach (Transform child in parent)
        {
            child.gameObject.SetActive(false);
        }
    }
}
