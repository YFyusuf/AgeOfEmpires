# Architecture

## 1. Components and trust boundaries

```mermaid
flowchart LR
  subgraph Client["Unity Client (player 2)"]
    P2[AiCommanderPanel] --> B2[AiCommanderBridge<br/>on own NetworkPlayerEconomy]
  end
  subgraph Host["Unity Host (state authority, player 1)"]
    B1[AiCommanderBridge] --> SB[AiSafeSnapshotBuilder]
    SB --> VS[VisibilityService.FilterFor<br/>fog of war]
    B1 --> PS[PendingPlanStore]
    B1 --> GV[GameActionValidator]
    GV --> EX[AiPlanExecutor]
    EX --> GP[Same Host methods as players:<br/>QueueProduction · TryUpgradeOnHost · TryStartHouseOnHost]
  end
  subgraph Py["Python Commander service 127.0.0.1:8770"]
    GW[Gateway /v1/ask<br/>X-Commander-Key] --> SC[RequestScheduler FIFO]
    SC --> SV[CommanderService]
    SV --> AR[AgentRunner]
    AR --> LLM[LLMClient → Ollama qwen2.5:7b]
    AR --> MC[MCP client<br/>Authorization: session token]
    MC --> MS[Custom RTS MCP server /mcp<br/>7 tools, scopes]
    MS --> SS[(Session store<br/>fog-filtered snapshot)]
    MS --> RAG[(FTS5 knowledge index)]
    MS --> PL[Plan validator + remediator]
  end
  B2 -- "RPC_ToHost (InputAuthority only)" --> B1
  B1 -- "RPC_ToClient (chunked)" --> B2
  B1 -- HTTP JSON --> GW
```

Three trust boundaries:
1. **Unity Host** is the only owner of game truth (Fusion Host Mode). Clients only send requests (RPCs).
2. **Python service** receives one player's `AiSafeSnapshot`, already fog-filtered on the Host. It never
   sees the full world, the enemy economy or hidden positions — they are never serialized.
3. **LLM** only sees tool results it asked for and can only *propose*; it has no write tool.

## 2. Ask flow

```mermaid
sequenceDiagram
  participant C as Client panel
  participant H as Host bridge
  participant G as Gateway/Service
  participant A as Agent
  participant M as MCP server
  participant L as LLM
  C->>H: RPC_ToHost(Ask, question)  [identity = RPC source]
  H->>H: AiSafeSnapshotBuilder.Build(player) (VisibilityService.FilterFor)
  H->>G: POST /v1/ask {match_id, player, question, snapshot}
  G->>G: create session (token, scopes, TTL 90 s)
  A->>L: system + question + read-only tool list
  L-->>A: tool calls (one or several)
  A->>M: call tools (Bearer session token)
  M-->>A: typed results (+ snapshot_age_s / stale)
  A->>L: results as labelled lines (≤3 tool rounds)
  A->>L: final turn, JSON grammar (answer, plan_requested, actions)
  A->>M: propose_action_plan (code submits the plan, scope plan:propose)
  G->>G: strict schema → evidence check → rule validation → remediation → confidence cap
  G-->>H: {answer, notes, plan?, plan_id, plan_status, tools_used}
  H->>H: PendingPlanStore.Add(owner, plan)
  H-->>C: RPC_ToClient(Answer) — chunks of 100 chars
```

## 3. Approval flow (human in the loop)

```mermaid
sequenceDiagram
  participant C as Client panel
  participant H as Host bridge
  C->>H: RPC_ToHost(Approve | Reject, plan_id)
  H->>H: PendingPlanStore.TryTake (owner match, TTL 120 s, single use)
  alt Reject
    H-->>C: "Plan reddedildi; oyun durumu değişmedi" (logged)
  else Approve
    H->>H: GameActionValidator.Validate(plan, CURRENT state)
    alt invalid now
      H-->>C: validator errors, nothing executed
    else valid
      H->>H: AiPlanExecutor → same Host methods as normal actions
      H-->>C: per-action results
    end
  end
  H->>H: POST /v1/decision (audit log)
```

## 4. Multiplayer authority model
- **Topology:** Photon Fusion 2.1.4 **Host Mode** (`FusionSessionLauncher`: Host / Client, 2 players).
- **State authority:** the Host simulates everything that changes the game: wallet (`ResourceWallet`),
  production queues, building/House construction, combat damage, Stronghold upgrades, fog grids for all
  players, match outcome. Networked properties (resources, population, health, Stronghold level,
  `Defeated`) replicate to clients.
- **Clients** send intents only: `RPC_RequestProduction`, `RPC_Upgrade`, `RPC_RequestHouse`,
  `RPC_RequestMove/Attack/Gather`, `RPC_ToHost` (AI). The Host validates each one.
- **Why Host Mode:** a two-player classroom RTS needs one authoritative economy and combat simulation;
  Host Mode gives that without a dedicated server and makes AI security simple (the AI is reachable
  only from the Host process).
- **AI actions use the same path:** an approved plan calls `NetworkBuildingProduction.QueueProduction`
  (via `TryQueueOnHost`), `NetworkStrongholdUpgrade.TryUpgradeOnHost` and
  `NetworkUnitMovement.TryStartHouseOnHost` — exactly what the player's RPCs call.

## 5. Security layers (code, not prompt)
| Threat | Control | Where |
|---|---|---|
| Fog-of-war leak | Snapshot built from what the player can see; zones instead of coordinates; strict snapshot schema rejects extra fields | `VisibilityService.FilterFor`, `domain/snapshot.py` (`extra="forbid"`) |
| Identity spoofing | No `player_id`/`match_id` tool arguments; identity = Fusion RPC source → session token in MCP header | `AiCommanderBridge`, `mcp_server/access.py` |
| Over-reach | Per-tool scopes; no write/file/shell/HTTP tools; unknown tools and extra arguments rejected and logged | `access.py`, `agent/runner.py` |
| Malformed/illegal plans | Strict typed schema (oneOf), rule validator, deterministic remediator; never re-asks the model | `domain/action_plan.py`, `planning/*` |
| Stale plans | Host re-validates the whole plan at approval against current state | `GameActionValidator` |
| Unapproved execution | Only `plan_id` travels back; plan is owner-bound, single use, TTL | `PendingPlanStore` |
| Prompt injection | Tool output/documents labelled as data; but the real guarantee is that hidden data is absent and no tool can act | prompts + all of the above |
| Service abuse | Shared key (outside repo), localhost only, request/queue limits, 30 s timeouts | `gateway/app.py`, `scheduler.py`, `CommanderGatewayClient` |

## 6. Design principles applied
- **SRP:** gateway (transport) / service (use case) / agent (loop) / tools (capabilities) / planning
  (rules) / rag / llm adapter are separate modules (`ai/commander/README.md`).
- **DIP:** the agent depends on `LLMClient` and `ToolGateway` protocols; Ollama and MCP are adapters.
  Tests use a scripted fake LLM and fake tools.
- **Patterns used only where they solve a problem:** Adapter (LLM, MCP client), Strategy (queue policy),
  registry by module (`register(mcp, …)` per tool group: a new tool group = a new file), Command-like
  executor on the Unity side (each action type validated and executed through one code path).
- **Single source of game truth for the AI:** `catalog_export.py` reads Unity assets; RAG records, the
  cost tool and the validator all use that catalog, so the AI cannot drift from the game data.
