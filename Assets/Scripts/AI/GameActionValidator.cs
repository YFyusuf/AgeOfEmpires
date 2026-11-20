using System.Collections.Generic;
using Fusion;

// Authoritative re-validation of an approved AI plan against the CURRENT Host state.
// Runs at approval time (resources may have been spent since the plan was made). The plan is
// validated as a whole: whitelist, ranges, ownership/prerequisites, total cost, population, builders.
public static class GameActionValidator
{
    private static readonly HashSet<string> UnitWhitelist = new() { "Worker", "Builder", "Soldier", "Archer" };

    public sealed class Result
    {
        public bool Ok => Errors.Count == 0;
        public readonly List<string> Errors = new();
    }

    public static Result Validate(AiActionPlan plan, NetworkRunner runner, PlayerRef player)
    {
        Result result = new Result();
        if (plan == null || plan.Actions == null || plan.Actions.Length < 1 || plan.Actions.Length > 5)
        { result.Errors.Add("Plan must contain 1-5 actions."); return result; }
        NetworkPlayerEconomy economy = NetworkPlayerEconomy.Find(runner, player);
        if (economy == null) { result.Errors.Add("Player economy is not available."); return result; }

        ResourceCost total = new ResourceCost(0, 0, 0, 0);
        int population = 0, houses = 0, research = 0;
        foreach (AiAction action in plan.Actions)
        {
            switch (action.Type)
            {
                case AiActionType.TrainUnit:
                    if (!UnitWhitelist.Contains(action.UnitType ?? "")) { result.Errors.Add($"Unknown unit type '{action.UnitType}'."); break; }
                    if (action.Count < 1 || action.Count > 20) { result.Errors.Add("Invalid unit count (1-20)."); break; }
                    UnitData unit = AiPlayerQueries.FindUnitData(runner, player, action.UnitType);
                    if (unit == null || AiPlayerQueries.ProducerFor(runner, player, unit) == null)
                    { result.Errors.Add($"Required building for {action.UnitType} is missing."); break; }
                    total = Add(total, ResourceCost.FromSingle(unit.costType, unit.costAmount * action.Count));
                    population += action.Count;
                    break;
                case AiActionType.Build:
                    if (action.BuildingType != "House") { result.Errors.Add($"Unknown building type '{action.BuildingType}'."); break; }
                    if (action.Count < 1 || action.Count > 2) { result.Errors.Add("Invalid House count (1-2)."); break; }
                    Building house = AiPlayerQueries.HouseSettings();
                    if (house == null) { result.Errors.Add("House prefab is not configured."); break; }
                    total = Add(total, ResourceCost.FromSingle(house.costType, house.buildCost * action.Count));
                    houses += action.Count;
                    break;
                case AiActionType.Research:
                    research++;
                    NetworkStrongholdUpgrade stronghold = AiPlayerQueries.Stronghold(runner, player);
                    StrongholdLevelController levels = stronghold != null ? stronghold.GetComponent<StrongholdLevelController>() : null;
                    if (levels == null) { result.Errors.Add("Stronghold is missing."); break; }
                    if (stronghold.Level >= levels.MaxLevel) { result.Errors.Add("Stronghold is already at max level."); break; }
                    if (action.TargetLevel != stronghold.Level + 1) { result.Errors.Add("Upgrade level does not match the current Stronghold level."); break; }
                    if (!levels.TryGetNextUpgradeCost(out ResourceCost cost)) { result.Errors.Add("Upgrade cost is not configured."); break; }
                    total = Add(total, cost);
                    break;
            }
        }
        if (research > 1) result.Errors.Add("Only one upgrade per plan.");
        if (economy.Wood < total.Wood || economy.Stone < total.Stone || economy.Gold < total.Gold || economy.Food < total.Food)
            result.Errors.Add($"Not enough resources now (needs {total.Wood} wood, {total.Stone} stone, {total.Gold} gold, {total.Food} food).");
        if (population > economy.PopulationCapacity - economy.Population)
            result.Errors.Add("Not enough free population capacity now.");
        if (houses > AiPlayerQueries.IdleBuilders(runner, player).Count)
            result.Errors.Add("Not enough idle Builders now.");
        return result;
    }

    private static ResourceCost Add(ResourceCost a, ResourceCost b) =>
        new ResourceCost(a.Wood + b.Wood, a.Stone + b.Stone, a.Gold + b.Gold, a.Food + b.Food);
}
