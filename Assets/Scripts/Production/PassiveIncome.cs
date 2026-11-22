using Fusion;
using UnityEngine;

// Farm: once built, adds a small amount of resources to its owner's wallet at a fixed interval (Host only).
[RequireComponent(typeof(Building))]
public sealed class PassiveIncome : NetworkBehaviour
{
    [SerializeField] private ResourceType resource = ResourceType.Food;
    [SerializeField, Min(1)] private int amount = 6;
    [SerializeField, Min(1f)] private float interval = 5f;

    private Building building;
    private UnitHealth health;
    private TickTimer next;

    public ResourceType Resource => resource;
    public float PerMinute => amount * 60f / interval;

    public override void Spawned()
    {
        building = GetComponent<Building>();
        health = GetComponent<UnitHealth>();
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || building == null || !building.isBuilt || (health != null && health.CurrentHealth <= 0)) return;
        if (!next.IsRunning) { next = TickTimer.CreateFromSeconds(Runner, interval); return; }
        if (!next.Expired(Runner)) return;
        next = TickTimer.CreateFromSeconds(Runner, interval);
        NetworkPlayerEconomy.Find(Runner, Object.InputAuthority)?.TryAddResource(resource, amount);
    }
}
