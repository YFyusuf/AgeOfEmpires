using System.Collections.Generic;
using Fusion;
using UnityEngine;

// Security boundary: the ONLY place enemy information enters the AI pipeline.
// Runs on the Host, which holds every player's fog grid. An enemy object is included only if the
// requesting player can currently see it (RTSFogOfWar.CanSee). Positions are reduced to coarse zones
// relative to the player's own base; hidden units, buildings and the enemy economy are never read.
public static class VisibilityService
{
    private const int MaxUnitGroups = 32;
    private const int MaxBuildings = 16;
    private static readonly string[] Directions = { "east", "northeast", "north", "northwest", "west", "southwest", "south", "southeast" };

    public static AiVisibleEnemies FilterFor(NetworkRunner runner, PlayerRef player)
    {
        Vector3 origin = AiPlayerQueries.BasePosition(runner, player) ?? Vector3.zero;
        Dictionary<(string, string), int> unitGroups = new();
        List<AiEnemyBuilding> buildings = new();
        foreach (FogEntity entity in FogEntity.Instances)
        {
            if (!entity.IsValid || entity.NetworkObject.Runner != runner) continue;
            PlayerRef owner = entity.Owner;
            if (owner == player || owner == PlayerRef.None) continue;          // own objects / neutral resources
            if (!RTSFogOfWar.CanSee(runner, player, entity.transform.position)) continue; // fog of war
            UnitHealth health = entity.GetComponent<UnitHealth>();
            if (health != null && health.CurrentHealth <= 0) continue;
            string zone = Zone(origin, entity.transform.position);
            UnitSelection unit = entity.GetComponent<UnitSelection>();
            if (unit != null && unit.Data != null)
            {
                var key = (unit.Data.unitName.ToLowerInvariant(), zone);
                unitGroups[key] = unitGroups.TryGetValue(key, out int count) ? count + 1 : 1;
                continue;
            }
            string kind = BuildingKind(entity);
            if (kind != null && buildings.Count < MaxBuildings)
                buildings.Add(new AiEnemyBuilding
                {
                    type = kind, zone = zone,
                    health_pct = health != null ? Mathf.RoundToInt(100f * health.CurrentHealth / Mathf.Max(1, health.MaxHealth)) : 100
                });
        }
        List<AiEnemyUnits> units = new();
        foreach (var pair in unitGroups)
        {
            if (units.Count >= MaxUnitGroups) break;
            units.Add(new AiEnemyUnits { type = pair.Key.Item1, zone = pair.Key.Item2, count = pair.Value });
        }
        return new AiVisibleEnemies { units = units.ToArray(), buildings = buildings.ToArray() };
    }

    public static string BuildingKind(Component entity)
    {
        CoreBuilding core = entity.GetComponent<CoreBuilding>();
        if (core != null)
            return core.Kind switch
            {
                CoreBuildingKind.Stronghold => "stronghold",
                CoreBuildingKind.TownCenter => "town_center",
                _ => "barracks"
            };
        return entity.GetComponent<Building>() != null ? "house" : null;
    }

    // e.g. "north_near" relative to the player's own base; "my_base" when inside it.
    public static string Zone(Vector3 origin, Vector3 position)
    {
        Vector3 delta = position - origin;
        delta.y = 0f;
        float distance = delta.magnitude;
        if (distance < 25f) return "my_base";
        float angle = Mathf.Atan2(delta.z, delta.x) * Mathf.Rad2Deg;
        int sector = Mathf.RoundToInt(((angle % 360f) + 360f) % 360f / 45f) % 8;
        string band = distance < 60f ? "near" : distance < 120f ? "mid" : "far";
        return $"{Directions[sector]}_{band}";
    }
}
