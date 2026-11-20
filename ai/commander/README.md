# AI Strategic Commander service (`ai/commander`)

One Python process: HTTP gateway for the Unity Host, the custom RTS **MCP server** (Streamable HTTP at
`/mcp`), the **agent runner**, the **Ollama adapter**, **RAG** and **deterministic plan validation**.

## Mapping to the course's suggested layout
| PDF suggestion | Here | Notes |
|---|---|---|
| `ai/mcp-server/server.py` | `commander/mcp_server/server.py` | `MCPServer` from the official SDK |
| `ai/mcp-server/tools/` | `commander/mcp_server/tools/` | one module per capability group |
| `ai/mcp-server/tests/` | `tests/test_mcp_tools.py` | real Streamable HTTP + SDK client |
| `ai/agent/agent_runner.py` | `commander/agent/runner.py` | bounded loop, tool choice by the model |
| `ai/agent/schemas/action_plan.schema.json` | `schemas/action_plan.schema.json` | generated from `domain/action_plan.py` |
| `ai/rag/knowledge/` | `knowledge/rules.md`, `knowledge/generated/*.json` | generated from Unity data |
| `ai/rag/build_index.py` | `commander/rag/build_index.py` | SQLite FTS5 (BM25) |
| `ai/rag/index/` | `index/` (gitignored, reproducible) | |

A single package is used because hyphenated folders cannot be imported in Python and the old `ai/agent`,
`ai/rag` folders contain leftovers of a removed prototype.

## Modules (one responsibility each)
| Module | Responsibility |
|---|---|
| `gateway/app.py` | composition root; `/v1/ask`, `/v1/decision`, `/v1/health`; service-key check |
| `gateway/scheduler.py` | one question at a time (single GPU), bounded FIFO queue, one in-flight per player (`QueuePolicy` strategy) |
| `service.py` | the *ask* use case: session → agent → strict schema → evidence check → remediation → confidence cap |
| `session/store.py`, `session/auth.py` | per-question sessions (token, player, snapshot, scopes, TTL); shared key file |
| `mcp_server/access.py` | per-tool authorization: token → session, scope check, rejects extra arguments, logs |
| `mcp_server/tools/*.py` | 7 tools (state, knowledge, plan) with typed inputs/outputs |
| `agent/runner.py` | tool turns (max 3 rounds) + one grammar-constrained JSON turn; step limit, cache, degradation |
| `agent/tools.py` | `ToolGateway` port + `McpToolGateway` adapter (official MCP client) |
| `llm/base.py`, `llm/ollama_client.py` | `LLMClient` port + Ollama adapter |
| `domain/*` | snapshot contract, catalog access, ActionPlan (strict) + flat model-facing args |
| `planning/*` | cost arithmetic, rule validator, deterministic remediator |
| `rag/*` | knowledge generation from the catalog, FTS5 index, retrieval |
| `catalog_export.py` | Unity YAML assets → `data/game_catalog.json` (single source of prices/stats) |
| `observability/trace.py` | JSONL logs (requests, tools, plans, security, decisions) with secret redaction |

## Commands (from `ai/commander`, venv active)
```
python -m commander                      # run the service (start_commander.bat does setup + this)
python -m pytest                         # 43 tests, fake LLM, no Ollama needed
python -m commander.catalog_export       # regenerate data/game_catalog.json from Unity assets (--check to verify)
python -m commander.rag.build_index      # regenerate knowledge records + FTS5 index
python -m commander.domain.action_plan   # regenerate schemas/action_plan.schema.json
python ../../evaluation/run_eval.py      # evaluation against the real model (Ollama running)
python ../../evaluation/mcp_tool_check.py  # MCP tool evidence (valid/invalid inputs)
```
Logs: `logs/*.jsonl` (gitignored). Configuration: `.env.example`.
