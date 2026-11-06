
using UnityEngine;

[RequireComponent(typeof(UnitMovement))]
public class BuildingConstruction : MonoBehaviour
{
    [Header("Construction Settings")]
    [SerializeField] private float buildDistance = 3.5f;

    private UnitMovement movement;
    private Building targetBuilding;
    private float buildTimer;
    private bool animationStarted;

    private void Awake()
    {
        movement = GetComponent<UnitMovement>();
    }

    public void Build(Building building)
    {
        if (building == null || building.isBuilt)
            return;

        if (!building.constructionStarted)
        {
            if (!building.StartConstruction())
            {
                Debug.Log("Not enough resources!");
                return;
            }
        }

        targetBuilding = building;
        buildTimer = 0f;
        animationStarted = false;

        Bounds bounds = building.GetVisualBounds();

        Vector3 direction = transform.position - bounds.center;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.01f)
            direction = Vector3.forward;

        direction.Normalize();

        float radius =
            Mathf.Abs(direction.x) * bounds.extents.x +
            Mathf.Abs(direction.z) * bounds.extents.z;

        float approachDistance = Mathf.Max(
            buildDistance,
            radius + movement.AgentRadius + 0.75f
        );

        Vector3 destination =
            bounds.center + direction * approachDistance;

        movement.MoveTo(destination, 0.2f);
    }

    private void Update()
    {
        if (targetBuilding == null)
            return;

        if (!movement.IsWithinStoppingDistance())
            return;

        movement.Stop();

        if (!animationStarted)
        {
            targetBuilding.BeginConstructionAnimation();
            animationStarted = true;
        }

        buildTimer += Time.deltaTime;

        if (buildTimer >= targetBuilding.buildTime)
        {
            targetBuilding.CompleteConstruction();
            targetBuilding = null;
            animationStarted = false;
        }
    }
}
