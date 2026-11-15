
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class RTSUnitCommandController : MonoBehaviour
{
    [SerializeField] private Camera mainCamera;
    [SerializeField] private RTSBuildingController commandController;
    [SerializeField] private FormationManager formationManager;
    [SerializeField] private UnitCommandDispatcher commandDispatcher;

    private void Awake()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

        if (commandController == null)
            commandController = GetComponent<RTSBuildingController>();

        if (formationManager == null)
            formationManager = GetComponent<FormationManager>();

        if (commandDispatcher == null)
            commandDispatcher = GetComponent<UnitCommandDispatcher>();

        if (formationManager == null)
            Debug.LogError("FormationManager component is missing!");

        if (commandDispatcher == null)
            Debug.LogError("UnitCommandDispatcher component is missing!");
    }

    private void Update()
    {
        if (Mouse.current == null || mainCamera == null)
            return;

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

        if (resource != null || target != null)
        {
            ExecuteInteractionCommands(resource, target, hit.point);
            return;
        }

        ExecuteFormationMove(hit.point);
    }

    private void ExecuteInteractionCommands(
        ResourceNode resource,
        UnitHealth target,
        Vector3 destination)
    {
        if (commandDispatcher == null)
            return;

        foreach (UnitSelection unit in UnitSelection.SelectedUnits)
        {
            if (unit == null)
                continue;

            commandDispatcher.ExecuteInteraction(
                unit,
                resource,
                target,
                destination
            );
        }
    }

    private void ExecuteFormationMove(Vector3 center)
    {
        if (formationManager == null ||
            commandDispatcher == null)
            return;

        List<UnitSelection> selectedUnits =
            new List<UnitSelection>(
                UnitSelection.SelectedUnits
            );

        Dictionary<UnitSelection, Vector3> assignments =
            formationManager.CalculateFormation(
                selectedUnits,
                center
            );

        foreach (KeyValuePair<UnitSelection, Vector3> assignment
                 in assignments)
        {
            commandDispatcher.ExecuteMove(
                assignment.Key,
                assignment.Value
            );
        }
    }
}
