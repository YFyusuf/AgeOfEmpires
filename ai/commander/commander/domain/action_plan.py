"""ActionPlan schema.

Two views of the same contract:
- `PlanActionArg` / `propose_action_plan` arguments: the *flat* shape shown to the 7B model
  (action_type enum + optional fields). Flat is easier for small models than oneOf/const.
- `ActionPlan`: the *strict* typed model (discriminated union == JSON Schema oneOf). Every plan must
  validate against it before it can reach Unity; `schemas/action_plan.schema.json` is generated
  from it (`python -m commander.domain.action_plan`).
"""
from __future__ import annotations

import json
import sys
from typing import Annotated, Any, Literal, Union

from pydantic import BaseModel, ConfigDict, Field, ValidationError

from commander.config import PACKAGE_ROOT

UNIT_ENUM = ["Worker", "Builder", "Soldier", "Archer"]
ACTION_ENUM = ["TRAIN_UNIT", "BUILD", "RESEARCH"]
TARGET_ENUM = UNIT_ENUM + ["House", "Stronghold"]
SCHEMA_PATH = PACKAGE_ROOT / "schemas" / "action_plan.schema.json"


# ---------- strict model (authoritative schema) ----------
class _Strict(BaseModel):
    model_config = ConfigDict(extra="forbid")


class TrainUnit(_Strict):
    action_type: Literal["TRAIN_UNIT"]
    unit_type: Literal["Worker", "Builder", "Soldier", "Archer"]
    count: int = Field(ge=1, le=20)
    reason: str = Field(default="", max_length=250)


class Build(_Strict):
    action_type: Literal["BUILD"]
    building_type: Literal["House"]
    count: int = Field(default=1, ge=1, le=2)
    reason: str = Field(default="", max_length=250)


class Research(_Strict):
    action_type: Literal["RESEARCH"]
    target_level: Literal[2, 3]
    reason: str = Field(default="", max_length=250)


PlanAction = Annotated[Union[TrainUnit, Build, Research], Field(discriminator="action_type")]


class ActionPlan(_Strict):
    """RTSActionPlan — adapted from the course schema for this game's three action types."""
    model_config = ConfigDict(extra="forbid", title="RTSActionPlan")
    summary: str = Field(min_length=1, max_length=400)
    confidence: float = Field(ge=0, le=1)
    evidence: list[Annotated[str, Field(max_length=64)]] = Field(default_factory=list, max_length=6)
    actions: list[PlanAction] = Field(min_length=1, max_length=5)


# ---------- flat model-facing argument shape ----------
class PlanActionArg(BaseModel):
    """One plan step as the LLM writes it. Deliberately lenient: the strict model decides."""
    model_config = ConfigDict(extra="allow")
    action_type: str = Field(description="TRAIN_UNIT | BUILD | RESEARCH", json_schema_extra={"enum": ACTION_ENUM})
    target: str | None = Field(None, description="Worker|Builder|Soldier|Archer (TRAIN_UNIT), House (BUILD), "
                                                 "Stronghold (RESEARCH)", json_schema_extra={"enum": TARGET_ENUM})
    unit_type: str | None = Field(None, description="TRAIN_UNIT only", json_schema_extra={"enum": UNIT_ENUM})
    building_type: str | None = Field(None, description="BUILD only", json_schema_extra={"enum": ["House"]})
    count: int | None = Field(None, description="TRAIN_UNIT 1-20, BUILD 1-2")
    target_level: int | None = Field(None, description="RESEARCH only: next Stronghold level (2 or 3)")
    reason: str = Field("", description="short reason")


def expand_targets(raw: dict[str, Any], stronghold_level: int) -> dict[str, Any]:
    """Translate the model-facing `target` field into the typed fields of each action type.

    TRAIN_UNIT target -> unit_type; BUILD target -> building_type; RESEARCH target "Stronghold" ->
    target_level = current level + 1 (the only legal next level). Pure structural mapping: a wrong
    combination (e.g. TRAIN_UNIT target House) is kept and rejected by the strict schema.
    """
    actions = []
    for action in raw.get("actions") or []:
        if not isinstance(action, dict) or "target" not in action:
            actions.append(action)
            continue
        action = dict(action)
        target = action.pop("target")
        kind = action.get("action_type")
        if kind == "TRAIN_UNIT":
            action.setdefault("unit_type", target)
        elif kind == "BUILD":
            action.setdefault("building_type", target)
        elif kind == "RESEARCH":
            action.pop("count", None)
            action.setdefault("target_level", stronghold_level + 1 if target == "Stronghold" else target)
        else:
            action["target"] = target
        actions.append(action)
    return {**raw, "actions": actions}


def normalize_plan(raw: dict[str, Any]) -> dict[str, Any]:
    """Structural normalisation only: drop null/empty optional fields the model filled in.

    No text is rewritten; values are passed unchanged to the strict validator.
    """
    actions = []
    for action in raw.get("actions") or []:
        if isinstance(action, dict):
            # The flat model-facing shape carries every optional field; empty placeholders
            # (null / "" / 0) are dropped. Any non-empty foreign field is kept and rejected strictly.
            actions.append({k: v for k, v in action.items() if v is not None and v != "" and v != 0})
        else:
            actions.append(action)
    plan = {k: v for k, v in raw.items() if v is not None}
    plan["actions"] = actions
    return plan


def parse_plan(raw: dict[str, Any]) -> tuple[ActionPlan | None, list[str]]:
    """Validate against the strict schema. Returns (plan, errors)."""
    try:
        return ActionPlan.model_validate(normalize_plan(raw)), []
    except ValidationError as exc:
        errors = []
        for err in exc.errors():
            location = ".".join(str(part) for part in err["loc"])
            errors.append(f"{location}: {err['msg']}")
        return None, errors


def json_schema() -> dict:
    schema = ActionPlan.model_json_schema()
    schema["$schema"] = "https://json-schema.org/draft/2020-12/schema"
    return schema


if __name__ == "__main__":
    rendered = json.dumps(json_schema(), indent=2) + "\n"
    if "--check" in sys.argv:
        ok = SCHEMA_PATH.exists() and SCHEMA_PATH.read_text(encoding="utf-8") == rendered
        print("schema up to date" if ok else "schema out of date")
        sys.exit(0 if ok else 1)
    SCHEMA_PATH.parent.mkdir(parents=True, exist_ok=True)
    SCHEMA_PATH.write_text(rendered, encoding="utf-8")
    print(f"wrote {SCHEMA_PATH}")
