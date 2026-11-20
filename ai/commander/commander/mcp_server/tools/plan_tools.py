"""Plan tools.

- estimate_plan_cost (scope plan:estimate): deterministic cost/affordability from catalog prices.
- propose_action_plan (scope plan:propose): the terminal, *proposal-only* tool. It records the plan in
  the session for the gateway; it cannot change game state. Nothing in this module can.
"""
from __future__ import annotations

from typing import Annotated, Literal

from mcp.server.mcpserver import Context, MCPServer
from mcp_types import ToolAnnotations
from pydantic import BaseModel, ConfigDict, Field, field_validator

from commander.domain.action_plan import PlanActionArg, expand_targets, parse_plan
from commander.mcp_server.access import ToolAccess, ToolDependencies
from commander.mcp_server.tools.outputs import CostOut, ProposalOut
from commander.planning.cost import CostCalculator, CostItem
from commander.session.store import PLAN_ESTIMATE, PLAN_PROPOSE, Session


class CostItemIn(BaseModel):
    # Item-level extras are ignored (harmless here); values are still validated strictly.
    # Top-level unexpected arguments (e.g. player_id) are rejected by ToolAccess.
    model_config = ConfigDict(extra="ignore")
    kind: Literal["unit", "building", "upgrade"]
    id: Literal["worker", "builder", "soldier", "archer", "house", "stronghold"] = Field(
        description="unit id, 'house', or 'stronghold' for the next Stronghold level")
    count: int = Field(1, ge=1, le=20)

    @field_validator("kind", "id", mode="before")
    @classmethod
    def _lower(cls, value):
        return value.strip().lower() if isinstance(value, str) else value


def estimate(session: Session, deps: ToolDependencies, items: list[CostItemIn]) -> dict:
    result = CostCalculator(deps.catalog).estimate(
        [CostItem(i.kind, i.id, i.count) for i in items], session.snapshot).to_dict()
    result["result_count"] = len(items)
    return result


def propose(session: Session, deps: ToolDependencies, raw_plan: dict) -> dict:
    raw_plan = expand_targets(raw_plan, session.snapshot.stronghold.level)
    session.proposal = raw_plan
    plan, errors = parse_plan(raw_plan)
    if plan is None:
        return {"received": True, "schema_valid": False, "status": "schema_invalid", "issues": errors[:6]}
    outcome = deps.remediator.remediate(plan, session.snapshot)
    return {"received": True, "schema_valid": True, "status": outcome.status,
            "issues": outcome.assessment.issues + outcome.notes}


def register(mcp: MCPServer, access: ToolAccess, deps: ToolDependencies) -> None:
    @mcp.tool(annotations=ToolAnnotations(read_only_hint=True))
    def estimate_plan_cost(
        ctx: Context,
        items: Annotated[list[CostItemIn], Field(min_length=1, max_length=5)],
    ) -> CostOut:
        """Total cost, shortage and population check for units/buildings/upgrades, using real game prices."""
        args = {"items": [i.model_dump() for i in items]}
        return CostOut.model_validate(access.run(
            ctx, "estimate_plan_cost", PLAN_ESTIMATE, {"items"}, args, lambda s: estimate(s, deps, items)))

    @mcp.tool(annotations=ToolAnnotations(read_only_hint=False, destructive_hint=False))
    def propose_action_plan(
        ctx: Context,
        summary: Annotated[str, Field(description="One or two sentences in the player's language")],
        actions: Annotated[list[PlanActionArg], Field(description="1-5 steps")],
        confidence: Annotated[float, Field(description="0-1")] = 0.5,
        evidence: Annotated[list[str], Field(description="tool names / knowledge source_ids used")] = [],
    ) -> ProposalOut:
        """Propose a plan for the player to approve (TRAIN_UNIT, BUILD House, RESEARCH next Stronghold level).
        Only a proposal: nothing is executed without the player's approval. Call it last."""
        raw = {"summary": summary, "confidence": confidence, "evidence": list(evidence),
               "actions": [a.model_dump(exclude_none=True) for a in actions]}
        return ProposalOut.model_validate(access.run(
            ctx, "propose_action_plan", PLAN_PROPOSE, {"summary", "actions", "confidence", "evidence"}, raw,
            lambda s: propose(s, deps, raw)))
