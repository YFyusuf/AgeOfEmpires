# AgeOfEmpires — Agentic Multiplayer RTS (CSE-377)

Two-player, Age-of-Empires-inspired RTS built with **Unity 6 + Photon Fusion 2 (Host Mode)**, extended
with a runtime **AI Strategic Commander**: a local LLM (Ollama `qwen2.5:7b`) that inspects the game
through a **custom MCP server**, retrieves game rules through **RAG**, proposes **schema-validated
ActionPlans**, and executes nothing without the player's **approval** and the Host's
**GameActionValidator**.

## Game
- Resources: wood, stone, gold, food (trees, rocks, gold rocks, fruit trees; Workers gather).
- Units: Worker (gather), Builder (Houses), Soldier (melee, +25% vs Archer), Archer (ranged, costs Gold).
- Buildings: Stronghold (3 levels: bigger base, vision, +5 population each), Town Center, Barracks, House (+5 population).
- Selection, formation moves, attacks on units and buildings, health/death, fog of war.
- Win/lose: a player whose Stronghold, Town Center and Barracks are all destroyed loses.

## AI Strategic Commander (F1 in game)
- Ask in Turkish or English: "Kaç askerim var?", "Nasıl gelişmeliyim?", "Okçulara karşı ne iyi?".
- The model chooses MCP tools (4 live-state, 1 RAG, 1 cost, 1 proposal); simple questions use one tool.
- Plans show cost, reasons, confidence and evidence with **[Onayla] [Reddet] [Neden?]**.
- Approval → Host re-validates against the current state → same code path as normal player actions.

## Quick start
1. `ollama pull qwen2.5:7b` (once) — Ollama must be running.
2. `ai\commander\start_commander.bat` (creates the venv on first run, warms the model, serves 127.0.0.1:8770).
3. Open the project in Unity 6000.6, play `MainWorld`, press **Host** (F9) in one instance and **Join** (F10) in another.

Details: [docs/setup.md](docs/setup.md).

## Documentation
| Topic | File |
|---|---|
| Setup & troubleshooting | [docs/setup.md](docs/setup.md) |
| Architecture, authority model, data flow | [docs/architecture.md](docs/architecture.md) |
| MCP tools (contracts, scopes) | [docs/tools.md](docs/tools.md) |
| Approved design / decisions / progress | [docs/design.md](docs/design.md), [docs/decisions.md](docs/decisions.md), [docs/progress.md](docs/progress.md) |
| Evaluation results | [evaluation/summary.md](evaluation/summary.md), [evaluation/results.csv](evaluation/results.csv) |
| Security tests | [evaluation/security-tests.md](evaluation/security-tests.md) |
| MCP tool evidence | [evaluation/mcp_tool_check.md](evaluation/mcp_tool_check.md) |
| Demo checklist (9 scenarios) | [docs/demo_checklist.md](docs/demo_checklist.md) |
| Oral defence notes (TR) | [docs/defense-notes.md](docs/defense-notes.md) |
| Report material list | [docs/report-materials.md](docs/report-materials.md) |
| Manual Unity checks | [docs/MANUAL_TEST.md](docs/MANUAL_TEST.md) |

## Repository layout
```
Assets/Scripts/            Unity gameplay (Base, BuildingS, Combat, Commands, Networking, Units, UI, …)
Assets/Scripts/AI/         AI integration: snapshot, VisibilityService, bridge, validator, executor, panel
ai/commander/              Python service: MCP server, agent, LLM adapter, RAG, planning (see its README)
evaluation/                prompts.jsonl, run_eval.py, results.csv, summary.md, security-tests.md, logs/
docs/                      architecture, setup, tools, demo checklist, defence notes
tools/compile_check.ps1    compile all scripts with dotnet (no Unity needed)
```
Legacy folders `ai/agent`, `ai/rag`, `ai/.venv`, `.ai-work/` are leftovers of a removed prototype; they are
ignored by Git and not used by the new system.

## Dependencies
Unity 6000.6.0f1, Photon Fusion 2.1.4, Input System, TextMeshPro, URP (in the Unity project).
Python ≥ 3.11: `mcp==2.3.0`, `pydantic==2.14.4`, `httpx==0.28.1`, `pytest==9.2.0` (dev) — pinned in
`ai/commander/pyproject.toml`. Ollama ≥ 0.40 with `qwen2.5:7b`. No API keys; the Unity↔service key is
generated at start-up outside the repository.
