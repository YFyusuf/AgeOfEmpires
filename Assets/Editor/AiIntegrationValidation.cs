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
using UnityEngine.UI;
using Object=UnityEngine.Object;

[InitializeOnLoad] public static class AiIntegrationValidation
{
    private const string Key="RTS.AiIntegrationValidation";
    private const string GameplayOnly="RTS.AiGameplayValidation";
    private static IEnumerator routine,wait;
    private static readonly List<string> results=new();
    static AiIntegrationValidation(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key,false)){results.Clear();routine=Run();EditorApplication.update+=Tick;}};}
    [MenuItem("RTS/Validation/Run AI Integration Checks")]
    public static void Start(){SessionState.SetBool(GameplayOnly,false);Begin();}
    [MenuItem("RTS/Validation/Run AI Gameplay Checks")]
    public static void StartGameplay(){SessionState.SetBool(GameplayOnly,true);Begin();}
    private static void Begin(){if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play first.");SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();}
    private static void Tick()
    {
        try{if(wait!=null){if(wait.MoveNext())return;wait=null;}if(routine.MoveNext()){if(routine.Current is IEnumerator nested)wait=nested;return;}}
        catch(Exception exception){results.Add("FAIL "+exception.Message);Debug.LogException(exception);}
        Directory.CreateDirectory("evaluation");File.WriteAllLines(SessionState.GetBool(GameplayOnly,false)?"evaluation/unity_gameplay_checks.txt":"evaluation/unity_checks.txt",results);
        Debug.Log("AI integration checks:\n"+string.Join("\n",results));
        EditorApplication.update-=Tick;SessionState.SetBool(Key,false);EditorApplication.ExitPlaymode();
    }
    private static IEnumerator Wait(float seconds){double until=EditorApplication.timeSinceStartup+seconds;while(EditorApplication.timeSinceStartup<until)yield return null;}
    private static void Check(bool value,string message){if(!value)throw new Exception(message);results.Add("PASS "+message);}
    private static NetworkObject Prefab(string path)=>AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<NetworkObject>();
    private static Vector3 Ground(Vector3 point){point.y=Terrain.activeTerrain.SampleHeight(point)+Terrain.activeTerrain.transform.position.y;return point;}
    private static AiActionPlan Plan(AiAction action)=>new AiActionPlan{plan_id=Guid.NewGuid().ToString("N"),snapshot_version="validation",summary="Controlled validator test",confidence=1,reason="Deterministic gameplay test",estimated_cost="75 Wood",evidence="Real UnitData",source_ids=Array.Empty<string>(),actions=new[]{action}};
    private static void Stage(AiCommanderService service,PlayerRef owner,AiActionPlan plan)=>typeof(AiCommanderService).GetMethod("StagePlan",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(service,new object[]{owner,plan});
    [Serializable] private class EvalItem {public string id;public AiActionPlan plan;}
    [Serializable] private class EvalInput {public EvalItem[] items;}
    [Serializable] private class EvalResult {public int total_actions,rejected_actions;public string[] reasons;}
    private static IEnumerator Run()
    {
        yield return Wait(.5f);
        foreach(var component in Object.FindObjectsByType<NetworkMatchSpawner>(FindObjectsSortMode.None))component.enabled=false;
        foreach(var component in Object.FindObjectsByType<NetworkMapSpawner>(FindObjectsSortMode.None))component.enabled=false;
        foreach(var component in Object.FindObjectsByType<NetworkPlayerEconomySpawner>(FindObjectsSortMode.None))component.enabled=false;
        FusionSessionLauncher launcher=Object.FindFirstObjectByType<FusionSessionLauncher>();
        NetworkRunner runner=launcher.gameObject.AddComponent<NetworkRunner>();
        var started=runner.StartGame(new StartGameArgs{GameMode=GameMode.Single,PlayerCount=2});while(!started.IsCompleted)yield return null;
        Check(started.Result.Ok,"Fusion Single starts for local AI integration checks");
        PlayerRef owner=runner.LocalPlayer,other=PlayerRef.FromIndex(owner==PlayerRef.FromIndex(1)?2:1);
        NetworkPlayerEconomy economy=runner.Spawn(Prefab("Assets/Prefabs/NetworkPlayerEconomy.prefab"),Vector3.zero,Quaternion.identity,owner).GetComponent<NetworkPlayerEconomy>();
        Vector3 center=Ground(GameObject.Find("Player1BaseSpawn").transform.position),far=Ground(GameObject.Find("Player2BaseSpawn").transform.position);
        NetworkObject home=runner.Spawn(Prefab("Assets/Prefabs/MultiplayerBuildings/NetworkStronghold.prefab"),center,Quaternion.identity,owner);
        NetworkObject town=runner.Spawn(Prefab("Assets/Prefabs/MultiplayerBuildings/NetworkTownCenter.prefab"),Ground(center+new Vector3(12,0,8)),Quaternion.identity,owner);
        NetworkObject barracks=runner.Spawn(Prefab("Assets/Prefabs/MultiplayerBuildings/NetworkBarracks.prefab"),Ground(center+new Vector3(-12,0,8)),Quaternion.identity,owner);
        NetworkMatchSpawner source=launcher.GetComponent<NetworkMatchSpawner>();List<Vector3> used=new();
        for(int type=0;type<4;type++)
        {
            NetworkObject prefab=source.GetUnitPrefab((RTSUnitKind)type);
            Check(NetworkSpawnPosition.TryFindNearBase(prefab,center+new Vector3(type*3,0,-16),center,Terrain.activeTerrain,used,out Vector3 point),"Owned AI fixture has valid navigation");
            NetworkObject unit=runner.Spawn(prefab,point,Quaternion.identity,owner);used.Add(point);if(unit.GetComponent<AutoAttack>()!=null)unit.GetComponent<AutoAttack>().enabled=false;
        }
        NetworkObject hidden=runner.Spawn(source.GetUnitPrefab(RTSUnitKind.Soldier),Ground(far+Vector3.back*15),Quaternion.identity,other);
        hidden.GetComponent<AutoAttack>().enabled=false;economy.InitializeStartingPopulation(4);
        yield return Wait(.5f);
        AiSafeSnapshot snapshot=AiSafeSnapshot.Capture(runner,owner);
        Check(snapshot.own_units.Length==4 && snapshot.buildings.Length==3 && snapshot.resources.wood==economy.Wood,"Safe snapshot uses real owned units, buildings and actual wallet");
        Check(snapshot.visible_enemies.All(enemy=>enemy.id!=hidden.Id.Raw),"Host removes the unseen enemy before Python/model access");
        string safe=JsonUtility.ToJson(snapshot);
        Check(!safe.Contains("opponent_economy") && !safe.Contains("DemoSessionControls"),"Snapshot has no enemy economy or debug authority fields");
        Directory.CreateDirectory("ai/.local");File.WriteAllText("ai/.local/live-snapshot.json",safe);
        Check(home.GetComponent<NetworkUnitState>()!=null && home.GetComponent<UnitHealth>().CurrentHealth==1500 && barracks.GetComponent<UnitHealth>().CurrentHealth==800,"Core building health/team/network state components are configured and spawned");
        Check(UnitCombat.CounterDamage(20,"Soldier","Archer")==25 && UnitCombat.CounterDamage(20,"Archer","Soldier")==20,"Soldier versus Archer counter is deterministic");
        AiAction training=new(){action_type="TRAIN_UNIT",unit_type="Soldier",count=1,actor_ids=Array.Empty<uint>(),target_id=barracks.Id.Raw,building_type="",reason="Test normal queue"};
        AiActionPlan plan=Plan(training);
        Check(AiPlanSchema.Parse(JsonUtility.ToJson(plan)).actions.Length==1,"C# strict schema accepts a real supported plan");
        bool denied=false;try{AiPlanSchema.Parse(JsonUtility.ToJson(plan).Replace("TRAIN_UNIT","GRANT_RESOURCES"));}catch{denied=true;}Check(denied,"C# schema rejects demo/resource-grant action types");
        denied=false;try{AiPlanSchema.Parse(JsonUtility.ToJson(plan).Replace("\"confidence\":1", "\"player_id\":2,\"confidence\":1"));}catch{denied=true;}Check(denied,"C# schema rejects unknown player identity properties");
        Check(GameActionValidator.Validate(runner,owner,plan)==null,"Current actual production plan passes Host validation");
        int balance=economy.Wood;economy.TrySpendResources(ResourceCost.FromSingle(ResourceType.Wood,balance));
        Check(GameActionValidator.Validate(runner,owner,plan)!=null,"Stale plan is rejected after actual resources are spent");economy.TryAddResource(ResourceType.Wood,balance);
        training.count=20;Check(GameActionValidator.Validate(runner,owner,plan)!=null,"Population overflow is rejected without reservation");training.count=1;
        training.target_id=hidden.Id.Raw;Check(GameActionValidator.Validate(runner,owner,plan)!=null,"Foreign production target is rejected");training.target_id=barracks.Id.Raw;
        NetworkObject soldier=UnitSelection.ActiveUnits.First(unit=>unit.NetworkObject!=null&&unit.NetworkObject.InputAuthority==owner&&unit.Data.unitName=="Soldier").NetworkObject;
        AiAction attack=new(){action_type="ATTACK_TARGET",unit_type="",building_type="",actor_ids=new[]{soldier.Id.Raw},target_id=hidden.Id.Raw,reason="Forbidden hidden target"};
        Check(GameActionValidator.Validate(runner,owner,Plan(attack))!=null,"Attack against a fog-hidden target is rejected");
        AiCommanderService service=launcher.GetComponent<AiCommanderService>();string response=null;service.Response+=text=>response=text;
        Stage(service,owner,plan);int population=economy.Population;balance=economy.Wood;
        service.Send("Reject",planId:plan.plan_id);yield return Wait(.3f);
        Check(response!=null && response.Contains("Rejected by player") && economy.Wood==balance && economy.Population==population,"Host Reject leaves real resources/population unchanged");
        response=null;service.Send("Approve",planId:plan.plan_id);yield return Wait(.3f);
        Check(response!=null && response.Contains("already consumed"),"Rejected plan cannot be replayed as approval");
        plan.plan_id=Guid.NewGuid().ToString("N");Stage(service,owner,plan);response=null;service.Send("Approve",planId:plan.plan_id);yield return Wait(.3f);
        Check(response!=null && response.Contains("Applied:") && economy.Wood==balance-75 && economy.Population==population+1,"Host Approve queues normal paid training and reserves real population once");
        response=null;service.Send("Approve",planId:plan.plan_id);yield return Wait(.3f);
        Check(response!=null && response.Contains("already consumed") && economy.Population==population+1,"Double approval cannot execute twice");
        yield return Wait(2.5f);Check(UnitRoster.Capture(runner,owner).Soldiers==2,"Approved training completes through existing NetworkBuildingProduction");
        if(SessionState.GetBool(GameplayOnly,false))
        {
            yield return Gameplay(runner,owner,other,economy,home,town,barracks,source,center);
            var localShutdown=runner.Shutdown();while(!localShutdown.IsCompleted)yield return null;
            yield break;
        }
        response=null;service.Send("Ask","Kaynaklarımı, ordumu ve görünür düşmanları incele. Mevcut Barracks binamı ve Soldier maliyetini araçlarla doğrula. Oyun kurallarına da bak. Yalnız bir Soldier üretimi için TRAIN_UNIT planı öner; diğer eylemleri ekleme.");
        double limit=EditorApplication.timeSinceStartup+250;while(response==null && EditorApplication.timeSinceStartup<limit)yield return null;
        Check(response!=null,"Unity receives a real asynchronous Gateway/Ollama reply through the Host service");
        AiGatewayReply real=JsonUtility.FromJson<AiGatewayReply>(response);
        Check(real.plan!=null && string.IsNullOrEmpty(real.error),"Real model returns a schema-valid ActionPlan to Unity");
        Check(real.tool_calls!=null && real.tool_calls.Distinct().Count()>=3,"Real model dynamically selects at least three distinct MCP tools");
        File.WriteAllText("evaluation/unity_model_reply.json",response);
        Check(real.plan.actions.Length==1 && real.plan.actions[0].action_type=="TRAIN_UNIT" && real.plan.actions[0].unit_type=="Soldier" && real.plan.actions[0].count==1 && GameActionValidator.Validate(runner,owner,real.plan)==null,"Real LLM plan identifies the correct owned producer and is gameplay-valid");
        int before=economy.Wood;response=null;service.Send("Approve",planId:real.plan.plan_id);yield return Wait(.3f);
        Check(response!=null&&response.Contains("Applied:")&&economy.Wood==before-75,"Actual LLM-generated plan is approved through the real paid Host production path");
        yield return Wait(2.5f);Check(UnitRoster.Capture(runner,owner).Soldiers==3,"Actual approved LLM plan creates the third real Soldier after normal production time");
        Transform canvas=Object.FindFirstObjectByType<RTSPlayerHUD>().transform.Find("Player HUD");
        canvas.Find("AI COMMANDER").GetComponent<Button>().onClick.Invoke();yield return Wait(.3f);
        ScreenCapture.CaptureScreenshot("evaluation/AI_COMMANDER_PREVIEW.png");yield return Wait(.4f);
        // Optional real-model batch; while waiting Unity keeps simulating normally.
        if(File.Exists("ai/.local/evaluation.requested"))
        {
            double batchDeadline=EditorApplication.timeSinceStartup+1000;
            while(!File.Exists("ai/.local/evaluation.done")&&EditorApplication.timeSinceStartup<batchDeadline)yield return null;
            Check(File.Exists("ai/.local/evaluation.done"),"Real-model ten-prompt batch completed while Unity remained responsive");
            EvalInput input=JsonUtility.FromJson<EvalInput>(File.ReadAllText("evaluation/plans.json"));
            int total=0,rejected=0;List<string> reasons=new();
            foreach(EvalItem item in input.items)foreach(AiAction action in item.plan.actions)
            {
                total++;string error=GameActionValidator.Validate(runner,owner,Plan(action));
                if(error!=null){rejected++;reasons.Add(item.id+": "+error);}
            }
            File.WriteAllText("evaluation/unity_evaluation.json",JsonUtility.ToJson(new EvalResult{total_actions=total,rejected_actions=rejected,reasons=reasons.ToArray()},true));
        }
        results.Add("NOT RUN: real two-instance Host/Client RPC delivery/isolation, replicated Victory/Defeat, physical deposit trip, EXE launch.");
        var shutdown=runner.Shutdown();while(!shutdown.IsCompleted)yield return null;
    }
    private static IEnumerator Gameplay(NetworkRunner runner,PlayerRef owner,PlayerRef other,NetworkPlayerEconomy economy,NetworkObject home,NetworkObject town,NetworkObject barracks,NetworkMatchSpawner source,Vector3 center)
    {
        NetworkObject soldier=UnitSelection.ActiveUnits.First(unit=>unit.NetworkObject!=null&&unit.NetworkObject.IsValid&&unit.NetworkObject.InputAuthority==owner&&unit.Data.unitName=="Soldier").NetworkObject;
        NetworkObject archer=UnitSelection.ActiveUnits.First(unit=>unit.NetworkObject!=null&&unit.NetworkObject.IsValid&&unit.NetworkObject.InputAuthority==owner&&unit.Data.unitName=="Archer").NetworkObject;
        AiAction move=new(){action_type="MOVE_GROUP",unit_type="",building_type="",actor_ids=new[]{soldier.Id.Raw,archer.Id.Raw},reason="Actual formation test",x=center.x,y=center.y,z=center.z-24};
        Check(GameActionValidator.Execute(runner,owner,Plan(move)).StartsWith("Applied:"),"MOVE_GROUP executes the existing two-unit formation/movement path");
        double until=EditorApplication.timeSinceStartup+.5;while(EditorApplication.timeSinceStartup<until)yield return null;
        Check(soldier.GetComponent<UnityEngine.AI.NavMeshAgent>().hasPath || soldier.GetComponent<UnitMovement>().HasReachedDestination,"Approved group movement has normal navigation state");
        move.x=float.NaN;Check(GameActionValidator.Validate(runner,owner,Plan(move))!=null,"NaN movement coordinates are rejected");
        List<Vector3> occupied=UnitSelection.ActiveUnits.Where(unit=>unit.NetworkObject!=null&&unit.NetworkObject.IsValid).Select(unit=>unit.transform.position).ToList();
        NetworkObject prefab=source.GetUnitPrefab(RTSUnitKind.Soldier);
        Check(NetworkSpawnPosition.TryFindNearBase(prefab,center+Vector3.back*20,center,Terrain.activeTerrain,occupied,out Vector3 enemyPoint),"Visible combat fixture has a distinct walkable location");
        NetworkObject enemy=runner.Spawn(prefab,enemyPoint,Quaternion.identity,other);enemy.GetComponent<AutoAttack>().enabled=false;
        AiAction attack=new(){action_type="ATTACK_TARGET",unit_type="",building_type="",actor_ids=new[]{soldier.Id.Raw},target_id=enemy.Id.Raw,reason="Visible combat test"};
        Check(GameActionValidator.Execute(runner,owner,Plan(attack)).StartsWith("Applied:") && soldier.GetComponent<AttackTarget>().Target==enemy.GetComponent<UnitHealth>(),"ATTACK_TARGET uses the existing command against a currently visible enemy");
        until=EditorApplication.timeSinceStartup+8;while(enemy!=null&&enemy.IsValid&&enemy.GetComponent<UnitHealth>().CurrentHealth==100&&EditorApplication.timeSinceStartup<until)yield return null;
        Check(enemy==null || !enemy.IsValid || enemy.GetComponent<UnitHealth>().CurrentHealth<100,"Approved visible attack inflicts actual authoritative combat damage");
        if(enemy!=null&&enemy.IsValid)enemy.GetComponent<UnitHealth>().TakeDamage(99999);
        NetworkObject builder=UnitSelection.ActiveUnits.First(unit=>unit.NetworkObject!=null&&unit.NetworkObject.IsValid&&unit.NetworkObject.InputAuthority==owner&&unit.Data.unitName=="Builder").NetworkObject;
        NetworkObject housePrefab=Object.FindFirstObjectByType<RTSBuildingController>().NetworkHousePrefab;
        Check(NetworkSpawnPosition.TryFindNearBase(housePrefab,center+new Vector3(20,0,-18),center,Terrain.activeTerrain,occupied,out Vector3 housePoint),"House test location passes the existing clear/NavMesh checks");
        AiAction build=new(){action_type="BUILD",unit_type="",building_type="House",actor_ids=new[]{builder.Id.Raw},reason="Normal Builder construction",x=housePoint.x,y=housePoint.y,z=housePoint.z};
        int wood=economy.Wood,capacity=economy.PopulationCapacity;
        Check(GameActionValidator.Execute(runner,owner,Plan(build)).StartsWith("Applied:") && economy.Wood==wood-housePrefab.GetComponent<Building>().buildCost,"BUILD House spends the real normal cost and starts Builder construction");
        until=EditorApplication.timeSinceStartup+30;while(economy.PopulationCapacity==capacity&&EditorApplication.timeSinceStartup<until)yield return null;
        Check(economy.PopulationCapacity==capacity+5,"Approved House completes normally and adds five real capacity");
        StrongholdLevelController level=home.GetComponent<StrongholdLevelController>();level.TryGetNextUpgradeCost(out ResourceCost cost);wood=economy.Wood;int stone=economy.Stone;
        AiAction upgrade=new(){action_type="UPGRADE_STRONGHOLD",unit_type="",building_type="",actor_ids=Array.Empty<uint>(),target_id=home.Id.Raw,reason="Normal paid progression"};
        Check(GameActionValidator.Execute(runner,owner,Plan(upgrade)).StartsWith("Applied:") && level.CurrentLevel==2 && economy.Wood==wood-cost.Wood && economy.Stone==stone-cost.Stone,"UPGRADE_STRONGHOLD uses the existing paid Level 2 path");
        Check(GameActionValidator.Execute(runner,owner,Plan(upgrade)).StartsWith("Applied:") && level.CurrentLevel==3,"Normal progression reaches Level 3 through the AI adapter");
        Check(GameActionValidator.Validate(runner,owner,Plan(upgrade))!=null,"Upgrading beyond the maximum level is rejected");
        int population=economy.Population;town.GetComponent<UnitHealth>().TakeDamage(99999);
        Check(!town.IsValid && economy.Population==population,"Building death despawns the real structure without reducing unit population");
        Check(!MatchResultService.IsCoreDefeated(7,6)&&!MatchResultService.IsCoreDefeated(7,4)&&MatchResultService.IsCoreDefeated(7,0)&&!MatchResultService.IsCoreDefeated(3,0),"Match objective requires all three observed core types destroyed, not just Stronghold");
        results.Add("NOT RUN: actual two-peer terminal match result replication or remote Client action RPCs.");
    }
}
#endif

