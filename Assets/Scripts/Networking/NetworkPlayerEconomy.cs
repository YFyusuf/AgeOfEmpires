
using Fusion;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
public sealed class NetworkPlayerEconomy : NetworkBehaviour
{
    [Header("Initial Resources")]
    [SerializeField, Min(0)] private int initialWood;
    [SerializeField, Min(0)] private int initialStone;
    [SerializeField, Min(0)] private int initialGold;
    [SerializeField, Min(0)] private int initialFood;

    [Header("Population")]
    [SerializeField, Min(7)]
    private int initialPopulationCapacity = 10;

    private ResourceWallet wallet;
    private bool startingPopulationInitialized;
    [Networked] public int Wood { get; set; }
    [Networked] public int Stone { get; set; }
    [Networked] public int Gold { get; set; }
    [Networked] public int Food { get; set; }

    [Networked] public int Population { get; set; }
    [Networked] public int PopulationCapacity { get; set; }

    public static NetworkPlayerEconomy Find(NetworkRunner runner, PlayerRef owner)
    {
        foreach (NetworkPlayerEconomy economy in FindObjectsByType<NetworkPlayerEconomy>(FindObjectsSortMode.None))
            if (economy.Object != null && economy.Object.IsValid && economy.Runner == runner && economy.Owner == owner)
                return economy;
        return null;
    }

    public PlayerRef Owner => Object.InputAuthority;

    public override void Spawned()
    {
        if (!Object.HasStateAuthority)
            return;

        ResourceCost startingResources = new ResourceCost(
            initialWood,
            initialStone,
            initialGold,
            initialFood
        );

        wallet = new ResourceWallet(startingResources);

        SynchronizeResources();

        Population = 0;
        PopulationCapacity = Mathf.Max(
            7,
            initialPopulationCapacity
        );
    }

    public bool CanAfford(ResourceCost cost)
    {
        return HasServerAuthority() &&
               wallet.CanAfford(cost);
    }

    public bool TrySpendResources(ResourceCost cost)
    {
        if (!CanAfford(cost))
            return false;

        if (!wallet.TrySpend(cost))
            return false;

        SynchronizeResources();
        return true;
    }

    public bool TryAddResource(ResourceType type, int amount)
    {
        if (!HasServerAuthority() || amount < 0)
            return false;

        if (!wallet.TryAdd(type, amount))
            return false;

        SynchronizeResources();
        return true;
    }

    public bool InitializeStartingPopulation(int unitCount)
    {
        if (!HasServerAuthority())
            return false;

        if (startingPopulationInitialized)
            return false;

        if (unitCount < 0 || unitCount > PopulationCapacity)
        {
            Debug.LogError(
                "Invalid starting population count.",
                this
            );
            return false;
        }

        Population = unitCount;
        startingPopulationInitialized = true;

        Debug.Log(
            $"Starting population initialized: " +
            $"{Population}/{PopulationCapacity}"
        );

        return true;
    }

    public bool TryReservePopulation()
    {
        if (!HasServerAuthority() ||
            Population >= PopulationCapacity)
        {
            return false;
        }

        Population++;
        return true;
    }

    public void ReleasePopulation()
    {
        if (!HasServerAuthority())
            return;

        if (Population > 0)
            Population--;
    }

    public void IncreasePopulationCapacity(int amount)
    {
        if (!HasServerAuthority() || amount <= 0)
            return;

        if (PopulationCapacity > int.MaxValue - amount)
            return;

        PopulationCapacity += amount;
    }

    private bool HasServerAuthority()
    {
        return Object != null &&
               Object.IsValid &&
               Object.HasStateAuthority &&
               wallet != null;
    }

    private void SynchronizeResources()
    {
        Wood = wallet.Wood;
        Stone = wallet.Stone;
        Gold = wallet.Gold;
        Food = wallet.Food;
    }
}
