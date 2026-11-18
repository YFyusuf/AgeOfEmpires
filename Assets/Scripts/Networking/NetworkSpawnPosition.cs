using Fusion;
using UnityEngine;
using UnityEngine.AI;

public static class NetworkSpawnPosition
{
    public static bool IsFinite(Vector3 point) =>
        float.IsFinite(point.x) && float.IsFinite(point.y) && float.IsFinite(point.z);

    public static bool TryFindNearBase(NetworkObject prefab, Vector3 desired, Vector3 basePosition,
        Terrain terrain, System.Collections.Generic.IReadOnlyList<Vector3> occupied, out Vector3 position,
        System.Func<Vector3, bool> extraValidation = null)
    {
        for (int attempt = 0; attempt < 129; attempt++)
        {
            float angle = attempt * 2.399963f;
            float radius = attempt == 0 ? 0f : 1.5f * Mathf.Sqrt(attempt);
            Vector3 candidate = desired + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            candidate.y = terrain.SampleHeight(candidate) + terrain.transform.position.y;
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1f, NavMesh.AllAreas)) continue;
            Vector3 delta = hit.position - basePosition; delta.y = 0;
            if (delta.sqrMagnitude > 35f * 35f) continue;
            bool separated = true;
            foreach (Vector3 used in occupied)
                if ((used - hit.position).sqrMagnitude < 2.5f * 2.5f) { separated = false; break; }
            if (!separated || !IsClear(hit.position, prefab) || extraValidation != null && !extraValidation(hit.position)) continue;
            position = hit.position;
            return true;
        }
        position = default;
        Debug.LogWarning($"No distinct walkable spawn near {basePosition}; requested={desired}, prefab={prefab.name}.");
        return false;
    }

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
