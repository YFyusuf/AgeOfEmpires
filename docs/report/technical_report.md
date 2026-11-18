# IEEE conference paper draft content

This is substantive draft content for transfer to the instructor's IEEE A4 conference template. It is not a typeset final paper. The team must supply its own names, reviewed figures, final measurements, slides and live-build evidence.

## Abstract

We extend a Unity6 multiplayer RTS prototype with an optional strategic adviser using Photon Fusion Host authority, a local Ollama model, custom Model Context Protocol tools and retrieval of project-specific rules. A Host-generated, visibility-filtered snapshot is isolated per request. The model selects read-only tools and produces a structured proposal; player approval and deterministic revalidation precede ordinary gameplay commands. The implementation demonstrates real local inference and paid production while retaining existing multiplayer rules. Initial evaluation exposed invalid model target identifiers; evidence-constrained proposal schemas address that failure without giving the model game authority. Two-peer and packaged-build acceptance remain separate from local Editor validation.

## 1. Introduction

RTS planning combines changing resources, force composition, production prerequisites and incomplete opponent information. An LLM can explain options but cannot reliably enforce ownership, numeric constraints or current-state legality. This prototype separates probabilistic advice from deterministic gameplay. Contributions are a per-player Host snapshot boundary, six real read-only MCP tools, local project-rule retrieval, an evidence-bound ActionPlan and a consume-once approval flow.

## 2. Game Design

Four resources support Worker/Builder/Soldier/Archer roles. Town Center and Barracks provide normal timed paid production; House completion adds five population capacity. Stronghold1–3 expands base boundaries, layout and sight. Group movement uses existing grid-slot formation. Soldier has a25% melee bonus against Archer, which retains a ranged advantage. Loss requires destruction of all three core building types, not Stronghold alone. Worker harvesting currently deposits directly into the owner wallet at the node; there is no physical carry/return cycle. This is a stated limitation against a strict gather-and-return interpretation.

## 3. System Architecture

Client questions target the Host through Fusion, whose sender identity supplies authorization. The Host refreshes its existing owner FogGrid and includes only own resources/units/buildings and currently visible enemy entities. An async fixed-loopback client authenticates to the Python gateway. Each request owns a private MCP subprocess/snapshot. Ollama receives discovered tool descriptions and selected tool results, never unrestricted game memory. A separate grammar-constrained pass creates the final plan. The UI shows cost proposal, actual game-data cost, reasons, confidence, evidence, source IDs and trace.

## 4. Multiplayer Method

The project uses Fusion2.1.4 Host/Client topology. InputAuthority denotes player ownership; StateAuthority performs economic/combat changes. New AI execution adapters call the same internal production/build/move/attack/upgrade paths as ordinary requests after checking the actual owner. Host-local delivery avoids relying on a self-directed RPC; remote questions/replies use targeted static RPCs. Existing player economies replicate the terminal match outcome. The AI feature does not convert visual fog into full replication-level anti-cheat secrecy.

## 5. MCP and Agent Design

The official Python SDK1.26.0 provides stdio discovery and calls. Resources, army, visible enemies and Stronghold tools inspect real safe state. Cost estimation uses the live UnitData catalog; knowledge search returns source IDs/text/scores. Tool schemas prohibit identity substitution and unknown arguments. The model chooses tools rather than running a fixed sequence. Limits, repeated-call caching and bounded schema correction prevent unlimited loops. Real protocol tests cover every tool with valid and invalid inputs and concurrent snapshot isolation.

## 6. RAG Method

Knowledge consists of four actual unit records, four building records, one real progression record and nine rules/strategies. Suggested PDF counts are not treated as a mandate to invent absent content. Export code resolves real asset GUIDs and chooses Archer's actual RangedCombat stats. Stable records are chunked at1200 characters and indexed in SQLite FTS5. BM25 with Unicode tokenization and small Turkish/English keyword aliases yields top-k results. This is documented lexical retrieval, not an embedding/vector claim. Three knowledge-query checks and actual strategy traces provide retrieval evidence.

## 7. Structured Actions and Human Control

The wire schema permits TRAIN_UNIT, BUILD House, MOVE_GROUP, ATTACK_TARGET and UPGRADE_STRONGHOLD. An additional generation schema restricts IDs to owned/visible entities actually returned by tools. This shapes proposals without creating authority. The Host validates the original JSON and binds plans to their owner/session. Approval expires after120 seconds and consumes the plan before effects. Current resources, reserved population, producer readiness, ownership, visibility and coordinates are checked again. Reject does not spend, spawn, move or build. Multi-order execution is explicitly partial: accepted earlier orders remain if a later command fails; no automatic replay occurs.

## 8. Security

Hidden opponent data is removed before gateway/model access. Tools have no shell, arbitrary HTTP, file-write, game-spawn or debug capability. The local bearer token never travels through Photon or prompts. RAG/tool contents are untrusted data. Obvious privilege/hidden-data bypass requests are restricted to read-only output, while capability boundaries and Host validation independently enforce safety. The trust model assumes the Host machine/account is trusted; a modified Host or same-account process with local credentials is outside scope.

## 9. Evaluation

Use `evaluation/metrics.json`, `results.csv`, `unity_evaluation.json`, protocol logs and Unity checks for final figures. Ten labeled bilingual questions measure HTTP end-to-end latency, exact tool-set match and precision/recall; the real Host validator measures rejected proposed actions. The preserved unconstrained baseline had mean41.3s, median34.0s, slowest85.6s, exact-set match50%, and7/8 invalid actions. The major failure was missing target IDs rather than illegal execution: the Host rejected them. Final measurements must be reported alongside this baseline, including any remaining failures. The controlled local Single scene is not a substitute for a two-peer network benchmark.

## 10. Challenges and Lessons Learned

Tool calling and final JSON grammar were separated to avoid interfering constraints. The model sometimes returned confidence100 instead of0–1, requiring an explicit semantic check and one correction. Model-selected tools could omit producer evidence; runtime reminders and evidence-bound identifiers reduce this problem. Grounded output still needs current Host checks, because resources and targets change while inference runs. The existing building prefabs lacked health, so they were connected to the existing combat/replication components with an idempotent Editor preparation step. Building death does not charge unit population.

## 11. Conclusion and Future Work

The implemented boundary supports a real local adviser, structured review and ordinary paid gameplay effects. Remaining work includes live two-peer tests, final Windows build, full physical deposit travel, broader language/strategy evaluation and optional transport-level interest management. These limitations are delivery/testing facts, not hidden behind a successful compile. Model quality and latency should continue to be measured before expanding autonomous responsibilities.

## Appendix and references

Include selected redacted tool logs, the ActionPlan schema, labeled prompts, the requirements matrix and setup instructions. Cite the supplied course brief, official Photon Fusion documentation, official MCP Python SDK, Ollama tool-calling/structured-output documentation and SQLite FTS5 documentation. Final authors must independently understand the authority model, three tools, retrieval pipeline, validator and one adversarial test.
