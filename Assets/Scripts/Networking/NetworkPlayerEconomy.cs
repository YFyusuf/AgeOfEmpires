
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

    private static readonly System.Collections.Generic.HashSet<NetworkPlayerEconomy> instances = new();
    public static event System.Action AvailabilityChanged;
    public event System.Action ResourcesChanged;
    public static NetworkPlayerEconomy Local
    {
        get
        {
            foreach (NetworkPlayerEconomy economy in instances)
                if (economy != null && economy.Object != null && economy.Object.IsValid && economy.Object.HasInputAuthority)
                    return economy;
            return null;
        }
    }
    private void NotifyResourcesChanged() => ResourcesChanged?.Invoke();
    private ResourceWallet wallet;
    private bool startingPopulationInitialized;
    public bool IsPopulationInitialized => startingPopulationInitialized;
    [Networked, OnChangedRender(nameof(NotifyResourcesChanged))] public int Wood { get; set; }
    [Networked, OnChangedRender(nameof(NotifyResourcesChanged))] public int Stone { get; set; }
    [Networked, OnChangedRender(nameof(NotifyResourcesChanged))] public int Gold { get; set; }
    [Networked, OnChangedRender(nameof(NotifyResourcesChanged))] public int Food { get; set; }

    [Networked] public int Population { get; set; }
    [Networked] public int PopulationCapacity { get; set; }

    public static NetworkPlayerEconomy Find(NetworkRunner runner, PlayerRef owner)
    {
        foreach (NetworkPlayerEconomy economy in instances)
            if (economy.Object != null && economy.Object.IsValid && economy.Runner == runner && economy.Owner == owner)
                return economy;
        return null;
    }

    public PlayerRef Owner => Object.InputAuthority;

    public override void Spawned()
    {
        instances.Add(this);
        AvailabilityChanged?.Invoke();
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

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        instances.Remove(this);
        AvailabilityChanged?.Invoke();
    }

    private void OnDestroy()
    {
        if (instances.Remove(this)) AvailabilityChanged?.Invoke();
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

    // Host: gives back a full multi-resource price (failed placement, destroyed construction site...).
    public bool RefundResources(ResourceCost cost)
    {
        if (!HasServerAuthority() || !cost.IsValid || !wallet.TryAdd(cost)) return false;
        SynchronizeResources();
        return true;
    }

    // Host: steady income (e.g. a Farm). Same path as gathering.
    public bool AddIncome(ResourceCost income) => RefundResources(income);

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

    public void DecreasePopulationCapacity(int amount)
    {
        if (!HasServerAuthority() || amount <= 0)
            return;

        PopulationCapacity = Mathf.Max(0, PopulationCapacity - amount);
    }

    // Explicit test-only entry points: wallet and network state always change together.
    public bool TryDemoResources(ResourceCost values, bool add)
    {
        if (!HasServerAuthority() || !DemoMode.CanMutate(Runner)) return false;
        if (!(add ? wallet.TryAdd(values) : wallet.TrySet(values))) return false;
        SynchronizeResources();
        return true;
    }

    public bool TryDemoCapacity(int capacity)
    {
        if (!HasServerAuthority() || !DemoMode.CanMutate(Runner) || !startingPopulationInitialized || capacity < Population || capacity < 0 || capacity > 10000) return false;
        PopulationCapacity = capacity;
        return true;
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
        NotifyResourcesChanged();
    }
}
