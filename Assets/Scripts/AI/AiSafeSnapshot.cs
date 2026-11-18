using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;

[Serializable] public sealed class AiResources
{
    public int wood, stone, gold, food, population, population_capacity;
    public AiResources(NetworkPlayerEconomy e) {wood=e.Wood;stone=e.Stone;gold=e.Gold;food=e.Food;population=e.Population;population_capacity=e.PopulationCapacity;}
}
[Serializable] public sealed class AiEntity
{
    public uint id;
    public string type;
    public int health;
    public bool built;
    public float x,y,z;
    public AiEntity(NetworkObject obj,string kind) {id=obj.Id.Raw;type=kind;health=obj.GetComponent<UnitHealth>()?.CurrentHealth??0;built=obj.GetComponent<Building>()?.isBuilt??true;x=obj.transform.position.x;y=obj.transform.position.y;z=obj.transform.position.z;}
}
[Serializable] public sealed class AiCatalogEntry
{
    public string unit_type,cost_type,trained_at;
    public int cost_amount;
    public float production_time;
}
[Serializable] public sealed class AiStronghold
{
    public int level,max_level,wood,stone,gold,food;
    public bool max_reached;
}
[Serializable] public sealed class AiCounts {public int Worker,Builder,Soldier,Archer;}
[Serializable] public sealed class AiSafeSnapshot
{
    public string snapshot_version;
    public AiResources resources;
    public AiCounts army;
    public AiEntity[] own_units,buildings,visible_enemies;
    public AiStronghold stronghold;
    public AiCatalogEntry[] catalog;
    public static AiSafeSnapshot Capture(NetworkRunner runner,PlayerRef owner)
    {
        if(runner==null || !runner.IsServer || !runner.ActivePlayers.Contains(owner) ||
            RTSFogOfWar.Instance==null || !RTSFogOfWar.Instance.RefreshAuthoritativeVisibility(runner,owner))
            throw new InvalidOperationException("Authoritative visibility is not ready.");
        NetworkPlayerEconomy economy=NetworkPlayerEconomy.Find(runner,owner);
        if(economy==null) throw new InvalidOperationException("Player economy is not ready.");
        List<AiEntity> units=new(), buildings=new(), enemies=new();
        AiStronghold stronghold=new();
        foreach(FogEntity entity in FogEntity.Instances)
        {
            if(!entity.IsValid || entity.NetworkObject.Runner!=runner)continue;
            UnitHealth health=entity.GetComponent<UnitHealth>();
            if(health!=null && health.CurrentHealth<=0)continue;
            if(entity.GetComponent<ResourceNode>()!=null)continue;
            UnitSelection unit=entity.GetComponent<UnitSelection>();
            string type=unit!=null?unit.Data?.unitName:entity.GetComponent<NetworkStrongholdUpgrade>()!=null?"Stronghold":entity.GetComponent<Building>()?.buildingName;
            if(string.IsNullOrEmpty(type))continue;
            if(entity.Owner==owner)
            {
                (unit!=null?units:buildings).Add(new AiEntity(entity.NetworkObject,type));
                StrongholdLevelController level=entity.GetComponent<StrongholdLevelController>();
                if(level!=null)
                {
                    level.TryGetNextUpgradeCost(out ResourceCost cost);
                    stronghold=new AiStronghold{level=level.CurrentLevel,max_level=level.MaxLevel,max_reached=level.CurrentLevel>=level.MaxLevel,wood=cost.Wood,stone=cost.Stone,gold=cost.Gold,food=cost.Food};
                }
            }
            else if(entity.Owner!=PlayerRef.None && RTSFogOfWar.CanSee(runner,owner,entity.transform.position))
                enemies.Add(new AiEntity(entity.NetworkObject,type));
        }
        NetworkMatchSpawner source=runner.GetComponent<NetworkMatchSpawner>();
        List<AiCatalogEntry> catalog=new();
        for(int i=0;i<4;i++)
        {
            UnitData data=source?.GetUnitPrefab((RTSUnitKind)i)?.GetComponent<UnitSelection>()?.Data;
            if(data!=null)catalog.Add(new AiCatalogEntry{unit_type=data.unitName,cost_type=data.costType.ToString(),cost_amount=data.costAmount,production_time=data.productionTime,trained_at=i<2?"Town Center":"Barracks"});
        }
        UnitRoster roster=UnitRoster.Capture(runner,owner);
        if(units.Count>200 || buildings.Count>80 || enemies.Count>120)throw new InvalidOperationException("AI snapshot exceeds bounded prototype limits.");
        return new AiSafeSnapshot{snapshot_version=Guid.NewGuid().ToString("N"),resources=new AiResources(economy),
            army=new AiCounts{Worker=roster.Workers,Builder=roster.Builders,Soldier=roster.Soldiers,Archer=roster.Archers},
            own_units=units.ToArray(),buildings=buildings.ToArray(),visible_enemies=enemies.ToArray(),stronghold=stronghold,catalog=catalog.ToArray()};
    }
}
