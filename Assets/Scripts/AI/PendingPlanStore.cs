using System.Collections.Generic;
using Fusion;
using UnityEngine;

// Host-only store of AI plans waiting for the owner's decision.
// A plan is bound to the player who asked, expires, and can be decided exactly once.
public sealed class PendingPlanStore
{
    private sealed class Entry
    {
        public PlayerRef Owner;
        public AiActionPlan Plan;
        public float CreatedAt;
    }

    private readonly Dictionary<string, Entry> entries = new();
    private readonly float ttlSeconds;

    public PendingPlanStore(float ttlSeconds = 120f) => this.ttlSeconds = ttlSeconds;

    public void Add(PlayerRef owner, AiActionPlan plan)
    {
        Purge();
        entries[plan.PlanId] = new Entry { Owner = owner, Plan = plan, CreatedAt = Time.unscaledTime };
    }

    // Removes the plan (single use) and returns it only to its owner while it is still fresh.
    public bool TryTake(string planId, PlayerRef requester, out AiActionPlan plan, out string error)
    {
        plan = null;
        if (string.IsNullOrEmpty(planId) || !entries.TryGetValue(planId, out Entry entry))
        { error = "Plan not found or already decided."; return false; }
        if (entry.Owner != requester)
        { error = "This plan belongs to another player."; return false; }  // not removed: owner can still decide
        entries.Remove(planId);
        if (Time.unscaledTime - entry.CreatedAt > ttlSeconds)
        { error = "Plan expired; ask the commander again."; return false; }
        plan = entry.Plan;
        error = null;
        return true;
    }

    private void Purge()
    {
        List<string> expired = new();
        foreach (var pair in entries)
            if (Time.unscaledTime - pair.Value.CreatedAt > ttlSeconds) expired.Add(pair.Key);
        foreach (string id in expired) entries.Remove(id);
    }
}
