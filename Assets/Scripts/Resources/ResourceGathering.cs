
using UnityEngine;

[RequireComponent(typeof(UnitMovement))]
public class ResourceGathering : MonoBehaviour
{
    [Header("Gathering Settings")]
    public float gatherDistance = 2.5f;
    public float gatherInterval = 1.5f;
    public int gatherAmount = 10;

    private UnitMovement movement;
    private ResourceNode targetResource;
    private float gatherTimer;

    private void Awake()
    {
        movement = GetComponent<UnitMovement>();
    }

    public void GatherResource(ResourceNode resource)
    {
        if (resource == null)
            return;

        targetResource = resource;
        gatherTimer = 0f;

        movement.MoveTo(
            resource.transform.position,
            gatherDistance
        );
    }

    public void MoveTo(Vector3 position)
    {
        targetResource = null;
        gatherTimer = 0f;

        movement.MoveTo(position);
    }

    private void Update()
    {
        if (targetResource != null)
            UpdateGathering();
    }

    private void UpdateGathering()
    {
        if (targetResource == null)
            return;

        if (!movement.IsWithinStoppingDistance())
            return;

        movement.Stop();

        gatherTimer += Time.deltaTime;

        if (gatherTimer < gatherInterval)
            return;

        gatherTimer = 0f;

        int collected =
            targetResource.Gather(gatherAmount);

        if (collected > 0 &&
            ResourceManager.Instance != null)
        {
            ResourceManager.Instance.AddResource(
                targetResource.resourceType,
                collected
            );
        }

        if (targetResource == null ||
            targetResource.amount <= 0)
        {
            targetResource = null;
        }
    }
}
