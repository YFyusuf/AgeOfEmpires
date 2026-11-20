using System.Collections.Generic;
using Fusion;
using UnityEngine;

// Read-only Host queries about ONE player's own objects (ownership = NetworkObject.InputAuthority).
// Shared by the snapshot builder, GameActionValidator and the plan executor.
public static class AiPlayerQueries
{
    public static IEnumerable<FogEntity> Owned(NetworkRunner runner, PlayerRef player)
    {
        foreach (FogEntity entity in FogEntity.Instances)
            if (entity.IsValid && entity.NetworkObject.Runner == runner && entity.Owner == player)
                yield return entity;
    }

    public static bool IsAlive(Component component)
    {
        UnitHealth health = component.GetComponent<UnitHealth>();
        return health == null || health.CurrentHealth > 0;
    }

    public static NetworkStrongholdUpgrade Stronghold(NetworkRunner runner, PlayerRef player)
    {
        foreach (FogEntity entity in Owned(runner, player))
        {
            NetworkStrongholdUpgrade upgrade = entity.GetComponent<NetworkStrongholdUpgrade>();
            if (upgrade != null && IsAlive(upgrade)) return upgrade;
        }
        return null;
    }

    // Owned, alive production building that can train the given unit.
    public static NetworkBuildingProduction ProducerFor(NetworkRunner runner, PlayerRef player, UnitData unit)
    {
        foreach (FogEntity entity in Owned(runner, player))
        {
            NetworkBuildingProduction production = entity.GetComponent<NetworkBuildingProduction>();
            UnitProduction options = entity.GetComponent<UnitProduction>();
            if (production == null || options == null || !IsAlive(production)) continue;
            foreach (UnitData available in options.AvailableUnits)
                if (available == unit) return production;
        }
        return null;
    }

    // UnitData by name, looked up from the player's own production buildings (whitelist).
    public static UnitData FindUnitData(NetworkRunner runner, PlayerRef player, string unitName)
    {
        foreach (FogEntity entity in Owned(runner, player))
        {
            UnitProduction options = entity.GetComponent<UnitProduction>();
            if (options == null) continue;
            foreach (UnitData unit in options.AvailableUnits)
                if (unit != null && unit.unitName == unitName) return unit;
        }
        return null;
    }

    public static List<BuildingConstruction> IdleBuilders(NetworkRunner runner, PlayerRef player)
    {
        List<BuildingConstruction> idle = new();
        foreach (FogEntity entity in Owned(runner, player))
        {
            BuildingConstruction builder = entity.GetComponent<BuildingConstruction>();
            if (builder != null && IsAlive(builder) && !builder.IsConstructing) idle.Add(builder);
        }
        return idle;
    }

    public static Vector3? BasePosition(NetworkRunner runner, PlayerRef player)
    {
        NetworkStrongholdUpgrade stronghold = Stronghold(runner, player);
        if (stronghold != null) return stronghold.transform.position;
        foreach (FogEntity entity in Owned(runner, player))
            if (entity.GetComponent<CoreBuilding>() != null) return entity.transform.position;
        return null;
    }

    public static Building HouseSettings()
    {
        RTSBuildingController controller = Object.FindFirstObjectByType<RTSBuildingController>();
        return controller != null && controller.NetworkHousePrefab != null
            ? controller.NetworkHousePrefab.GetComponent<Building>()
            : null;
    }
}
