
using UnityEngine;
using Fusion;
using System.Collections.Generic;

public class UnitSelection : MonoBehaviour
{
    public static List<UnitSelection> SelectedUnits =
        new List<UnitSelection>();

    private static readonly HashSet<UnitSelection> activeUnits = new();
    public static IEnumerable<UnitSelection> ActiveUnits => activeUnits;
    public NetworkObject NetworkObject => networkObject;
    public static event System.Action SelectionChanged;
    [SerializeField] private UnitData unitData;
    public UnitData Data => unitData;
    public string DisplayName => unitData != null ? unitData.DisplayName : "Unit";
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
        activeUnits.Add(this);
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

        SelectionChanged?.Invoke();
    }

    public void Deselect()
    {
        IsSelected = false;
        bool removed = SelectedUnits.Remove(this);

        if (ringInstance != null)
            ringInstance.SetActive(false);
        if (removed) SelectionChanged?.Invoke();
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

    private void OnDisable()
    {
        activeUnits.Remove(this);
        if (IsSelected) Deselect();
    }

    private void OnDestroy()
    {
        activeUnits.Remove(this);
        if (SelectedUnits.Remove(this)) SelectionChanged?.Invoke();

        if (ResourceManager.Instance != null)
            ResourceManager.Instance.UnregisterUnit(this);
    }
}
