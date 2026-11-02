
using UnityEngine;
using UnityEngine.InputSystem;

public class RTSCommandController : MonoBehaviour
{
    public Camera mainCamera;

    void Start()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;
    }

    void Update()
    {
        if (Mouse.current == null || mainCamera == null)
            return;

        // LEFT CLICK: Select units
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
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

        // RIGHT CLICK: Give commands to all selected units
        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            if (UnitSelection.SelectedUnits.Count == 0)
                return;

            Ray ray = mainCamera.ScreenPointToRay(
                Mouse.current.position.ReadValue()
            );

            if (Physics.Raycast(ray, out RaycastHit hit, 500f))
            {
                ResourceNode resource =
                    hit.collider.GetComponentInParent<ResourceNode>();

                foreach (UnitSelection unit in UnitSelection.SelectedUnits)
                {
                    if (unit == null)
                        continue;

                    WorkerGathering gathering =
                        unit.GetComponent<WorkerGathering>();

                    if (gathering == null)
                        continue;

                    if (resource != null)
                        gathering.GatherResource(resource);
                    else
                        gathering.MoveTo(hit.point);
                }
            }
        }
    }
}
