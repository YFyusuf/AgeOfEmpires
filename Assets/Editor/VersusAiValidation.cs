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

// End-to-end checks of the "vs AI + build menu" update in a real single-player session (MainWorld):
// session start through the launcher, computer opponent activity, new buildings, cavalry and balance.
// Menu: RTS/Validation/Run Versus AI Checks   Batch: -executeMethod VersusAiValidation.RunBatch
[InitializeOnLoad]
public static class VersusAiValidation
{
    private const string Key = "RTS.VersusAiValidation";
    private const string BatchKey = "RTS.VersusAiValidation.Batch";
    private const string Report = "VERSUS_AI_VALIDATION.txt";
    private static IEnumerator routine, waiting;
    private static readonly List<string> results = new();
    private static bool failed;

    static VersusAiValidation()
    {
        EditorApplication.playModeStateChanged += change =>
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            { results.Clear(); failed = false; routine = Run(); EditorApplication.update += Tick; }
        };
    }

    [MenuItem("RTS/Validation/Run Versus AI Checks")]
    public static void Start()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        EditorSceneManager.OpenScene("Assets/Scenes/MainWorld.unity");
        SessionState.SetBool(Key, true);
        MainMenuPlayModeStart.BypassNextPlay();
        EditorApplication.EnterPlaymode();
    }

    public static void RunBatch() { SessionState.SetBool(BatchKey, true); Start(); }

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
        Debug.Log("Versus AI validation:\n" + string.Join("\n", results));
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

    private static void Info(string message) => results.Add("INFO " + message);

    private static List<FogEntity> Owned(NetworkRunner runner, PlayerRef player) =>
        AiPlayerQueries.Owned(runner, player).Where(AiPlayerQueries.IsAlive).ToList();

    private static int CountUnits(NetworkRunner runner, PlayerRef player, string name) =>
        Owned(runner, player).Count(e => e.GetComponent<UnitSelection>()?.Data?.unitName == name);

    private static Vector3 FreeSite(Vector3 center, float radius, Vector2 half, NetworkObject prefab, NetworkRunner runner, PlayerRef owner)
    {
        List<Bounds> footprints = BaseFenceController.BuildingFootprints();
        for (int ring = 0; ring < 6; ring++) for (int i = 0; i < 24; i++)
        {
            float angle = i * Mathf.PI * 2f / 24f;
            Vector3 candidate = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (radius + ring * 3f);
            candidate.y = Terrain.activeTerrain.SampleHeight(candidate) + Terrain.activeTerrain.transform.position.y;
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1f, NavMesh.AllAreas)) continue;
            if (!NetworkSpawnPosition.IsClear(hit.position, prefab) || BaseFenceController.OverlapsBuilding(hit.position, half + Vector2.one, footprints)) continue;
            if (!RTSFogOfWar.CanSee(runner, owner, hit.position)) continue;
            return hit.position;
        }
        throw new Exception("No free site near " + center);
    }

    private static IEnumerator Run()
    {
        Application.targetFrameRate = 60; // headless runs otherwise render thousands of frames per Fusion tick
        yield return Wait(0.5f);

        // ---- Static content ----
        BuildingCatalog catalog = BuildingCatalog.Instance;
        Check(catalog != null && catalog.Options.Count == 4 && catalog.Options.All(o => o.prefab != null && o.Settings != null),
            "Build menu catalog has House, Stable, Catapult Tower and Farm");
        Check(catalog.Options.All(o => o.Settings.grantsPopulationCapacity && o.Settings.populationCapacityBonus == 5),
            "Every buildable building grants +5 population");
        GameObject soldier = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/NetworkSoldierUnit.prefab");
        GameObject worker = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/NetworkWorkerUnit.prefab");
        GameObject builderPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/NetworkBuilderUnit.prefab");
        GameObject cavalryPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/NetworkCavalryUnit.prefab");
        Check(soldier.GetComponent<UnitCombat>().AttackDamage == 32 && worker.GetComponent<UnitCombat>().AttackDamage < 32 &&
              builderPrefab.GetComponent<UnitCombat>() != null && worker.GetComponent<AutoAttack>() != null,
            "All units can fight; Soldiers hit hardest (32 vs worker 6)");
        Check(cavalryPrefab != null && cavalryPrefab.GetComponent<UnitHealth>().MaxHealth > soldier.GetComponent<UnitHealth>().MaxHealth &&
              cavalryPrefab.GetComponent<HorseGait>() != null, "Cavalry prefab exists with more health than a Soldier");

        // ---- Session through the real launcher ----
        FusionSessionLauncher launcher = Object.FindFirstObjectByType<FusionSessionLauncher>();
        launcher.BeginVersusAI(AiDifficulty.Hard);
        NetworkRunner runner = null;
        yield return WaitUntil(() => (runner = launcher.GetComponent<NetworkRunner>()) != null && runner.IsRunning && MatchPlayers.HasBot, 20f);
        Check(runner != null && runner.IsRunning && runner.IsServer && MatchPlayers.HasBot, "NEW GAME starts a single-player session with a computer opponent");
        PlayerRef me = runner.LocalPlayer, bot = MatchPlayers.Bot;
        yield return WaitUntil(() => AiPlayerQueries.Stronghold(runner, me) != null && AiPlayerQueries.Stronghold(runner, bot) != null &&
                                     NetworkPlayerEconomy.Find(runner, bot) != null && NetworkPlayerEconomy.Find(runner, bot).IsPopulationInitialized, 30f);
        Check(AiPlayerQueries.Stronghold(runner, bot) != null, "Computer opponent gets its own base and economy");
        Check(launcher.GetComponent<AiOpponentController>() != null, "Computer opponent controller is running");
        UnitHealth myStronghold = AiPlayerQueries.Stronghold(runner, me).GetComponent<UnitHealth>();
        Check(myStronghold.MaxHealth == 3000, $"Stronghold is tougher (3000 HP per building, now {myStronghold.MaxHealth})");
        float started = Time.time;
        yield return Wait(3f);
        foreach (PlayerRef player in new[] { me, bot })
        {
            Vector3 basePos = AiPlayerQueries.BasePosition(runner, player).Value;
            ResourceNode[] all = Object.FindObjectsByType<ResourceNode>(FindObjectsSortMode.None);
            int visible = all.Count(n => RTSFogOfWar.CanSee(runner, player, n.transform.position));
            float nearest = all.Select(n => Vector3.Distance(n.transform.position, basePos)).DefaultIfEmpty(-1).Min();
            FogEntity strongholdFog = AiPlayerQueries.Stronghold(runner, player).GetComponent<FogEntity>();
            List<FogEntity> owned = Owned(runner, player);
            Info($"Fog {(player == me ? "player" : "bot")}: base {basePos}, nodes {all.Length}, visible {visible}, nearest node {nearest:0} m, " +
                 $"stronghold sight {strongholdFog.SightRadius:0}, owned {owned.Count}, base visible {RTSFogOfWar.CanSee(runner, player, basePos)}");
            NetworkBuildingProduction townCenter = owned.Select(e => e.GetComponent<NetworkBuildingProduction>())
                .FirstOrDefault(p => p != null && p.GetComponent<UnitProduction>().AvailableUnits.Any(u => u.unitName == "Worker"));
            if (townCenter != null)
            {
                Bounds b = new Bounds(townCenter.transform.position, Vector3.one);
                foreach (Renderer r in townCenter.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                bool provided = townCenter.GetComponent<SpawnPositionProvider>().TryGetSpawnPosition(out Vector3 pos);
                Info($"  Town Center at {townCenter.transform.position}, bounds {b.size}, provider {provided} {pos}, visible {RTSFogOfWar.CanSee(runner, player, townCenter.transform.position)}" +
                     (provided ? $", queue check: {townCenter.TryQueueOnHost(townCenter.GetComponent<UnitProduction>().AvailableUnits.First(u => u.unitName == "Worker"), pos) ?? "ok"}" : ""));
            }
        }
        if (Environment.GetEnvironmentVariable("RTS_VSAI_DIAG") == "1") yield break;

        // ---- Stable placed by a Builder through the same path as the build menu ----
        NetworkPlayerEconomy economy = NetworkPlayerEconomy.Find(runner, me);
        yield return WaitUntil(() => economy.IsPopulationInitialized, 10f);
        Vector3 home = AiPlayerQueries.BasePosition(runner, me).Value;
        BuildingConstruction builder = AiPlayerQueries.IdleBuilders(runner, me).First();
        int stableIndex = catalog.IndexOf("stable");
        BuildingCatalog.Option stableOption = catalog.Get(stableIndex);
        Vector3 stableSite = FreeSite(builder.transform.position, 10f, stableOption.Settings.footprintHalfSize, stableOption.prefab, runner, me);
        int wood = economy.Wood, gold = economy.Gold;
        string error = builder.GetComponent<NetworkUnitMovement>().TryStartBuildOnHost(stableIndex, stableSite);
        Check(error == null, "Builder starts a Stable from the build menu option" + (error != null ? $" ({error})" : ""));
        Check(economy.Wood == wood - stableOption.Cost.Wood && economy.Gold == gold - stableOption.Cost.Gold,
            $"Stable charges its multi-resource price ({UiFactory.CostText(stableOption.Cost)})");
        string blocked = builder.GetComponent<NetworkUnitMovement>().TryStartBuildOnHost(stableIndex, stableSite);
        Check(blocked != null, "A second building on the same spot is rejected: " + blocked);

        // ---- Farm income + population ----
        int capacity = economy.PopulationCapacity;
        BuildingCatalog.Option farmOption = catalog.Get(catalog.IndexOf("farm"));
        Vector3 farmSite = FreeSite(home, 20f, farmOption.Settings.footprintHalfSize, farmOption.prefab, runner, me);
        NetworkObject farm = runner.Spawn(farmOption.prefab, farmSite, Quaternion.identity, me);
        yield return Wait(0.3f);
        farm.GetComponent<Building>().CompleteConstruction();
        Check(economy.PopulationCapacity == capacity + 5, "Completed Farm adds +5 population capacity");
        int food = economy.Food;
        yield return WaitUntil(() => economy.Food >= food + 6, 8f);
        Check(economy.Food >= food + 6, "Farm produces Food over time");

        // ---- Catapult Tower hits an enemy in range ----
        BuildingCatalog.Option catapultOption = catalog.Get(catalog.IndexOf("catapult_tower"));
        Vector3 catapultSite = FreeSite(home, 24f, catapultOption.Settings.footprintHalfSize, catapultOption.prefab, runner, me);
        NetworkObject catapult = runner.Spawn(catapultOption.prefab, catapultSite, Quaternion.identity, me);
        yield return Wait(0.3f);
        catapult.GetComponent<Building>().CompleteConstruction();
        Vector3 away = (catapultSite - home); away.y = 0; away = away.normalized;
        Vector3 enemyPoint = catapultSite + away * 14f;
        NavMesh.SamplePosition(enemyPoint, out NavMeshHit enemyHit, 6f, NavMesh.AllAreas);
        NetworkObject dummy = runner.Spawn(soldier.GetComponent<NetworkObject>(), enemyHit.position, Quaternion.identity, bot);
        UnitHealth dummyHealth = dummy.GetComponent<UnitHealth>();
        yield return WaitUntil(() => dummy == null || !dummy.IsValid || dummyHealth.CurrentHealth < dummyHealth.MaxHealth, 15f);
        Check(dummy == null || !dummy.IsValid || dummyHealth.CurrentHealth < dummyHealth.MaxHealth, "Catapult Tower hurls boulders at enemies in range");
        if (dummy != null && dummy.IsValid) runner.Despawn(dummy);

        // ---- Cavalry from the finished Stable ----
        Building stable = null;
        yield return WaitUntil(() => (stable = Object.FindObjectsByType<Building>(FindObjectsSortMode.None)
            .FirstOrDefault(b => b.buildingName == "Stable" && b.GetComponent<NetworkObject>().InputAuthority == me)) != null && stable.isBuilt, 70f);
        Check(stable != null && stable.isBuilt, "Builder walks to the Stable site and finishes construction");
        UnitData cavalryData = AssetDatabase.LoadAssetAtPath<UnitData>("Assets/Data/Units/CavalryData.asset");
        string queueError = "no spawn position";
        for (int attempt = 0; attempt < 10 && queueError != null; attempt++)
            if (stable.GetComponent<SpawnPositionProvider>().TryGetSpawnPosition(out Vector3 spawn))
                queueError = stable.GetComponent<NetworkBuildingProduction>().TryQueueOnHost(cavalryData, spawn);
        Check(queueError == null, "Stable trains Cavalry" + (queueError != null ? $" ({queueError})" : ""));
        yield return WaitUntil(() => CountUnits(runner, me, "Cavalry") > 0, 10f);
        Check(CountUnits(runner, me, "Cavalry") == 1 && UnitRoster.Capture(runner, me).Cavalry == 1, "Cavalry appears and is counted in the army panel");

        // ---- Computer opponent plays ----
        NetworkPlayerEconomy botEconomy = NetworkPlayerEconomy.Find(runner, bot);
        yield return WaitUntil(() => Time.time - started > 75f, 90f);
        int gatherers = Owned(runner, bot).Count(e => e.GetComponent<ResourceGathering>()?.IsGathering ?? false);
        int botBuildings = Owned(runner, bot).Count(e => e.GetComponent<Building>() != null);
        UnitRoster botArmy = UnitRoster.Capture(runner, bot);
        Info($"Bot after {Time.time - started:0}s: pop {botEconomy.Population}/{botEconomy.PopulationCapacity}, workers {botArmy.Workers}, " +
             $"builders {botArmy.Builders}, soldiers {botArmy.Soldiers}, archers {botArmy.Archers}, cavalry {botArmy.Cavalry}, gathering {gatherers}, buildings {botBuildings}");
        Check(gatherers >= 3, "Computer opponent sends its workers to gather");
        Check(botEconomy.Population > 7, "Computer opponent trains new units");
        Check(botBuildings >= 1, "Computer opponent constructs buildings");

        yield return WaitUntil(() => Time.time - started > 175f, 120f);
        Vector3 myBase = AiPlayerQueries.BasePosition(runner, me).Value;
        float closest = Owned(runner, bot).Where(e => { string n = e.GetComponent<UnitSelection>()?.Data?.unitName; return n == "Soldier" || n == "Archer" || n == "Cavalry"; })
            .Select(e => Vector3.Distance(e.transform.position, myBase)).DefaultIfEmpty(float.MaxValue).Min();
        botArmy = UnitRoster.Capture(runner, bot);
        Info($"Bot after {Time.time - started:0}s: military {botArmy.Military}, closest to my base {closest:0} m, my Stronghold {myStronghold.CurrentHealth}/{myStronghold.MaxHealth}");
        Check(botArmy.Military > 0, "Computer opponent builds an army");
        float baseDistance = Vector3.Distance(myBase, AiPlayerQueries.BasePosition(runner, bot).Value);
        Check(closest < baseDistance * 0.75f, "Computer opponent sends an attack wave towards the player");
    }
}
#endif
