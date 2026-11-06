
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

        foreach (UnitSelection unit in UnitSelection.SelectedUnits)
        {
            if (unit == null)
                continue;

            UnitMovement movement =
                unit.GetComponent<UnitMovement>();

            ResourceGathering gathering =
                unit.GetComponent<ResourceGathering>();

            IUnitCommand command = null;

            if (resource != null && gathering != null)
            {
                command = new GatherCommand(
                    gathering,
                    resource
                );
            }
            else if (movement != null)
            {
                command = new MoveCommand(
                    movement,
                    hit.point
                );
            }

            command?.Execute();
        }
    }
}
