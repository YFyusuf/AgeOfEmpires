using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Fusion;
using UnityEngine;

// Network bridge between a player and the AI commander (lives on the player's NetworkPlayerEconomy).
//
// Client -> Host: RPC_ToHost (RpcSources.InputAuthority): only the owning player can send, so the Host
//                 derives identity from Object.InputAuthority, never from message text.
// Host  -> Client: RPC_ToClient (RpcTargets.InputAuthority): answers and plan results for that player only.
// Messages are split into small chunks to stay well under Fusion's RPC payload limit.
// Only a plan id travels back on approval; the plan itself never leaves the Host's PendingPlanStore.
[RequireComponent(typeof(NetworkPlayerEconomy))]
public sealed class AiCommanderBridge : NetworkBehaviour
{
    private const int ChunkChars = 100;
    private const int MaxQuestionChars = 300;
    private const int KindAsk = 1, KindApprove = 2, KindReject = 3, KindAnswer = 10, KindPlanResult = 11;

    private static readonly HashSet<AiCommanderBridge> instances = new();
    private static readonly PendingPlanStore plans = new PendingPlanStore(120f);

    public static AiCommanderBridge Local
    {
        get
        {
            foreach (AiCommanderBridge bridge in instances)
                if (bridge != null && bridge.Object != null && bridge.Object.IsValid && bridge.Object.HasInputAuthority)
                    return bridge;
            return null;
        }
    }

    public event Action<AiAskResponse> AnswerReceived;
    public event Action<AiPlanResult> PlanResultReceived;

    private readonly Dictionary<int, string[]> inbound = new();
    private int nextMessageId;
    private bool hostBusy;

    public override void Spawned() => instances.Add(this);
    public override void Despawned(NetworkRunner runner, bool hasState) => instances.Remove(this);

    // ---------------- client API ----------------
    public bool Ask(string question)
    {
        if (Object == null || !Object.IsValid || !Object.HasInputAuthority) return false;
        question = (question ?? "").Trim();
        if (question.Length == 0) return false;
        if (question.Length > MaxQuestionChars) question = question.Substring(0, MaxQuestionChars);
        Send(KindAsk, question, toHost: true);
        return true;
    }

    public void Decide(string planId, bool approve)
    {
        if (Object != null && Object.IsValid && Object.HasInputAuthority)
            Send(approve ? KindApprove : KindReject, planId ?? "", toHost: true);
    }

    // ---------------- transport ----------------
    private void Send(int kind, string payload, bool toHost)
    {
        int id = ++nextMessageId;
        int count = Mathf.Max(1, Mathf.CeilToInt(payload.Length / (float)ChunkChars));
        for (int i = 0; i < count; i++)
        {
            string part = payload.Substring(i * ChunkChars, Mathf.Min(ChunkChars, payload.Length - i * ChunkChars));
            if (toHost) RPC_ToHost(id, kind, i, count, part);
            else RPC_ToClient(id, kind, i, count, part);
        }
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_ToHost(int id, int kind, int index, int count, string part)
    {
        if (count > 8) return; // questions/plan ids are short; reject oversized input
        if (Assemble(id, index, count, part, out string message)) HandleOnHost(kind, message);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
    private void RPC_ToClient(int id, int kind, int index, int count, string part)
    {
        if (count > 200 || !Assemble(id, index, count, part, out string message)) return;
        if (kind == KindAnswer) AnswerReceived?.Invoke(JsonUtility.FromJson<AiAskResponse>(message));
        else if (kind == KindPlanResult) PlanResultReceived?.Invoke(JsonUtility.FromJson<AiPlanResult>(message));
    }

    private bool Assemble(int id, int index, int count, string part, out string message)
    {
        message = null;
        if (index < 0 || index >= count) return false;
        if (!inbound.TryGetValue(id, out string[] parts) || parts.Length != count) inbound[id] = parts = new string[count];
        parts[index] = part ?? "";
        foreach (string piece in parts) if (piece == null) return false;
        inbound.Remove(id);
        message = string.Concat(parts);
        return true;
    }

    // ---------------- Host ----------------
    private void HandleOnHost(int kind, string message)
    {
        if (!HasStateAuthority) return;
        PlayerRef player = Object.InputAuthority; // authenticated by Fusion (RpcSources.InputAuthority)
        if (kind == KindAsk) StartCoroutine(AskOnHost(player, message));
        else if (kind == KindApprove || kind == KindReject) DecideOnHost(player, message, kind == KindApprove);
    }

    private IEnumerator AskOnHost(PlayerRef player, string question)
    {
        string requestId = $"{player.PlayerId}-{Guid.NewGuid():N}".Substring(0, 24);
        if (hostBusy)
        {
            Reply(new AiAskResponse { request_id = requestId, ok = false, error_code = "PLAYER_BUSY",
                                      answer = "The previous question is still being answered, please wait." });
            yield break;
        }
        hostBusy = true;
        AiAskRequest request = new AiAskRequest
        {
            request_id = requestId,
            match_id = MatchId(),
            player = $"P{player.PlayerId}",
            question = question,
            snapshot = AiSafeSnapshotBuilder.Build(Runner, player)
        };
        AiAskResponse response = null;
        yield return CommanderGatewayClient.Ask(request, result => response = result);
        hostBusy = false;
        if (response.has_plan)
        {
            if (AiActionPlan.TryFrom(response.plan_id, response.plan, out AiActionPlan plan, out string error))
                plans.Add(player, plan);
            else
            {
                Debug.LogWarning($"AI plan rejected before display: {error}");
                response.has_plan = false;
                response.plan_status = "invalid";
            }
        }
        Reply(response);
    }

    private void Reply(AiAskResponse response) => Send(KindAnswer, JsonUtility.ToJson(response), toHost: false);

    private void DecideOnHost(PlayerRef player, string planId, bool approve)
    {
        AiPlanResult result = new AiPlanResult { plan_id = planId, approved = approve };
        if (!plans.TryTake(planId, player, out AiActionPlan plan, out string error))
            result.messages = new[] { error };
        else if (!approve)
            result.messages = new[] { "Plan rejected; the game state was not changed." };
        else
        {
            GameActionValidator.Result validation = GameActionValidator.Validate(plan, Runner, player);
            if (!validation.Ok)
                result.messages = Prefix("GameActionValidator reddetti: ", validation.Errors);
            else
            {
                result.executed = true;
                result.messages = AiPlanExecutor.Execute(plan, Runner, player).ToArray();
            }
        }
        Debug.Log($"[AI-HITL] player=P{player.PlayerId} plan={planId} decision={(approve ? "APPROVE" : "REJECT")} " +
                  $"executed={result.executed} {string.Join(" | ", result.messages)}");
        StartCoroutine(CommanderGatewayClient.LogDecision(JsonUtility.ToJson(new AiDecisionLog
        {
            plan_id = planId, match_id = MatchId(), player = $"P{player.PlayerId}",
            decision = approve ? "approved" : "rejected", executed = result.executed, messages = result.messages
        })));
        Send(KindPlanResult, JsonUtility.ToJson(result), toHost: false);
    }

    private static string[] Prefix(string prefix, List<string> items)
    {
        string[] output = new string[items.Count];
        for (int i = 0; i < items.Count; i++) output[i] = prefix + items[i];
        return output;
    }

    private string MatchId()
    {
        string name = Runner != null && Runner.SessionInfo != null ? Runner.SessionInfo.Name : "local";
        string safe = Regex.Replace(name ?? "local", "[^A-Za-z0-9_-]", "_");
        return safe.Length > 64 ? safe.Substring(0, 64) : safe;
    }

    [Serializable]
    private sealed class AiDecisionLog
    {
        public string plan_id, match_id, player, decision;
        public bool executed;
        public string[] messages;
    }
}
