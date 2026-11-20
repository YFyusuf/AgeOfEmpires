
using UnityEngine;
using Fusion;

[RequireComponent(typeof(UnitMovement))]
public class BuildingConstruction : MonoBehaviour
{
    [Header("Construction Settings")]
    [SerializeField] private float buildDistance = 3.5f;

    private UnitMovement movement;
    private Building targetBuilding;
    private Bounds constructionBounds;
    private float buildTimer;
    private bool animationStarted;

    public bool IsConstructing => targetBuilding != null;

    private void Awake()
    {
        movement = GetComponent<UnitMovement>();
    }

    public void CancelConstruction()
    {
        targetBuilding = null;
        buildTimer = 0f;
        animationStarted = false;
    }

    public void Build(Building building)
    {
        NetworkObject unit = GetComponent<NetworkObject>();
        NetworkObject target = building != null ? building.GetComponent<NetworkObject>() : null;
        if (unit != null && unit.IsValid && (!unit.HasStateAuthority || target == null ||
            !target.IsValid || target.InputAuthority != unit.InputAuthority)) return;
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

        GetComponent<ResourceGathering>()?.CancelGathering();
        GetComponent<AttackTarget>()?.CancelAttack();
        targetBuilding = building;
        buildTimer = 0f;
        animationStarted = false;

        Bounds bounds = building.GetVisualBounds();
        constructionBounds = bounds;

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
        NetworkObject unit = GetComponent<NetworkObject>();
        if (unit != null && unit.IsValid && !unit.HasStateAuthority) return;
        if (targetBuilding == null)
            return;

        if (!movement.IsWithinStoppingDistance())
            return;

        Bounds bounds = constructionBounds;
        Vector3 closest = bounds.ClosestPoint(transform.position);
        Vector3 distance = transform.position - closest;
        distance.y = 0f;
        if (distance.sqrMagnitude > (buildDistance + movement.AgentRadius + 1f) *
            (buildDistance + movement.AgentRadius + 1f)) return;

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
