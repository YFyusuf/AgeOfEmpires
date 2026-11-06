
using UnityEngine;
using System.Collections.Generic;

public class UnitSelection : MonoBehaviour
{
    public static List<UnitSelection> SelectedUnits = new List<UnitSelection>();

    public GameObject ringPrefab;

    private GameObject ringInstance;

    public bool IsSelected { get; private set; }

    void OnEnable()
    {
        if (ResourceManager.Instance != null)
            ResourceManager.Instance.RegisterUnit(this);
    }

    void Start()
    {
        if (ringPrefab != null)
        {
            ringInstance = Instantiate(ringPrefab, transform);
            ringInstance.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            ringInstance.transform.localRotation = Quaternion.identity;
            ringInstance.SetActive(false);
        }
    }

    public void Select(bool additive = false)
    {
        if (!additive)
            ClearSelection();

        if (IsSelected)
            return;

        SelectedUnits.Add(this);
        IsSelected = true;

        if (ringInstance != null)
            ringInstance.SetActive(true);

        Debug.Log("Selected: " + gameObject.name);
    }

    public void Deselect()
    {
        IsSelected = false;
        SelectedUnits.Remove(this);

        if (ringInstance != null)
            ringInstance.SetActive(false);
    }

    public static void ClearSelection()
    {
        foreach (UnitSelection unit in SelectedUnits.ToArray())
        {
            if (unit != null)
                unit.Deselect();
        }

        SelectedUnits.Clear();
    }

    void OnDestroy()
    {
        SelectedUnits.Remove(this);
        if (ResourceManager.Instance != null)
            ResourceManager.Instance.UnregisterUnit(this);
    }
}
