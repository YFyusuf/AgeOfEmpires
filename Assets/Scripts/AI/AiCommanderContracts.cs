using System;

// HTTP contract with the AI gateway (POST /v1/ask). Mirrors commander/gateway/contracts.py.
[Serializable]
public sealed class AiAskRequest
{
    public string request_id;
    public string match_id;
    public string player;
    public string question;
    public AiSafeSnapshot snapshot;
}

[Serializable]
public sealed class AiAskResponse
{
    public string request_id;
    public bool ok = true;
    public string error_code = "";
    public string language = "tr";
    public string answer = "";
    public bool has_plan;
    public string plan_id = "";
    public string plan_status = "none";
    public AiPlanView plan = new();
    public string[] notes = Array.Empty<string>();
    public bool degraded;
    public AiToolUse[] tools_used = Array.Empty<AiToolUse>();
    public int llm_calls;
    public float latency_ms;
}

[Serializable] public sealed class AiToolUse { public string name; public bool ok; public float duration_ms; }

[Serializable]
public sealed class AiResourceAmounts
{
    public int wood, stone, gold, food;
    public ResourceCost ToCost() => new ResourceCost(wood, stone, gold, food);
}

[Serializable]
public sealed class AiPlanView
{
    public string summary = "";
    public float confidence;
    public bool confidence_limited;
    public string[] evidence = Array.Empty<string>();
    public AiPlanActionView[] actions = Array.Empty<AiPlanActionView>();
    public AiResourceAmounts total_cost = new();
}

[Serializable]
public sealed class AiPlanActionView
{
    public string action_type;
    public string unit_type = "";
    public string building_type = "";
    public int count;
    public int target_level;
    public string reason = "";
    public AiResourceAmounts cost = new();
}

// Result of an approve/reject decision, sent back to the requesting player.
[Serializable]
public sealed class AiPlanResult
{
    public string plan_id;
    public bool approved;
    public bool executed;
    public string[] messages = Array.Empty<string>();
}

// Typed, executable plan kept on the Host (never trusted from the client: only plan_id travels back).
public enum AiActionType { TrainUnit, Build, Research }

public sealed class AiAction
{
    public AiActionType Type;
    public string UnitType;      // TRAIN_UNIT
    public string BuildingType;  // BUILD (House)
    public int Count;            // TRAIN_UNIT 1-20, BUILD 1-2
    public int TargetLevel;      // RESEARCH 2|3
}

public sealed class AiActionPlan
{
    public string PlanId;
    public string Summary;
    public AiAction[] Actions = Array.Empty<AiAction>();

    // Converts the gateway's schema-validated view into the typed model; unknown types are rejected.
    public static bool TryFrom(string planId, AiPlanView view, out AiActionPlan plan, out string error)
    {
        plan = null;
        error = null;
        if (view?.actions == null || view.actions.Length < 1 || view.actions.Length > 5)
        { error = "Plan must contain 1-5 actions."; return false; }
        AiAction[] actions = new AiAction[view.actions.Length];
        for (int i = 0; i < actions.Length; i++)
        {
            AiPlanActionView a = view.actions[i];
            AiActionType type;
            switch (a.action_type)
            {
                case "TRAIN_UNIT": type = AiActionType.TrainUnit; break;
                case "BUILD": type = AiActionType.Build; break;
                case "RESEARCH": type = AiActionType.Research; break;
                default: error = $"Unknown action type '{a.action_type}'."; return false;
            }
            actions[i] = new AiAction { Type = type, UnitType = a.unit_type, BuildingType = a.building_type,
                                        Count = a.count, TargetLevel = a.target_level };
        }
        plan = new AiActionPlan { PlanId = planId, Summary = view.summary, Actions = actions };
        return true;
    }
}
