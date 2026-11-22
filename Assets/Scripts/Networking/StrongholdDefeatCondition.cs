using Fusion;

// A player is defeated when their Stronghold falls. The Stronghold only falls after every building
// of its current level is destroyed (see StrongholdSegmentHealth): Level 3 = three buildings.
public sealed class StrongholdDefeatCondition : IDefeatCondition
{
    public string DefeatReason => "Your Stronghold has been destroyed.";
    public string VictoryReason => "The enemy Stronghold has been destroyed.";

    public bool IsAlive(NetworkRunner runner, PlayerRef player)
    {
        foreach (FogEntity entity in FogEntity.Instances)
        {
            if (!entity.IsValid || entity.NetworkObject.Runner != runner || entity.Owner != player) continue;
            CoreBuilding core = entity.GetComponent<CoreBuilding>();
            if (core == null || core.Kind != CoreBuildingKind.Stronghold) continue;
            UnitHealth health = entity.GetComponent<UnitHealth>();
            if (health == null || health.CurrentHealth > 0) return true;
        }
        return false;
    }
}
