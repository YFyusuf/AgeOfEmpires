"""Game-rule validation of a schema-valid ActionPlan against the session snapshot.

This is *informative* (it decides what the player is shown). Unity's GameActionValidator re-runs
the authoritative checks on the Host at approval time against the current state.
"""
from __future__ import annotations

from dataclasses import dataclass, field

from commander.domain.action_plan import ActionPlan, Build, Research, TrainUnit
from commander.domain.catalog import PLAN_UNIT_NAMES, GameCatalog
from commander.domain.snapshot import AiSafeSnapshot
from commander.planning.cost import CostCalculator, CostEstimate, CostItem

# Issue codes, grouped by how the remediator may treat them.
HARD_INVALID = {"PRODUCER_MISSING", "RESEARCH_LEVEL_MISMATCH", "ONE_RESEARCH_PER_PLAN", "NO_IDLE_BUILDER"}


@dataclass
class PlanAssessment:
    status: str  # executable | needs_prerequisite | not_affordable | invalid
    issues: list[str]
    estimate: CostEstimate
    action_costs: list[dict[str, int]] = field(default_factory=list)


def plan_items(plan: ActionPlan) -> list[CostItem]:
    items = []
    for action in plan.actions:
        if isinstance(action, TrainUnit):
            items.append(CostItem("unit", PLAN_UNIT_NAMES[action.unit_type], action.count))
        elif isinstance(action, Build):
            items.append(CostItem("building", "house", action.count))
        elif isinstance(action, Research):
            items.append(CostItem("upgrade", "stronghold"))
    return items


class PlanRuleValidator:
    def __init__(self, catalog: GameCatalog):
        self._catalog = catalog
        self._costs = CostCalculator(catalog)

    def assess(self, plan: ActionPlan, snapshot: AiSafeSnapshot) -> PlanAssessment:
        issues: list[str] = []
        alive = {b.kind for b in snapshot.buildings if b.health > 0 and not b.under_construction}
        research = [a for a in plan.actions if isinstance(a, Research)]
        if len(research) > 1:
            issues.append("ONE_RESEARCH_PER_PLAN")
        for action in research:
            if snapshot.stronghold.level >= snapshot.stronghold.max_level:
                issues.append("STRONGHOLD_MAX_LEVEL")
            elif action.target_level != snapshot.stronghold.level + 1:
                issues.append("RESEARCH_LEVEL_MISMATCH")
        if research and "stronghold" not in alive:
            issues.append("PRODUCER_MISSING")
        for action in plan.actions:
            if isinstance(action, TrainUnit):
                producer = self._catalog.producer_of(PLAN_UNIT_NAMES[action.unit_type])
                if producer not in alive:
                    issues.append("PRODUCER_MISSING")
        houses = sum(a.count for a in plan.actions if isinstance(a, Build))
        if houses > snapshot.builders.idle:
            issues.append("NO_IDLE_BUILDER")

        estimate = self._costs.estimate(plan_items(plan), snapshot)
        if not estimate.population_ok:
            issues.append("POPULATION_FULL")
        if not estimate.affordable:
            issues.append("INSUFFICIENT_RESOURCES")
        issues = list(dict.fromkeys(issues))  # stable de-duplication

        if any(code in HARD_INVALID or code == "STRONGHOLD_MAX_LEVEL" for code in issues):
            status = "invalid"
        elif "INSUFFICIENT_RESOURCES" in issues:
            status = "not_affordable"
        elif "POPULATION_FULL" in issues:
            status = "needs_prerequisite"
        else:
            status = "executable"
        per_action = [self._costs.estimate([item], snapshot).total for item in plan_items(plan)]
        return PlanAssessment(status=status, issues=issues, estimate=estimate, action_costs=per_action)
