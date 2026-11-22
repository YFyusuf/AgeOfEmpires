using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

// Buildings a Builder can place, in build-menu order (hotkeys 1..n). Loaded from Resources/BuildingCatalog.
// Prices, build time and population bonus live on each prefab's Building component (single source);
// the catalog only adds what the menu shows: a name, the building's role and a colour.
[CreateAssetMenu(fileName = "BuildingCatalog", menuName = "RTS/Building Catalog")]
public sealed class BuildingCatalog : ScriptableObject
{
    [Serializable]
    public sealed class Option
    {
        public string id;
        public string displayName;
        [TextArea] public string role;
        public NetworkObject prefab;
        public Color accent = new(0.83f, 0.73f, 0.49f);

        public Building Settings => prefab != null ? prefab.GetComponent<Building>() : null;
        public ResourceCost Cost => Settings != null ? Settings.Cost : default;
    }

    [SerializeField] private List<Option> options = new();
    public IReadOnlyList<Option> Options => options;

    private static BuildingCatalog instance;
    public static BuildingCatalog Instance
    {
        get
        {
            if (instance == null) instance = UnityEngine.Resources.Load<BuildingCatalog>("BuildingCatalog");
            return instance;
        }
    }

    public Option Get(int index) => index >= 0 && index < options.Count ? options[index] : null;

    public int IndexOf(string id) => options.FindIndex(option => option.id == id);

    public int IndexOf(NetworkObject prefab) => options.FindIndex(option => option.prefab == prefab);
}
