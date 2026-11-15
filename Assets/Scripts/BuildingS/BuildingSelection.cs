
using UnityEngine;

public class BuildingSelection : MonoBehaviour
{
    public static BuildingSelection SelectedBuilding { get; private set; }

    public bool IsSelected => SelectedBuilding == this;

    public void Select()
    {
        if (SelectedBuilding == this)
            return;

        if (SelectedBuilding != null)
            SelectedBuilding.Deselect();

        UnitSelection.ClearSelection();

        SelectedBuilding = this;

        Debug.Log("Building selected: " + gameObject.name);
    }

    public void Deselect()
    {
        if (SelectedBuilding != this)
            return;

        SelectedBuilding = null;

        Debug.Log("Building deselected: " + gameObject.name);
    }

    private void OnDisable()
    {
        Deselect();
    }
}
