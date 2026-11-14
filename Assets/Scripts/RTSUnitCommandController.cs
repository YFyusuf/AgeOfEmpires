
using UnityEngine;
using UnityEngine.InputSystem;

public class RTSUnitCommandController : MonoBehaviour
{
    [SerializeField] private Camera mainCamera;
    [SerializeField] private RTSBuildingController commandController;

    private void Awake()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

        if (commandController == null)
            commandController = GetComponent<RTSBuildingController>();
    }

    private void Update()
    {
        if (Mouse.current == null || mainCamera == null)
            return;

        // Do not issue commands during building placement.
        if (commandController != null &&
            commandController.IsBuildModeActive)
            return;

        if (!Mouse.current.rightButton.wasPressedThisFrame)
            return;

        if (UnitSelection.SelectedUnits.Count == 0)
            return;

        Ray ray = mainCamera.ScreenPointToRay(
            Mouse.current.position.ReadValue()
        );

        if (!Physics.Raycast(ray, out RaycastHit hit, 500f))
            return;

        ResourceNode resource =
            hit.collider.GetComponentInParent<ResourceNode>();

        UnitHealth target =
            hit.collider.GetComponentInParent<UnitHealth>();

        foreach (UnitSelection unit in UnitSelection.SelectedUnits)
        {
            if (unit == null)
                continue;

            UnitMovement movement =
                unit.GetComponent<UnitMovement>();

            ResourceGathering gathering =
                unit.GetComponent<ResourceGathering>();

            UnitCombat combat =
                unit.GetComponent<UnitCombat>();

            UnitTeam myTeam =
                unit.GetComponent<UnitTeam>();

            IUnitCommand command = null;

            // 1. Attack an enemy.
            if (target != null &&
                combat != null &&
                myTeam != null &&
                myTeam.IsEnemy(target.GetComponent<UnitTeam>()))
            {
                command = new AttackCommand(
                    movement,
                    combat,
                    target
                );
            }
            // 2. Gather resources.
            else if (resource != null && gathering != null)
            {
                command = new GatherCommand(
                    gathering,
                    resource
                );
            }
            // 3. Move to destination.
            // 3. Move to destination.
else if (movement != null)
{
    AttackTarget attackTarget =
        unit.GetComponent<AttackTarget>();

    if (attackTarget != null)
        attackTarget.CancelAttack();

    command = new MoveCommand(
        movement,
        hit.point
    );
}

            command?.Execute();
        }
    }
}
