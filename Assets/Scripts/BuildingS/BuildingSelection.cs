
using System;
using UnityEngine;

public class BuildingSelection : MonoBehaviour
{
    public static BuildingSelection SelectedBuilding { get; private set; }

    public static event Action<BuildingSelection> OnSelectionChanged;

    public bool IsSelected => SelectedBuilding == this;

    public void Select()
    {
        if (SelectedBuilding == this)
            return;

        // Onceki binanin secimini kaldir.
        if (SelectedBuilding != null)
        {
            BuildingSelection previous = SelectedBuilding;
            SelectedBuilding = null;

            Debug.Log("Building deselected: " + previous.gameObject.name);
        }

        // Secili birimleri temizle.
        UnitSelection.ClearSelection();

        SelectedBuilding = this;

        Debug.Log("Building selected: " + gameObject.name);

        // Yeni secimi dinleyen sistemlere bildir.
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
