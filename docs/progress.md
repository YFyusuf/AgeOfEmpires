# Progress (autonomous run on `feature/ai-commander`)

## Done
- [x] 1. Prep: branch, `.gitignore`, `docs/design.md`, `docs/decisions.md`, `tools/compile_check.ps1`.
- [x] 2. Gameplay: P1 stats, P2 Soldier→Archer +25 %, P3 Gold/Food nodes + Archer Gold cost, P4 Stronghold
      +5 pop per level, House bonus as data, duplicate `UnitHealth` removed (Archer, Worker).
- [x] 3. Catalog export from Unity YAML (`commander.catalog_export`) + Editor menu launcher.
- [x] 4. Python commander: MCP server (7 tools, scopes, session auth), agent (tool rounds + JSON final turn),
      Ollama adapter, RAG (FTS5, recall@3 0.94), planning (schema, validator, remediator), gateway,
      observability; 43 tests; MCP tool evidence (`evaluation/mcp_tool_check.md`).
- [x] 5. P5 building health/bars/attack from range; P6 defeat when all three core buildings fall + result screen.
- [x] 6. Unity AI: snapshot + VisibilityService, bridge (chunked RPCs), PendingPlanStore,
      GameActionValidator, executor (same Host paths), House site selector, F1 panel, start script.
- [x] 7. Evaluation (16 prompts, results.csv, summary.md, analysis.md, raw logs), security-tests.md, README,
      setup, architecture, tools, demo checklist, defence notes, report materials, MANUAL_TEST.

## Remaining (needs a human in Unity)
- Play-test everything in `docs/MANUAL_TEST.md` (Unity was open during the run; compile-checked only).
- Re-run `evaluation/run_eval.py` with both game instances open if GPU-shared latency is wanted in the report.
- Screenshots/video listed in `docs/report-materials.md`.

## Next
Manual Unity test → fix anything found → push from your machine.
