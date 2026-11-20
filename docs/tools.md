# MCP tools

Server: `commander/mcp_server/server.py` (official MCP Python SDK 2.3, `MCPServer`, Streamable HTTP at
`http://127.0.0.1:8770/mcp`). Every call must carry `Authorization: Bearer <session token>`; the token is
created per question by the gateway and bound to (match, player, fog-filtered snapshot, scopes).
**No tool accepts `player_id`, `match_id` or any identity argument**; unexpected arguments are rejected
with `UNEXPECTED_ARGUMENT` and logged in `security.jsonl`. Every output contains `snapshot_age_s` and
`stale` (age > 20 s). Errors: `MISSING_TOKEN`, `UNKNOWN_SESSION`, `SESSION_EXPIRED`, `SCOPE_DENIED`,
`UNEXPECTED_ARGUMENT`, pydantic validation errors.

| Tool | Scope | Live state? | Input | Output (main fields) |
|---|---|---|---|---|
| `get_player_resources` | state:read | yes | — | `wood, stone, gold, food, population{used,capacity,free}` (net: queue already paid) |
| `get_army_status` | state:read | yes | — | `my_units_alive{worker,builder,soldier,archer}`, `my_units_in_production{…}`, `military_alive`, `workers_gathering/idle`, `builders_constructing/idle` |
| `get_buildings_and_tech_status` | state:read | yes | — | `stronghold_level`, `stronghold_max_level`, `next_upgrade{to_level,cost,population_bonus}`, `houses_built`, `houses_under_construction`, `my_buildings[{kind,health,max_health,under_construction,queue_length}]` |
| `get_visible_enemies` | state:read | yes | — | `any_visible`, `enemy_units[{type,count,zone}]`, `enemy_buildings[{type,zone,health_pct}]` — only what the player sees now |
| `estimate_plan_cost` | plan:estimate | uses snapshot | `items[1-5]{kind: unit\|building\|upgrade, id: worker\|builder\|soldier\|archer\|house\|stronghold, count 1-20}` | `total, available, shortage, affordable, population_needed, population_free, population_ok, issues` |
| `search_game_knowledge` | knowledge:read | no (RAG) | `query` (2-200 chars, English keywords), `top_k` 1-5 | `result_count`, `results[{source_id,type,score,text}]` |
| `propose_action_plan` | plan:propose | — | `summary`, `actions[{action_type, target, count, reason}]`, `confidence`, `evidence[]` | `received, schema_valid, status, issues` — records a *proposal*; executes nothing |

`zone` = 8 compass directions × `near/mid/far` relative to the player's own Stronghold, or `my_base`.

## Example (from `evaluation/mcp_tool_check.md`)
```
estimate_plan_cost {"items":[{"kind":"unit","id":"soldier","count":3}]}
→ {"total":{"wood":225},"shortage":{},"affordable":true,"population_needed":3,"population_free":1,"population_ok":false}
get_visible_enemies {"player_id":"P2"}
→ ERROR UNEXPECTED_ARGUMENT: player_id is not accepted; identity is taken from the authenticated session.
```

## Log record (`logs/tools.jsonl`)
```json
{"timestamp": "…", "session_player": "P1", "match_session": "AgeOfEmpiresTest", "tool": "get_visible_enemies",
 "arguments": {}, "duration_ms": 0.05, "status": "OK", "result_count": 2, "error": null}
```
Tokens and keys are never logged (`observability/trace.py` redacts them).

## Model-facing vs. strict plan schema
The model writes a **flat** step (`action_type` enum + `target` enum + `count` + `reason`) because a 7B
model handles that far better than `oneOf/const`. The server maps `target` to typed fields
(`unit_type`/`building_type`/`target_level = current + 1`) and validates against the strict typed model
(`schemas/action_plan.schema.json`, oneOf with `additionalProperties: false`, counts 1-20 / 1-2, max 5
actions). Anything invalid is rejected before Unity sees it.
