
using System;
using Fusion;
using UnityEngine;

public class BuildingSelection : MonoBehaviour
{
    public static BuildingSelection SelectedBuilding { get; private set; }

    public static event Action<BuildingSelection> OnSelectionChanged;

    private NetworkObject networkObject;

    public bool IsSelected => SelectedBuilding == this;

    public bool CanLocalPlayerControl
    {
        get
        {
            // Existing offline buildings remain selectable.
            if (networkObject == null)
                return !RTSFogOfWar.IsRunning;

            // Only the owning player can select a network building.
            return networkObject.IsValid &&
                   networkObject.HasInputAuthority;
        }
    }

    private void Awake()
    {
        networkObject = GetComponentInParent<NetworkObject>();
    }

    public void Select()
    {
        if (!CanLocalPlayerControl)
        {
            // Close any previously selected building's UI.
            if (SelectedBuilding != null)
                SelectedBuilding.Deselect();

            UnitSelection.ClearSelection();
            return;
        }

        if (SelectedBuilding == this)
            return;

        if (SelectedBuilding != null)
            SelectedBuilding.Deselect();

        UnitSelection.ClearSelection();

        SelectedBuilding = this;

        Debug.Log("Building selected: " + gameObject.name);

        OnSelectionChanged?.Invoke(this);
    }

    public void Deselect()
    {
        if (SelectedBuilding != this)
            return;

        SelectedBuilding = null;

        Debug.Log("Building deselected: " + gameObject.name);

        OnSelectionChanged?.Invoke(null);
    }

    private void OnDisable()
    {
        Deselect();
    }
}
