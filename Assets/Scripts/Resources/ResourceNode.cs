using Fusion;
using UnityEngine;
using UnityEngine.AI;

public enum ResourceType { Wood, Stone, Gold, Food }

public class ResourceNode : MonoBehaviour
{
    public ResourceType resourceType;
    public int amount = 500;
    private Collider[] interactionColliders;
    private NetworkObject networkObject;
    private void Awake()
    {
        interactionColliders = GetComponentsInChildren<Collider>();
        networkObject = GetComponent<NetworkObject>();
    }
    public bool CanGather => amount > 0 && isActiveAndEnabled &&
        (networkObject == null || (networkObject.IsValid && networkObject.HasStateAuthority));

    public int Gather(int requestedAmount)
    {
        if (!CanGather || requestedAmount <= 0) return 0;
        int collected = Mathf.Min(requestedAmount, amount);
        amount -= collected;
        if (amount == 0)
        {
            if (networkObject != null) networkObject.Runner.Despawn(networkObject);
            else Destroy(gameObject);
        }
        return collected;
    }

    // Credit and depletion run consecutively on the Host, before any other Worker can harvest.
    public int Harvest(NetworkPlayerEconomy economy, int requestedAmount)
    {
        if (!CanGather || economy == null || networkObject == null || economy.Runner != networkObject.Runner) return 0;
        int collected = Mathf.Min(Mathf.Max(0, requestedAmount), amount);
        if (collected == 0 || !economy.TryAddResource(resourceType, collected)) return 0;
        return Gather(collected);
    }

    public float SurfaceDistance(Vector3 position)
    {
        float nearest = float.PositiveInfinity;
        foreach (Collider collider in interactionColliders)
        {
            if (collider == null || !collider.enabled || collider.isTrigger) continue;
            Vector3 point = position;
            point.y = Mathf.Clamp(point.y, collider.bounds.min.y, collider.bounds.max.y);
            Vector3 delta = collider.ClosestPoint(point) - point;
            delta.y = 0f;
            nearest = Mathf.Min(nearest, delta.magnitude);
        }
        return nearest;
    }

    public bool TryGetApproachPosition(NavMeshAgent agent, float gatherDistance, out Vector3 position)
    {
        position = default;
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        bool hasBounds = false;
        foreach (Collider collider in interactionColliders)
        {
            if (collider == null || !collider.enabled || collider.isTrigger) continue;
            if (!hasBounds) { bounds = collider.bounds; hasBounds = true; }
            else bounds.Encapsulate(collider.bounds);
        }
        if (!hasBounds) return false;
        float bestLength = float.PositiveInfinity;
        float startAngle = Mathf.Atan2(agent.transform.position.z - bounds.center.z, agent.transform.position.x - bounds.center.x);
        for (int i = 0; i < 24; i++)
        {
            float angle = startAngle + i * Mathf.PI * 2f / 24f;
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            float radius = Mathf.Min(
                Mathf.Abs(direction.x) > 0.001f ? bounds.extents.x / Mathf.Abs(direction.x) : float.PositiveInfinity,
                Mathf.Abs(direction.z) > 0.001f ? bounds.extents.z / Mathf.Abs(direction.z) : float.PositiveInfinity);
            Vector3 candidate = bounds.center + direction * (radius + agent.radius + 0.35f);
            Terrain terrain = Terrain.activeTerrain;
            candidate.y = terrain != null ? terrain.SampleHeight(candidate) + terrain.transform.position.y : agent.transform.position.y;
            NavMeshQueryFilter filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1f, filter) ||
                SurfaceDistance(hit.position) > gatherDistance || SurfaceDistance(hit.position) < agent.radius) continue;
            NavMeshPath path = new NavMeshPath();
            if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) continue;
            float length = 0f;
            Vector3 previous = agent.transform.position;
            foreach (Vector3 corner in path.corners) { length += Vector3.Distance(previous, corner); previous = corner; }
            if (length >= bestLength) continue;
            bestLength = length;
            position = hit.position;
        }
        return !float.IsPositiveInfinity(bestLength);
    }
}
