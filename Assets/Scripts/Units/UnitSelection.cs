
using UnityEngine;
using Fusion;
using System.Collections.Generic;

public class UnitSelection : MonoBehaviour
{
    public static List<UnitSelection> SelectedUnits =
        new List<UnitSelection>();

    public GameObject ringPrefab;

    private GameObject ringInstance;
    private NetworkObject networkObject;

    public bool IsSelected { get; private set; }

    public bool CanLocalPlayerControl
    {
        get
        {
            // Offline birimler mevcut sistemle çalışır.
            if (networkObject == null)
                return true;

            // Network birimlerini yalnızca sahipleri seçebilir.
            return networkObject.IsValid &&
                   networkObject.HasInputAuthority;
        }
    }

    private void Awake()
    {
        networkObject = GetComponent<NetworkObject>();
    }

    private void OnEnable()
    {
        if (ResourceManager.Instance != null)
            ResourceManager.Instance.RegisterUnit(this);
    }

    private void Start()
    {
        if (ringPrefab != null)
        {
            ringInstance = Instantiate(ringPrefab, transform);

            ringInstance.transform.localPosition =
                new Vector3(0f, 0.05f, 0f);

            ringInstance.transform.localRotation =
                Quaternion.identity;

            ringInstance.SetActive(false);
        }
    }

    public void Select(bool additive = false)
    {
        // Rakip oyuncunun network birimi seçilemez.
        if (!CanLocalPlayerControl)
            return;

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

    private void OnDestroy()
    {
        SelectedUnits.Remove(this);

        if (ResourceManager.Instance != null)
            ResourceManager.Instance.UnregisterUnit(this);
    }
}
