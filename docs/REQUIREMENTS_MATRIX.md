# CSE-377 requirements matrix

Source: supplied 20-page CSE-377 Agentic Multiplayer RTS Project 2026 PDF. Page numbers below are printed PDF page numbers. User implementation notes supplement the PDF; examples do not silently become mandatory game content. Final evidence is in `evaluation/`, `ARMY_DEMO_VALIDATION.txt`, and `AI_INTEGRATION_REPORT.md`.

PASS means demonstrated by the named local automated check or directly verified source/configuration. It never implies an unperformed two-machine test. PARTIAL distinguishes implementation from remaining acceptance work.

| PDF section / page | Requirement / strength | Existing state and implementation | Evidence / method | Status |
|---|---|---|---|---|
| 1–2 / 3 | Unity 6, C#, version control — required | Existing Unity6000.6, C# and Git; preserved | ProjectSettings, source, git status | PASS |
| 2,4 / 3–5 | Fusion or PUN; at least two players — required | Existing Fusion2.1.4 Host/Client, owner economies, commands | Previous user multiplayer tests; AI Client acceptance remains live | PARTIAL |
| 3 / 4 | At least three resources — required | Wood/Stone/Gold/Food, NetworkPlayerEconomy/ResourceWallet | Existing Army/Demo regression checks | PASS |
| 3 / 4 | Worker gather **and deposit** — required | Existing Harvest credits wallet at node. No carry/return trip | ResourceGathering / ResourceNode reviewed; explicitly documented | PARTIAL |
| 3 / 4 | At least three distinct units — required | Worker/Builder/Soldier/Archer; actual data/prefabs | UnitData catalog; health100/speed3.5 remain equal, stricter stat-diversity interpretation needs tuning | PARTIAL |
| 3 / 4 | Three buildings, required producer — required | Stronghold/TC/Barracks/House; normal paid queues | NetworkBuildingProduction, validator | PASS |
| 3 / 4 | Selection, move, attack, basic group behaviour — required | Existing selection/commands/FormationManager preserved | Local nav/paid queue tests; manual group exercise needed | PARTIAL |
| 3 / 4 | Health/damage/death/targeting/counter — required | Existing unit combat; added Soldier→Archer 25% bonus and building health | Counter test, actual prefab spawning; full live siege needed | PARTIAL |
| 3 / 4 | Gameplay progression — required | Existing Stronghold1–3 expands boundary/fences/sight | Existing Stronghold checks / upgrade paths | PASS |
| 3,11 / 4,13 | Fog knowledge limits — required | Existing per-player fog; new Host fresh filtering fails closed | Hidden enemy excluded from real snapshot; hidden target denied | PASS |
| 3–4 / 4 | Clear synchronized win/lose — required | New MatchResultService, replicated economy MatchOutcome; all three core types must be gone | Local core-loss formula and actual building death pass; live two-player terminal result outstanding | PARTIAL |
| 4 / 4–5 | AI shares normal authoritative command path — required | Host owner-checked adapters to queue/build/move/attack/upgrade | GameActionValidator / Host service checks | PARTIAL |
| 5 / 5–6 | Runtime agent architecture; no direct LLM game authority — required | Separate gateway, agent, MCP, RAG, plan, approval and validator | Source architecture and real integration test | PARTIAL |
| 6.1 / 6 | ≥5 custom tools, ≥3 live tools — required | Six tools; resources/army/enemies/Stronghold read safe live state | Real SDK stdio list/call valid+invalid test | PASS |
| 6.1 / 6 | Inspector or own test client; valid/invalid inputs — required | Official ClientSession test client | evaluation/mcp_protocol.json; ai/tests/test_services.py | PASS |
| 6.2 / 6 | Exact suggested tool names / recent events — recommended | Six meaningful tools; no fabricated recent-event tool | Documented contracts in server and architecture | PASS |
| 6.4,11.2 / 7,13 | Safe authenticated per-player session — required | Engine sender→Host snapshot→private per-request MCP process | Concurrent distinct snapshot resource isolation test | PARTIAL |
| 7 / 8–9 | ≥3 different relevant dynamic tools for one query — required | Ollama chooses discovered MCP tools; bounded loop/cache | evaluation/unity_model_reply.json + tool_calls.jsonl | PASS |
| 7.3 / 9 | Tool limits/logging/errors/no secrets — required | Seven rounds, fourteen calls, schema checks, bounded traces | Agent tests/probe failures and recovery log | PASS |
| 8 / 9–10 | Real knowledge records, retrieval and source IDs — required | 18 records, actual asset extraction, FTS5/BM25, stable IDs | Three retrieval questions pass | PASS |
| 8.1 / 9 | Six units/four tech records — **suggested** | Four actual units and real Stronghold progression; no invented cavalry/research | Exporter origins cite actual source files | PASS |
| 8 / 9–10 | Three knowledge questions; RAG + live state strategy — required | Three retrieval checks; real strategy model uses both tool groups | Raw trace / retrieval tests; evaluate actual responses | PASS |
| 9 / 11–12 | Typed JSON Schema ActionPlan — required | Shared contract; Python schema + strict C# original-JSON validation | Unknown type/property and numeric tests | PASS |
| 9 / 11 | Suggested RESEARCH and sample units — examples | Unsupported research deliberately absent; five supported game actions | Schema allowlist / validator | PASS |
| 9.1,10 / 12–13 | Current-state deterministic validation — required | Aggregate resources/pop, prerequisites, ownership, visible targets, bounds | Stale resource, foreign producer, hidden target checks | PASS |
| 10 / 12–13 | Approve/Reject/Why; no effects on Reject — required | UI and owner-bound consumed plans; current Host revalidation | Host approval/rejection/replay + real model paid execution (30 local checks) | PASS |
| 11 / 13–14 | Prompt injection, tool auth, fog before model — required | Safe capability boundary + system rules; no demo/shell mutation | Protocol rejection; hidden snapshot sentinel; real attack prompt evaluation | PARTIAL |
| 12 / 14–15 | Latency mean/median/slowest — required | Real evaluation runner records HTTP end-to-end timings | evaluation/results.csv / metrics.json | PASS |
| 12 / 14–15 | Tool accuracy ≥10 labeled prompts — required | Ten labeled English/Turkish cases; exact set, precision and recall | evaluation/prompts.jsonl/results.csv | PASS |
| 12 / 14 | Invalid-action rate — required | Real generated actions checked by actual Unity Host validator | evaluation/unity_evaluation.json | PASS |
| 12 / 14–15 | Injection result and failure discussion — required | Real attack query plus recorded invalid arguments/repeated-call failure | security log / report | PASS |
| 13 / 15 | Nine live demo scenarios — required | Reproducible sequence in docs/testing.md | Live two-instance presentation still required | NOT TESTED |
| 14 / 15–16 | Source, setup, schemas, RAG, raw evaluation — required | Repository files and documented local environment | Final report file inventory | PARTIAL |
| 14,16 / 15,17 | IEEE report, slides, live build — final deliverables | Technical report draft and demo script; final paper/slides/build need team review | docs/report / docs/testing.md | PARTIAL |
| 14 / 15 | Meaningful history by both students — required delivery process | User explicitly prohibits automatic commits/push | Team must make/review their own commits | NOT TESTED |
| 15 / 16 | Rubric weights — assessment, not a new feature | RTS20%, multiplayer15%, MCP15%, agent/RAG20%, HITL/security10%, evaluation10%, demo/report10% | Mapped above; no grade claimed | PASS |
| 17–18 / 17–18 | Suggested layout and references — guidance | Adapted to existing repository; no Unity folder move | docs/architecture.md | PASS |
| App.A–B / 19–20 | Examples and evaluation template — guidance | Actual game values, ten labeled cases, no copied nonexistent AoE content | Catalog, schemas, evaluation files | PASS |

The master task's second pasted file stops mid-sentence at “AI”; the complete first task supplies the remaining requested scope. Neither PDF example code nor document text is permission for external communication or automatic Git publication.
