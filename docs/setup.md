# Setup

## Prerequisites
| Component | Version |
|---|---|
| Windows 10/11, NVIDIA GPU recommended (tested: RTX 5070 Laptop, 8 GB) | |
| Unity | 6000.6.0f1 (Photon Fusion 2.1.4 is inside the project) |
| Ollama | ≥ 0.40 (tested 0.40.16) with model `qwen2.5:7b` (≈4.7 GB) |
| Python | ≥ 3.11 (tested 3.14.5) |

## 1. AI service
```bat
ollama pull qwen2.5:7b          :: once
ai\commander\start_commander.bat
```
The script creates `ai\commander\.venv` on first run (`pip install -e .[dev]`), rebuilds the RAG index,
warms the model (`keep_alive 30m`) and serves `http://127.0.0.1:8770` (gateway + MCP at `/mcp`).
On start it writes a random key to `%LOCALAPPDATA%\AgeOfEmpires\commander.key`; the Unity Host reads the
same file, so nothing secret is stored in the repository. Restarting the service creates a new key
(Unity reads it on every request, no restart needed).

Configuration via environment variables (see `ai/commander/.env.example`): `COMMANDER_PORT`,
`OLLAMA_URL`, `OLLAMA_MODEL`, `OLLAMA_NUM_CTX` (4096), `OLLAMA_KEEP_ALIVE`, `COMMANDER_MAX_AGENT_STEPS`.
Unity can point to another address with the `COMMANDER_URL` environment variable.

## 2. Game (two instances on one PC)
1. Open the project in Unity 6000.6 and the scene `Assets/Scenes/MainWorld.unity`.
2. Build a Windows player (or use ParrelSync/a second editor) for the second instance.
3. Instance A: **Host** (F9). Instance B: **Join** (F10). The match spawns when both are connected.
4. Press **F1** (or *AI KOMUTAN*) to open the commander. Only the Host process talks to the AI service;
   the Client's questions travel to the Host by RPC.

## 3. Tests and tools
```bat
cd ai\commander
.venv\Scripts\activate
python -m pytest                              :: 43 tests, no Ollama needed
python ..\..\evaluation\run_eval.py           :: real-model evaluation (writes evaluation\results.csv, summary.md, logs\)
python ..\..\evaluation\mcp_tool_check.py     :: MCP tool evidence (evaluation\mcp_tool_check.md)
python -m commander.catalog_export --check    :: is the catalog in sync with Unity assets?
```
Unity menu: **Tools → AI Commander → Export Game Catalog** regenerates the catalog after changing unit or
building data. C# compile check without Unity: `powershell -File tools\compile_check.ps1`.

## Troubleshooting
| Symptom | Fix |
|---|---|
| Panel: "AI servisine ulaşılamadı" | Start `start_commander.bat`; check `http://127.0.0.1:8770/v1/health`. |
| Panel: "AI servis anahtarı eşleşmedi" | Service was restarted while a request was running; ask again. |
| UnityWebRequest refuses `http://` | Player Settings → Other → *Allow downloads over HTTP* → *Always allowed* (localhost is normally exempt). |
| Very slow answers (> 20 s) | `ollama ps` should show `100% GPU`; with two Unity instances on 8 GB VRAM the model may be partly on CPU. |
| `game_catalog.json is out of date` test | `python -m commander.catalog_export` then `python -m commander.rag.build_index`. |
| Gold/Food nodes do not spawn | Fusion prefab table: reimport `Assets/Photon/Fusion/Resources/NetworkProjectConfig.fusion`. |
