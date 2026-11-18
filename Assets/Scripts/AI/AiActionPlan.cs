using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using UnityEngine;

[Serializable] public sealed class AiAction
{
    public string action_type, unit_type, building_type, reason;
    public int count;
    public uint[] actor_ids;
    public uint target_id;
    public float x, y, z;
    public Vector3 Position => new Vector3(x, y, z);
}
[Serializable] public sealed class AiActionPlan
{
    public string plan_id, snapshot_version, summary, reason, estimated_cost, evidence;
    public float confidence;
    public string[] source_ids;
    public AiAction[] actions;
}
[Serializable] public sealed class AiGatewayReply
{
    public AiActionPlan plan;
    public string[] tool_calls;
    public float duration_ms;
    public string error;
    public string actual_cost, validation_status;
}

// Mirrors ai/schemas/action_plan.schema.json; reject unknown fields before JsonUtility.
public static class AiPlanSchema
{
    private static readonly string[] PlanKeys = {"plan_id","snapshot_version","summary","confidence","reason","estimated_cost","evidence","source_ids","actions"};
    private static readonly string[] ActionKeys = {"action_type","unit_type","count","actor_ids","target_id","building_type","x","y","z","reason"};
    public static AiActionPlan Parse(string json)
    {
        if (string.IsNullOrEmpty(json) || json.Length > 24000) throw new FormatException("Plan size invalid.");
        using JsonDocument document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 12 });
        JsonElement root = document.RootElement;
        Keys(root, PlanKeys);
        String(root,"plan_id",64); String(root,"snapshot_version",64); String(root,"summary",1200);
        String(root,"reason",1600); String(root,"estimated_cost",300); String(root,"evidence",1200);
        Number(root,"confidence",0,1);
        JsonElement sources = root.GetProperty("source_ids");
        if (sources.ValueKind != JsonValueKind.Array || sources.GetArrayLength()>12) throw new FormatException("Invalid sources.");
        foreach (JsonElement source in sources.EnumerateArray())
            if (source.ValueKind != JsonValueKind.String || source.GetString().Length>120) throw new FormatException("Invalid source ID.");
        JsonElement actions = root.GetProperty("actions");
        if (actions.ValueKind != JsonValueKind.Array || actions.GetArrayLength()>8) throw new FormatException("Invalid action count.");
        foreach (JsonElement action in actions.EnumerateArray())
        {
            Keys(action,ActionKeys);
            string type=String(action,"action_type",30), unit=String(action,"unit_type",20), building=String(action,"building_type",20);
            if (!new[]{"TRAIN_UNIT","UPGRADE_STRONGHOLD","MOVE_GROUP","ATTACK_TARGET","BUILD"}.Contains(type) ||
                !new[]{"","Worker","Builder","Soldier","Archer"}.Contains(unit) || !new[]{"","House"}.Contains(building)) throw new FormatException("Unsupported action/type.");
            String(action,"reason",400);
            JsonElement count=action.GetProperty("count"), target=action.GetProperty("target_id");
            if (!count.TryGetInt32(out int n) || n<0 || n>20 || !target.TryGetUInt32(out _)) throw new FormatException("Invalid integer.");
            Number(action,"x",-10000,10000); Number(action,"y",-1000,10000); Number(action,"z",-10000,10000);
            JsonElement actors=action.GetProperty("actor_ids");
            if (actors.ValueKind!=JsonValueKind.Array || actors.GetArrayLength()>20) throw new FormatException("Invalid actor IDs.");
            HashSet<uint> unique = new();
            foreach (JsonElement actor in actors.EnumerateArray())
                if (!actor.TryGetUInt32(out uint id) || id==0 || !unique.Add(id)) throw new FormatException("Invalid/duplicate actor ID.");
        }
        return JsonUtility.FromJson<AiActionPlan>(json);
    }
    private static void Keys(JsonElement element, string[] expected)
    {
        if (element.ValueKind != JsonValueKind.Object) throw new FormatException("Expected object.");
        HashSet<string> seen=new();
        foreach (JsonProperty property in element.EnumerateObject())
            if (!expected.Contains(property.Name) || !seen.Add(property.Name)) throw new FormatException("Unknown/duplicate field.");
        if (seen.Count != expected.Length) throw new FormatException("Required field missing.");
    }
    private static string String(JsonElement element,string key,int limit)
    { JsonElement value=element.GetProperty(key); if(value.ValueKind!=JsonValueKind.String || value.GetString().Length>limit) throw new FormatException("Invalid string."); return value.GetString(); }
    private static void Number(JsonElement element,string key,double min,double max)
    { if(!element.GetProperty(key).TryGetDouble(out double value) || double.IsNaN(value) || double.IsInfinity(value) || value<min || value>max) throw new FormatException("Invalid number."); }
}
