
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class UnitMovement : MonoBehaviour
{
    private NavMeshAgent agent;

    public bool IsMoving =>
        agent != null &&
        agent.isOnNavMesh &&
        !agent.isStopped &&
        agent.velocity.sqrMagnitude > 0.01f;

    public bool HasReachedDestination =>
        agent != null &&
        agent.isOnNavMesh &&
        !agent.pathPending &&
        !agent.hasPath &&
        agent.velocity.sqrMagnitude < 0.01f;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    public void MoveTo(Vector3 destination, float stoppingDistance = 0.2f)
    {
        if (!agent.isOnNavMesh)
            return;

        agent.stoppingDistance = stoppingDistance;
        agent.isStopped = false;
        agent.SetDestination(destination);
    }

    public void Stop()
    {
        if (agent.isOnNavMesh)
            agent.isStopped = true;
    }

    public bool IsWithinStoppingDistance(float tolerance = 0.2f)
    {
        if (!agent.isOnNavMesh || agent.pathPending)
            return false;

        return agent.remainingDistance <=
               agent.stoppingDistance + tolerance;
    }

    public float AgentRadius => agent.radius;
}
