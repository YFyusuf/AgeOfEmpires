
using UnityEngine;
using UnityEngine.InputSystem;

public class RTSSelectionController : MonoBehaviour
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

        // Do not select units while placing buildings.
        if (commandController != null &&
            commandController.IsBuildModeActive)
            return;

        if (!Mouse.current.leftButton.wasPressedThisFrame)
            return;

        Ray ray = mainCamera.ScreenPointToRay(
            Mouse.current.position.ReadValue()
        );

        bool shiftPressed =
            Keyboard.current != null &&
            (Keyboard.current.leftShiftKey.isPressed ||
             Keyboard.current.rightShiftKey.isPressed);

        if (Physics.Raycast(ray, out RaycastHit hit, 500f))
        {
            UnitSelection unit =
                hit.collider.GetComponentInParent<UnitSelection>();

            if (unit != null)
            {
                unit.Select(shiftPressed);
            }
            else if (!shiftPressed)
            {
                UnitSelection.ClearSelection();
            }
        }
        else if (!shiftPressed)
        {
            UnitSelection.ClearSelection();
        }
    }
}
