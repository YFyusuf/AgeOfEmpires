
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class UnitProduction : MonoBehaviour
{
    [Header("Production Settings")]
    [SerializeField] private List<UnitData> availableUnits = new();
    [SerializeField] private SpawnPositionProvider spawnPositionProvider;

    private NetworkBuildingProduction networkProduction;

    private struct ProductionOrder
    {
        public UnitData Unit;
        public Vector3 SpawnPosition;

        public ProductionOrder(UnitData unit, Vector3 spawnPosition)
        {
            Unit = unit;
            SpawnPosition = spawnPosition;
        }
    }

    private readonly Queue<ProductionOrder> productionQueue = new();
    private Coroutine productionCoroutine;

    public IReadOnlyList<UnitData> AvailableUnits => availableUnits;
    public int QueueCount => productionQueue.Count;

    private void Awake()
    {
        if (spawnPositionProvider == null)
            spawnPositionProvider = GetComponent<SpawnPositionProvider>();

        networkProduction = GetComponent<NetworkBuildingProduction>();
    }

    public bool TryQueueUnit(UnitData unit)
    {
        if (spawnPositionProvider == null)
            return false;

        if (!spawnPositionProvider.TryGetSpawnPosition(
                out Vector3 position))
        {
            Debug.LogWarning("No valid spawn position found.");
            return false;
        }

        return TryQueueUnit(unit, position);
    }

    public bool TryQueueUnit(UnitData unit, Vector3 selectedPosition)
    {
        if (unit == null || unit.unitPrefab == null)
            return false;

        if (!availableUnits.Contains(unit))
            return false;

        // NETWORK PRODUCTION
        // Network buildings send production requests to the Host.
        if (networkProduction != null && networkProduction.Object != null && networkProduction.Object.IsValid)
        {
            return networkProduction.RequestProduction(
                unit,
                selectedPosition
            );
        }

        // OFFLINE PRODUCTION
        // Preserve the existing single-player system.
        ResourceManager resources = ResourceManager.Instance;

        if (resources == null)
            return false;

        if (!resources.CanCreateUnit())
        {
            string message =
                "Population limit reached! Build a House.";

            Debug.LogWarning(message);

            if (ProductionWarningUI.Instance != null)
                ProductionWarningUI.Instance.ShowWarning(message);

            return false;
        }

        if (!NavMesh.SamplePosition(
                selectedPosition,
                out NavMeshHit hit,
                1.5f,
                NavMesh.AllAreas))
        {
            Debug.LogWarning(
                "Invalid spawn location: No NavMesh."
            );
            return false;
        }

        if (!resources.SpendResource(
                unit.costType,
                unit.costAmount))
        {
            Debug.LogWarning("Not enough resources!");
            ProductionWarningUI.Instance?.ShowWarning("Not enough resources!");
            return false;
        }

        productionQueue.Enqueue(
            new ProductionOrder(unit, hit.position)
        );

        Debug.Log(
            unit.unitName + " queued at " + hit.position
        );

        if (productionCoroutine == null)
            productionCoroutine = StartCoroutine(ProcessQueue());

        return true;
    }

    private IEnumerator ProcessQueue()
    {
        while (productionQueue.Count > 0)
        {
            ProductionOrder order = productionQueue.Peek();

            yield return new WaitForSeconds(
                order.Unit.productionTime
            );

            ResourceManager resources = ResourceManager.Instance;

            if (resources == null)
                break;

            while (!resources.CanCreateUnit())
                yield return null;

            if (resources.TryCreateUnit(
                    order.Unit.unitPrefab,
                    order.SpawnPosition,
                    transform.rotation))
            {
                productionQueue.Dequeue();

                Debug.Log(
                    order.Unit.unitName +
                    " produced at " +
                    order.SpawnPosition
                );
            }
            else
            {
                Debug.LogWarning("Unit production failed.");
                break;
            }
        }

        productionCoroutine = null;
    }
}
