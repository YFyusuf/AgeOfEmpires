# AI Commander architecture

Unity/Photon Fusion Host remains the sole game authority. AI is an optional adviser.

```mermaid
sequenceDiagram
    participant P as Player / approval UI
    participant H as Fusion Host
    participant G as Loopback gateway
    participant L as Ollama qwen2.5:7b
    participant M as Per-request MCP subprocess
    participant R as SQLite FTS5 RAG
    P->>H: Targeted Fusion question RPC (RpcInfo.Source)
    H->>H: Validate sender, refresh own FogGrid, filter snapshot
    H->>G: Async authenticated HTTP, fixed 127.0.0.1
    G->>M: Private safe snapshot; real MCP initialize/list_tools
    loop Bounded model-selected tool calls
        G->>L: Question + discovered tools + prior results
        L->>G: Tool selection/arguments
        G->>M: MCP call_tool with schema validation
        M->>R: Relevant knowledge search if selected
        M->>G: Safe result
    end
    G->>L: Separate grammar-constrained final ActionPlan pass
    G->>H: Schema-valid plan, host snapshot version, trace
    H->>P: Targeted reply, proposal only
    P->>H: Approve or Reject + opaque plan ID
    H->>H: Consume owner-bound unexpired plan; validate current state
    H->>H: Existing paid production/movement/attack/build/upgrade commands
```

## Responsibilities

- `AiNetworkBridge`: static Fusion RPCs, without new scene/prefab NetworkBehaviour attachment. Questions target the server (`PlayerRef.None`); responses target the requesting player. Host-local responses use direct delivery. Client response handlers require server source. The RPC sender identity is engine supplied, never read from the question/model.
- `AiCommanderService`: bounded fragment assembly, per-player busy/cooldown, request sequence, safe capture, async request lifecycle, pending owner-bound plans, 120-second approval expiry, replay consumption. Host connection credentials remain local.
- `AiGatewayClient`: fixed loopback HttpClient endpoint; proxies and redirects disabled, cancellation, timeout, bounded response. No global relaxation of Unity HTTP policy.
- `AiSafeSnapshot`: own wallet, own living units/buildings, real UnitData catalog, Stronghold progression, currently visible enemies. Uses the same fresh `RTSFogOfWar.UpdatePlayer` rules through an authority-only method; fails closed if unavailable.
- `ai.gateway.server`: loopback-only token authentication, 256 KiB requests, bounded two-request admission, one inference at a time, 240-second total timeout.
- `ai.agent.runtime`: real SDK client, discovers tools, calls Ollama, validates tool parameters, feeds results/errors back, caches identical calls, stops repetition, limits seven rounds/fourteen calls. No hard-coded tool sequence.
- `ai.mcp_server`: official MCP SDK 1.26.0 FastMCP API, six read-only tools. Each subprocess receives one private snapshot; no global shared player store or player-ID tool parameter.
- `GameActionValidator`: strict gameplay checks and existing Host adapters. AI has no references to the demo APIs.

## Supported actions and partial execution

TRAIN_UNIT uses a completed owned producer and real UnitData. BUILD supports House through one owned Builder only. MOVE_GROUP uses existing FormationManager. ATTACK_TARGET requires current visibility and enemy ownership. UPGRADE_STRONGHOLD uses existing upgrade rules.

Schema validation and gameplay validation are separate. Gateway validation does not make an action legal. Host parses the original plan JSON strictly, not only JsonUtility's permissive DTO. Approval preflights aggregate resources/population and checks ownership, prerequisites and targets again. Then existing authority-side methods perform effects. Production reserves population, spends actual resources, and waits for its normal timer.

Multi-order plans are **not transactional**. If a later queue placement, path or command fails, earlier accepted orders remain; execution stops, reports the accepted count and does not automatically replay. Normal production retains its existing spawn-failure refund behaviour.

The model's text cost/confidence are advisory; the Host always recomputes actual costs. AI unavailability never blocks ordinary RTS play.

## Existing RTS review

Resources: NetworkPlayerEconomy/ResourceWallet; InputAuthority identifies owner, StateAuthority mutates. Group slots already existed. Worker Harvest directly credits the owner wallet at the resource node; no physical carry/return cycle is implemented. Stronghold Levels 1–3 change base layout/boundaries/sight. Building health was absent and is now configured using existing UnitHealth/UnitTeam/NetworkUnitState. Soldier melee versus Archer now has a small 25% damage bonus. MatchResultService waits until both players' three core types have been observed, then declares loss only when none remain. Terminal results replicate on each existing economy. Disconnect victory is not part of this objective rule.

## API references consulted

- [Official MCP Python SDK](https://github.com/modelcontextprotocol/python-sdk) — implementation targets pinned installed 1.26.0 APIs, checked by real stdio protocol tests.
- [Ollama tool calling](https://github.com/ollama/ollama/blob/main/docs/capabilities/tool-calling.mdx)
- [Ollama structured outputs](https://github.com/ollama/ollama/blob/main/docs/capabilities/structured-outputs.mdx)

Dynamic tool selection and final JSON grammar are deliberately separate requests. Existing Ollama/model were reused; no model download or upgrade was performed.
