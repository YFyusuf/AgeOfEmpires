
using UnityEngine;
using System.Collections.Generic;

public class ResourceManager : MonoBehaviour
{
    public static ResourceManager Instance;

    [Header("Player Resources")]
    public int wood = 0;
    public int stone = 0;
    public int gold = 0;
    public int food = 0;

    [Header("Population")]
    public int startingPopulationCapacity = 5;
    public int populationPerHouse = 5;
    public int populationCapacity;
    public int population { get { return populationUnits.Count; } }

    private readonly HashSet<UnitSelection> populationUnits = new HashSet<UnitSelection>();
    private GUIStyle populationStyle;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        populationCapacity = startingPopulationCapacity;
        foreach (UnitSelection unit in FindObjectsOfType<UnitSelection>())
            RegisterUnit(unit);
    }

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
            populationStyle.normal.background = MakePopulationPanel();
        }

        GUI.Label(new Rect(16f, 16f, 240f, 52f),
            $"Nüfus: {population}/{populationCapacity}", populationStyle);
    }

    private Texture2D MakePopulationPanel()
    {
        Texture2D texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, new Color(0.05f, 0.07f, 0.08f, 0.9f));
        texture.Apply();
        return texture;
    }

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

    public bool TryCreateUnit(GameObject unitPrefab, Vector3 position, Quaternion rotation)
    {
        if (unitPrefab == null || !CanCreateUnit())
        {
            Debug.Log("Population capacity reached or unit prefab is missing.");
            return false;
        }

        Instantiate(unitPrefab, position, rotation);
        return true;
    }

    public void IncreasePopulationCapacity(int amount)
    {
        populationCapacity += Mathf.Max(0, amount);
    }

    public void AddResource(ResourceType type, int amount)
    {
        switch (type)
        {
            case ResourceType.Wood:
                wood += amount;
                break;

            case ResourceType.Stone:
                stone += amount;
                break;

            case ResourceType.Gold:
                gold += amount;
                break;

            case ResourceType.Food:
                food += amount;
                break;
        }

        Debug.Log(
            $"Resources | Wood: {wood} | Stone: {stone} | Gold: {gold} | Food: {food}"
        );
    }

    public bool SpendResource(ResourceType type, int amount)
    {
        switch (type)
        {
            case ResourceType.Wood:
                if (wood < amount) return false;
                wood -= amount;
                break;

            case ResourceType.Stone:
                if (stone < amount) return false;
                stone -= amount;
                break;

            case ResourceType.Gold:
                if (gold < amount) return false;
                gold -= amount;
                break;

            case ResourceType.Food:
                if (food < amount) return false;
                food -= amount;
                break;
        }

        return true;
    }
}
