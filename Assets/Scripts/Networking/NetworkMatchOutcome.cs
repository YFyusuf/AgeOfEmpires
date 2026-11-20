using System.Collections.Generic;
using Fusion;
using UnityEngine;

// One per player (lives on the player's NetworkPlayerEconomy object).
// Host: a player is defeated once their Stronghold, Town Center and Barracks are all destroyed.
// Everyone: the local player's result screen is shown when either side is defeated.
[RequireComponent(typeof(NetworkPlayerEconomy))]
public sealed class NetworkMatchOutcome : NetworkBehaviour
{
    private static readonly HashSet<NetworkMatchOutcome> instances = new();

    [Networked] public NetworkBool Defeated { get; private set; }
    private bool coreBuildingsSeen;
    private bool shown;

    public override void Spawned() => instances.Add(this);
    public override void Despawned(NetworkRunner runner, bool hasState) => instances.Remove(this);

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || Defeated) return;
        int alive = CountAliveCoreBuildings(Runner, Object.InputAuthority);
        if (alive > 0) { coreBuildingsSeen = true; return; }
        if (coreBuildingsSeen)
        {
            Defeated = true;
            Debug.Log($"Player {Object.InputAuthority} lost all core buildings: defeated.");
        }
    }

    public static int CountAliveCoreBuildings(NetworkRunner runner, PlayerRef owner)
    {
        int alive = 0;
        foreach (FogEntity entity in FogEntity.Instances)
        {
            if (!entity.IsValid || entity.NetworkObject.Runner != runner || entity.Owner != owner) continue;
            if (entity.GetComponent<CoreBuilding>() == null) continue;
            UnitHealth health = entity.GetComponent<UnitHealth>();
            if (health == null || health.CurrentHealth > 0) alive++;
        }
        return alive;
    }

    public override void Render()
    {
        if (shown || !Object.HasInputAuthority) return;
        bool lost = Defeated;
        bool won = false;
        foreach (NetworkMatchOutcome other in instances)
            if (other != this && other.Object != null && other.Object.IsValid && other.Defeated) won = true;
        if (!lost && !won) return;
        shown = true;
        MatchOutcomeScreen.Show(lost);
    }
}
