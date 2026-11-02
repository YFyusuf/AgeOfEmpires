
using UnityEngine;
using UnityEngine.AI;

public class WorkerGathering : MonoBehaviour
{
    public float gatherDistance = 2.5f;
    public float gatherInterval = 1.5f;
    public int gatherAmount = 10;

    private NavMeshAgent agent;
    private ResourceNode targetResource;
    private float gatherTimer;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.stoppingDistance = gatherDistance;
    }

    public void GatherResource(ResourceNode resource)
    {
        if (resource == null) return;

        targetResource = resource;
        gatherTimer = 0f;

        agent.isStopped = false;
        agent.SetDestination(resource.transform.position);
    }

    public void MoveTo(Vector3 position)
    {
        targetResource = null;
        agent.isStopped = false;
        agent.SetDestination(position);
    }

    void Update()
    {
        if (targetResource == null) return;
        if (agent.pathPending) return;

        if (agent.remainingDistance > agent.stoppingDistance + 0.2f)
            return;

        agent.isStopped = true;
        gatherTimer += Time.deltaTime;

        if (gatherTimer >= gatherInterval)
        {
            gatherTimer = 0f;

            int collected = targetResource.Gather(gatherAmount);

            if (collected > 0 && ResourceManager.Instance != null)
            {
                ResourceManager.Instance.AddResource(
                    targetResource.resourceType,
                    collected
                );
            }

            if (targetResource == null || targetResource.amount <= 0)
            {
                targetResource = null;
                agent.isStopped = false;
            }
        }
    }
}
