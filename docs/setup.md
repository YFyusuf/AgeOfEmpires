# Windows setup and operation

Run commands from the repository root. Use Python 3.12 (the tested version). Ollama already contains qwen2.5:7b (~4.7 GB); do not download another model.

```powershell
ollama list
Invoke-RestMethod http://127.0.0.1:11434/api/version
# If Ollama is stopped, launch the installed Ollama app, or run: ollama serve
python -m venv ai/.venv
& ai/.venv/Scripts/python.exe -m pip install -r ai/requirements.txt
& ai/.venv/Scripts/python.exe -m ai.rag.export_project
& ai/.venv/Scripts/python.exe -m ai.rag.build_index
./ai/start.ps1
```

On this machine the existing tested interpreter is:
`C:\Users\yusuf\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe`.
If `python` resolves to an inaccessible Windows Store alias, pass that actual interpreter to `ai/start.ps1 -Python 'absolute-path'`, or use it for the venv command. The project venv was already prepared during implementation.

`start.ps1` creates a random private `ai/.local/gateway-token.txt` if absent, indexes knowledge, starts the gateway on **127.0.0.1:8765**, and owns its MCP child processes. A separate always-running MCP service is unnecessary; it starts per request. Press Ctrl+C in the gateway terminal to stop it. No public port, firewall change or Client-side Python/Ollama installation is required. Dependency packages are isolated under `ai/.venv`; deleting that folder reverses their installation. Transitive versions are pinned in requirements.txt.

Open `Assets/Scenes/MainWorld.unity`, Play, then Host/Join normally. Press **AI COMMANDER**, type Turkish or English, then **Ask AI / Analyze**. Read actions, reasons, cost proposal, confidence, sources and tool trace. **ASK WHY / JSON** expands the explanation/JSON; the response area scrolls. Approve submits only the plan ID to the Host; Reject consumes it without gameplay effects. Cancel stops waiting and invalidates the pending plan. Closing the window does not approve anything.

No new Inspector wiring is required. Core building health/team/network components have already been saved into the four existing prefabs. `RTS > AI > Prepare Core Building Combat` is an idempotent repair/setup menu if those component additions are intentionally reverted; it does not alter existing configured health values.

## EXE / two-machine setup

Run Ollama and the gateway on the **Host** machine. The Client connects through Photon and only uses the AI UI. For an EXE outside the repository, set the absolute token-file location **before starting the Host EXE**:

```powershell
$env:RTS_AI_TOKEN_FILE = 'C:\Users\yusuf\AgeOfEmpires\ai\.local\gateway-token.txt'
& 'C:\path\to\AgeOfEmpires.exe'
```

The token is never sent to other Photon players or the model. AI does not require demo mode or Development Build. `-rts-demo` remains a separate, development-only manual testing capability. Never copy credentials into Assets, a prefab, a build, a report, or Git.

After initial package installation/indexing/model setup, LLM/MCP/RAG inference is local. Photon multiplayer still needs the connectivity required by the existing Photon service. An EXE build and two-machine AI test remain separate acceptance steps; do not assume they passed from Editor tests.

If you see AI unavailable: check Ollama `/api/version`, gateway `/health`, local token path, then `ai/.local/logs/errors.jsonl`. Tokens are not printed. Normal play remains usable. Cold model loading and a queued second player can take longer; the UI permits cancellation and has a timeout.
