using System.Collections.Generic;
using Fusion;
using UnityEngine;

// A watchtower near the Stronghold that shelters up to 'capacity' archers.
// Responsibility: who is inside (replicated), letting archers in/out (Host) and hiding them (every peer).
// Health and shooting live in separate components (GarrisonHealthPool, GarrisonVolley) that read Occupants.
[RequireComponent(typeof(UnitHealth))]
public sealed class ArcherTower : NetworkBehaviour
{
    public const int MaxCapacity = 3;

    [SerializeField, Range(1, MaxCapacity)] private int capacity = MaxCapacity;
    [SerializeField, Min(0f)] private float rangeBonus = 4f;
    [Tooltip("Where sheltered archers sit (inside the upper floor).")]
    [SerializeField] private Transform seat;
    [Tooltip("Seconds an unused tower (nobody inside or on the way) is kept before it is removed.")]
    [SerializeField, Min(1f)] private float emptyGraceSeconds = 30f;

    [Networked, Capacity(MaxCapacity)] private NetworkArray<NetworkId> Members => default;

    private readonly List<UnitHealth> occupants = new();
    private readonly HashSet<NetworkUnitMovement> reserved = new(); // Host only: archers walking here
    private UnitHealth health;
    private float emptySince;
    private bool hadOccupants;

    public IReadOnlyList<UnitHealth> Occupants => occupants;
    public int Capacity => capacity;
    public int FreeSlots => capacity - occupants.Count - reserved.Count;
    public UnitHealth Health => health;
    public Vector3 Entrance => transform.position + transform.forward * 3.5f;

    private void Awake() => health = GetComponent<UnitHealth>();

    public override void Spawned()
    {
        emptySince = Time.time;
        SyncOccupants();
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        foreach (UnitHealth occupant in occupants)
        {
            Expose(occupant);
            // Host: anyone still inside (e.g. session shutdown) gets their NavMeshAgent back.
            NetworkUnitMovement archer = occupant != null ? occupant.GetComponent<NetworkUnitMovement>() : null;
            if (archer != null && runner.IsServer && archer.Object != null && archer.Object.IsValid)
            {
                archer.ManualOrderIssued -= Release;
                archer.GetComponent<RangedCombat>()?.SetRangeBonus(0f);
                archer.LeaveShelter(Entrance);
            }
        }
        occupants.Clear();
        reserved.Clear();
    }

    // ---------- Host API ----------
    public bool Reserve(NetworkUnitMovement archer)
    {
        if (!HasStateAuthority || archer == null || FreeSlots <= 0) return false;
        return reserved.Add(archer);
    }

    public void CancelReservation(NetworkUnitMovement archer) => reserved.Remove(archer);

    public bool TryAdmit(NetworkUnitMovement archer)
    {
        reserved.Remove(archer);
        if (!HasStateAuthority || archer == null || !archer.Object.IsValid || archer.IsSheltered) return false;
        int slot = -1;
        for (int i = 0; i < capacity; i++)
            if (!Members[i].IsValid) { slot = i; break; }
        if (slot < 0) return false;
        Members.Set(slot, archer.Object.Id);
        archer.EnterShelter(seat != null ? seat.position : transform.position + Vector3.up * 3f);
        archer.GetComponent<RangedCombat>()?.SetRangeBonus(rangeBonus);
        archer.ManualOrderIssued += Release; // a direct order from the owner brings the archer out
        hadOccupants = true;
        SyncOccupants();
        return true;
    }

    public void Release(NetworkUnitMovement archer)
    {
        if (!HasStateAuthority || archer == null) return;
        archer.ManualOrderIssued -= Release;
        for (int i = 0; i < capacity; i++)
            if (Members[i] == archer.Object.Id) Members.Set(i, default);
        archer.GetComponent<RangedCombat>()?.SetRangeBonus(0f);
        archer.LeaveShelter(Entrance);
        SyncOccupants();
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority) return;
        // Archers that died inside free their slot.
        for (int i = 0; i < capacity; i++)
            if (Members[i].IsValid && !Runner.TryFindObject(Members[i], out _)) Members.Set(i, default);
        reserved.RemoveWhere(archer => archer == null || archer.Object == null || !archer.Object.IsValid);
        SyncOccupants();

        if (occupants.Count > 0 || reserved.Count > 0) { emptySince = Time.time; return; }
        // Destroyed (every archer inside died) or never used: the tower disappears.
        if (hadOccupants || Time.time - emptySince > emptyGraceSeconds)
            Runner.Despawn(Object);
    }

    // ---------- Every peer ----------
    public override void Render() => SyncOccupants();

    private readonly List<UnitHealth> current = new();
    private void SyncOccupants()
    {
        if (Object == null || !Object.IsValid) return;
        current.Clear();
        for (int i = 0; i < capacity; i++)
            if (Members[i].IsValid && Runner.TryFindObject(Members[i], out NetworkObject member))
            {
                UnitHealth unit = member.GetComponent<UnitHealth>();
                if (unit != null && unit.CurrentHealth > 0) current.Add(unit);
            }
        foreach (UnitHealth old in occupants)
            if (old != null && !current.Contains(old)) Expose(old);
        foreach (UnitHealth unit in current)
            if (!occupants.Contains(unit)) Conceal(unit);
        occupants.Clear();
        occupants.AddRange(current);
    }

    private void Conceal(UnitHealth unit)
    {
        unit.GetComponent<FogEntity>()?.SetConcealed(true);
        GarrisonRegistry.Register(unit, health);
    }

    private void Expose(UnitHealth unit)
    {
        if (unit == null) return;
        unit.GetComponent<FogEntity>()?.SetConcealed(false);
        GarrisonRegistry.Unregister(unit, health);
    }
}
