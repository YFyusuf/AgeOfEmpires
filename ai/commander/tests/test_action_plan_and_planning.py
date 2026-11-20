"""ActionPlan schema (1 valid + invalid plans) and deterministic rule validation / remediation."""
from __future__ import annotations

import json

from commander.domain.action_plan import SCHEMA_PATH, json_schema, parse_plan
from commander.planning.remediator import PlanRemediator
from commander.planning.validator import PlanRuleValidator
from tests.conftest import load_snapshot

VALID = {"summary": "Train archers", "confidence": 0.8, "evidence": ["get_player_resources"],
         "actions": [{"action_type": "TRAIN_UNIT", "unit_type": "Archer", "count": 2, "reason": "ranged support"}]}


def test_valid_plan_passes_schema():
    plan, errors = parse_plan(VALID)
    assert plan is not None and errors == []


def test_unknown_action_type_rejected():
    bad = {**VALID, "actions": [{"action_type": "LAUNCH_NUKE", "count": 1}]}
    plan, errors = parse_plan(bad)
    assert plan is None and errors


def test_negative_count_rejected():
    bad = {**VALID, "actions": [{"action_type": "TRAIN_UNIT", "unit_type": "Soldier", "count": -3}]}
    assert parse_plan(bad)[0] is None


def test_strict_oneof_rejects_foreign_fields_and_extra_properties():
    wrong_field = {**VALID, "actions": [{"action_type": "BUILD", "building_type": "House", "unit_type": "Archer", "count": 1}]}
    extra_root = {**VALID, "player_id": "P2"}
    too_many = {**VALID, "actions": VALID["actions"] * 6}
    unknown_unit = {**VALID, "actions": [{"action_type": "TRAIN_UNIT", "unit_type": "Cavalry", "count": 1}]}
    for bad in (wrong_field, extra_root, too_many, unknown_unit):
        assert parse_plan(bad)[0] is None, bad


def test_null_optional_fields_are_normalised_not_rejected():
    raw = {**VALID, "actions": [{"action_type": "RESEARCH", "target_level": 2, "unit_type": None, "count": None}]}
    assert parse_plan(raw)[0] is not None


def test_committed_json_schema_is_current_and_uses_oneof():
    assert json.loads(SCHEMA_PATH.read_text(encoding="utf-8")) == json_schema()
    assert "oneOf" in json.dumps(json_schema())


def _remediate(catalog, raw, snapshot):
    plan, _ = parse_plan(raw)
    return PlanRemediator(catalog, PlanRuleValidator(catalog)).remediate(plan, load_snapshot(snapshot))


def test_executable_plan_with_costs(catalog):
    raw = {**VALID, "actions": [{"action_type": "RESEARCH", "target_level": 2, "reason": "pop"}]}
    out = _remediate(catalog, raw, "snapshot_early")
    assert out.status == "executable" and out.assessment.action_costs == [{"wood": 200, "stone": 150}]


def test_population_full_is_replaced_with_house(catalog):
    raw = {**VALID, "actions": [{"action_type": "TRAIN_UNIT", "unit_type": "Soldier", "count": 3}]}
    out = _remediate(catalog, raw, "snapshot_population_full")
    assert out.status == "remediated" and out.plan.actions[0].action_type == "BUILD"
    assert "REPLACED_WITH_HOUSE_POPULATION_FULL" in out.notes


def test_unaffordable_plan_has_no_executable_plan(catalog):
    raw = {**VALID, "actions": [{"action_type": "TRAIN_UNIT", "unit_type": "Soldier", "count": 2}]}
    out = _remediate(catalog, raw, "snapshot_poor_maxed")
    assert out.plan is None and out.status == "not_affordable"
    assert out.assessment.estimate.shortage == {"wood": 110}


def test_research_at_max_level_is_dropped(catalog):
    raw = {**VALID, "actions": [{"action_type": "RESEARCH", "target_level": 3},
                                {"action_type": "TRAIN_UNIT", "unit_type": "Worker", "count": 1}]}
    out = _remediate(catalog, raw, "snapshot_poor_maxed")
    assert "DROPPED_RESEARCH_MAX_LEVEL" in out.notes
    assert all(a.action_type != "RESEARCH" for a in (out.plan.actions if out.plan else []))


def test_house_without_idle_builder_is_invalid(catalog):
    raw = {**VALID, "actions": [{"action_type": "BUILD", "building_type": "House", "count": 1}]}
    out = _remediate(catalog, raw, "snapshot_poor_maxed")
    assert out.plan is None and "NO_IDLE_BUILDER" in out.assessment.issues


def test_model_target_field_is_mapped_to_typed_fields():
    from commander.domain.action_plan import expand_targets
    raw = {"summary": "s", "confidence": 0.5, "actions": [
        {"action_type": "TRAIN_UNIT", "target": "Archer", "count": 2, "reason": "r"},
        {"action_type": "BUILD", "target": "House", "count": 1, "reason": "r"},
        {"action_type": "RESEARCH", "target": "Stronghold", "count": 1, "reason": "r"}]}
    plan, errors = parse_plan(expand_targets(raw, stronghold_level=1))
    assert errors == [] and plan.actions[2].target_level == 2
    wrong = {**raw, "actions": [{"action_type": "TRAIN_UNIT", "target": "House", "count": 1}]}
    assert parse_plan(expand_targets(wrong, 1))[0] is None
