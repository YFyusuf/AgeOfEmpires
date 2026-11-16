
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class ResourceManager : MonoBehaviour
{
    // Existing systems use this reference.
    public static ResourceManager Instance;

    [Header("Initial Player Resources")]
    [FormerlySerializedAs("wood")]
    [SerializeField, Min(0)] private int initialWood;

    [FormerlySerializedAs("stone")]
    [SerializeField, Min(0)] private int initialStone;

    [FormerlySerializedAs("gold")]
    [SerializeField, Min(0)] private int initialGold;

    [FormerlySerializedAs("food")]
    [SerializeField, Min(0)] private int initialFood;

    private ResourceWallet wallet;

    // Read-only compatibility properties.
    public int wood => wallet?.Wood ?? initialWood;
    public int stone => wallet?.Stone ?? initialStone;
    public int gold => wallet?.Gold ?? initialGold;
    public int food => wallet?.Food ?? initialFood;

    public event Action OnResourcesChanged;

    [Header("Population")]
    public int startingPopulationCapacity = 5;
    public int populationPerHouse = 5;
    public int populationCapacity;

    private readonly HashSet<UnitSelection> populationUnits = new();

    public int population => populationUnits.Count;

    private GUIStyle populationStyle;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        ResourceCost startingResources = new ResourceCost(
            Mathf.Max(0, initialWood),
            Mathf.Max(0, initialStone),
            Mathf.Max(0, initialGold),
            Mathf.Max(0, initialFood)
        );

        wallet = new ResourceWallet(startingResources);

        wallet.OnResourcesChanged += HandleResourcesChanged;
    }

    private void Start()
    {
        populationCapacity = startingPopulationCapacity;

        foreach (UnitSelection unit in
                 FindObjectsByType<UnitSelection>(
                     FindObjectsSortMode.None))
        {
            RegisterUnit(unit);
        }
    }

    private void OnDestroy()
    {
        if (wallet != null)
            wallet.OnResourcesChanged -= HandleResourcesChanged;

        if (Instance == this)
            Instance = null;
    }

    private void HandleResourcesChanged()
    {
        OnResourcesChanged?.Invoke();
    }

    // -----------------------------
    // RESOURCE OPERATIONS
    // -----------------------------

    public bool CanAfford(ResourceCost cost)
    {
        return wallet != null && wallet.CanAfford(cost);
    }

    public bool TrySpendResources(ResourceCost cost)
    {
        return wallet != null && wallet.TrySpend(cost);
    }

    public bool SpendResource(ResourceType type, int amount)
    {
        if (amount < 0)
            return false;

        switch (type)
        {
            case ResourceType.Wood:
            case ResourceType.Stone:
            case ResourceType.Gold:
            case ResourceType.Food:
                return TrySpendResources(
                    ResourceCost.FromSingle(type, amount)
                );

            default:
                return false;
        }
    }

    public void AddResource(ResourceType type, int amount)
    {
        if (wallet == null || !wallet.TryAdd(type, amount))
        {
            Debug.LogWarning(
                "Invalid resource addition.",
                this
            );
            return;
        }

        Debug.Log(
            $"Resources | Wood: {wood} | Stone: {stone} | " +
            $"Gold: {gold} | Food: {food}"
        );
    }

    // -----------------------------
    // POPULATION
    // -----------------------------

    public void RegisterUnit(UnitSelection unit)
    {
        if (unit != null)
            populationUnits.Add(unit);
    }

    public void UnregisterUnit(UnitSelection unit)
    {
        if (unit != null)
            populationUnits.Remove(unit);
    }

    public bool CanCreateUnit()
    {
        return population < populationCapacity;
    }

    public bool TryCreateUnit(
        GameObject unitPrefab,
        Vector3 position,
        Quaternion rotation)
    {
        if (unitPrefab == null || !CanCreateUnit())
        {
            Debug.LogWarning(
                "Population capacity reached or unit prefab missing."
            );
            return false;
        }

        Instantiate(unitPrefab, position, rotation);
        return true;
    }

    public void IncreasePopulationCapacity(int amount)
    {
        if (amount <= 0)
            return;

        if (populationCapacity > int.MaxValue - amount)
        {
            Debug.LogWarning("Population capacity overflow.", this);
            return;
        }

        populationCapacity += amount;
    }

    // -----------------------------
    // EXISTING POPULATION UI
    // -----------------------------

    private void OnGUI()
    {
        if (populationStyle == null)
        {
            populationStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(14, 14, 8, 8),
                normal = { textColor = Color.white }
            };

            populationStyle.normal.background =
                MakePopulationPanel();
        }

        GUI.Label(
            new Rect(16f, 16f, 240f, 52f),
            $"Nüfus: {population}/{populationCapacity}",
            populationStyle
        );
    }

    private Texture2D MakePopulationPanel()
    {
        Texture2D texture = new Texture2D(1, 1);

        texture.SetPixel(
            0,
            0,
            new Color(0.05f, 0.07f, 0.08f, 0.9f)
        );

        texture.Apply();

        return texture;
    }
}
