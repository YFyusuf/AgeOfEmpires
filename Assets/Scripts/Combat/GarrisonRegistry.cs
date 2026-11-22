using System.Collections.Generic;

// Which units are currently sheltered inside which building (e.g. archers in an archer tower).
// Maintained on every peer by the sheltering building; read by targeting code.
public static class GarrisonRegistry
{
    private static readonly Dictionary<UnitHealth, UnitHealth> shelters = new();

    public static void Register(UnitHealth unit, UnitHealth shelter)
    {
        if (unit != null && shelter != null) shelters[unit] = shelter;
    }

    public static void Unregister(UnitHealth unit, UnitHealth shelter)
    {
        if (unit != null && shelters.TryGetValue(unit, out UnitHealth current) && current == shelter) shelters.Remove(unit);
    }

    public static bool TryGetShelter(UnitHealth unit, out UnitHealth shelter)
    {
        shelter = null;
        return unit != null && shelters.TryGetValue(unit, out shelter) && shelter != null;
    }

    public static bool IsSheltered(UnitHealth unit) => TryGetShelter(unit, out _);
}
