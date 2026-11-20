# AI Strategic Commander — Approved Design (Stage 1)

Source of truth for decisions approved on 2026-11-20. Details/rationale of later
choices live in `docs/decisions.md`; progress in `docs/progress.md`.

## Trust boundaries
- **Unity Host** owns all game truth (Fusion 2.1.4 Host Mode). Only the Host talks to the AI service.
- **Python Commander Service** (`ai/commander`, one process, `127.0.0.1:8770`) only ever sees a
  fog-of-war-filtered `AiSafeSnapshot` built on the Host for one player.
- **LLM** (Ollama `qwen2.5:7b`, ctx 4096) selects tools and proposes plans; it never changes game state.

## Data flow
1. Client types a question → `AiCommanderBridge.RPC_Ask` (RpcSources.InputAuthority on the player's
   own `NetworkPlayerEconomy` object) → identity = RPC source, never message text.
2. Host builds `AiSafeSnapshot` (`VisibilityService.FilterFor(player)`), POSTs `/v1/ask`
   with header `X-Commander-Key` (key file written by the service to
   `%LOCALAPPDATA%\AgeOfEmpires\commander.key`, never in the repo). Timeout 30 s.
3. Gateway creates a `Session` (random token, match_id, player label, snapshot, scopes, TTL 90 s),
   queues the job FIFO, runs the agent.
4. Agent ⇄ LLM (Ollama adapter) and Agent ⇄ MCP client → MCP server (`/mcp`, Streamable HTTP).
   The session token travels only in the MCP `Authorization` header; the LLM never sees it.
   Tools have **no** `player_id` / `match_id` arguments (`extra="forbid"`).
5. Response `{answer, plan?, plan_status, issues, tools_used, degraded}` → Host stores the plan in
   `PendingPlanStore` (single use, owner-bound, TTL) → chunked RPC to the player.
6. Approve → `RPC_ApprovePlan(plan_id)` → Host `GameActionValidator` re-validates the **whole plan**
   against current authoritative state → executes through the same Host methods as normal
   gameplay (`TryQueueOnHost`, `TryUpgradeOnHost`, `TryStartHouseOnHost`) → `RPC_PlanResult`.
   Reject → logged only, no state change.

## MCP tools (7)
| Tool | Scope | Notes |
|---|---|---|
| get_player_resources | state:read | net values (queue already paid) |
| get_army_status | state:read | alive vs queued, idle/gathering workers, idle/constructing builders |
| get_buildings_and_tech_status | state:read | stronghold level/next cost, TC/Barracks HP+queue, houses |
| get_visible_enemies | state:read | fog-filtered on Host, zones not coordinates |
| estimate_plan_cost | plan:estimate | costs from Unity-exported catalog |
| search_game_knowledge | knowledge:read | FTS5 top-k with source ids |
| propose_action_plan | plan:propose | terminal tool; flat schema for the model |

## ActionPlan
- Model-facing schema is **flat** (`action_type` enum + optional fields) because 7B models struggle
  with `oneOf/const`. Strict per-type validation (oneOf semantics) is enforced in code.
- `maxItems` 5, TRAIN_UNIT count 1–20, BUILD (House) count 1–2, RESEARCH target_level 2|3.
- `evidence` ids must be tools called / RAG ids retrieved in this session (checked in code).
- `confidence` capped at 0.5 + "limited confidence" when any tool failed or data is stale.
- `PlanRemediator` (deterministic, no LLM re-call): population full → BUILD House if possible;
  unaffordable → advice only (no buttons); stronghold max → drop RESEARCH; unknown → text only.
- Approve/Reject buttons only for a currently executable plan.

## RAG
- `game_catalog.json` is generated from Unity data (units, buildings, stronghold levels).
- Knowledge records (units/buildings/progression) are generated from the catalog; `rules.md` is
  hand-written without numbers (placeholders filled from the catalog).
- SQLite FTS5 + `aliases_tr` + "query in English keywords" tool instruction. Target recall@3 ≥ 0.9
  on 15–20 labelled queries; below that → hybrid with an embedding model (CPU if VRAM is tight).

## BUILD (House)
- Builder: owned, alive, not constructing; nearest to the site. None → action invalid.
- Site: deterministic rings around own Stronghold via `NetworkSpawnPosition.TryFindNearBase`,
  then the same checks as `RPC_RequestHouse` (visible, ≤40 from builder, NavMesh, clear, reachable).

## Parallel gameplay stream
- P1 stats: Worker 60 HP/3.5, Builder 70/3.2, Soldier 140/3.0, Archer 80/3.6.
- P2 Soldier deals +25% vs Archer (data-driven multiplier on `UnitCombat`).
- P3 Gold & Food nodes (no deposit trip — documented simplification). Archer costs **Gold** only.
- P4 Stronghold level = +5 population capacity per level (data in `StrongholdUpgradeCosts`).
- House +5 moved to data (`Building.populationCapacityBonus`).
- P5 building health/destruction/health bars/attack from range; P6 defeat when Stronghold +
  Town Center + Barracks are all destroyed, result screen for both players.
- Archer duplicate `UnitHealth` removed.

## Layout
`ai/commander/` single Python package (maps to PDF `ai/mcp-server`, `ai/agent`, `ai/rag`),
`evaluation/` (prompts.jsonl, results.csv, security-tests.md), `docs/`. Legacy `ai/*` leftovers and
`.ai-work/` are untouched and never imported.
