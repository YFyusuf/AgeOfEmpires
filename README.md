# AgeOfEmpires — CSE-377 Agentic Multiplayer RTS

Unity 6000.6.0f1 / Photon Fusion 2.1.4. Open `Assets/Scenes/MainWorld.unity`; use the existing Host/Join controls.

The optional runtime AI Commander uses the Host's safe visibility-filtered state, a local Python gateway, the official MCP SDK, Ollama `qwen2.5:7b`, SQLite FTS5 RAG, structured plans and explicit player approval. It never uses the manual demo economy/spawn APIs.

- [AI setup and EXE instructions](docs/setup.md)
- [Architecture and action semantics](docs/architecture.md)
- [Requirements matrix with PDF pages](docs/REQUIREMENTS_MATRIX.md)
- [Security boundaries](docs/security.md)
- [Tests and eight-minute demo](docs/testing.md)
- [Detailed implementation report](AI_INTEGRATION_REPORT.md)
- [Manual army/demo controls](ARMY_DEMO_PANEL.md)

Python dependencies are pinned under `ai/requirements.txt`, isolated in `ai/.venv`. Local credentials, transient snapshots and model/server logs stay in ignored `ai/.local`. No model binary belongs in Git. Rebuild the knowledge index after changing unit/building/rule data. Normal RTS gameplay works without the AI services.

Editor validation menus are under `RTS > Validation`. Local Fusion Single tests do not replace a two-instance Host/Client acceptance run. Final Windows build, team paper/slides and the students' own commits remain delivery tasks documented in the report.
