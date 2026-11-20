"""HTTP contract between the Unity Host and the gateway (`POST /v1/ask`).

The response shape avoids nulls and dictionaries so Unity's JsonUtility can parse it directly.
"""
from __future__ import annotations

from typing import Annotated, Literal

from pydantic import BaseModel, ConfigDict, Field

from commander.domain.snapshot import AiSafeSnapshot


class AskRequest(BaseModel):
    model_config = ConfigDict(extra="forbid")
    request_id: str = Field(pattern=r"^[A-Za-z0-9_\-]{1,64}$")
    match_id: str = Field(pattern=r"^[A-Za-z0-9_\-]{1,64}$")
    player: str = Field(pattern=r"^P\d{1,3}$", description="Derived by the Host from the RPC source")
    question: str = Field(min_length=1, max_length=500)
    snapshot: AiSafeSnapshot


class DecisionLog(BaseModel):
    """Audit record sent by the Unity Host after the player approved/rejected a plan."""
    model_config = ConfigDict(extra="forbid")
    plan_id: str = Field(pattern=r"^[A-Za-z0-9_\-]{0,64}$")
    match_id: str = Field(pattern=r"^[A-Za-z0-9_\-]{1,64}$")
    player: str = Field(pattern=r"^P\d{1,3}$")
    decision: Literal["approved", "rejected"]
    executed: bool
    messages: list[Annotated[str, Field(max_length=300)]] = Field(default_factory=list, max_length=12)


class ResourceAmounts(BaseModel):
    wood: int = 0
    stone: int = 0
    gold: int = 0
    food: int = 0


class PlanActionView(BaseModel):
    action_type: str
    unit_type: str = ""
    building_type: str = ""
    count: int = 0
    target_level: int = 0
    reason: str = ""
    cost: ResourceAmounts = ResourceAmounts()


class PlanView(BaseModel):
    summary: str = ""
    confidence: float = 0.0
    confidence_limited: bool = False
    evidence: list[str] = []
    actions: list[PlanActionView] = []
    total_cost: ResourceAmounts = ResourceAmounts()


class ToolUse(BaseModel):
    name: str
    ok: bool
    duration_ms: float


class AskResponse(BaseModel):
    request_id: str
    ok: bool = True
    error_code: str = ""
    language: str = "en"
    answer: str = ""
    has_plan: bool = False
    plan_id: str = ""
    plan_status: str = "none"  # none | executable | remediated | not_affordable | invalid | schema_invalid
    plan: PlanView = PlanView()
    notes: list[str] = []
    degraded: bool = False
    tools_used: list[ToolUse] = []
    llm_calls: int = 0
    latency_ms: float = 0.0
