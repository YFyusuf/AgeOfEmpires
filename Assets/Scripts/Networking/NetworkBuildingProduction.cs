
using System.Collections;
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
        public int optionIndex;
        public Vector3 position;

        public ProductionOrder(int index, Vector3 spawnPosition)
        {
            optionIndex = index;
            position = spawnPosition;
        }
    }

    [Header("Available Network Units")]
    [SerializeField]
    private List<ProductionOption> options = new();

    [Header("Spawn Validation")]
    [SerializeField, Min(1f)]
    private float maxSpawnDistance = 40f;

    private readonly Queue<ProductionOrder> productionQueue = new();
    private Coroutine productionCoroutine;

    public bool RequestProduction(UnitData unit, Vector3 position)
    {
        if (Object == null ||
            !Object.IsValid ||
            !Object.HasInputAuthority ||
            unit == null)
        {
            return false;
        }

        int index = FindOptionIndex(unit);

        if (index < 0)
            return false;

        if (Object.HasStateAuthority)
            return QueueProduction(index, position);

        RPC_RequestProduction(index, position);
        return true;
    }

    private int FindOptionIndex(UnitData unit)
    {
        for (int i = 0; i < options.Count; i++)
        {
            if (options[i].unitData == unit)
                return i;
        }

        return -1;
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_RequestProduction(
        int optionIndex,
        Vector3 position)
    {
        QueueProduction(optionIndex, position);
    }

    private bool QueueProduction(int index, Vector3 position)
    {
        if (!Object.HasStateAuthority ||
            index < 0 ||
            index >= options.Count)
        {
            return false;
        }

        ProductionOption option = options[index];

        if (option.unitData == null ||
            option.networkPrefab == null ||
            !IsUnitAllowed(option.unitData))
        {
            return false;
        }

        Vector3 difference = position - transform.position;
        difference.y = 0f;

        if (difference.magnitude > maxSpawnDistance)
        {
            Debug.LogWarning("Spawn location is too far.");
            return false;
        }

        if (!NavMesh.SamplePosition(
                position,
                out NavMeshHit hit,
                1.5f,
                NavMesh.AllAreas))
        {
            Debug.LogWarning("Invalid network spawn position.");
            return false;
        }

        NetworkPlayerEconomy economy = FindOwnerEconomy();

        if (economy == null)
        {
            Debug.LogWarning("Player economy not found.");
            return false;
        }

        ResourceCost cost = ResourceCost.FromSingle(
            option.unitData.costType,
            option.unitData.costAmount
        );

        if (!economy.TryReservePopulation())
        {
            Debug.LogWarning("Player population limit reached.");
            return false;
        }

        if (!economy.TrySpendResources(cost))
        {
            economy.ReleasePopulation();
            Debug.LogWarning("Player cannot afford production.");
            return false;
        }

        productionQueue.Enqueue(
            new ProductionOrder(index, hit.position)
        );

        if (productionCoroutine == null)
            productionCoroutine = StartCoroutine(ProcessQueue());

        Debug.Log(
            $"Network production queued: {option.unitData.unitName}"
        );

        return true;
    }

    private bool IsUnitAllowed(UnitData unit)
    {
        UnitProduction production = GetComponent<UnitProduction>();

        if (production == null)
            return false;

        foreach (UnitData available in production.AvailableUnits)
        {
            if (available == unit)
                return true;
        }

        return false;
    }

    private NetworkPlayerEconomy FindOwnerEconomy()
    {
        NetworkPlayerEconomy[] economies =
            FindObjectsByType<NetworkPlayerEconomy>(
                FindObjectsSortMode.None
            );

        foreach (NetworkPlayerEconomy economy in economies)
        {
            if (economy != null &&
                economy.Object != null &&
                economy.Object.IsValid &&
                economy.Owner == Object.InputAuthority)
            {
                return economy;
            }
        }

        return null;
    }

    private IEnumerator ProcessQueue()
    {
        while (productionQueue.Count > 0)
        {
            ProductionOrder order = productionQueue.Peek();
            ProductionOption option = options[order.optionIndex];

            yield return new WaitForSeconds(
                Mathf.Max(0f, option.unitData.productionTime)
            );

            NetworkObject spawned = Runner.Spawn(
                option.networkPrefab,
                order.position,
                transform.rotation,
                Object.InputAuthority
            );

            if (spawned == null)
            {
                NetworkPlayerEconomy economy = FindOwnerEconomy();

                if (economy != null)
                {
                    economy.ReleasePopulation();
                    economy.TryAddResource(
                        option.unitData.costType,
                        option.unitData.costAmount
                    );
                }

                Debug.LogError("Network unit spawn failed.");
            }
            else
            {
                Debug.Log(
                    $"Network unit produced: {option.unitData.unitName}"
                );
            }

            productionQueue.Dequeue();
        }

        productionCoroutine = null;
    }
}
