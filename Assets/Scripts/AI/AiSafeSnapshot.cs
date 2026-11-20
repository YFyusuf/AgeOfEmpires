using System;

// Fog-of-war-filtered game state for ONE player, sent to the AI gateway (JsonUtility).
// Field names match ai/commander/commander/domain/snapshot.py exactly; the gateway rejects
// any extra field, so hidden data cannot be added here by accident.
[Serializable]
public sealed class AiSafeSnapshot
{
    public int schema_version = 1;
    public float game_time_s;
    public AiResources resources = new();
    public AiPopulation population = new();
    public AiUnitCounts units_alive = new();
    public AiUnitCounts units_queued = new();
    public AiWorkerActivity workers = new();
    public AiBuilderActivity builders = new();
    public AiOwnBuilding[] buildings = Array.Empty<AiOwnBuilding>();
    public AiStrongholdStatus stronghold = new();
    public AiVisibleEnemies visible_enemies = new();
}

[Serializable] public sealed class AiResources { public int wood, stone, gold, food; }
[Serializable] public sealed class AiPopulation { public int used, capacity; }
[Serializable] public sealed class AiUnitCounts { public int worker, builder, soldier, archer; }
[Serializable] public sealed class AiWorkerActivity { public int gathering, idle; }
[Serializable] public sealed class AiBuilderActivity { public int constructing, idle; }
[Serializable] public sealed class AiStrongholdStatus { public int level = 1, max_level = 3; }

[Serializable]
public sealed class AiOwnBuilding
{
    public string kind;
    public int health, max_health;
    public bool under_construction;
    public int queue_length;
}

[Serializable]
public sealed class AiVisibleEnemies
{
    public AiEnemyUnits[] units = Array.Empty<AiEnemyUnits>();
    public AiEnemyBuilding[] buildings = Array.Empty<AiEnemyBuilding>();
}

[Serializable] public sealed class AiEnemyUnits { public string type; public int count; public string zone; }
[Serializable] public sealed class AiEnemyBuilding { public string type; public string zone; public int health_pct; }
