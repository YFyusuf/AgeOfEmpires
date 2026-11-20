
using UnityEngine;
using UnityEngine.EventSystems;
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
        if (RTSDemoPanel.IsEditingText) return;
        if (Mouse.current == null || mainCamera == null)
            return;

        if (commandController != null &&
            commandController.IsBuildModeActive)
            return;

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        if (!Mouse.current.rightButton.wasPressedThisFrame)
            return;

        // Only locally controlled units can receive commands.
        List<UnitSelection> controllableUnits =
            GetControllableUnits();

        if (controllableUnits.Count == 0)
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

        bool hiddenHit = !RTSFogOfWar.LocallyVisible(hit.collider.gameObject);
        if (hiddenHit)
        {
            resource = null; target = null;
            TerrainCollider terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain.GetComponent<TerrainCollider>() : null;
            if (terrain == null || !terrain.Raycast(ray, out hit, 1000f)) return;
        }
        // Own buildings now have health too: right-clicking one is a move, never an attack order.
        if (target != null && target.IsStructure)
        {
            Fusion.NetworkObject owner = target.GetComponent<Fusion.NetworkObject>();
            if (owner == null || (owner.IsValid && owner.HasInputAuthority)) target = null;
        }
        if (resource != null || target != null)
        {
            ExecuteInteractionCommands(
                controllableUnits,
                resource,
                target,
                hit.point
            );
            return;
        }

        ExecuteFormationMove(controllableUnits, hit.point);
    }

    private List<UnitSelection> GetControllableUnits()
    {
        List<UnitSelection> result = new List<UnitSelection>();

        foreach (UnitSelection unit in UnitSelection.SelectedUnits)
        {
            if (unit == null || !unit.CanLocalPlayerControl)
                continue;

            result.Add(unit);
        }

        return result;
    }

    private void ExecuteInteractionCommands(
        List<UnitSelection> units,
        ResourceNode resource,
        UnitHealth target,
        Vector3 destination)
    {
        if (commandDispatcher == null)
            return;

        foreach (UnitSelection unit in units)
        {
            commandDispatcher.ExecuteInteraction(
                unit,
                resource,
                target,
                destination
            );
        }
    }

    private void ExecuteFormationMove(
        List<UnitSelection> units,
        Vector3 center)
    {
        if (formationManager == null ||
            commandDispatcher == null)
            return;

        Dictionary<UnitSelection, Vector3> assignments =
            formationManager.CalculateFormation(units, center);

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
