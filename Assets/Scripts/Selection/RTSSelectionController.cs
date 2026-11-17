
using UnityEngine;
using Fusion;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class RTSSelectionController : MonoBehaviour
{
    [SerializeField] private Camera mainCamera;
    [SerializeField] private RTSBuildingController commandController;
    [SerializeField] private RTSSelectionBox selectionBox;

    [Header("Player Settings")]
    [SerializeField] private int playerTeamId = 1;

    private bool pointerStartedOnUI;

    private void Awake()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

        if (commandController == null)
            commandController = GetComponent<RTSBuildingController>();

        if (selectionBox == null)
            selectionBox = FindFirstObjectByType<RTSSelectionBox>();
    }

    private void Update()
    {
        if (Mouse.current == null || mainCamera == null)
            return;

        SpawnLocationSelectionController spawnController =
            SpawnLocationSelectionController.Instance;

        if (spawnController != null &&
            spawnController.IsSelectingLocation)
            return;

        if (commandController != null &&
            commandController.IsBuildModeActive)
            return;

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            pointerStartedOnUI =
                EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject();
        }

        if (!Mouse.current.leftButton.wasReleasedThisFrame)
            return;

        if (pointerStartedOnUI)
        {
            pointerStartedOnUI = false;
            return;
        }

        // Sürükleme yapıldıysa tekli seçim çalışmasın.
        if (selectionBox != null &&
            selectionBox.DidDragThisFrame)
            return;

        Ray ray = mainCamera.ScreenPointToRay(
            Mouse.current.position.ReadValue()
        );

        bool shiftPressed =
            Keyboard.current != null &&
            (Keyboard.current.leftShiftKey.isPressed ||
             Keyboard.current.rightShiftKey.isPressed);

        if (!Physics.Raycast(ray, out RaycastHit hit, 500f))
        {
            ClearSelection(shiftPressed);
            return;
        }

        UnitSelection unit =
            hit.collider.GetComponentInParent<UnitSelection>();

        if (unit != null)
        {
            UnitTeam team = unit.GetComponent<UnitTeam>();

            bool canSelect =
                unit.GetComponent<NetworkObject>() != null ? unit.CanLocalPlayerControl :
                team == null || team.TeamId == playerTeamId;

            if (canSelect)
            {
                BuildingSelection.SelectedBuilding?.Deselect();
                unit.Select(shiftPressed);
            }
            else
            {
                ClearSelection(shiftPressed);
            }

            return;
        }

        BuildingSelection building =
            hit.collider.GetComponentInParent<BuildingSelection>();

        if (building != null)
        {
            building.Select();
            return;
        }

        ClearSelection(shiftPressed);
    }

    private void ClearSelection(bool shiftPressed)
    {
        if (shiftPressed)
            return;

        UnitSelection.ClearSelection();
        BuildingSelection.SelectedBuilding?.Deselect();
    }
}
