"""Deterministic plan repair. The model is never re-called; code decides.

Rules (approved design):
- executable                      -> keep the plan (buttons shown)
- only STRONGHOLD_MAX_LEVEL       -> drop RESEARCH steps, re-assess the rest
- POPULATION_FULL (nothing worse) -> replace with "BUILD House" if a House is affordable and a
                                     Builder is idle (buttons shown, note explains why)
- INSUFFICIENT_RESOURCES          -> no executable plan, advice text with exact shortage
- anything else                   -> no executable plan, text only
"""
from __future__ import annotations

from dataclasses import dataclass, field

from commander.domain.action_plan import ActionPlan, Build, Research
from commander.domain.catalog import GameCatalog
from commander.domain.snapshot import AiSafeSnapshot
from commander.planning.validator import PlanAssessment, PlanRuleValidator, plan_items


@dataclass
class RemediationOutcome:
    plan: ActionPlan | None        # plan the player may approve, or None (text only)
    status: str                    # executable | remediated | not_affordable | invalid
    assessment: PlanAssessment     # assessment of `plan` (or of the original when plan is None)
    notes: list[str] = field(default_factory=list)  # machine codes explaining what code changed


class PlanRemediator:
    def __init__(self, catalog: GameCatalog, validator: PlanRuleValidator):
        self._catalog = catalog
        self._validator = validator

    def remediate(self, plan: ActionPlan, snapshot: AiSafeSnapshot) -> RemediationOutcome:
        assessment = self._validator.assess(plan, snapshot)
        notes: list[str] = []
        if assessment.status == "invalid" and set(assessment.issues) - {"POPULATION_FULL", "INSUFFICIENT_RESOURCES"} == {"STRONGHOLD_MAX_LEVEL"}:
            remaining = [a for a in plan.actions if not isinstance(a, Research)]
            notes.append("DROPPED_RESEARCH_MAX_LEVEL")
            if not remaining:
                return RemediationOutcome(None, "invalid", assessment, notes)
            plan = plan.model_copy(update={"actions": remaining})
            assessment = self._validator.assess(plan, snapshot)

        if assessment.status == "executable":
            return RemediationOutcome(plan, "remediated" if notes else "executable", assessment, notes)
        if assessment.status == "needs_prerequisite":
            house_plan = self._house_first(plan, snapshot)
            if house_plan is not None:
                house_assessment = self._validator.assess(house_plan, snapshot)
                if house_assessment.status == "executable":
                    notes.append("REPLACED_WITH_HOUSE_POPULATION_FULL")
                    return RemediationOutcome(house_plan, "remediated", house_assessment, notes)
            notes.append("POPULATION_FULL_NO_HOUSE_POSSIBLE")
            return RemediationOutcome(None, "not_affordable", assessment, notes)
        if assessment.status == "not_affordable":
            return RemediationOutcome(None, "not_affordable", assessment, notes)
        return RemediationOutcome(None, "invalid", assessment, notes)

    def _house_first(self, plan: ActionPlan, snapshot: AiSafeSnapshot) -> ActionPlan | None:
        if any(isinstance(a, Build) for a in plan.actions) or snapshot.builders.idle < 1:
            return None
        bonus = self._catalog.building("house").get("population_bonus", 0) or 1
        missing = plan_population(plan, self._catalog) - max(0, snapshot.population.capacity - snapshot.population.used)
        houses = 2 if missing > bonus and snapshot.builders.idle >= 2 else 1
        return ActionPlan(
            summary=plan.summary,
            confidence=plan.confidence,
            evidence=plan.evidence,
            actions=[Build(action_type="BUILD", building_type="House", count=houses,
                           reason="Population capacity is full; a House is required before training.")],
        )


def plan_population(plan: ActionPlan, catalog: GameCatalog) -> int:
    return sum(catalog.unit(i.id)["population"] * i.count for i in plan_items(plan) if i.kind == "unit")
