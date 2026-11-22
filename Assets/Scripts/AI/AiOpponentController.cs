using System.Collections.Generic;
using Fusion;
using UnityEngine;

// Computer opponent for "NEW GAME" (vs AI). Runs on the Host only and plays the bot player through the
// SAME authoritative entry points a human uses (TryQueueOnHost, TryStartBuildOnHost, TryUpgradeOnHost,
// Host-side move/attack/gather orders), so it cannot cheat past costs, population, fog or placement rules.
// Rule-based on purpose: decisions every ~1-2 s must be instant and predictable (the LLM commander is
// an advisor for the human player, not a real-time controller).
public sealed class AiOpponentController : MonoBehaviour
{
    private sealed class Profile
    {
        public float Interval;          // seconds between decisions
        public int Workers;             // target worker count
        public int Builders;            // target builder count
        public float FirstAttack;       // seconds after start before the first wave
        public int WaveSize;            // military units needed to launch a wave
        public int WaveGrowth;          // each wave needs this many more units
        public int CatapultTowers;      // defensive towers to build
        public int Farms;
        public int MaxQueue;            // production orders per building
        public int IncomeBonus;         // extra resources of each type every 10 s (Hard)
        public float UpgradeAfter;      // seconds before the Stronghold is upgraded
    }

    private static Profile For(AiDifficulty difficulty) => difficulty switch
    {
        AiDifficulty.Easy => new Profile { Interval = 2.5f, Workers = 7, Builders = 2, FirstAttack = 330f, WaveSize = 5, WaveGrowth = 2,
            CatapultTowers = 0, Farms = 1, MaxQueue = 1, IncomeBonus = 0, UpgradeAfter = 600f },
        AiDifficulty.Hard => new Profile { Interval = 1f, Workers = 14, Builders = 3, FirstAttack = 150f, WaveSize = 8, WaveGrowth = 4,
            CatapultTowers = 2, Farms = 3, MaxQueue = 3, IncomeBonus = 12, UpgradeAfter = 240f },
        _ => new Profile { Interval = 1.6f, Workers = 10, Builders = 2, FirstAttack = 220f, WaveSize = 7, WaveGrowth = 3,
            CatapultTowers = 1, Farms = 2, MaxQueue = 2, IncomeBonus = 0, UpgradeAfter = 420f },
    };

    private const float DefenseRadius = 34f;
    private const float EngageRadius = 15f;

    private NetworkRunner runner;
    private PlayerRef bot;
    private Profile profile;
    private float startTime;
    private float nextThink;
    private float nextBonus;
    private int wavesSent;
    private readonly HashSet<NetworkUnitMovement> wave = new();
    private readonly List<ResourceNode> nodes = new();
    private float nextNodeScan;

    // Snapshot of the bot's own things, rebuilt every decision.
    private readonly List<UnitSelection> workers = new(), builders = new(), military = new();
    private readonly List<Building> buildings = new();
    private readonly Dictionary<string, int> unitCounts = new();

    public void Initialize(NetworkRunner networkRunner, PlayerRef botPlayer, AiDifficulty difficulty)
    {
        runner = networkRunner;
        bot = botPlayer;
        profile = For(difficulty);
        startTime = Time.time;
        nextThink = Time.time + 3f;
        nextBonus = Time.time + 10f;
        Debug.Log($"Computer opponent ready: player {bot}, difficulty {difficulty}.");
    }

    private void Update()
    {
        if (runner == null || !runner.IsRunning || !runner.IsServer || profile == null || Time.time < nextThink) return;
        nextThink = Time.time + profile.Interval;
        NetworkPlayerEconomy economy = NetworkPlayerEconomy.Find(runner, bot);
        Vector3? home = AiPlayerQueries.BasePosition(runner, bot);
        if (economy == null || !economy.IsPopulationInitialized || home == null) return;
        try
        {
            Census();
            if (profile.IncomeBonus > 0 && Time.time >= nextBonus)
            {
                nextBonus = Time.time + 10f;
                economy.AddIncome(new ResourceCost(profile.IncomeBonus, profile.IncomeBonus, profile.IncomeBonus, profile.IncomeBonus));
            }
            AssignWorkers(economy);
            Construct(economy, home.Value);
            Produce(economy);
            Upgrade(economy);
            Fight(home.Value);
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception, this); // one bad decision must not stop the opponent
        }
    }

    private float Elapsed => Time.time - startTime;

    private PlayerRef Enemy
    {
        get
        {
            foreach (PlayerRef player in MatchPlayers.All(runner))
                if (player != bot) return player;
            return PlayerRef.None;
        }
    }

    private void Census()
    {
        workers.Clear(); builders.Clear(); military.Clear(); buildings.Clear(); unitCounts.Clear();
        foreach (FogEntity entity in AiPlayerQueries.Owned(runner, bot))
        {
            if (!AiPlayerQueries.IsAlive(entity)) continue;
            Building building = entity.GetComponent<Building>();
            if (building != null) { buildings.Add(building); continue; }
            UnitSelection unit = entity.GetComponent<UnitSelection>();
            if (unit == null || unit.Data == null) continue;
            string name = unit.Data.unitName;
            unitCounts[name] = Count(name) + 1;
            if (name == "Worker") workers.Add(unit);
            else if (name == "Builder") builders.Add(unit);
            else military.Add(unit);
        }
    }

    private int Count(string unitName) => unitCounts.TryGetValue(unitName, out int count) ? count : 0;

    // ---------------- economy ----------------
    private void AssignWorkers(NetworkPlayerEconomy economy)
    {
        if (Time.time >= nextNodeScan)
        {
            nextNodeScan = Time.time + 5f;
            nodes.Clear();
            nodes.AddRange(FindObjectsByType<ResourceNode>(FindObjectsSortMode.None));
        }
        int[] assigned = new int[4];
        foreach (UnitSelection worker in workers)
        {
            ResourceGathering gathering = worker.GetComponent<ResourceGathering>();
            if (gathering != null && gathering.Target != null) assigned[(int)gathering.Target.resourceType]++;
        }
        foreach (UnitSelection worker in workers)
        {
            ResourceGathering gathering = worker.GetComponent<ResourceGathering>();
            NetworkUnitMovement movement = worker.GetComponent<NetworkUnitMovement>();
            AttackTarget attack = worker.GetComponent<AttackTarget>();
            if (gathering == null || movement == null || gathering.IsGathering || (attack != null && attack.HasTarget)) continue;
            ResourceType wanted = MostNeeded(economy, assigned);
            ResourceNode node = NearestNode(worker.transform.position, wanted, true) ?? NearestNode(worker.transform.position, null, true);
            if (node == null)
            {
                // Nothing in sight yet: scout towards the closest deposit (like a player exploring the map).
                ResourceNode distant = NearestNode(worker.transform.position, wanted, false) ?? NearestNode(worker.transform.position, null, false);
                if (distant != null && !movement.GetComponent<UnitMovement>().IsMoving)
                {
                    Vector3 approach = Vector3.MoveTowards(distant.transform.position, worker.transform.position, 6f);
                    if (UnityEngine.AI.NavMesh.SamplePosition(approach, out UnityEngine.AI.NavMeshHit hit, 6f, UnityEngine.AI.NavMesh.AllAreas))
                        movement.HostMove(hit.position);
                }
                continue;
            }
            if (movement.HostGather(node) && gathering.IsGathering) assigned[(int)node.resourceType]++;
            else LogOnce("gather-" + node.resourceType, $"Worker could not start gathering {node.resourceType} at {node.transform.position}.");
        }
    }

    // Lowest (stock + incoming work) relative to how much the bot spends of each resource.
    private static ResourceType MostNeeded(NetworkPlayerEconomy economy, int[] assigned)
    {
        float[] weight = { 1.2f, 0.6f, 0.9f, 1.0f }; // wood, stone, gold, food
        int[] stock = { economy.Wood, economy.Stone, economy.Gold, economy.Food };
        int best = 0;
        float bestScore = float.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            float score = (stock[i] + assigned[i] * 150f) / weight[i];
            if (score < bestScore) { bestScore = score; best = i; }
        }
        return (ResourceType)best;
    }

    private ResourceNode NearestNode(Vector3 from, ResourceType? type, bool visibleOnly)
    {
        ResourceNode best = null;
        float bestDistance = float.MaxValue;
        foreach (ResourceNode node in nodes)
        {
            if (node == null || !node.CanGather || (type.HasValue && node.resourceType != type.Value)) continue;
            if (visibleOnly && !RTSFogOfWar.CanSee(runner, bot, node.transform.position)) continue;
            float distance = (node.transform.position - from).sqrMagnitude;
            if (distance < bestDistance) { bestDistance = distance; best = node; }
        }
        return best;
    }

    // ---------------- production ----------------
    private void Produce(NetworkPlayerEconomy economy)
    {
        int free = economy.PopulationCapacity - economy.Population;
        if (free <= 0) return;
        if (Count("Builder") < profile.Builders) Train("Builder", ref free);
        if (Count("Worker") < profile.Workers) Train("Worker", ref free);
        if (Count("Worker") < 3) return; // economy first
        int soldiers = Count("Soldier"), archers = Count("Archer"), cavalry = Count("Cavalry");
        // Mixed army: roughly 45% soldiers, 30% archers, 25% cavalry (when a Stable exists).
        string pick = cavalry * 4 < military.Count && HasBuilt("stable") ? "Cavalry" : archers * 10 < military.Count * 3 ? "Archer" : "Soldier";
        if (soldiers == 0) pick = "Soldier";
        if (!Train(pick, ref free) && pick != "Soldier") Train("Soldier", ref free);
    }

    private bool Train(string unitName, ref int freePopulation)
    {
        if (freePopulation <= 0) return false;
        UnitData unit = AiPlayerQueries.FindUnitData(runner, bot, unitName);
        NetworkBuildingProduction producer = unit != null ? AiPlayerQueries.ProducerFor(runner, bot, unit) : null;
        if (producer == null || producer.QueueLength >= profile.MaxQueue) return false;
        string error = null;
        foreach (Vector3 position in SpawnCandidates(producer))
        {
            error = producer.TryQueueOnHost(unit, position);
            if (error == null) { freePopulation--; return true; }
            if (!error.Contains("location") && !error.Contains("blocked") && !error.Contains("far")) break; // not a placement problem
        }
        LogOnce("train-" + unitName + error, $"{unitName} not trained: {error}");
        return false;
    }

    // The building's own spawn helper first, then a ring of open, visible NavMesh points around the building.
    private IEnumerable<Vector3> SpawnCandidates(NetworkBuildingProduction producer)
    {
        SpawnPositionProvider spawns = producer.GetComponent<SpawnPositionProvider>();
        if (spawns != null && spawns.TryGetSpawnPosition(out Vector3 provided)) yield return provided;
        Bounds bounds = new Bounds(producer.transform.position, Vector3.one * 4f);
        foreach (Renderer renderer in producer.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(renderer.bounds);
        float radius = Mathf.Max(bounds.extents.x, bounds.extents.z) + 2.5f;
        for (int ring = 0; ring < 3; ring++)
            for (int i = 0; i < 10; i++)
            {
                float angle = (i * 36f + ring * 18f) * Mathf.Deg2Rad;
                Vector3 point = bounds.center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (radius + ring * 2.5f);
                Terrain terrain = Terrain.activeTerrain;
                if (terrain != null) point.y = terrain.SampleHeight(point) + terrain.transform.position.y;
                if (!UnityEngine.AI.NavMesh.SamplePosition(point, out UnityEngine.AI.NavMeshHit hit, 2f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                if (!NetworkSpawnPosition.IsClear(hit.position, producer.GetComponent<NetworkObject>())) continue;
                if (!RTSFogOfWar.CanSee(runner, bot, hit.position)) continue;
                yield return hit.position;
            }
    }

    private readonly HashSet<string> logged = new();
    private void LogOnce(string key, string message)
    {
        if (logged.Add(key)) Debug.Log("[AI opponent] " + message);
    }

    // ---------------- construction ----------------
    private bool HasBuilt(string id) => CountBuildings(id, builtOnly: true) > 0;

    private int CountBuildings(string id, bool builtOnly = false)
    {
        BuildingCatalog catalog = BuildingCatalog.Instance;
        int index = catalog != null ? catalog.IndexOf(id) : -1;
        BuildingCatalog.Option option = catalog?.Get(index);
        if (option == null) return 0;
        string name = option.Settings != null ? option.Settings.buildingName : null;
        int count = 0;
        foreach (Building building in buildings)
            if (building.buildingName == name && (!builtOnly || building.isBuilt)) count++;
        return count;
    }

    private void Construct(NetworkPlayerEconomy economy, Vector3 home)
    {
        BuildingCatalog catalog = BuildingCatalog.Instance;
        if (catalog == null) return;
        foreach (Building building in buildings) if (!building.isBuilt && building.constructionStarted) return; // one site at a time
        List<BuildingConstruction> idle = AiPlayerQueries.IdleBuilders(runner, bot);
        if (idle.Count == 0) return;

        string choice = null;
        int free = economy.PopulationCapacity - economy.Population;
        if (free <= 3 && economy.PopulationCapacity < 120) choice = "house";
        else if (CountBuildings("farm") < 1) choice = "farm";
        else if (CountBuildings("stable") < 1 && Elapsed > 60f) choice = "stable";
        else if (CountBuildings("catapult_tower") < profile.CatapultTowers && Elapsed > 120f) choice = "catapult_tower";
        else if (CountBuildings("farm") < profile.Farms && Elapsed > 180f) choice = "farm";
        if (choice == null) return;

        int index = catalog.IndexOf(choice);
        BuildingCatalog.Option option = catalog.Get(index);
        if (option == null || option.Settings == null) return;
        ResourceCost cost = option.Cost;
        if (economy.Wood < cost.Wood || economy.Stone < cost.Stone || economy.Gold < cost.Gold || economy.Food < cost.Food) return;

        // Catapult towers face the enemy; everything else goes around the Stronghold.
        Vector3 toward = Vector3.forward;
        Vector3? enemyBase = AiPlayerQueries.BasePosition(runner, Enemy);
        if (enemyBase.HasValue) { toward = enemyBase.Value - home; toward.y = 0f; toward.Normalize(); }
        if (!TryFindSite(option, home, toward, choice == "catapult_tower", idle, out BuildingConstruction builder, out Vector3 site)) return;
        string error = builder.GetComponent<NetworkUnitMovement>().TryStartBuildOnHost(index, site);
        if (error != null)
        {
            failedSites.Add(site); // don't try the same spot again
            LogOnce("build-" + error, $"{option.displayName} not started: {error}");
        }
    }

    private bool TryFindSite(BuildingCatalog.Option option, Vector3 home, Vector3 toward, bool frontLine,
        List<BuildingConstruction> idle, out BuildingConstruction builder, out Vector3 site)
    {
        builder = null; site = default;
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null) return false;
        Vector2 half = option.Settings.footprintHalfSize + Vector2.one * 1.5f; // leave walking space
        List<Bounds> footprints = BaseFenceController.BuildingFootprints();
        float[] radii = frontLine ? new[] { 20f, 26f, 16f } : new[] { 18f, 24f, 30f, 14f };
        float baseAngle = Mathf.Atan2(toward.z, toward.x);
        for (int r = 0; r < radii.Length; r++)
            for (int step = 0; step < 16; step++)
            {
                // Front line: sweep +-60 degrees around the enemy direction; otherwise the full circle.
                float spread = frontLine ? (step - 7.5f) * 8f * Mathf.Deg2Rad : (step * 22.5f + r * 11f) * Mathf.Deg2Rad + baseAngle + Mathf.PI;
                float angle = frontLine ? baseAngle + spread : spread;
                Vector3 desired = home + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radii[r];
                if (!NetworkSpawnPosition.TryFindNearBase(option.prefab, desired, home, terrain, System.Array.Empty<Vector3>(), out Vector3 candidate,
                        point => !BaseFenceController.OverlapsBuilding(point, half, footprints))) continue;
                if (!RTSFogOfWar.CanSee(runner, bot, candidate) || NearFailedSite(candidate)) continue;
                BuildingConstruction nearest = null;
                float best = 38f;
                foreach (BuildingConstruction b in idle)
                {
                    float distance = Vector3.Distance(b.transform.position, candidate);
                    if (distance < best && Reachable(b.transform.position, candidate)) { best = distance; nearest = b; }
                }
                if (nearest == null) continue;
                builder = nearest; site = candidate;
                return true;
            }
        return false;
    }

    private readonly List<Vector3> failedSites = new();
    private UnityEngine.AI.NavMeshPath path; // created on first use (Unity forbids it in field initializers)

    private bool NearFailedSite(Vector3 point)
    {
        foreach (Vector3 failed in failedSites)
            if ((failed - point).sqrMagnitude < 9f) return true;
        return false;
    }

    private bool Reachable(Vector3 from, Vector3 to)
    {
        path ??= new UnityEngine.AI.NavMeshPath();
        return UnityEngine.AI.NavMesh.CalculatePath(from, to, UnityEngine.AI.NavMesh.AllAreas, path) &&
               path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
    }

    private void Upgrade(NetworkPlayerEconomy economy)
    {
        if (Elapsed < profile.UpgradeAfter) return;
        NetworkStrongholdUpgrade stronghold = AiPlayerQueries.Stronghold(runner, bot);
        StrongholdLevelController levels = stronghold != null ? stronghold.GetComponent<StrongholdLevelController>() : null;
        if (levels == null || !levels.TryGetNextUpgradeCost(out ResourceCost cost)) return;
        if (Elapsed < profile.UpgradeAfter * stronghold.Level) return; // level 2 after T, level 3 after 2T
        if (economy.Wood < cost.Wood + 150 || economy.Stone < cost.Stone || economy.Gold < cost.Gold || economy.Food < cost.Food + 100) return;
        stronghold.TryUpgradeOnHost(stronghold.Level);
    }

    // ---------------- combat ----------------
    private void Fight(Vector3 home)
    {
        PlayerRef enemy = Enemy;
        // 1) Defend: anything hostile close to the base is attacked by the whole home army.
        UnitHealth intruder = NearestEnemyNear(home, DefenseRadius, enemy);
        if (intruder != null)
        {
            foreach (UnitSelection unit in military)
            {
                NetworkUnitMovement movement = unit.GetComponent<NetworkUnitMovement>();
                if (movement == null || movement.IsSheltered || wave.Contains(movement)) continue;
                AttackTarget attack = unit.GetComponent<AttackTarget>();
                if (attack != null && attack.HasTarget) continue;
                movement.HostAttack(intruder);
            }
        }

        // 2) Attack waves.
        wave.RemoveWhere(member => member == null || member.Object == null || !member.Object.IsValid);
        int needed = profile.WaveSize + wavesSent * profile.WaveGrowth;
        if (wave.Count == 0 && Elapsed >= profile.FirstAttack && military.Count >= needed && intruder == null)
        {
            foreach (UnitSelection unit in military)
            {
                NetworkUnitMovement movement = unit.GetComponent<NetworkUnitMovement>();
                if (movement != null && !movement.IsSheltered) wave.Add(movement);
            }
            wavesSent++;
            Debug.Log($"[AI opponent] Attack wave {wavesSent} launched with {wave.Count} units.");
        }
        if (wave.Count == 0) return;

        NetworkStrongholdUpgrade target = AiPlayerQueries.Stronghold(runner, enemy);
        Vector3? goal = target != null ? target.transform.position : AiPlayerQueries.BasePosition(runner, enemy);
        if (goal == null) return;
        foreach (NetworkUnitMovement member in wave)
        {
            AttackTarget attack = member.GetComponent<AttackTarget>();
            if (attack != null && attack.HasTarget) continue;
            // Attack-move: fight whatever is met on the way, otherwise keep marching / hit the Stronghold.
            UnitHealth nearby = CombatTargeting.FindNearestEnemy(member.gameObject, member.transform.position, EngageRadius);
            if (nearby != null && member.HostAttack(nearby)) continue;
            UnitHealth stronghold = target != null ? target.GetComponent<UnitHealth>() : null;
            if (stronghold != null && RTSFogOfWar.CanSee(member.gameObject, stronghold.gameObject) && member.HostAttack(stronghold)) continue;
            Vector3 step = Vector3.MoveTowards(member.transform.position, goal.Value, 30f);
            if (UnityEngine.AI.NavMesh.SamplePosition(step, out UnityEngine.AI.NavMeshHit hit, 8f, UnityEngine.AI.NavMesh.AllAreas))
                member.HostMove(hit.position);
        }
    }

    private UnitHealth NearestEnemyNear(Vector3 center, float radius, PlayerRef enemy)
    {
        UnitHealth best = null;
        float bestDistance = radius;
        foreach (FogEntity entity in AiPlayerQueries.Owned(runner, enemy))
        {
            if (entity.GetComponent<UnitSelection>() == null) continue;
            UnitHealth health = entity.GetComponent<UnitHealth>();
            if (health == null || health.CurrentHealth <= 0 || GarrisonRegistry.IsSheltered(health)) continue;
            if (!RTSFogOfWar.CanSee(runner, bot, entity.transform.position)) continue;
            float distance = Vector3.Distance(center, entity.transform.position);
            if (distance < bestDistance) { bestDistance = distance; best = health; }
        }
        return best;
    }
}
