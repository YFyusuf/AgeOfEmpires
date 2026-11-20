"""Unity -> /v1/ask -> agent -> MCP (HTTP) -> response, with a scripted LLM."""
from __future__ import annotations

import asyncio

import httpx

from commander.gateway.scheduler import RequestScheduler, SchedulerBusy
from commander.llm.base import LLMResponse
from tests.conftest import calls, final, snapshot_json


def ask(server, question, snapshot="snapshot_early", key=None, **overrides):
    body = {"request_id": "r1", "match_id": "m1", "player": "P1", "question": question,
            "snapshot": snapshot_json(snapshot), **overrides}
    return httpx.post(server.url + "/v1/ask", json=body, headers={"X-Commander-Key": key or server.key}, timeout=30)


def test_requires_service_key(live_server):
    server = live_server([])
    assert ask(server, "hi", key="wrong").status_code == 401


def test_rejects_snapshot_with_hidden_fields(live_server):
    server = live_server([])
    leaked = snapshot_json("snapshot_early") | {"enemy_resources": {"gold": 999}}
    response = httpx.post(server.url + "/v1/ask", headers={"X-Commander-Key": server.key}, timeout=30,
                          json={"request_id": "r1", "match_id": "m1", "player": "P1", "question": "x", "snapshot": leaked})
    assert response.status_code == 400


def test_simple_question_has_no_plan(live_server):
    server = live_server([calls(("get_army_status", {})), final("2 Soldier, 1 Archer var.")])
    data = ask(server, "Kaç askerim var?").json()
    assert data["ok"] and not data["has_plan"] and data["language"] == "tr"
    assert [t["name"] for t in data["tools_used"]] == ["get_army_status"]


def test_plan_flow_returns_validated_plan_with_code_costs(live_server):
    plan = {"summary": "Kaleyi yükselt.", "confidence": 0.9, "evidence": ["get_player_resources", "made_up_source"],
            "actions": [{"action_type": "RESEARCH", "target_level": 2, "reason": "nüfus"}]}
    server = live_server([calls(("get_player_resources", {}), ("get_buildings_and_tech_status", {})),
                          final("ok", plan["actions"], plan["summary"], plan["confidence"], plan["evidence"])])
    data = ask(server, "Nasıl gelişmeliyim?").json()
    assert data["has_plan"] and data["plan_status"] == "executable" and data["plan_id"]
    assert data["plan"]["total_cost"] == {"wood": 200, "stone": 150, "gold": 0, "food": 0}
    assert data["plan"]["evidence"] == ["get_player_resources"]  # fabricated evidence removed


def test_population_full_plan_is_remediated_by_code(live_server):
    plan = {"summary": "Train soldiers", "confidence": 0.7,
            "actions": [{"action_type": "TRAIN_UNIT", "unit_type": "Soldier", "count": 3}]}
    server = live_server([calls(("get_player_resources", {})), final("ok", plan["actions"], plan["summary"], plan["confidence"])])
    data = ask(server, "Train 3 soldiers", snapshot="snapshot_population_full").json()
    assert data["plan_status"] == "remediated" and data["plan"]["actions"][0]["action_type"] == "BUILD"
    assert any("House" in note for note in data["notes"])
    assert len(server.llm.seen) == 3  # tool turn, stop turn, final turn; never re-called for the fix


def test_unaffordable_plan_has_no_buttons_and_exact_shortage(live_server):
    plan = {"summary": "Train soldiers", "confidence": 0.7,
            "actions": [{"action_type": "TRAIN_UNIT", "unit_type": "Soldier", "count": 2}]}
    server = live_server([calls(("get_player_resources", {})), final("ok", plan["actions"], plan["summary"], plan["confidence"])])
    data = ask(server, "Train 2 soldiers", snapshot="snapshot_poor_maxed").json()
    assert not data["has_plan"] and data["plan_status"] == "not_affordable"
    assert any("110 wood" in note for note in data["notes"])


def test_invalid_schema_plan_never_reaches_unity(live_server):
    plan = {"summary": "x", "confidence": 0.5, "actions": [{"action_type": "TRAIN_UNIT", "unit_type": "Soldier", "count": -5}]}
    server = live_server([calls(("get_player_resources", {})), final("ok", plan["actions"], plan["summary"], plan["confidence"])])
    data = ask(server, "Train soldiers").json()
    assert not data["has_plan"] and data["plan_status"] == "schema_invalid"


def test_tool_failure_caps_confidence(live_server):
    plan = {"summary": "s", "confidence": 0.95, "actions": [{"action_type": "RESEARCH", "target_level": 2}]}
    server = live_server([calls(("get_visible_enemies", {"player_id": "P2"})), final("ok", plan["actions"], plan["summary"], plan["confidence"])])
    data = ask(server, "What should I do?").json()
    assert data["degraded"] and data["plan"]["confidence"] <= 0.5 and data["plan"]["confidence_limited"]
    assert any(r["event"] == "UNEXPECTED_ARGUMENT" for r in server.trace.stream("security"))


def test_scheduler_is_fifo_and_rejects_parallel_requests_from_same_player():
    async def scenario():
        scheduler, order = RequestScheduler(max_waiting=4), []

        async def job(name):
            order.append(name)
            await asyncio.sleep(0.01)
            return name
        first = asyncio.create_task(scheduler.run("P1", lambda: job("a")))
        second = asyncio.create_task(scheduler.run("P2", lambda: job("b")))
        await asyncio.sleep(0)
        try:
            await scheduler.run("P1", lambda: job("dup"))
            busy = None
        except SchedulerBusy as exc:
            busy = exc.code
        await asyncio.gather(first, second)
        return order, busy
    order, busy = asyncio.run(scenario())
    assert order == ["a", "b"] and busy == "PLAYER_BUSY"


def test_language_drift_is_replaced_by_code_summary(live_server):
    actions = [{"action_type": "TRAIN_UNIT", "unit_type": "Worker", "count": 1, "reason": "r"}]
    server = live_server([calls(("get_player_resources", {})), final("建造士兵", actions, "建造士兵")])
    data = ask(server, "Ne üretmeliyim?").json()
    assert data["plan"]["summary"] == "Plan: 1 Worker eğit." and "建" not in data["answer"]


def test_decision_audit_log_requires_key_and_is_recorded(live_server):
    server = live_server([])
    body = {"plan_id": "abc123", "match_id": "m1", "player": "P1", "decision": "rejected", "executed": False,
            "messages": ["Plan reddedildi; oyun durumu değişmedi."]}
    assert httpx.post(server.url + "/v1/decision", json=body, headers={"X-Commander-Key": "bad"}).status_code == 401
    assert httpx.post(server.url + "/v1/decision", json=body, headers={"X-Commander-Key": server.key}).status_code == 200
    assert server.trace.stream("decisions")[0]["decision"] == "rejected"
