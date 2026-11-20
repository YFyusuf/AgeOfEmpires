"""CommanderService: the 'ask' use case.

session -> agent (LLM + MCP tools) -> strict schema -> evidence check -> rule validation/remediation
-> confidence cap -> response. Transport (HTTP) and model/tool details live elsewhere.
"""
from __future__ import annotations

import asyncio
import secrets
import time
from typing import AsyncContextManager, Callable

from commander.agent.runner import AgentResult, AgentRunner
from commander.agent.tools import ToolGateway
from commander.domain.action_plan import Build, TrainUnit, parse_plan
from commander.domain.catalog import RESOURCE_KEYS, add_costs
from commander.gateway.contracts import (AskRequest, AskResponse, PlanActionView, PlanView, ResourceAmounts,
                                         ToolUse)
from commander.messages import describe_actions, detect_language, issues_text, off_script, shortage_text, text
from commander.observability.trace import TraceSink
from commander.planning.remediator import PlanRemediator
from commander.session.store import Session, SessionStore

ToolGatewayFactory = Callable[[str], AsyncContextManager[ToolGateway]]
SECURITY_ERRORS = ("UNKNOWN_TOOL", "UNEXPECTED_ARGUMENT")


def _amounts(cost: dict[str, int]) -> ResourceAmounts:
    return ResourceAmounts(**{k: cost.get(k, 0) for k in RESOURCE_KEYS})


class CommanderService:
    def __init__(self, sessions: SessionStore, runner: AgentRunner, tools_for: ToolGatewayFactory,
                 remediator: PlanRemediator, trace: TraceSink, deadline_s: float):
        self._sessions = sessions
        self._runner = runner
        self._tools_for = tools_for
        self._remediator = remediator
        self._trace = trace
        self._deadline = deadline_s

    async def ask(self, request: AskRequest) -> AskResponse:
        started = time.perf_counter()
        lang = detect_language(request.question)
        session = self._sessions.create(request.match_id, request.player, request.snapshot)
        try:
            result = await self._run_agent(request.question, session, lang)
            response = self._build_response(request, session, result, lang)
        finally:
            self._sessions.discard(session.token)
        response.latency_ms = round((time.perf_counter() - started) * 1000, 1)
        self._log(request, response, result, session.proposal)
        return response

    async def _run_agent(self, question: str, session: Session, lang: str) -> AgentResult:
        async def run() -> AgentResult:
            async with self._tools_for(session.token) as tools:
                return await self._runner.run(question, tools, lang)
        try:
            return await asyncio.wait_for(run(), timeout=self._deadline)
        except asyncio.TimeoutError:
            return AgentResult(answer="", degraded=True, stop_reason="timeout")

    def _build_response(self, request: AskRequest, session: Session, result: AgentResult, lang: str) -> AskResponse:
        response = AskResponse(request_id=request.request_id, language=lang, degraded=result.degraded,
                               llm_calls=len(result.llm_calls),
                               tools_used=[ToolUse(name=c.name, ok=c.ok, duration_ms=c.duration_ms)
                                           for c in result.tool_calls])
        if result.stop_reason in ("llm_error", "timeout"):
            response.ok, response.error_code = False, result.stop_reason.upper()
            response.answer = text(lang, result.stop_reason)
            return response
        notes: list[str] = []
        answer = result.answer
        if session.proposal is not None:
            answer = self._apply_plan(response, session, result, lang, notes) or answer
        if off_script(answer):  # model drifted into another script: never show it to the player
            self._trace.write("requests_guard", {"event": "LANGUAGE_GUARD", "field": "answer",
                                                 "request_id": request.request_id})
            answer = response.plan.summary if response.has_plan else ""
        if result.stop_reason == "max_steps" and not answer:
            notes.append(text(lang, "max_steps"))
        if result.degraded:
            notes.append(text(lang, "confidence_limited"))
        response.answer = answer or (notes.pop(0) if notes else text(lang, "empty"))
        response.notes = notes
        return response

    def _apply_plan(self, response: AskResponse, session: Session, result: AgentResult, lang: str,
                    notes: list[str]) -> str:
        plan, errors = parse_plan(session.proposal)
        if plan is None:
            response.plan_status = "schema_invalid"
            notes.append(text(lang, "schema_invalid"))
            self._trace.write("plans", {"status": "schema_invalid", "errors": errors, "raw": session.proposal})
            return ""
        # Evidence must be something this session really used (server-side record).
        used = set(session.called_tools) | session.retrieved_ids
        evidence = [e for e in plan.evidence if e in used] or sorted(
            (set(session.called_tools) - {"propose_action_plan"}) | session.retrieved_ids)[:6]
        outcome = self._remediator.remediate(plan, session.snapshot)
        response.plan_status = outcome.status
        self._trace.write("plans", {"status": outcome.status, "issues": outcome.assessment.issues,
                                    "notes": outcome.notes, "evidence_dropped": len(plan.evidence) - len(
                                        [e for e in plan.evidence if e in used])})
        snapshot = session.snapshot
        if outcome.plan is None:
            estimate = outcome.assessment.estimate
            if outcome.status == "not_affordable" and "POPULATION_FULL_NO_HOUSE_POSSIBLE" in outcome.notes:
                notes.append(text(lang, "population_no_house"))
            elif outcome.status == "not_affordable":
                notes.append(text(lang, "not_affordable", shortage=shortage_text(lang, estimate.shortage)))
            else:
                if "DROPPED_RESEARCH_MAX_LEVEL" in outcome.notes:
                    notes.append(text(lang, "dropped_research"))
                notes.append(text(lang, "invalid", issues=issues_text(lang, outcome.assessment.issues)))
            return ""
        summary = outcome.plan.summary
        if "REPLACED_WITH_HOUSE_POPULATION_FULL" in outcome.notes:
            houses = sum(a.count for a in outcome.plan.actions if isinstance(a, Build))
            summary = text(lang, "remediated_house", used=snapshot.population.used,
                           capacity=snapshot.population.capacity, count=houses)
            notes.append(summary)
        if "DROPPED_RESEARCH_MAX_LEVEL" in outcome.notes:
            notes.append(text(lang, "dropped_research"))
        confidence = min(plan.confidence, 0.5) if result.degraded else plan.confidence
        actions = []
        total: dict[str, int] = {}
        for action, cost in zip(outcome.plan.actions, outcome.assessment.action_costs):
            total = add_costs(total, cost)
            actions.append(PlanActionView(
                action_type=action.action_type,
                unit_type=getattr(action, "unit_type", "") or "",
                building_type=getattr(action, "building_type", "") or "",
                count=action.count if isinstance(action, (TrainUnit, Build)) else 1,
                target_level=getattr(action, "target_level", 0) or 0,
                reason=action.reason, cost=_amounts(cost)))
        if off_script(summary):
            summary = describe_actions(lang, actions)
            self._trace.write("plans", {"event": "LANGUAGE_GUARD", "field": "summary"})
        response.has_plan = True
        response.plan_id = secrets.token_hex(6)
        response.plan = PlanView(summary=summary, confidence=round(confidence, 2),
                                 confidence_limited=result.degraded, evidence=evidence, actions=actions,
                                 total_cost=_amounts(total))
        return ""

    def _log(self, request: AskRequest, response: AskResponse, result: AgentResult, proposal: dict | None) -> None:
        for call in result.tool_calls:
            if call.error and call.error.startswith(SECURITY_ERRORS):
                self._trace.write("security", {"event": call.error.split(":")[0], "tool": call.name,
                                               "request_id": request.request_id, "source": "agent"})
        self._trace.write("requests", {
            "request_id": request.request_id, "match_session": request.match_id, "player": request.player,
            "question": request.question, "language": response.language, "stop_reason": result.stop_reason,
            "tool_calls": [{"step": c.step, "tool": c.name, "arguments": c.arguments, "ok": c.ok,
                            "duration_ms": c.duration_ms, "cached": c.cached, "error": c.error}
                           for c in result.tool_calls],
            "llm_calls": result.llm_calls, "plan_status": response.plan_status, "has_plan": response.has_plan,
            "degraded": response.degraded, "latency_ms": response.latency_ms, "ok": response.ok,
            "final_json_valid": result.final_json_valid, "proposal": proposal,
        })
