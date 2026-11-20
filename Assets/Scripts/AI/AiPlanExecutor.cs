using System.Collections.Generic;
using Fusion;
using UnityEngine;

// Executes a validated plan on the Host through the SAME authoritative methods normal player
// actions use (NetworkBuildingProduction.QueueProduction, NetworkStrongholdUpgrade.TryUpgradeOnHost,
// NetworkUnitMovement.TryStartHouseOnHost). Each step re-checks its own rules; failures are reported.
public static class AiPlanExecutor
{
    public static List<string> Execute(AiActionPlan plan, NetworkRunner runner, PlayerRef player)
    {
        List<string> messages = new();
        foreach (AiAction action in plan.Actions)
        {
            switch (action.Type)
            {
                case AiActionType.Research:
                    NetworkStrongholdUpgrade stronghold = AiPlayerQueries.Stronghold(runner, player);
                    string upgradeError = stronghold != null ? stronghold.TryUpgradeOnHost(stronghold.Level) : "Stronghold is missing.";
                    messages.Add(upgradeError == null ? $"Stronghold upgraded to level {stronghold.Level}." : $"Upgrade failed: {upgradeError}");
                    break;
                case AiActionType.TrainUnit:
                    messages.Add(Train(action, runner, player));
                    break;
                case AiActionType.Build:
                    if (!HouseSiteSelector.TrySelect(runner, player, action.Count, out var assignments, out string siteError))
                    { messages.Add($"House not started: {siteError}"); break; }
                    foreach (HouseSiteSelector.Assignment assignment in assignments)
                    {
                        string buildError = assignment.Builder.TryStartHouseOnHost(assignment.Site);
                        messages.Add(buildError == null ? "House construction started near the Stronghold." : $"House not started: {buildError}");
                    }
                    break;
            }
        }
        return messages;
    }

    private static string Train(AiAction action, NetworkRunner runner, PlayerRef player)
    {
        UnitData unit = AiPlayerQueries.FindUnitData(runner, player, action.UnitType);
        NetworkBuildingProduction producer = unit != null ? AiPlayerQueries.ProducerFor(runner, player, unit) : null;
        SpawnPositionProvider spawns = producer != null ? producer.GetComponent<SpawnPositionProvider>() : null;
        if (producer == null || spawns == null) return $"{action.UnitType}: production building unavailable.";
        int queued = 0;
        string lastError = null;
        for (int i = 0; i < action.Count; i++)
        {
            if (!spawns.TryGetSpawnPosition(out Vector3 position)) { lastError = "no free spawn position"; continue; }
            string error = producer.TryQueueOnHost(unit, position);
            if (error == null) queued++; else lastError = error;
        }
        return lastError == null ? $"{queued} {action.UnitType} queued." : $"{queued}/{action.Count} {action.UnitType} queued ({lastError}).";
    }
}
