using UnityEngine;

public enum CoreBuildingKind { Stronghold, TownCenter, Barracks }

// Marks the three buildings that decide the match (lose all three -> defeat).
// Also lets other systems (e.g. the AI snapshot) identify building types without name matching.
public sealed class CoreBuilding : MonoBehaviour
{
    [SerializeField] private CoreBuildingKind kind;
    public CoreBuildingKind Kind => kind;
}
