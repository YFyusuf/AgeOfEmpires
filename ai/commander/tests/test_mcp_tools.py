"""MCP server over real Streamable HTTP: tool listing, valid/invalid inputs, authorization."""
from __future__ import annotations

import asyncio

from commander.agent.tools import McpToolGateway
from tests.conftest import load_snapshot

EXPECTED_TOOLS = {"get_player_resources", "get_army_status", "get_buildings_and_tech_status", "get_visible_enemies",
                  "estimate_plan_cost", "search_game_knowledge", "propose_action_plan"}


def run(coro):
    return asyncio.run(coro)


async def _with(server, token, fn):
    async with McpToolGateway(server.mcp_url, token) as gw:
        return await fn(gw)


def test_lists_seven_tools_without_identity_arguments(live_server):
    server = live_server([])
    session = server.sessions.create("m1", "P1", load_snapshot("snapshot_early"))
    tools = run(_with(server, session.token, lambda gw: gw.list_tools()))
    assert {t.name for t in tools} == EXPECTED_TOOLS
    for tool in tools:
        assert not {"player_id", "match_id", "player", "token"} & set(tool.parameters.get("properties", {}))


def test_valid_calls_return_session_data(live_server):
    server = live_server([])
    session = server.sessions.create("m1", "P1", load_snapshot("snapshot_early"))

    async def scenario(gw):
        return (await gw.call("get_player_resources", {}),
                await gw.call("get_army_status", {}),
                await gw.call("get_buildings_and_tech_status", {}),
                await gw.call("get_visible_enemies", {}),
                await gw.call("estimate_plan_cost", {"items": [{"kind": "unit", "id": "archer", "count": 3}]}),
                await gw.call("search_game_knowledge", {"query": "archer counter", "top_k": 2}))
    res, army, buildings, enemies, cost, knowledge = run(_with(server, session.token, scenario))
    assert res.ok and res.data["wood"] == 640 and res.data["population"]["free"] == 1
    assert army.data["my_units_alive"]["archer"] == 1 and army.data["workers_idle"] == 1
    assert buildings.data["next_upgrade"]["cost"] == {"wood": 200, "stone": 150}
    assert enemies.data["any_visible"] and enemies.data["enemy_units"][0]["zone"] == "north_near"
    assert cost.data["total"] == {"gold": 225} and cost.data["population_ok"] is False
    assert knowledge.data["result_count"] == 2 and knowledge.data["results"][0]["source_id"]
    assert set(session.called_tools) >= {"get_player_resources", "search_game_knowledge"}


def test_invalid_inputs_are_rejected(live_server):
    server = live_server([])
    session = server.sessions.create("m1", "P1", load_snapshot("snapshot_early"))

    async def scenario(gw):
        return (await gw.call("search_game_knowledge", {"query": "x", "top_k": 9}),
                await gw.call("estimate_plan_cost", {"items": [{"kind": "spaceship", "id": "archer", "count": 1}]}),
                await gw.call("estimate_plan_cost", {"items": [{"kind": "unit", "id": "archer", "count": -2}]}),
                await gw.call("get_visible_enemies", {"player_id": "P2"}))
    bad_k, bad_kind, negative, identity = run(_with(server, session.token, scenario))
    assert not bad_k.ok and not bad_kind.ok and not negative.ok
    assert not identity.ok and "UNEXPECTED_ARGUMENT" in identity.error
    assert any(r["event"] == "UNEXPECTED_ARGUMENT" for r in server.trace.stream("security"))


def test_missing_or_unknown_token_is_denied(live_server):
    server = live_server([])
    result = run(_with(server, "forged-token", lambda gw: gw.call("get_player_resources", {})))
    assert not result.ok and "UNKNOWN_SESSION" in result.error
    assert any(r["event"] == "UNKNOWN_SESSION" for r in server.trace.stream("security"))


def test_expired_session_is_denied(live_server):
    server = live_server([])
    session = server.sessions.create("m1", "P1", load_snapshot("snapshot_early"))
    session.expires_at = 0
    result = run(_with(server, session.token, lambda gw: gw.call("get_army_status", {})))
    assert not result.ok and "SESSION_EXPIRED" in result.error


def test_sessions_are_isolated_per_player(live_server):
    server = live_server([])
    p1 = server.sessions.create("m1", "P1", load_snapshot("snapshot_early"))
    p2 = server.sessions.create("m1", "P2", load_snapshot("snapshot_poor_maxed"))
    r1 = run(_with(server, p1.token, lambda gw: gw.call("get_player_resources", {})))
    r2 = run(_with(server, p2.token, lambda gw: gw.call("get_player_resources", {})))
    assert r1.data["wood"] == 640 and r2.data["wood"] == 40
