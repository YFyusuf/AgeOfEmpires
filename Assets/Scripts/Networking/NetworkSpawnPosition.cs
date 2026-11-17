using Fusion;
using UnityEngine;
using UnityEngine.AI;

public static class NetworkSpawnPosition
{
    public static bool IsFinite(Vector3 point) =>
        float.IsFinite(point.x) && float.IsFinite(point.y) && float.IsFinite(point.z);

    public static bool IsClear(Vector3 position, NetworkObject prefab)
    {
        NavMeshAgent agent = prefab.GetComponent<NavMeshAgent>();
        float radius = agent != null ? Mathf.Max(0.6f, agent.radius) : 0.75f;
        foreach (Collider collider in Physics.OverlapCapsule(position + Vector3.up * radius,
                     position + Vector3.up * 1.5f, radius, ~0, QueryTriggerInteraction.Ignore))
        {
            if (collider is TerrainCollider || collider.CompareTag("Ground")) continue;
            return false;
        }
        foreach (Building building in Object.FindObjectsByType<Building>(FindObjectsSortMode.None))
        {
            Bounds bounds = building.GetVisualBounds();
            bounds.Expand(radius * 2f);
            Vector3 point = position;
            point.y = bounds.center.y;
            if (bounds.Contains(point)) return false;
        }
        return true;
    }
}
