#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

// Play-mode checks for: archer towers (garrison, health pool, target redirect, volley, leaving, collapse),
// Stronghold segments (one building per level), nearest-enemy auto attack, the Stronghold defeat rule and
// demo spawn grouping. Uses a Fusion Single session (no Photon room). Fog is removed for this run because
// a Single session only simulates the local player's vision; fog behaviour has its own validation.
// Menu: RTS/Validation/Run Archer Tower Checks   Batch: -executeMethod ArcherTowerValidation.RunBatch
[InitializeOnLoad]
public static class ArcherTowerValidation
{
    private const string Key = "RTS.ArcherTowerValidation";
    private const string BatchKey = "RTS.ArcherTowerValidation.Batch";
    private const string Report = "ARCHER_TOWER_VALIDATION.txt";
    private static IEnumerator routine;
    private static IEnumerator waiting;
    private static readonly List<string> results = new();
    private static NetworkRunner runner;
    private static bool failed;

    static ArcherTowerValidation()
    {
        EditorApplication.playModeStateChanged += change =>
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            { results.Clear(); failed = false; routine = Run(); EditorApplication.update += Tick; }
        };
    }

    [MenuItem("RTS/Validation/Run Archer Tower Checks")]
    public static void Start()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != "Assets/Scenes/MainWorld.unity") throw new InvalidOperationException("Open MainWorld.");
        SessionState.SetBool(Key, true);
        MainMenuPlayModeStart.BypassNextPlay(); EditorApplication.EnterPlaymode();
    }

    public static void RunBatch()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainWorld.unity");
        SessionState.SetBool(BatchKey, true);
        Start();
    }

    private static void Tick()
    {
        try
        {
            if (waiting != null) { if (waiting.MoveNext()) return; waiting = null; }
            if (routine.MoveNext()) { if (routine.Current is IEnumerator nested) waiting = nested; return; }
        }
        catch (Exception exception) { failed = true; results.Add("FAIL " + exception.Message); Debug.LogException(exception); }
        EditorApplication.update -= Tick;
        File.WriteAllLines(Report, results);
        Debug.Log("Archer tower validation:\n" + string.Join("\n", results));
        SessionState.SetBool(Key, false);
        if (SessionState.GetBool(BatchKey, false)) { SessionState.SetBool(BatchKey, false); EditorApplication.Exit(failed ? 1 : 0); }
        else EditorApplication.ExitPlaymode();
    }

    private static IEnumerator Wait(float seconds)
    { double deadline = EditorApplication.timeSinceStartup + seconds; while (EditorApplication.timeSinceStartup < deadline) yield return null; }

    private static IEnumerator WaitUntil(Func<bool> condition, float timeout)
    { double deadline = EditorApplication.timeSinceStartup + timeout; while (!condition() && EditorApplication.timeSinceStartup < deadline) yield return null; }

    private static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); results.Add("PASS " + message); }

    private static Vector3 Ground(Vector3 point)
    { point.y = Terrain.activeTerrain.SampleHeight(point) + Terrain.activeTerrain.transform.position.y; return point; }

    private static NetworkObject Spawn(string path, Vector3 position, PlayerRef owner) =>
        runner.Spawn(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<NetworkObject>(), position, Quaternion.identity, owner);

    private static Vector3 FreePosition(Vector3 center, string prefabPath)
    {
        NetworkObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<NetworkObject>();
        for (int ring = 0; ring < 8; ring++) for (int i = 0; i < 16; i++)
        {
            float angle = i * Mathf.PI * 2f / 16;
            Vector3 candidate = Ground(center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * ring * 2.5f);
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1f, NavMesh.AllAreas) && NetworkSpawnPosition.IsClear(hit.position, prefab)) return hit.position;
        }
        throw new Exception("No clear fixture position near " + center);
    }

    private static List<ArcherTower> Towers(PlayerRef owner) =>
        Object.FindObjectsByType<ArcherTower>(FindObjectsSortMode.None).Where(t => t.Object != null && t.Object.IsValid && t.Object.InputAuthority == owner).ToList();

    private static IEnumerator Run()
    {
        const string archerPath = "Assets/Prefabs/NetworkArcherUnit.prefab";
        const string soldierPath = "Assets/Prefabs/NetworkSoldierUnit.prefab";
        Application.targetFrameRate = 60; // headless runs otherwise render thousands of frames per Fusion tick
        yield return Wait(0.5f);

        // Pure layout check first (no session needed).
        SpawnClusterLayout cluster = new SpawnClusterLayout(new[] { 3, 0, 4, 2 });
        Vector3[] workers = Enumerable.Range(0, 3).Select(i => cluster.Position(Vector3.zero, 0, i)).ToArray();
        Vector3[] soldiers = Enumerable.Range(0, 4).Select(i => cluster.Position(Vector3.zero, 2, i)).ToArray();
        Check(workers.Max(p => p.x) < soldiers.Min(p => p.x) - 3f, "Demo spawns put each unit type in its own block (no mixing)");

        foreach (RTSFogOfWar fog in Object.FindObjectsByType<RTSFogOfWar>(FindObjectsSortMode.None)) Object.DestroyImmediate(fog);
        foreach (NetworkMatchSpawner spawner in Object.FindObjectsByType<NetworkMatchSpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
        foreach (NetworkMapSpawner spawner in Object.FindObjectsByType<NetworkMapSpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
        foreach (NetworkPlayerEconomySpawner spawner in Object.FindObjectsByType<NetworkPlayerEconomySpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
        GameObject manager = Object.FindFirstObjectByType<FusionSessionLauncher>().gameObject;
        runner = manager.AddComponent<NetworkRunner>();
        var start = runner.StartGame(new StartGameArgs { GameMode = GameMode.Single, PlayerCount = 2 });
        double deadline = EditorApplication.timeSinceStartup + 15;
        while (!start.IsCompleted && EditorApplication.timeSinceStartup < deadline) yield return null;
        Check(start.IsCompleted && start.Result.Ok && runner.IsServer, "Fusion Single session started");

        PlayerRef owner = runner.LocalPlayer, opponent = PlayerRef.FromIndex(1);
        if (opponent == owner) opponent = PlayerRef.FromIndex(2);
        Vector3 ownBase = Ground(GameObject.Find("Player1BaseSpawn").transform.position);
        Vector3 enemyBase = Ground(GameObject.Find("Player2BaseSpawn").transform.position);
        NetworkPlayerEconomy ownEconomy = Spawn("Assets/Prefabs/NetworkPlayerEconomy.prefab", Vector3.zero, owner).GetComponent<NetworkPlayerEconomy>();
        Spawn("Assets/Prefabs/NetworkPlayerEconomy.prefab", Vector3.zero, opponent);
        NetworkObject home = Spawn("Assets/Prefabs/MultiplayerBuildings/NetworkStronghold.prefab", ownBase, owner);
        Spawn("Assets/Prefabs/MultiplayerBuildings/NetworkStronghold.prefab", enemyBase, opponent);
        yield return Wait(1f);

        // ---- Stronghold: one building per level ----
        UnitHealth homeHealth = home.GetComponent<UnitHealth>();
        StrongholdSegmentHealth segments = home.GetComponent<StrongholdSegmentHealth>();
        NetworkStrongholdUpgrade upgrade = home.GetComponent<NetworkStrongholdUpgrade>();
        Transform visualRoot = home.GetComponentInChildren<StrongholdVisualController>(true).transform;
        Check(segments != null && homeHealth.MaxHealth == segments.HealthPerBuilding && segments.StandingBuildings == 1,
            "Level 1 Stronghold = one building worth of health");
        ownEconomy.TryAddResource(ResourceType.Wood, 5000); ownEconomy.TryAddResource(ResourceType.Stone, 5000);
        upgrade.RequestUpgrade();
        yield return WaitUntil(() => upgrade.Level == 2 && !upgrade.RequestPending, 3f);
        upgrade.RequestUpgrade();
        yield return WaitUntil(() => upgrade.Level == 3 && !upgrade.RequestPending, 3f);
        int share = segments.HealthPerBuilding;
        Check(upgrade.Level == 3 && homeHealth.MaxHealth == 3 * share && homeHealth.CurrentHealth == 3 * share && segments.StandingBuildings == 3,
            "Level 3 Stronghold = three buildings, each adds the same health (" + share + ")");
        homeHealth.TakeDamage(share + 10);
        Check(segments.StandingBuildings == 2 && !visualRoot.Find("Level3Additions").gameObject.activeSelf && visualRoot.Find("Level2Additions").gameObject.activeSelf,
            "Losing one building's worth of health collapses the Level 3 building first");
        homeHealth.TakeDamage(share);
        Check(segments.StandingBuildings == 1 && !visualRoot.Find("Level2Additions").gameObject.activeSelf && home.IsValid,
            "Second collapse removes the Level 2 building; the Stronghold still stands");

        // ---- Archer towers ----
        List<NetworkUnitMovement> archers = new();
        for (int i = 0; i < 4; i++)
            archers.Add(Spawn(archerPath, FreePosition(ownBase + new Vector3(-4 + i * 2.6f, 0, -28f), archerPath), owner).GetComponent<NetworkUnitMovement>());
        yield return WaitUntil(() => archers.All(a => a != null && a.IsSheltered), 40f);
        if (!archers.All(a => a.IsSheltered))
            foreach (NetworkUnitMovement a in archers)
            {
                NavMeshAgent agent = a.GetComponent<NavMeshAgent>();
                results.Add($"  archer {a.Object.Id} sheltered={a.IsSheltered} pos={a.transform.position} agent={agent.enabled} onMesh={agent.isOnNavMesh} " +
                    $"dest={agent.destination} remaining={agent.remainingDistance} path={agent.pathStatus} canAuto={a.CanAcceptAutomaticOrder} stopped={agent.isStopped} speed={agent.speed} vel={agent.velocity} ts={Time.timeScale} t={Time.time} tick={runner.Tick} sim={runner.IsRunning}/{runner.Mode} upd={agent.updatePosition} " +
                    $"towers=[{string.Join("; ", Towers(owner).Select(t => t.transform.position + " entrance " + t.Entrance + " free " + t.FreeSlots))}]");
            }
        Check(archers.All(a => a.IsSheltered), "Idle archers walk to archer towers and enter them");
        List<ArcherTower> towers = Towers(owner);
        Check(towers.Count == 2 && towers.Sum(t => t.Occupants.Count) == 4 && towers.All(t => t.Occupants.Count <= ArcherTower.MaxCapacity),
            "4 archers -> 2 towers (3 per tower): the tower count follows the archer count");
        Check(archers.All(a => a.GetComponent<FogEntity>().IsConcealed && !a.GetComponent<NavMeshAgent>().enabled),
            "Archers inside a tower are hidden and their NavMeshAgent is off");
        Check(archers.All(a => a.GetComponent<RangedCombat>().Range > 10f), "Archers inside a tower get extra range");
        yield return Wait(0.3f);
        Check(archers.All(a => towers.Any(t => { Vector3 d = a.transform.position - t.transform.position; d.y = 0f; return d.magnitude < 1f; })),
            "Sheltered archers really sit inside their tower (networked teleport)");
        yield return Wait(0.2f);
        ArcherTower full = towers.First(t => t.Occupants.Count == 3);
        int archerMax = archers[0].GetComponent<UnitHealth>().MaxHealth;
        Check(full.Health.MaxHealth == 3 * archerMax && full.Health.CurrentHealth == 3 * archerMax,
            $"Tower health = sum of the archers inside ({3 * archerMax})");

        NetworkObject enemySoldier = Spawn(soldierPath, FreePosition(enemyBase + Vector3.back * 16f, soldierPath), opponent);
        yield return Wait(0.2f);
        AttackTarget enemyAttack = enemySoldier.GetComponent<AttackTarget>();
        enemyAttack.SetTarget(full.Occupants[0]);
        Check(enemyAttack.Target == full.Health, "Attacking a garrisoned archer targets its tower instead");
        enemyAttack.CancelAttack();

        int before = full.Health.CurrentHealth;
        UnitHealth firstArcher = full.Occupants[0];
        full.Health.TakeDamage(archerMax + 20);
        yield return Wait(0.3f);
        Check(firstArcher == null && full.Occupants.Count == 2 && full.Health.CurrentHealth == before - archerMax - 20,
            "Tower damage is taken by the archers inside (first archer dies, the rest spills over)");

        ArcherTower partial = towers.First(t => t != full);
        NetworkUnitMovement leaving = partial.Occupants[0].GetComponent<NetworkUnitMovement>();
        leaving.RequestMove(Ground(ownBase + new Vector3(0, 0, -30f)));
        yield return Wait(0.3f);
        Check(!leaving.IsSheltered && leaving.GetComponent<NavMeshAgent>().enabled && !leaving.GetComponent<FogEntity>().IsConcealed,
            "A direct move order brings an archer out of its tower");

        // ---- Nearest enemy auto attack + tower volley ----
        Vector3 outward = full.transform.position - ownBase; outward.y = 0f;
        Vector3 nearTower = full.transform.position + outward.normalized * 7f;
        enemySoldier.GetComponent<AttackTarget>().CancelAttack();
        NetworkObject raider = Spawn(soldierPath, FreePosition(nearTower, soldierPath), opponent); // idle next to the tower
        AttackTarget raiderAttack = raider.GetComponent<AttackTarget>();
        UnitHealth soldierHealth = raider.GetComponent<UnitHealth>();
        yield return WaitUntil(() => raiderAttack.HasTarget, 10f);
        Check(raiderAttack.Target != null && raiderAttack.Target.GetComponent<ArcherTower>() != null,
            "An idle soldier automatically attacks the nearest enemy element (a tower here)");
        yield return WaitUntil(() => soldierHealth == null || soldierHealth.CurrentHealth < soldierHealth.MaxHealth, 10f);
        if (soldierHealth != null && soldierHealth.CurrentHealth >= soldierHealth.MaxHealth)
        {
            RangedCombat bow = full.Occupants.Count > 0 ? full.Occupants[0].GetComponent<RangedCombat>() : null;
            UnitHealth found = CombatTargeting.FindNearestEnemy(full.gameObject, full.transform.position, bow != null ? bow.Range - 1f : 13f);
            results.Add($"  occupants={full.Occupants.Count} range={(bow != null ? bow.Range : -1)} raiderDist={CombatGeometry.DistanceTo(full.transform.position, soldierHealth):0.0} " +
                $"archerDist={(bow != null ? CombatGeometry.DistanceTo(bow.transform.position, soldierHealth) : -1):0.0} found={(found != null ? found.name : "null")} " +
                $"arrows={Object.FindObjectsByType<ArrowProjectile>(FindObjectsSortMode.None).Length} volley={full.GetComponent<GarrisonVolley>()?.enabled} aiming={(bow != null && bow.IsAiming)}");
        }
        Check(soldierHealth == null || soldierHealth.CurrentHealth < soldierHealth.MaxHealth, "Archers inside a tower shoot nearby enemies");

        NetworkObject fullObject = full.Object;
        full.Health.TakeDamage(100000);
        yield return Wait(0.5f);
        Check(fullObject == null || !fullObject.IsValid, "A tower whose archers all die is destroyed");

        // ---- Defeat: the Stronghold falls with its last building ----
        NetworkMatchOutcome outcome = ownEconomy.GetComponent<NetworkMatchOutcome>();
        Check(!outcome.Defeated, "No defeat while the Stronghold still stands");
        homeHealth.TakeDamage(100000);
        yield return Wait(0.5f);
        Check(home == null || !home.IsValid, "The Stronghold is destroyed together with its last building");
        Check(outcome.Defeated, "Losing the Stronghold defeats its owner");
        runner.Shutdown();
        yield return Wait(0.5f);
    }
}
#endif
