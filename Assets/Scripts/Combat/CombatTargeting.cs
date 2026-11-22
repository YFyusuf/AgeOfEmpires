using UnityEngine;

// Shared target rules for automatic and manual attacks.
public static class CombatTargeting
{
    // A sheltered unit cannot be hit directly: attacks go to the building that shelters it.
    public static UnitHealth Resolve(UnitHealth target) =>
        GarrisonRegistry.TryGetShelter(target, out UnitHealth shelter) ? shelter : target;

    // Nearest living, visible enemy element (unit OR building) within range of 'origin'.
    // Distances to buildings are measured to their footprint, so a big Stronghold counts as near when its wall is.
    public static UnitHealth FindNearestEnemy(GameObject attacker, Vector3 origin, float range,
        System.Func<UnitHealth, bool> canEngage = null)
    {
        UnitTeam myTeam = attacker.GetComponent<UnitTeam>();
        if (myTeam == null) return null;
        UnitHealth nearest = null;
        float nearestDistance = range;
        foreach (UnitHealth candidate in Object.FindObjectsByType<UnitHealth>(FindObjectsSortMode.None))
        {
            // Only a GameObject's primary health component counts (guards against stray duplicates).
            if (candidate == null || candidate.CurrentHealth <= 0 || candidate.gameObject == attacker ||
                candidate.GetComponent<UnitHealth>() != candidate || GarrisonRegistry.IsSheltered(candidate))
                continue;
            if (!myTeam.IsEnemy(candidate.GetComponent<UnitTeam>()) || !RTSFogOfWar.CanSee(attacker, candidate.gameObject) ||
                (canEngage != null && !canEngage(candidate)))
                continue;
            float distance = CombatGeometry.DistanceTo(origin, candidate);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = candidate;
            }
        }
        return nearest;
    }
}
