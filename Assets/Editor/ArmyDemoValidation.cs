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
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ArmyDemoValidation
{
    private const string Key = "RTS.ArmyDemoValidation";
    private static IEnumerator routine, waiting;
    private static readonly List<string> results = new();
    private static NetworkRunner runner;
    private static int sequence;
    static ArmyDemoValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            { results.Clear(); sequence = 0; routine = Run(); waiting = null; EditorApplication.update += Tick; }
        };
    }
    [MenuItem("RTS/Validation/Run Army and Demo Panel Checks")]
    public static void Start()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != "Assets/Scenes/MainWorld.unity") throw new InvalidOperationException("Open MainWorld.");
        SessionState.SetBool(Key, true); MainMenuPlayModeStart.BypassNextPlay(); EditorApplication.EnterPlaymode();
    }
    private static void Tick()
    {
        try
        {
            if (waiting != null) { if (waiting.MoveNext()) return; waiting = null; }
            if (routine.MoveNext()) { if (routine.Current is IEnumerator nested) waiting = nested; return; }
        }
        catch (Exception exception) { results.Add("FAIL " + exception.Message); Debug.LogException(exception); }
        EditorApplication.update -= Tick;
        File.WriteAllLines("ARMY_DEMO_VALIDATION.txt", results);
        Debug.Log("Army/Demo checks:\n" + string.Join("\n", results));
        SessionState.SetBool(Key, false); EditorApplication.ExitPlaymode();
    }
    private static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); results.Add("PASS " + message); }
    private static IEnumerator Wait(float seconds)
    { double end = EditorApplication.timeSinceStartup + seconds; while (EditorApplication.timeSinceStartup < end) yield return null; }
    private static NetworkObject Prefab(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<NetworkObject>();
    private static Vector3 Ground(Vector3 position)
    { position.y = Terrain.activeTerrain.SampleHeight(position) + Terrain.activeTerrain.transform.position.y; return position; }
    private static NetworkObject Spawn(NetworkObject prefab, Vector3 position, PlayerRef owner) => runner.Spawn(prefab, position, Quaternion.identity, owner);
    private static void RefreshArmy(RTSPlayerHUD hud) => typeof(RTSPlayerHUD).GetMethod("RefreshArmy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
    private static Text[] Labels(GameObject root) => root.GetComponentsInChildren<Text>(true);
    private static bool Overlaps(RectTransform a, RectTransform b)
    {
        Vector3[] ac = new Vector3[4], bc = new Vector3[4]; a.GetWorldCorners(ac); b.GetWorldCorners(bc);
        return new Rect(ac[0], ac[2] - ac[0]).Overlaps(new Rect(bc[0], bc[2] - bc[0]));
    }
    private static IEnumerator Run()
    {
        yield return Wait(0.5f);
        Check(!RTSDemoPanel.TryAmount("bad", out _) && !RTSDemoPanel.TryAmount("-1", out _) &&
            !RTSDemoPanel.TryAmount("9999999999999999", out _) && RTSDemoPanel.TryAmount("7500", out int parsed) && parsed == 7500,
            "Numeric entry rejects text, negatives and overflow without throwing");
        ResourceWallet wallet = new ResourceWallet(new ResourceCost(int.MaxValue, 2, 3, 4));
        Check(!wallet.TryAdd(new ResourceCost(1, 10, 10, 10)) && wallet.Wood == int.MaxValue && wallet.Stone == 2,
            "Bulk resource addition is atomic when any field would overflow");
        Check(wallet.TrySet(new ResourceCost(10, 20, 30, 40)) && wallet.TrySpend(new ResourceCost(1, 2, 3, 4)) && wallet.Wood == 9,
            "Set updates the same ResourceWallet used by normal spending");
        foreach (NetworkMatchSpawner component in Object.FindObjectsByType<NetworkMatchSpawner>(FindObjectsSortMode.None)) component.enabled = false;
        foreach (NetworkMapSpawner component in Object.FindObjectsByType<NetworkMapSpawner>(FindObjectsSortMode.None)) component.enabled = false;
        foreach (NetworkPlayerEconomySpawner component in Object.FindObjectsByType<NetworkPlayerEconomySpawner>(FindObjectsSortMode.None)) component.enabled = false;
        FusionSessionLauncher launcher = Object.FindFirstObjectByType<FusionSessionLauncher>();
        runner = launcher.gameObject.AddComponent<NetworkRunner>();
        var start = runner.StartGame(new StartGameArgs { GameMode = GameMode.Single, PlayerCount = 2 });
        while (!start.IsCompleted) yield return null;
        Check(start.Result.Ok && runner.IsServer, "Fusion Single starts without creating a Photon room");
        PlayerRef owner = runner.LocalPlayer, other = PlayerRef.FromIndex(1);
        if (other == owner) other = PlayerRef.FromIndex(2);
        NetworkPlayerEconomy economy = Spawn(Prefab("Assets/Prefabs/NetworkPlayerEconomy.prefab"), Vector3.zero, owner).GetComponent<NetworkPlayerEconomy>();
        NetworkPlayerEconomy otherEconomy = Spawn(Prefab("Assets/Prefabs/NetworkPlayerEconomy.prefab"), Vector3.zero, other).GetComponent<NetworkPlayerEconomy>();
        Vector3 center = Ground(GameObject.Find("Player1BaseSpawn").transform.position);
        Vector3 otherBase = Ground(GameObject.Find("Player2BaseSpawn").transform.position);
        NetworkObject home = Spawn(Prefab("Assets/Prefabs/MultiplayerBuildings/NetworkStronghold.prefab"), center, owner);
        NetworkObject barracks = Spawn(Prefab("Assets/Prefabs/MultiplayerBuildings/NetworkBarracks.prefab"), Ground(center + new Vector3(-12,0,8)), owner);
        NetworkMatchSpawner spawner = launcher.GetComponent<NetworkMatchSpawner>();
        List<Vector3> occupied = new();
        int[] initial = { 3, 2, 1, 1 };
        for (int kind = 0; kind < 4; kind++) for (int i = 0; i < initial[kind]; i++)
        {
            NetworkObject prefab = spawner.GetUnitPrefab((RTSUnitKind)kind);
            Check(NetworkSpawnPosition.TryFindNearBase(prefab, center + new Vector3(-5 + occupied.Count * 2.5f,0,-16), center, Terrain.activeTerrain, occupied, out Vector3 point), "Fixture unit receives a distinct valid NavMesh position");
            Spawn(prefab, point, owner); occupied.Add(point);
        }
        Spawn(spawner.GetUnitPrefab(RTSUnitKind.Soldier), Ground(otherBase + Vector3.back * 14), other);
        economy.InitializeStartingPopulation(7); otherEconomy.InitializeStartingPopulation(1);
        yield return Wait(0.5f);
        RTSPlayerHUD hud = Object.FindFirstObjectByType<RTSPlayerHUD>();
        Transform canvas = hud.transform.Find("Player HUD");
        GameObject army = canvas.Find("Army and population").gameObject;
        GameObject resources = canvas.Find("Resources").gameObject;
        UnitRoster counts = UnitRoster.Capture(runner, owner);
        Check(counts.Workers == 3 && counts.Builders == 2 && counts.Soldiers == 1 && counts.Archers == 1 && counts.Total == 7,
            "Initial army census is exactly 3 Worker, 2 Builder, 1 Soldier, 1 Archer");
        Check(UnitRoster.Capture(runner, other).Soldiers == 1 && counts.Total == 7, "Visible or hidden foreign-owned units are excluded from the local census");
        Check(Labels(army).Any(label => label.text == "Population: 7 / 10"), "Army footer reads the real network population 7 / 10");
        Check(!Overlaps(army.GetComponent<RectTransform>(), resources.GetComponent<RectTransform>()), "Resource and army panels do not overlap");
        canvas.Find("Toggle resources").GetComponent<Button>().onClick.Invoke();
        Check(!resources.activeSelf && army.activeSelf, "Closing resources does not close the army panel");
        canvas.Find("Toggle army").GetComponent<Button>().onClick.Invoke();
        Check(!army.activeSelf, "Army toggle closes its own panel");
        canvas.Find("Toggle army").GetComponent<Button>().onClick.Invoke();
        canvas.Find("Toggle resources").GetComponent<Button>().onClick.Invoke();
        Check(army.activeSelf && resources.activeSelf, "Both panels can remain open independently");
        FogEntity ownUnit = UnitSelection.ActiveUnits.First(unit => unit.NetworkObject != null && unit.NetworkObject.IsValid && unit.NetworkObject.InputAuthority == owner).GetComponent<FogEntity>();
        ownUnit.SetVisible(false); RefreshArmy(hud);
        Check(UnitRoster.Capture(runner, owner).Total == 7, "Own units remain counted when their fog visuals are hidden");
        ownUnit.SetVisible(true);
        economy.TryReservePopulation(); RefreshArmy(hud);
        Check(UnitRoster.Capture(runner, owner).Total == 7 && Labels(army).Any(label => label.text == "Population: 8 / 10"),
            "A population reservation changes only the footer, not living type counts");
        economy.ReleasePopulation();
        DemoSessionControls controls = launcher.GetComponent<DemoSessionControls>();
        DemoMode.SetEditorEnabled(false);
        int initialWood = economy.Wood;
        Check(!controls.ApplyResources(++sequence, owner, new ResourceCost(5000,5000,5000,5000), false, out _) && economy.Wood == initialWood,
            "Normal mode rejects demo resource commands");
        Check(!economy.TryDemoCapacity(50), "Normal mode also rejects the economy's demo capacity entry point");
        DemoMode.SetEditorEnabled(true); yield return Wait(0.4f);
        int resourceSequence = ++sequence;
        Check(controls.ApplyResources(resourceSequence, owner, new ResourceCost(5000,5000,5000,5000), false, out _), "Enabled Host can Set all four actual resources to 5000");
        Check(economy.Wood == 5000 && economy.Stone == 5000 && economy.Gold == 5000 && economy.Food == 5000 && Labels(resources).Any(label => label.text == "5,000" || label.text == "5.000"),
            "Network balances and resource HUD show the same updated wallet values");
        yield return Wait(0.4f);
        Check(!controls.ApplyResources(resourceSequence, owner, new ResourceCost(1000,0,0,0), true, out _) && economy.Wood == 5000,
            "Replayed request id cannot apply resources twice");
        Check(controls.ApplyResources(++sequence, owner, new ResourceCost(1000,0,0,0), true, out _) && economy.Wood == 6000,
            "Add mode adds to the current balance instead of replacing it");
        Check(!controls.ApplyResources(++sequence, owner, new ResourceCost(1000,0,0,0), true, out _) && economy.Wood == 6000,
            "Rapid repeated clicks are rate limited");
        yield return Wait(0.4f);
        Check(!controls.ApplyResources(++sequence, owner, new ResourceCost(int.MaxValue,100,0,0), true, out _) && economy.Wood == 6000 && economy.Stone == 5000,
            "Overflow is rejected without partially changing other resources");
        yield return Wait(0.4f);
        int otherWood = otherEconomy.Wood;
        Check(!controls.ApplyResources(++sequence, other, new ResourceCost(1,1,1,1), false, out _) && otherEconomy.Wood == otherWood,
            "Disconnected/unknown target players cannot be modified");
        yield return Wait(0.4f);
        Check(!controls.ApplyCapacity(++sequence, owner, 6, out _) && economy.PopulationCapacity == 10, "Capacity cannot drop below living/reserved population");
        yield return Wait(0.4f);
        Check(controls.ApplyCapacity(++sequence, owner, 50, out _) && economy.PopulationCapacity == 50 && otherEconomy.PopulationCapacity == 10,
            "Capacity 50 applies only to the chosen economy");
        yield return Wait(0.4f);
        Check(!controls.SpawnUnits(++sequence, owner, new[] {0,0,51,0}, out _) && economy.Population == 7, "Oversized batches are rejected before any population is reserved");
        yield return Wait(0.4f);
        int spawnSequence = ++sequence;
        Check(controls.SpawnUnits(spawnSequence, owner, new[] {0,0,10,0}, out _) && controls.IsBusy && UnitRoster.Capture(runner, owner).Soldiers == 1,
            "Demo batch starts asynchronously without ghost unit counts");
        double deadline = EditorApplication.timeSinceStartup + 12;
        while (controls.IsBusy && EditorApplication.timeSinceStartup < deadline) yield return null;
        yield return Wait(0.4f);
        counts = UnitRoster.Capture(runner, owner);
        Check(!controls.IsBusy && counts.Soldiers == 11 && counts.Total == 17 && economy.Population == 17 && economy.PopulationCapacity == 50,
            "Ten additional real Soldiers produce 11 Soldiers and population 17 / 50");
        Check(economy.Wood == 6000 && economy.Food == 5000 && otherEconomy.Wood == otherWood && otherEconomy.Population == 1,
            "Demo spawns are free and do not alter the other owner's resources or population");
        NetworkObject[] ownSoldiers = UnitSelection.ActiveUnits.Where(unit => unit.NetworkObject != null && unit.NetworkObject.IsValid && unit.NetworkObject.InputAuthority == owner && unit.Data.unitName == "Soldier").Select(unit => unit.NetworkObject).ToArray();
        Check(ownSoldiers.All(unit => unit.GetComponent<NavMeshAgent>().isOnNavMesh && unit.GetComponent<NetworkUnitMovement>() != null),
            "Every demo Soldier has valid navigation and the existing network movement component");
        bool separated = true;
        for (int i = 0; i < ownSoldiers.Length; i++) for (int j = i+1; j < ownSoldiers.Length; j++)
            if ((ownSoldiers[i].transform.position - ownSoldiers[j].transform.position).sqrMagnitude < 1f) separated = false;
        Check(separated, "New Soldiers do not occupy the same spawn position");
        Check(!controls.SpawnUnits(spawnSequence, owner, new[] {0,0,10,0}, out _) && economy.Population == 17,
            "Replaying a completed spawn request cannot create a second batch");
        yield return Wait(1.2f);
        StrongholdPatrolController patrol = home.GetComponent<StrongholdPatrolController>();
        Check(patrol.DesiredCount(counts.Soldiers) >= 2 && patrol.DesiredCount(counts.Soldiers) <= 3,
            "The existing patrol threshold uses the total 11 living Soldiers");
        ownSoldiers.Last().GetComponent<UnitHealth>().TakeDamage(9999); yield return Wait(0.4f);
        Check(UnitRoster.Capture(runner, owner).Soldiers == 10 && economy.Population == 16, "Soldier death reduces both the living census and normal network population");
        UnitData soldierData = AssetDatabase.LoadAssetAtPath<UnitData>("Assets/Data/Units/SoldierData.asset");
        NetworkObject soldierPrefab = spawner.GetUnitPrefab(RTSUnitKind.Soldier);
        List<Vector3> used = UnitSelection.ActiveUnits.Where(unit => unit.NetworkObject != null && unit.NetworkObject.IsValid).Select(unit => unit.transform.position).ToList();
        Check(NetworkSpawnPosition.TryFindNearBase(soldierPrefab, center + Vector3.back * 24, center, Terrain.activeTerrain, used, out Vector3 productionPoint), "Normal production fixture has a free walkable position");
        int woodBeforeProduction = economy.Wood;
        Check(barracks.GetComponent<NetworkBuildingProduction>().RequestProduction(soldierData, productionPoint), "Normal Barracks still accepts production using the edited wallet");
        Check(economy.Population == 17 && UnitRoster.Capture(runner, owner).Soldiers == 10 && economy.Wood == woodBeforeProduction - soldierData.costAmount,
            "Queued normal production reserves population without prematurely increasing Soldier count");
        yield return Wait(soldierData.productionTime + 0.5f);
        Check(UnitRoster.Capture(runner, owner).Soldiers == 11 && economy.Population == 17, "Completed normal production updates the real roster once");
        NetworkObject house = Spawn(Prefab("Assets/Prefabs/MultiplayerBuildings/NetworkHouse.prefab"), Ground(center + new Vector3(-20,0,-24)), owner);
        house.GetComponent<Building>().constructionStarted = true; house.GetComponent<Building>().CompleteConstruction();
        yield return Wait(0.4f);
        Check(economy.PopulationCapacity == 55 && Labels(army).Any(label => label.text == "Population: 17 / 55"), "House completion still adds +5 capacity and refreshes the army footer");
        StrongholdLevelController level = home.GetComponent<StrongholdLevelController>(); level.TryGetNextUpgradeCost(out ResourceCost upgradeCost);
        int upgradeWood = economy.Wood, upgradeStone = economy.Stone;
        DemoMode.SetEditorEnabled(false);
        Check(home.GetComponent<NetworkStrongholdUpgrade>().RequestUpgrade(), "Normal Stronghold upgrade remains usable after demo mode is switched off");
        yield return Wait(0.4f);
        Check(level.CurrentLevel == 2 && economy.Wood == upgradeWood-upgradeCost.Wood && economy.Stone == upgradeStone-upgradeCost.Stone,
            "Stronghold spends the updated actual wallet, not a HUD-only balance");
        Check(!controls.SpawnUnits(++sequence, owner, new[] {0,0,1,0}, out _) && !economy.TryDemoResources(new ResourceCost(1,1,1,1), false),
            "Switching demo mode off closes both spawn and direct economy test entry points");
        DemoMode.SetEditorEnabled(true); yield return Wait(0.4f);
        GameObject demo = canvas.Find("Demo controls").gameObject;
        canvas.Find("Toggle demo").GetComponent<Button>().onClick.Invoke(); yield return Wait(0.2f);
        Check(demo.activeSelf && !Overlaps(demo.GetComponent<RectTransform>(), army.GetComponent<RectTransform>()) && !Overlaps(demo.GetComponent<RectTransform>(), resources.GetComponent<RectTransform>()),
            "Demo, resource and army panels can be open without overlapping");
        ScreenCapture.CaptureScreenshot("ARMY_DEMO_PREVIEW.png"); yield return Wait(0.4f);
        DemoMode.SetEditorEnabled(false);
        results.Add("NOT RUN: real two-machine Host/Client replication, Client command rejection and Player 2 mutation through a connected Host selector.");
        var shutdown = runner.Shutdown(); while (!shutdown.IsCompleted) yield return null;
    }
}
#endif
