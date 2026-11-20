using System.Collections.Generic;
using Fusion;
using UnityEngine;

// Host-only: builds the AiSafeSnapshot for one player from authoritative state.
// Own data comes from the player's own objects; enemy data only via VisibilityService.FilterFor.
public static class AiSafeSnapshotBuilder
{
    public static AiSafeSnapshot Build(NetworkRunner runner, PlayerRef player)
    {
        AiSafeSnapshot snapshot = new AiSafeSnapshot { game_time_s = Mathf.Round(Time.timeSinceLevelLoad * 10f) / 10f };
        NetworkPlayerEconomy economy = NetworkPlayerEconomy.Find(runner, player);
        if (economy != null)
        {
            snapshot.resources = new AiResources { wood = economy.Wood, stone = economy.Stone, gold = economy.Gold, food = economy.Food };
            snapshot.population = new AiPopulation { used = economy.Population, capacity = economy.PopulationCapacity };
        }

        UnitRoster roster = UnitRoster.Capture(runner, player);
        snapshot.units_alive = new AiUnitCounts { worker = roster.Workers, builder = roster.Builders, soldier = roster.Soldiers, archer = roster.Archers };

        List<AiOwnBuilding> buildings = new();
        foreach (FogEntity entity in AiPlayerQueries.Owned(runner, player))
        {
            ResourceGathering gathering = entity.GetComponent<ResourceGathering>();
            BuildingConstruction construction = entity.GetComponent<BuildingConstruction>();
            if (entity.GetComponent<UnitSelection>() != null)
            {
                if (!AiPlayerQueries.IsAlive(entity)) continue;
                if (gathering != null) { if (gathering.IsGathering) snapshot.workers.gathering++; else snapshot.workers.idle++; }
                if (construction != null) { if (construction.IsConstructing) snapshot.builders.constructing++; else snapshot.builders.idle++; }
                continue;
            }
            string kind = VisibilityService.BuildingKind(entity);
            if (kind == null) continue;
            UnitHealth health = entity.GetComponent<UnitHealth>();
            if (health != null && health.CurrentHealth <= 0) continue;
            NetworkBuildingProduction production = entity.GetComponent<NetworkBuildingProduction>();
            Building building = entity.GetComponent<Building>();
            buildings.Add(new AiOwnBuilding
            {
                kind = kind,
                health = health != null ? health.CurrentHealth : 0,
                max_health = health != null ? health.MaxHealth : 0,
                under_construction = building != null && !building.isBuilt,
                queue_length = production != null ? production.QueueLength : 0
            });
            if (production != null) AddQueued(snapshot.units_queued, production, entity.GetComponent<UnitProduction>());
        }
        snapshot.buildings = buildings.ToArray();

        NetworkStrongholdUpgrade stronghold = AiPlayerQueries.Stronghold(runner, player);
        StrongholdLevelController levels = stronghold != null ? stronghold.GetComponent<StrongholdLevelController>() : null;
        snapshot.stronghold = new AiStrongholdStatus
        {
            level = stronghold != null ? Mathf.Clamp(stronghold.Level, 1, 3) : 1,
            max_level = levels != null ? levels.MaxLevel : 3
        };
        snapshot.visible_enemies = VisibilityService.FilterFor(runner, player);
        return snapshot;
    }

    private static void AddQueued(AiUnitCounts counts, NetworkBuildingProduction production, UnitProduction options)
    {
        if (options == null) return;
        foreach (UnitData unit in options.AvailableUnits)
        {
            if (unit == null) continue;
            int queued = production.QueuedCount(unit);
            switch (unit.unitName)
            {
                case "Worker": counts.worker += queued; break;
                case "Builder": counts.builder += queued; break;
                case "Soldier": counts.soldier += queued; break;
                case "Archer": counts.archer += queued; break;
            }
        }
    }
}
