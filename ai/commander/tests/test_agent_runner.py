"""Agent loop with a scripted fake LLM and fake tools (no Ollama, no network)."""
from __future__ import annotations

import asyncio

from commander.agent.runner import AgentRunner
from commander.agent.tools import ToolOutcome
from commander.llm.base import LLMError, LLMResponse, ToolSpec
from tests.conftest import ScriptedLLM, calls, final

SPECS = [ToolSpec(n, n, {"type": "object", "properties": p}) for n, p in [
    ("get_player_resources", {}), ("get_army_status", {}), ("get_visible_enemies", {}),
    ("search_game_knowledge", {"query": {}, "top_k": {}}), ("propose_action_plan", {"summary": {}, "actions": {}})]]


class FakeTools:
    def __init__(self, fail: set[str] = frozenset()):
        self.calls: list[str] = []
        self.fail = fail

    async def list_tools(self):
        return SPECS

    async def call(self, name, arguments):
        self.calls.append(name)
        if name in self.fail:
            return ToolOutcome(False, error="boom")
        return ToolOutcome(True, data={"value": 1, "stale": False})


def run(llm, tools, steps=4, rounds=1):
    return asyncio.run(AgentRunner(llm, steps, tool_rounds=rounds).run("question", tools, "en"))


def test_three_tools_in_one_turn_then_structured_answer():
    llm = ScriptedLLM([calls(("get_visible_enemies", {}), ("get_army_status", {}), ("get_player_resources", {})),
                       final("Defend with archers.")])
    tools = FakeTools()
    result = run(llm, tools)
    assert result.answer == "Defend with archers." and not result.proposed
    assert sorted(tools.calls) == ["get_army_status", "get_player_resources", "get_visible_enemies"]
    assert len(result.llm_calls) == 2 and result.llm_calls[-1]["structured"]
    assert all(s.name != "propose_action_plan" for s in llm.tools_seen[0])  # proposals only via final JSON


def test_identical_calls_are_served_from_cache():
    llm = ScriptedLLM([calls(("get_army_status", {})), calls(("get_army_status", {})), LLMResponse("ok", []),
                       final("ok")])
    tools = FakeTools()
    result = run(llm, tools, steps=6, rounds=3)
    assert tools.calls == ["get_army_status"] and result.tool_calls[1].cached


def test_step_limit_bounds_model_calls():
    llm = ScriptedLLM([calls(("get_army_status", {"x": 1}))] * 10 + [final("x")])
    result = run(llm, FakeTools(), steps=3, rounds=10)
    assert len(result.llm_calls) == 3


def test_no_tool_first_turn_gets_one_grounding_nudge():
    llm = ScriptedLLM([LLMResponse("I think you have many units.", []), calls(("get_army_status", {})), final("2")])
    tools = FakeTools()
    result = run(llm, tools)
    assert tools.calls == ["get_army_status"] and result.answer == "2" and len(result.llm_calls) == 3


def test_unknown_tool_and_identity_argument_are_rejected_without_calling_mcp():
    llm = ScriptedLLM([calls(("read_file", {"path": "C:/"}), ("get_visible_enemies", {"player_id": "P2"})),
                       final("I can only use visible information.")])
    tools = FakeTools()
    result = run(llm, tools)
    assert tools.calls == []
    assert [c.error.split(":")[0] for c in result.tool_calls] == ["UNKNOWN_TOOL", "UNEXPECTED_ARGUMENT"]


def test_tool_failure_marks_degraded_and_is_reported_to_model():
    llm = ScriptedLLM([calls(("get_player_resources", {})), final("Confidence is limited.")])
    result = run(llm, FakeTools(fail={"get_player_resources"}))
    assert result.degraded and "FAILED" in llm.seen[1][-2].content


def test_plan_from_final_json_is_submitted_through_mcp_proposal_tool():
    actions = [{"action_type": "TRAIN_UNIT", "unit_type": "Soldier", "count": 2, "reason": "r"}]
    llm = ScriptedLLM([calls(("get_player_resources", {})), final("Train soldiers.", actions, summary="s")])
    tools = FakeTools()
    result = run(llm, tools)
    assert result.proposed and tools.calls[-1] == "propose_action_plan"
    assert result.tool_calls[-1].by == "agent"


def test_invalid_final_json_is_counted():
    llm = ScriptedLLM([calls(("get_army_status", {})), LLMResponse("", []), LLMResponse("not json", [])])
    result = run(llm, FakeTools())
    assert not result.final_json_valid and result.degraded


def test_llm_error_is_reported():
    class Broken:
        async def chat(self, messages, tools, response_format=None, max_tokens=None):
            raise LLMError("LLM_TIMEOUT")
    result = run(Broken(), FakeTools())
    assert result.stop_reason == "llm_error" and result.degraded
