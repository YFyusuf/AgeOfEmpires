# Decisions log (autonomous run)

Short entries for choices made without asking. Newest last.

- 2026-11-20: Unity Editor was open on the project, so batch-mode builds are impossible. C# compile
  checks use `dotnet build` on gitignored copies of Unity's generated csproj files with a wildcard
  include for new scripts (`tools/compile_check.ps1`).
- P1/P2: only the **network** unit prefabs were changed (offline prefabs are legacy single-player).
  Soldier counter is data-driven (`UnitCombat.bonusAgainst = ArcherData`, x1.25 -> 25 dmg).
- Duplicate health: Archer's second `UnitHealth` removed. Worker also had a stray
  `UnitHealth`+`UnitHealthBar` pair on its `HealthBarCanvas` child (added via `RequireComponent`);
  removed too. `AutoAttack` now ignores any non-primary `UnitHealth` on a GameObject as a guard.
- P3: Gold/Food nodes reuse rock/tree placement (35% of rocks -> Gold, 20% of trees -> Food) as tinted
  prefab variants (`ResourceVisualTint`). No deposit trip (documented simplification).
  Archer costs **75 Gold** (same amount, Gold type).
- P4: Stronghold L2 and L3 each grant +5 population capacity (data in `StrongholdUpgradeCosts`),
  applied on the Host after a successful upgrade (also offline path). House bonus is
  `Building.populationCapacityBonus`.
- AI agent: Ollama ignores tool calls when `format` is set, so the loop is: up to 3 tool rounds (model
  picks tools, several per turn) -> one grammar-constrained JSON turn (`answer`, `plan_requested`,
  flat `actions[{action_type,target,count,reason}]`). A non-empty plan is submitted by code through the
  MCP `propose_action_plan` tool (scope plan:propose). The model-facing `target` is mapped
  deterministically to typed fields (RESEARCH -> next Stronghold level) before strict validation.
- Tool turns are capped at 160 tokens and the model is told to answer `DONE` when it has the data
  (its text is discarded anyway); final turn capped at 400 tokens; temperature 0 for reproducible evals.
- Tool results are given to the model as labelled `key: value` lines (generic renderer); own vs enemy
  fields are prefixed `my_` / `enemy_`. Code-generated texts (errors, remediation notes) use a simple
  TR/EN detector; a script guard replaces model text in another script (seen: Chinese) with a
  deterministic summary built from the structured actions.
- RAG stayed on SQLite FTS5 (recall@3 = 0.94 >= 0.9 target), so no embedding model was downloaded.
- MCP Inspector (npm) was not installed; evidence comes from the SDK test client over real Streamable
  HTTP (`tests/test_mcp_tools.py`, `evaluation/mcp_tool_check.py`). The PDF allows "your own test client".
- P5: buildings reuse `UnitHealth` (+ `NetworkUnitState` sync, `UnitTeam`); HP Stronghold 1500,
  Town Center 1000, Barracks 800, House 300. Attack distance to buildings is measured to the
  footprint (collider AABB, else visual bounds) via `CombatGeometry`. Auto-attack still targets units
  only; buildings are attacked on explicit orders. Right-clicking an own building is a move order.
  A destroyed House removes its +5 capacity; Stronghold level bonuses are not removed (simplification).
- P6: `CoreBuilding` marker on Stronghold/Town Center/Barracks; `NetworkMatchOutcome` (on the player's
  economy object) sets `Defeated` on the Host when all three are gone; both players get a
  runtime-built ZAFER/YENILGI overlay.
