using UnityEngine;

// Attack distance rules shared by melee, ranged and pursuit code.
// Units are measured centre-to-centre (unchanged behaviour); buildings are measured to their
// footprint so attackers stop at the wall instead of walking into the building's centre.
public static class CombatGeometry
{
    public static float DistanceTo(Vector3 from, UnitHealth target)
    {
        if (target == null) return float.PositiveInfinity;
        if (!target.IsStructure) return Vector3.Distance(from, target.transform.position);
        Vector3 closest = ClosestFootprintPoint(from, target);
        Vector3 delta = closest - from;
        delta.y = 0f;
        return delta.magnitude;
    }

    // Point an attacker should walk towards: the target itself, or the nearest edge of a building.
    public static Vector3 ApproachPoint(Vector3 from, UnitHealth target) =>
        target.IsStructure ? ClosestFootprintPoint(from, target) : target.transform.position;

    private static Vector3 ClosestFootprintPoint(Vector3 from, UnitHealth target)
    {
        Bounds footprint = Footprint(target);
        Vector3 point = footprint.ClosestPoint(new Vector3(from.x, footprint.center.y, from.z));
        point.y = from.y;
        return point;
    }

    // Solid colliders when present (AABB, works for any collider type); otherwise the building visuals.
    private static Bounds Footprint(UnitHealth target)
    {
        bool found = false;
        Bounds bounds = new Bounds(target.transform.position, Vector3.zero);
        foreach (Collider collider in target.GetComponentsInChildren<Collider>())
        {
            if (collider == null || !collider.enabled || collider.isTrigger) continue;
            if (!found) { bounds = collider.bounds; found = true; }
            else bounds.Encapsulate(collider.bounds);
        }
        if (found) return bounds;
        Building building = target.GetComponent<Building>();
        if (building != null) return building.GetVisualBounds();
        return new Bounds(target.transform.position, Vector3.one * 6f);
    }
}
