using System.Collections.Generic;
using Fusion;
using UnityEngine;

// One per player (lives on the player's NetworkPlayerEconomy object).
// Host: evaluates the defeat rule (IDefeatCondition) for this player and replicates the result.
// Everyone: the local player's result screen is shown when either side is defeated.
[RequireComponent(typeof(NetworkPlayerEconomy))]
public sealed class NetworkMatchOutcome : NetworkBehaviour
{
    private static readonly HashSet<NetworkMatchOutcome> instances = new();
    private static readonly IDefeatCondition rule = new StrongholdDefeatCondition();

    [Networked] public NetworkBool Defeated { get; private set; }
    private bool baseSeen; // the base spawns after the economy object; don't report defeat before it exists
    private bool shown;

    public override void Spawned() => instances.Add(this);
    public override void Despawned(NetworkRunner runner, bool hasState) => instances.Remove(this);

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || Defeated) return;
        if (rule.IsAlive(Runner, Object.InputAuthority)) { baseSeen = true; return; }
        if (baseSeen)
        {
            Defeated = true;
            Debug.Log($"Player {Object.InputAuthority} lost their Stronghold: defeated.");
        }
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
        MatchOutcomeScreen.Show(lost, lost ? rule.DefeatReason : rule.VictoryReason);
    }
}
