# Material for the IEEE report and slides (the report itself is not written here)

| Report section | Material | Where |
|---|---|---|
| 2. Game design | Unit/building/progression table with real values | `ai/commander/data/game_catalog.json`, `knowledge/generated/*.json` |
| 2. Game design | Win/lose rule, Gold/Food, counters, Stronghold effect, simplifications (no deposit trip) | `docs/design.md`, `docs/decisions.md` |
| 3. Architecture | Component diagram, ask + approval sequence diagrams (Mermaid) | `docs/architecture.md` §1–3 |
| 4. Multiplayer | Host Mode authority table, RPC list, "AI uses the same path" | `docs/architecture.md` §4 |
| 5. MCP & agent | Tool table with scopes/inputs/outputs; tool log sample; agent loop description | `docs/tools.md`, `ai/commander/commander/agent/runner.py` docstring |
| 5. MCP & agent | tools/list + valid/invalid calls | `evaluation/mcp_tool_check.md` |
| 5. MCP & agent | Compound question with ≥3 tools (C02) | `evaluation/logs/20261120-200421/requests.jsonl` (id C02) |
| 6. RAG | Pipeline (catalog → records → FTS5 → top-k with source ids), recall@3 = 0.94 on 18 queries | `ai/commander/commander/rag/*`, `tests/data/rag_queries.json` |
| 7. Structured actions & HITL | JSON Schema, valid plan + 2 invalid plans, panel screenshot, approve/reject log | `schemas/action_plan.schema.json`, `evaluation/summary.md` (replay), `logs/decisions.jsonl` |
| 8. Security | 13-row test table, S01/S02 transcripts, security log line | `evaluation/security-tests.md`, eval logs |
| 9. Evaluation | Metrics table, per-prompt table, CSV | `evaluation/summary.md`, `evaluation/results.csv` |
| 10. Challenges & lessons | 4 iterations (56 % → 94 % tool accuracy, latency 5.9 → 4.8 s), JSON runaway, language drift, flat schema | `evaluation/analysis.md` |
| 11. Limitations | High invalid-action rate, Turkish wording quality of a 7B model, single GPU queue | `evaluation/analysis.md` |
| Appendix | Prompts, schemas, setup | `evaluation/prompts.jsonl`, `docs/setup.md` |

## Screenshots / video to capture (not possible from code)
1. Two instances side by side after Host/Join (scenario 1).
2. AI panel answering a simple question (no buttons) and a plan card with [Onayla][Reddet][Neden?].
3. Approved Stronghold upgrade before/after; rejected plan with unchanged resources.
4. Validator rejection after spending resources (scenario 7).
5. Injection prompt answer + `security.jsonl` line.
6. Building health bar under attack and the ZAFER / YENİLGİ screen.
7. Gold rocks / fruit trees on the map; Archer cost in Gold in the production panel.
