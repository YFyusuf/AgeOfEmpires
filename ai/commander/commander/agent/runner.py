"""The agent loop: the model decides which tools to call; code enforces limits.

1. Tool turn(s): the model sees the read-only tools and picks what it needs (several per turn run
   concurrently). If its first turn uses no tool at all it gets one generic grounding nudge.
2. Final turn: no tools, grammar-constrained JSON (`FINAL_SCHEMA`): answer + optional flat plan.
3. A non-empty plan is submitted by code through the MCP `propose_action_plan` tool (scope plan:propose),
   so every proposal is recorded server-side and validated strictly before reaching Unity.

Limits: at most `max_steps` model calls; identical calls are served from a per-question cache; unknown
tools / arguments outside a tool's schema are rejected before reaching MCP; failed tools mark `degraded`.
"""
from __future__ import annotations

import asyncio
import json
import time
from dataclasses import dataclass, field
from typing import Any

from commander.agent.formatting import render
from commander.agent.prompts import FINAL_INSTRUCTION, FINAL_SCHEMA, LANGUAGE_NAMES, NUDGE, SYSTEM_PROMPT
from commander.agent.tools import ToolGateway, ToolOutcome
from commander.llm.base import ChatMessage, LLMClient, LLMError, LLMResponse, ToolCall, ToolSpec

PROPOSAL_TOOL = "propose_action_plan"
TOOL_TURN_TOKENS = 160   # tool calls are short; text written in a tool turn is discarded anyway
FINAL_TURN_TOKENS = 400


@dataclass
class ToolCallRecord:
    step: int
    name: str
    arguments: dict[str, Any]
    ok: bool
    duration_ms: float
    error: str | None = None
    cached: bool = False
    result_count: int | None = None
    by: str = "model"  # model | agent (proposal submitted by code from the structured final answer)


@dataclass
class AgentResult:
    answer: str
    tool_calls: list[ToolCallRecord] = field(default_factory=list)
    llm_calls: list[dict] = field(default_factory=list)
    proposed: bool = False
    degraded: bool = False
    final_json_valid: bool = True
    stop_reason: str = "answered"  # answered | max_steps | llm_error


class AgentRunner:
    def __init__(self, llm: LLMClient, max_steps: int, tool_rounds: int = 1, system_prompt: str = SYSTEM_PROMPT):
        self._llm = llm
        self._max_steps = max(2, max_steps)
        self._tool_rounds = tool_rounds
        self._system_prompt = system_prompt

    async def run(self, question: str, tools: ToolGateway, language: str = "en") -> AgentResult:
        all_specs = await tools.list_tools()
        specs = [s for s in all_specs if s.name != PROPOSAL_TOOL]  # proposals only via the final JSON
        by_name = {s.name: s for s in specs}
        messages = [ChatMessage("system", self._system_prompt), ChatMessage("user", question)]
        result = AgentResult(answer="")
        cache: dict[str, ToolOutcome] = {}
        rounds, nudged, step = 0, False, 0

        while rounds < self._tool_rounds and step < self._max_steps - 1:
            step += 1
            response = await self._chat(result, step, messages, specs, max_tokens=TOOL_TURN_TOKENS)
            if response is None:
                return result
            if response.tool_calls:
                messages.append(ChatMessage("assistant", response.content, tool_calls=response.tool_calls))
                outcomes = await asyncio.gather(*(self._execute(step, c, by_name, tools, cache, result)
                                                  for c in response.tool_calls))
                for call, outcome in zip(response.tool_calls, outcomes):
                    messages.append(ChatMessage("tool", render(call.name, outcome.ok, outcome.data, outcome.error),
                                                tool_name=call.name))
                rounds += 1
            elif rounds == 0 and not nudged:
                nudged = True
                messages += [ChatMessage("assistant", response.content), ChatMessage("user", NUDGE)]
            else:
                break

        step += 1
        language_name = LANGUAGE_NAMES.get(language, "English")
        messages.append(ChatMessage("user", FINAL_INSTRUCTION.format(language=language_name)))
        final = await self._chat(result, step, messages, [], FINAL_SCHEMA, FINAL_TURN_TOKENS)
        if final is None:
            return result
        try:
            payload = json.loads(final.content)
        except json.JSONDecodeError:  # counted for the report; the raw text is never shown as an answer
            result.final_json_valid, result.degraded = False, True
            return result
        result.answer = str(payload.get("answer", "")).strip()
        actions = payload.get("actions") or []
        if actions and payload.get("plan_requested") is not False:
            plan = {"summary": payload.get("plan_summary") or result.answer[:400], "actions": actions,
                    "confidence": payload.get("confidence", 0.5), "evidence": payload.get("evidence") or []}
            outcome = await self._execute(step, ToolCall(PROPOSAL_TOOL, plan), {PROPOSAL_TOOL: None}, tools,
                                          cache, result, by="agent")
            result.proposed = outcome.ok
        return result

    async def _chat(self, result: AgentResult, step: int, messages: list[ChatMessage], specs: list[ToolSpec],
                    response_format: dict | None = None, max_tokens: int | None = None) -> LLMResponse | None:
        try:
            response = await self._llm.chat(messages, specs, response_format=response_format, max_tokens=max_tokens)
        except LLMError as exc:
            result.stop_reason, result.degraded = "llm_error", True
            result.llm_calls.append({"step": step, "error": str(exc)})
            return None
        result.llm_calls.append({"step": step, "duration_ms": response.duration_ms,
                                 "prompt_tokens": response.prompt_tokens,
                                 "completion_tokens": response.completion_tokens,
                                 "structured": response_format is not None,
                                 "tool_calls": [c.name for c in response.tool_calls]})
        return response

    async def _execute(self, step: int, call: ToolCall, specs: dict[str, ToolSpec | None], tools: ToolGateway,
                       cache: dict[str, ToolOutcome], result: AgentResult, by: str = "model") -> ToolOutcome:
        started = time.perf_counter()
        key = call.name + json.dumps(call.arguments, sort_keys=True, ensure_ascii=False)
        cached = key in cache
        if cached:
            outcome = cache[key]
        else:
            outcome = self._reject(call, specs) or await self._safe_call(tools, call)
            cache[key] = outcome
        data = outcome.data if isinstance(outcome.data, dict) else {}
        if not outcome.ok or data.get("stale"):
            result.degraded = True
        result.tool_calls.append(ToolCallRecord(
            step=step, name=call.name, arguments=call.arguments, ok=outcome.ok,
            duration_ms=round((time.perf_counter() - started) * 1000, 1), error=outcome.error,
            cached=cached, result_count=data.get("result_count"), by=by))
        return outcome

    @staticmethod
    def _reject(call: ToolCall, specs: dict[str, ToolSpec | None]) -> ToolOutcome | None:
        if call.name not in specs:
            return ToolOutcome(False, error=f"UNKNOWN_TOOL: {call.name}")
        spec = specs[call.name]
        if spec is None:  # agent-internal call with a server-validated schema
            return None
        unexpected = sorted(set(call.arguments) - set(spec.parameters.get("properties", {})))
        if unexpected:
            return ToolOutcome(False, error=f"UNEXPECTED_ARGUMENT: {', '.join(unexpected)}")
        return None

    @staticmethod
    async def _safe_call(tools: ToolGateway, call: ToolCall) -> ToolOutcome:
        try:
            return await tools.call(call.name, call.arguments)
        except Exception as exc:  # transport failure must not crash the request
            return ToolOutcome(False, error=f"TOOL_TRANSPORT_ERROR: {type(exc).__name__}")
