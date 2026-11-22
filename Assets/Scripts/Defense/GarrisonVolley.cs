using Fusion;
using UnityEngine;

// Host: the archers inside a tower shoot the nearest visible enemy element (unit or building) in range.
// Each archer uses its own RangedCombat (damage, cooldown, arrow), so towers stay consistent with archers.
[RequireComponent(typeof(ArcherTower))]
public sealed class GarrisonVolley : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float scanInterval = 0.5f;

    private ArcherTower tower;
    private NetworkObject networkObject;
    private float nextScan;

    private void Awake()
    {
        tower = GetComponent<ArcherTower>();
        networkObject = GetComponent<NetworkObject>();
    }

    private void Update()
    {
        if (networkObject == null || !networkObject.IsValid || !networkObject.HasStateAuthority) return;
        if (tower.Occupants.Count == 0 || Time.time < nextScan) return;
        nextScan = Time.time + scanInterval;

        RangedCombat bow = FirstBow();
        if (bow == null) return;
        // Archers sit a few metres up; keep a small margin so their own (3D) range check also passes.
        UnitHealth target = CombatTargeting.FindNearestEnemy(gameObject, transform.position, bow.Range - 1f);
        if (target == null) return;
        foreach (UnitHealth archer in tower.Occupants)
            if (archer != null) archer.GetComponent<RangedCombat>()?.Attack(target);
    }

    private RangedCombat FirstBow()
    {
        foreach (UnitHealth archer in tower.Occupants)
        {
            RangedCombat bow = archer != null ? archer.GetComponent<RangedCombat>() : null;
            if (bow != null) return bow;
        }
        return null;
    }
}
