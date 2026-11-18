# AI runtime

From the repository root, run `./ai/start.ps1` after preparing Python3.12/Ollama as described in [setup](../docs/setup.md). Only the Host needs these services.

| Module | Responsibility |
|---|---|
| gateway/server.py | Loopback bearer authentication, input/admission bounds and request timeout |
| agent/runtime.py | Ollama dynamic tool loop, real MCP client, bounded corrections and strict final schema |
| mcp_server.py | Six typed, read-only project tools; one isolated safe snapshot per stdio process |
| rag/export_project.py | Read real UnitData/prefab/upgrade values into stable knowledge records |
| rag/retrieval.py | Record chunks, Unicode tokens, English/Turkish aliases, SQLite FTS5 BM25 top-k |
| schemas/action_plan.schema.json | Full wire plan contract; stricter evidence-bound generation schema is derived per request |
| tests/test_services.py | Real stdio protocol, invalid identity parameters, isolation, retrieval, schema and gateway auth/limits |

Available tools: `get_player_resources()`, `get_army_status()`, `get_visible_enemies()`, `get_stronghold_status()`, `estimate_plan_cost(items)`, `search_game_knowledge(query, top_k)`.

The gateway starts MCP itself; do not launch an unauthenticated public MCP endpoint. MCP bootstrap is a temporary private snapshot path passed to the child environment, not a model tool. The model cannot change snapshot/session/owner identity. There are no gameplay-mutation tools.

The tool-selection loop and schema formatting use separate Ollama calls. Repeated identical tool calls use cached evidence; repeated-only rounds stop. Invalid tool arguments return an error to the model. A final formatting error allows one bounded correction. Seven tool rounds/fourteen actual attempts and gateway240-second timeout bound work. Targets in the generated schema come only from actually returned owned/visible entity evidence. This does not replace Host validation.

Raw runtime logs are in `.local/logs`, without credentials or hidden opponent state. Curated evaluation artifacts live in `evaluation/`. Stop a foreground server with Ctrl+C. A same-account local attacker/modified Host is outside the prototype trust boundary; do not expose port8765 beyond loopback.
