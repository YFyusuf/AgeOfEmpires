#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Fusion;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class StrongholdWorldValidation
{
    private const string Key = "RTS.WorldValidation";
    private static IEnumerator routine;
    private static readonly List<string> results = new();
    private static NetworkRunner runner;
    static StrongholdWorldValidation()
    {
        EditorApplication.playModeStateChanged += change =>
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            { results.Clear(); routine = Run(); EditorApplication.update += Tick; }
        };
    }
    [MenuItem("RTS/Validation/Run Stronghold Fog Fence Patrol Checks")]
    public static void Start()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != "Assets/Scenes/MainWorld.unity") throw new InvalidOperationException("Open MainWorld.");
        SessionState.SetBool(Key, true); EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Wait(float seconds)
    { double deadline = EditorApplication.timeSinceStartup + seconds; while (EditorApplication.timeSinceStartup < deadline) yield return null; }
    private static IEnumerator waiting;
    private static void Tick()
    {
        try
        {
            if (waiting != null) { if (waiting.MoveNext()) return; waiting = null; }
            if (routine.MoveNext()) { if (routine.Current is IEnumerator nested) waiting = nested; return; }
        }
        catch (Exception exception) { results.Add("FAIL " + exception.Message); Debug.LogException(exception); }
        EditorApplication.update -= Tick;
        File.WriteAllLines("STRONGHOLD_VALIDATION.txt", results);
        Debug.Log("Stronghold/Fog/Fence/Patrol validation:\n" + string.Join("\n", results));
        SessionState.SetBool(Key, false); EditorApplication.ExitPlaymode();
    }
    private static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); results.Add("PASS " + message); }
    private static GameObject Prefab(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);
    private static Vector3 Ground(Vector3 point)
    { point.y = Terrain.activeTerrain.SampleHeight(point) + Terrain.activeTerrain.transform.position.y; return point; }
    private static Vector3 Walkable(Vector3 point)
    { if (!NavMesh.SamplePosition(Ground(point), out NavMeshHit hit, 3f, NavMesh.AllAreas)) throw new Exception("Missing NavMesh at " + point); return hit.position; }
    private static NetworkObject Spawn(string path, Vector3 position, PlayerRef owner) => runner.Spawn(Prefab(path).GetComponent<NetworkObject>(), position, Quaternion.identity, owner);
    private static Vector3 FreePosition(Vector3 center, NetworkObject prefab)
    {
        for (int ring = 1; ring < 5; ring++) for (int i = 0; i < 16; i++)
        {
            float angle = i * Mathf.PI * 2f / 16;
            Vector3 candidate = Ground(center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * ring * 4f);
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1f, NavMesh.AllAreas) && NetworkSpawnPosition.IsClear(hit.position, prefab)) return hit.position;
        }
        throw new Exception("No clear fixture position near " + center);
    }
    private static bool GatePaths(BaseFenceController fences)
    {
        foreach (Vector3 gate in fences.GateCenters)
        {
            // Ring order is N,S,E,W for each boundary.
            int index = fences.GateCenters.ToList().IndexOf(gate) % 4;
            Vector3 direction = index < 2 ? Vector3.forward : Vector3.right;
            if (!NavMesh.SamplePosition(Ground(gate + direction * 2), out NavMeshHit a, 1f, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(Ground(gate - direction * 2), out NavMeshHit b, 1f, NavMesh.AllAreas)) return false;
            NavMeshPath path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return false;
        }
        return true;
    }
    private static IEnumerator Run()
    {
        yield return Wait(0.5f);
        FogGrid first = new FogGrid(128, Vector2.zero, new Vector2(200, 200));
        FogGrid second = new FogGrid(128, Vector2.zero, new Vector2(200, 200));
        Vector3 reveal = new Vector3(50, 0, 50);
        Check(!first.IsVisible(reveal) && !first.IsExplored(reveal), "Unexplored cells begin dark");
        first.Reveal(reveal, 15);
        Check(first.IsVisible(reveal) && first.IsExplored(reveal) && !second.IsExplored(reveal), "Visibility/exploration is independent for each player");
        Color32[] currentlyVisible = new Color32[128 * 128]; first.WriteMask(currentlyVisible);
        Check(currentlyVisible.Any(pixel => pixel.a == 0), "Currently visible cells are transparent in the terrain fog mask");
        first.BeginUpdate();
        Check(!first.IsVisible(reveal) && first.IsExplored(reveal), "Exploration memory remains after current vision leaves");
        Color32[] pixels = new Color32[128 * 128]; first.WriteMask(pixels);
        Check(pixels.Any(pixel => pixel.a == 155) && pixels.Any(pixel => pixel.a == 250), "Explored and unexplored areas use distinct fog opacity");
        foreach (NetworkMatchSpawner spawner in Object.FindObjectsByType<NetworkMatchSpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
        foreach (NetworkMapSpawner spawner in Object.FindObjectsByType<NetworkMapSpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
        foreach (NetworkPlayerEconomySpawner spawner in Object.FindObjectsByType<NetworkPlayerEconomySpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
        GameObject manager = Object.FindFirstObjectByType<FusionSessionLauncher>().gameObject;
        runner = manager.AddComponent<NetworkRunner>();
        var start = runner.StartGame(new StartGameArgs { GameMode = GameMode.Single, PlayerCount = 2 });
        double deadline = EditorApplication.timeSinceStartup + 15;
        while (!start.IsCompleted && EditorApplication.timeSinceStartup < deadline) yield return null;
        Check(start.IsCompleted && start.Result.Ok && runner.IsServer, "Fusion Single starts an authoritative local simulation without a Photon room");
        PlayerRef owner = runner.LocalPlayer, opponent = PlayerRef.FromIndex(1);
        if (opponent == owner) opponent = PlayerRef.FromIndex(2);
        Vector3 ownBase = Ground(GameObject.Find("Player1BaseSpawn").transform.position);
        Vector3 enemyBase = Ground(GameObject.Find("Player2BaseSpawn").transform.position);
        NetworkPlayerEconomy ownEconomy = Spawn("Assets/Prefabs/NetworkPlayerEconomy.prefab", Vector3.zero, owner).GetComponent<NetworkPlayerEconomy>();
        NetworkPlayerEconomy enemyEconomy = Spawn("Assets/Prefabs/NetworkPlayerEconomy.prefab", Vector3.zero, opponent).GetComponent<NetworkPlayerEconomy>();
        NetworkObject home = Spawn("Assets/Prefabs/MultiplayerBuildings/NetworkStronghold.prefab", ownBase, owner);
        NetworkObject enemyHome = Spawn("Assets/Prefabs/MultiplayerBuildings/NetworkStronghold.prefab", enemyBase, opponent);
        NetworkObject town = Spawn("Assets/Prefabs/MultiplayerBuildings/NetworkTownCenter.prefab", Ground(ownBase + new Vector3(12, 0, 8)), owner);
        Spawn("Assets/Prefabs/MultiplayerBuildings/NetworkBarracks.prefab", Ground(ownBase + new Vector3(-12, 0, 8)), owner);
        yield return Wait(1);
        StrongholdLevelController legacy = Object.FindObjectsByType<StrongholdLevelController>(FindObjectsSortMode.None).First(item => item.GetComponent<NetworkObject>() == null);
        Check(!legacy.CanUpgrade() && !legacy.GetComponent<BuildingSelection>().CanLocalPlayerControl &&
            !legacy.GetComponentInChildren<StrongholdVisualController>(true).gameObject.activeInHierarchy,
            "Legacy offline Stronghold visuals and upgrades stay separate from the network bases");
        Check(!ShaderUtil.ShaderHasError(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/TerrainFog.shader")), "URP terrain fog shader compiles without errors");
        StrongholdLevelController level = home.GetComponent<StrongholdLevelController>();
        NetworkStrongholdUpgrade upgrade = home.GetComponent<NetworkStrongholdUpgrade>();
        BaseExpansionController expansion = home.GetComponent<BaseExpansionController>();
        BaseFenceController fences = home.GetComponent<BaseFenceController>();
        int initialFenceCount = fences.SegmentCount;
        Check(upgrade.Level == 1 && level.CurrentLevel == 1 && level.CanApplyLevel(3), "Network Stronghold starts at Level 1 with valid cumulative Level 3 references");
        GameObject fencePrefab = Prefab(StrongholdSystemsSetup.FencePrefab);
        Check(fencePrefab.GetComponentsInChildren<LODGroup>(true).All(group => group.GetLODs().Last().screenRelativeTransitionHeight <= 0.01f),
            "Fence LOD remains visible from the RTS camera distance");
        Check(fences.IsConfigured && initialFenceCount > 0 && fences.GateCenters.Count == 8, "Inner and outer fences have four entrances each");
        Check(GatePaths(fences), "All eight starting entrances have complete NavMesh paths across them");
        Check(!home.GetComponentsInChildren<Collider>().Any(collider => collider.enabled && collider.transform.IsChildOf(home.transform.Find("Boundary fences (visual only)"))), "Generated fence segments are visual only and do not block units");
        Check(level.TryGetNextUpgradeCost(out ResourceCost cost), "Upgrade costs come from the configured ScriptableObject");
        int wood = ownEconomy.Wood, stone = ownEconomy.Stone, otherWood = enemyEconomy.Wood, otherStone = enemyEconomy.Stone;
        Check(upgrade.RequestUpgrade(), "Owned Stronghold sends the upgrade RPC");
        yield return Wait(0.4f);
        Check(upgrade.Level == 2 && ownEconomy.Wood == wood - cost.Wood && ownEconomy.Stone == stone - cost.Stone, "Host RPC upgrades to Level 2 and charges exactly the owner's cost");
        Check(enemyHome.GetComponent<NetworkStrongholdUpgrade>().Level == 1 && enemyEconomy.Wood == otherWood && enemyEconomy.Stone == otherStone, "Other owner's Stronghold level and resources remain unchanged");
        Check(!enemyHome.GetComponent<NetworkStrongholdUpgrade>().RequestUpgrade(), "Non-owner cannot submit an upgrade request");
        typeof(NetworkStrongholdUpgrade).GetMethod("RPC_Upgrade", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(upgrade, new object[] { 1, 1 });
        yield return Wait(0.2f);
        Check(upgrade.Level == 2 && ownEconomy.Wood == wood - cost.Wood, "Duplicate upgrade sequence does not charge or advance twice");
        // Establish the insufficient-balance fixture explicitly; prefab starting values are user-configurable.
        Check(ownEconomy.TrySpendResources(new ResourceCost(ownEconomy.Wood, ownEconomy.Stone, ownEconomy.Gold, ownEconomy.Food)),
            "Insufficient-balance fixture empties only its temporary owner wallet");
        wood = ownEconomy.Wood; stone = ownEconomy.Stone;
        upgrade.RequestUpgrade(); yield return Wait(0.3f);
        Check(upgrade.Level == 2 && ownEconomy.Wood == wood && ownEconomy.Stone == stone && !upgrade.RequestPending, "Insufficient resources reject the upgrade without losing resources");
        Check(level.TryGetNextUpgradeCost(out ResourceCost finalCost), "Level 2 exposes the existing Level 3 cost");
        ownEconomy.TryAddResource(ResourceType.Wood, finalCost.Wood); ownEconomy.TryAddResource(ResourceType.Stone, finalCost.Stone);
        upgrade.RequestUpgrade(); yield return Wait(0.8f);
        Check(upgrade.Level == 3 && level.CurrentLevel == 3 && expansion.CurrentLevel == 3, "Level 3 state and boundary expansion apply together");
        Transform visual = home.GetComponentInChildren<StrongholdVisualController>().transform;
        Check(visual.Find("Level1MainBuild").gameObject.activeSelf && visual.Find("Level2Additions").gameObject.activeSelf && visual.Find("Level3Additions").gameObject.activeSelf, "Level 1 and Level 2 buildings remain active after Level 3");
        Check(fences.SegmentCount > initialFenceCount && fences.GateCenters.Count == 8 && GatePaths(fences), "Expanded fences retain eight usable entrances inside terrain");
        wood = ownEconomy.Wood; stone = ownEconomy.Stone;
        upgrade.RequestUpgrade(); yield return Wait(0.2f);
        Check(upgrade.Level == 3 && ownEconomy.Wood == wood && ownEconomy.Stone == stone, "Level 3 rejects further upgrades without spending");
        NetworkBuildingProduction production = town.GetComponent<NetworkBuildingProduction>();
        UnitData workerData = AssetDatabase.LoadAssetAtPath<UnitData>("Assets/Data/Units/WorkerData.asset");
        NetworkObject workerPrefab = Prefab("Assets/Prefabs/NetworkWorkerUnit.prefab").GetComponent<NetworkObject>();
        int foodBefore = ownEconomy.Food;
        Check(!production.RequestProduction(workerData, enemyBase) && ownEconomy.Food == foodBefore,
            "Production in unseen terrain is rejected before spending or probing occupancy");
        Vector3 productionPoint = FreePosition(town.transform.position + Vector3.back * 10, workerPrefab);
        int workersBefore = FogEntity.Instances.Count(entity => entity.IsValid && entity.Owner == owner && entity.GetComponent<ResourceGathering>() != null);
        Check(production.RequestProduction(workerData, productionPoint), "Existing network production accepts a visible clear location");
        yield return Wait(workerData.productionTime + 0.5f);
        Check(ownEconomy.Food == foodBefore - workerData.costAmount &&
            FogEntity.Instances.Count(entity => entity.IsValid && entity.Owner == owner && entity.GetComponent<ResourceGathering>() != null) == workersBefore + 1,
            "Existing production still spawns the owned Worker and charges exactly once");
        NetworkObject builder = Spawn("Assets/Prefabs/NetworkBuilderUnit.prefab", Walkable(ownBase + new Vector3(-18, 0, -18)), owner);
        yield return Wait(0.4f);
        NetworkObject housePrefab = Prefab("Assets/Prefabs/MultiplayerBuildings/NetworkHouse.prefab").GetComponent<NetworkObject>();
        Building houseSettings = housePrefab.GetComponent<Building>();
        ownEconomy.TryAddResource(houseSettings.costType, houseSettings.buildCost);
        int capacity = ownEconomy.PopulationCapacity, otherCapacity = enemyEconomy.PopulationCapacity;
        builder.GetComponent<NetworkUnitMovement>().RequestHouse(FreePosition(builder.transform.position, housePrefab));
        double houseDeadline = EditorApplication.timeSinceStartup + houseSettings.buildTime + 12;
        while (ownEconomy.PopulationCapacity == capacity && EditorApplication.timeSinceStartup < houseDeadline) yield return null;
        Check(ownEconomy.PopulationCapacity == capacity + 5 && enemyEconomy.PopulationCapacity == otherCapacity,
            "Existing House construction still completes through the Host and grants only its owner +5 capacity");
        RTSFogOfWar fog = manager.GetComponent<RTSFogOfWar>();
        Check(fog.GetGrid(owner).IsVisible(ownBase) && !fog.GetGrid(owner).IsVisible(enemyBase), "Local player's base is visible while the opposing base remains unseen");
        NetworkObject[] soldiers = new NetworkObject[10];
        for (int i = 0; i < 9; i++)
            soldiers[i] = Spawn("Assets/Prefabs/NetworkSoldierUnit.prefab", Walkable(ownBase + new Vector3(-16 + i * 2.5f, 0, -16)), owner);
        yield return Wait(1.2f);
        StrongholdPatrolController patrol = home.GetComponent<StrongholdPatrolController>();
        Check(patrol.DesiredCount(5) == 0 && patrol.AssignedCount == 0, "Fewer than ten Soldiers do not start automatic patrol");
        soldiers[9] = Spawn("Assets/Prefabs/NetworkSoldierUnit.prefab", Walkable(ownBase + new Vector3(9, 0, -16)), owner);
        yield return Wait(1.4f);
        Check(patrol.Route.Count >= 3 && patrol.AssignedCount >= 2 && patrol.AssignedCount <= 3, "Ten Soldiers allocate 20–30 percent to a reachable Stronghold perimeter route");
        Spawn("Assets/Prefabs/NetworkWorkerUnit.prefab", Walkable(ownBase + new Vector3(0, 0, -20)), owner);
        Spawn("Assets/Prefabs/NetworkBuilderUnit.prefab", Walkable(ownBase + new Vector3(3, 0, -20)), owner);
        Spawn("Assets/Prefabs/NetworkArcherUnit.prefab", Walkable(ownBase + new Vector3(6, 0, -20)), owner);
        yield return Wait(1.1f);
        Check(patrol.AssignedCount <= 3 && patrol.DesiredCount(20) >= 4 && patrol.DesiredCount(20) <= 6, "Worker, Builder and Archer do not inflate the Soldier patrol quota");
        NetworkObject enemy = Spawn("Assets/Prefabs/NetworkSoldierUnit.prefab", Walkable(enemyBase + Vector3.back * 16), opponent);
        yield return Wait(0.4f);
        Check(!enemy.GetComponent<FogEntity>().IsLocallyVisible && !RTSFogOfWar.CanSee(soldiers[0].gameObject, enemy.gameObject), "Unseen enemy is hidden and rejected by authoritative visibility queries");
        Check(enemy.GetComponentsInChildren<Canvas>().All(canvas => !canvas.enabled), "Hidden enemy health canvases are disabled locally");
        soldiers[0].GetComponent<NetworkUnitMovement>().RequestAttack(enemy.GetComponent<UnitHealth>());
        yield return Wait(0.2f);
        Check(!soldiers[0].GetComponent<AttackTarget>().HasTarget, "A direct attack command cannot acquire an unseen enemy");
        NetworkUnitMovement guard = soldiers.Select(soldier => soldier.GetComponent<NetworkUnitMovement>()).First(soldier => soldier.IsAutoPatrolling);
        enemy.GetComponent<NavMeshAgent>().Warp(Walkable(guard.transform.position + Vector3.forward * 4));
        yield return Wait(0.9f);
        Check(enemy.GetComponent<FogEntity>().IsLocallyVisible && guard.GetComponent<AttackTarget>().HasTarget, "Patrolling Soldier detects a visible threat while moving and enters existing combat");
        enemy.GetComponent<NavMeshAgent>().Warp(Walkable(enemyBase + Vector3.back * 16));
        yield return Wait(0.6f);
        Check(guard.IsAutoPatrolling && !guard.GetComponent<AttackTarget>().HasTarget, "Guard drops an unseen/distant target and retains its patrol assignment");
        guard.RequestMove(Walkable(guard.transform.position + Vector3.left * 4)); yield return Wait(0.3f);
        Check(!guard.IsAutoPatrolling && !guard.CanAcceptAutomaticOrder, "Manual movement overrides patrol and starts the reassignment cooldown");
        yield return Wait(1.1f);
        Check(!guard.IsAutoPatrolling, "Patrol reconciliation does not immediately overwrite the manual order");
        soldiers[8].GetComponent<UnitHealth>().TakeDamage(9999); yield return Wait(1.2f);
        Check(patrol.AssignedCount == 0, "A Soldier death below the threshold removes automatic patrol assignments");
        Camera.main.GetComponent<RTSCameraController>().FocusBase(ownBase, enemyBase);
        yield return Wait(0.2f);
        Vector3 baseViewport = Camera.main.WorldToViewportPoint(ownBase);
        Check(baseViewport.z > 0 && baseViewport.x > 0.15f && baseViewport.x < 0.85f && baseViewport.y > 0.15f && baseViewport.y < 0.85f,
            "Actual RTS camera keeps the base in frame after map-bound clamping");
        ScreenCapture.CaptureScreenshot("STRONGHOLD_PREVIEW.png"); yield return Wait(0.5f);
        results.Add("NOT RUN: two-machine Host/Client replication, delayed RPC delivery and late join snapshot.");
        var shutdown = runner.Shutdown(); while (!shutdown.IsCompleted) yield return null;
    }
}
#endif
