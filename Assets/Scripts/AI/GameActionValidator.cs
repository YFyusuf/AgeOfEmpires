using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;
using UnityEngine.AI;

// Deterministic authority-side rules, independent of prompts and the demo console.
public static class GameActionValidator
{
    public static string PreviewCost(NetworkRunner runner,PlayerRef owner,AiActionPlan plan)
    {
        long wood=0,stone=0,gold=0,food=0;
        foreach(AiAction action in plan.actions)
        {
            ResourceCost cost=default;int multiplier=1;
            if(action.action_type=="TRAIN_UNIT" && Enum.TryParse(action.unit_type,out RTSUnitKind kind))
            {
                UnitData data=runner.GetComponent<NetworkMatchSpawner>()?.GetUnitPrefab(kind)?.GetComponent<UnitSelection>()?.Data;
                if(data==null)return "Unknown unit cost.";
                cost=ResourceCost.FromSingle(data.costType,data.costAmount);multiplier=action.count;
            }
            else if(action.action_type=="UPGRADE_STRONGHOLD")
            {
                NetworkObject home=Find(runner,action.target_id);
                if(!Owned(home,runner,owner))return "Upgrade cost unavailable for an unowned target.";
                home.GetComponent<StrongholdLevelController>()?.TryGetNextUpgradeCost(out cost);
            }
            else if(action.action_type=="BUILD")
            {
                Building house=UnityEngine.Object.FindFirstObjectByType<RTSBuildingController>()?.NetworkHousePrefab?.GetComponent<Building>();
                if(house!=null)cost=ResourceCost.FromSingle(house.costType,house.buildCost);
            }
            wood+=(long)cost.Wood*multiplier;stone+=(long)cost.Stone*multiplier;gold+=(long)cost.Gold*multiplier;food+=(long)cost.Food*multiplier;
        }
        return $"Wood {wood}, Stone {stone}, Gold {gold}, Food {food}";
    }
    public static NetworkObject Find(NetworkRunner runner, uint id) => runner.TryFindObject(new NetworkId{Raw=id},out NetworkObject obj)?obj:null;
    private static bool Owned(NetworkObject obj, NetworkRunner runner, PlayerRef owner) => obj!=null && obj.IsValid && obj.Runner==runner && obj.HasStateAuthority && obj.InputAuthority==owner && (obj.GetComponent<UnitHealth>()?.CurrentHealth??1)>0;
    public static string Validate(NetworkRunner runner, PlayerRef owner, AiActionPlan plan)
    {
        if(runner==null || !runner.IsRunning || !runner.IsServer || !runner.ActivePlayers.Contains(owner))return "Player authority denied.";
        if(plan==null || plan.actions==null || plan.actions.Length>8)return "Invalid plan.";
        if(MatchResultService.IsFinished(runner))return "Match has ended.";
        if(RTSFogOfWar.Instance==null || !RTSFogOfWar.Instance.RefreshAuthoritativeVisibility(runner,owner))return "Visibility not ready.";
        NetworkPlayerEconomy economy=NetworkPlayerEconomy.Find(runner,owner);
        if(economy==null || !economy.IsPopulationInitialized)return "Economy is not ready.";
        long wood=0,stone=0,gold=0,food=0,population=0;
        HashSet<uint> upgrades=new();
        Dictionary<uint,int> queues=new();
        foreach(AiAction action in plan.actions)
        {
            if(action==null)return "Null action.";
            NetworkObject target=Find(runner,action.target_id);
            ResourceCost cost=default;
            switch(action.action_type)
            {
                case "TRAIN_UNIT":
                    if(action.count<1 || action.count>20 || !Owned(target,runner,owner))return "Invalid training owner/count.";
                    NetworkBuildingProduction production=target.GetComponent<NetworkBuildingProduction>();
                    UnitData unit=production?.FindOption(action.unit_type);
                    if(unit==null || target.GetComponent<Building>()?.isBuilt!=true)return "Required completed production building is missing.";
                    queues.TryGetValue(action.target_id,out int queued);queued+=action.count;queues[action.target_id]=queued;
                    if(production.QueuedCount+queued>40)return "Production queue limit exceeded.";
                    cost=ResourceCost.FromSingle(unit.costType,unit.costAmount);population+=action.count;
                    wood+=(long)cost.Wood*action.count;stone+=(long)cost.Stone*action.count;gold+=(long)cost.Gold*action.count;food+=(long)cost.Food*action.count;
                    break;
                case "UPGRADE_STRONGHOLD":
                    if(!Owned(target,runner,owner) || target.GetComponent<NetworkStrongholdUpgrade>()==null || !upgrades.Add(action.target_id))return "Invalid/repeated Stronghold upgrade.";
                    StrongholdLevelController level=target.GetComponent<StrongholdLevelController>();
                    if(level==null || !level.CanApplyLevel(level.CurrentLevel+1) || !level.TryGetNextUpgradeCost(out cost))return "Stronghold is at maximum level or unavailable.";
                    wood+=cost.Wood;stone+=cost.Stone;gold+=cost.Gold;food+=cost.Food;
                    break;
                case "BUILD":
                    if(action.building_type!="House" || action.actor_ids?.Length!=1)return "Only one owned Builder may build a House.";
                    NetworkObject builder=Find(runner,action.actor_ids[0]);
                    if(!Owned(builder,runner,owner) || builder.GetComponent<BuildingConstruction>()==null)return "Builder ownership denied.";
                    NetworkObject house=UnityEngine.Object.FindFirstObjectByType<RTSBuildingController>()?.NetworkHousePrefab;
                    Building settings=house!=null?house.GetComponent<Building>():null;
                    if(settings==null || !ValidPosition(action.Position) || !RTSFogOfWar.CanSee(runner,owner,action.Position) ||
                        (builder.transform.position-action.Position).sqrMagnitude>1600 || !NetworkSpawnPosition.IsClear(action.Position,house))return "Invalid visible House position.";
                    cost=ResourceCost.FromSingle(settings.costType,settings.buildCost);
                    wood+=cost.Wood;stone+=cost.Stone;gold+=cost.Gold;food+=cost.Food;
                    break;
                case "MOVE_GROUP": case "ATTACK_TARGET":
                    if(action.actor_ids==null || action.actor_ids.Length<1 || action.actor_ids.Length>20 || action.actor_ids.Distinct().Count()!=action.actor_ids.Length)return "Invalid group.";
                    foreach(uint id in action.actor_ids)
                    {
                        NetworkObject actor=Find(runner,id);
                        if(!Owned(actor,runner,owner) || actor.GetComponent<NetworkUnitMovement>()==null)return "Unit ownership denied.";
                        if(action.action_type=="ATTACK_TARGET" && (actor.GetComponent<UnitCombat>()==null || target==null || target.GetComponent<UnitHealth>()==null || target.GetComponent<UnitHealth>().CurrentHealth<=0 ||
                            actor.GetComponent<UnitTeam>()?.IsEnemy(target.GetComponent<UnitTeam>())!=true || !RTSFogOfWar.CanSee(runner,owner,target.transform.position)))return "Attack target is invalid or hidden.";
                    }
                    if(action.action_type=="MOVE_GROUP" && !ValidPosition(action.Position))return "Invalid movement coordinate.";
                    break;
                default:return "Action type is not allowed. Demo/research operations are unavailable.";
            }
        }
        if(wood>economy.Wood || stone>economy.Stone || gold>economy.Gold || food>economy.Food)return "Resources changed or insufficient.";
        if((long)economy.Population+population>economy.PopulationCapacity)return "Population capacity changed or insufficient.";
        return null;
    }
    private static bool ValidPosition(Vector3 point) => NetworkSpawnPosition.IsFinite(point) && Mathf.Abs(point.x)<=10000 && Mathf.Abs(point.y)<=10000 && Mathf.Abs(point.z)<=10000 && NavMesh.SamplePosition(point,out _,1.5f,NavMesh.AllAreas);
    public static string Execute(NetworkRunner runner,PlayerRef owner,AiActionPlan plan)
    {
        string invalid=Validate(runner,owner,plan);if(invalid!=null)return "Rejected: "+invalid;
        int accepted=0;
        List<Vector3> occupied=UnitSelection.ActiveUnits.Where(unit=>unit!=null).Select(unit=>unit.transform.position).ToList();
        foreach(AiAction action in plan.actions)
        {
            NetworkObject target=Find(runner,action.target_id);
            string error=null;
            switch(action.action_type)
            {
                case "TRAIN_UNIT":
                    NetworkBuildingProduction production=target.GetComponent<NetworkBuildingProduction>();
                    UnitData data=production.FindOption(action.unit_type);
                    NetworkMatchSpawner source=runner.GetComponent<NetworkMatchSpawner>();
                    if(!Enum.TryParse(action.unit_type,out RTSUnitKind kind))return "Unknown unit type.";
                    NetworkObject prefab=source.GetUnitPrefab(kind);
                    for(int i=0;i<action.count;i++)
                    {
                        if(!NetworkSpawnPosition.TryFindNearBase(prefab,target.transform.position+Vector3.back*9,target.transform.position,Terrain.activeTerrain,occupied,out Vector3 position))
                        {error="No clear production location.";break;}
                        error=production.TryQueueForPlayer(owner,data,position);
                        if(error!=null)break;
                        occupied.Add(position);accepted++;
                    }
                    break;
                case "UPGRADE_STRONGHOLD":
                    NetworkStrongholdUpgrade upgrade=target.GetComponent<NetworkStrongholdUpgrade>();
                    error=upgrade.TryUpgradeForPlayer(owner,upgrade.Level);if(error==null)accepted++;break;
                case "BUILD":
                    error=Find(runner,action.actor_ids[0]).GetComponent<NetworkUnitMovement>().TryHouseForPlayer(owner,action.Position);
                    if(error==null)accepted++;break;
                case "MOVE_GROUP":
                    List<UnitSelection> units=action.actor_ids.Select(id=>Find(runner,id).GetComponent<UnitSelection>()).ToList();
                    FormationManager formation=UnityEngine.Object.FindFirstObjectByType<FormationManager>();
                    if(formation==null){error="Formation service unavailable.";break;}
                    foreach(var slot in formation.CalculateFormation(units,action.Position))
                        if(slot.Key.GetComponent<NetworkUnitMovement>().TryMoveForPlayer(owner,slot.Value))accepted++;else {error="Movement rejected.";break;}
                    break;
                case "ATTACK_TARGET":
                    foreach(uint id in action.actor_ids)
                        if(Find(runner,id).GetComponent<NetworkUnitMovement>().TryAttackForPlayer(owner,target.Id))accepted++;else {error="Attack rejected.";break;}
                    break;
            }
            if(error!=null)return $"Partially applied: {accepted} orders accepted; stopped: {error} No automatic replay.";
        }
        return $"Applied: {accepted} normal gameplay orders accepted. Training completes through the normal queue.";
    }
}
