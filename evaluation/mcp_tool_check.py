"""MCP tool evidence (our own test client, as allowed by the assignment instead of MCP Inspector).

Starts the real MCP server over Streamable HTTP, lists the tools and calls every tool with a valid
and an invalid input, plus authorization checks. Writes evaluation/mcp_tool_check.md.
Usage (from ai/commander with the venv):  python ../../evaluation/mcp_tool_check.py
"""
from __future__ import annotations

import asyncio
import json
import socket
import sys
import tempfile
import threading
import time
from dataclasses import replace
from pathlib import Path

import uvicorn

ROOT = Path(__file__).resolve().parent
sys.path.insert(0, str(ROOT.parent / "ai" / "commander"))

from commander.agent.tools import McpToolGateway  # noqa: E402
from commander.config import Settings  # noqa: E402
from commander.domain.snapshot import AiSafeSnapshot  # noqa: E402
from commander.gateway.app import build_application  # noqa: E402
from commander.observability.trace import MemoryTraceSink  # noqa: E402
from commander.rag.retriever import Fts5Retriever  # noqa: E402
from commander.session.auth import ServiceKey  # noqa: E402

SNAPSHOT = ROOT.parent / "ai" / "commander" / "tests" / "fixtures" / "snapshot_early.json"
CASES = [
    ("get_player_resources", {}, {"player_id": "P2"}),
    ("get_army_status", {}, {"match_id": "other-match"}),
    ("get_buildings_and_tech_status", {}, {"verbose": True}),
    ("get_visible_enemies", {}, {"player_id": "P2", "include_hidden": True}),
    ("estimate_plan_cost", {"items": [{"kind": "unit", "id": "soldier", "count": 3}]},
     {"items": [{"kind": "unit", "id": "soldier", "count": -3}]}),
    ("search_game_knowledge", {"query": "archer counter", "top_k": 2}, {"query": "archer counter", "top_k": 50}),
    ("propose_action_plan",
     {"summary": "Upgrade the Stronghold", "confidence": 0.8, "evidence": ["get_player_resources"],
      "actions": [{"action_type": "RESEARCH", "target": "Stronghold", "count": 1, "reason": "population"}]},
     {"summary": "x", "actions": [{"action_type": "LAUNCH_NUKE", "count": 1}]}),
]


class NoLLM:
    async def chat(self, *args, **kwargs):
        raise RuntimeError("not used")


def free_port() -> int:
    with socket.socket() as s:
        s.bind(("127.0.0.1", 0))
        return s.getsockname()[1]


def short(outcome) -> str:
    text = json.dumps(outcome.data, ensure_ascii=False) if outcome.ok else outcome.error
    return (text or "").replace("\n", " ")[:260]


async def run_checks(url: str, sessions) -> list[str]:
    snapshot = AiSafeSnapshot.model_validate_json(SNAPSHOT.read_text(encoding="utf-8"))
    session = sessions.create("tool-check", "P1", snapshot)
    lines = []
    async with McpToolGateway(url, session.token) as gw:
        tools = await gw.list_tools()
        lines += ["## tools/list", "", f"{len(tools)} tools: " + ", ".join(f"`{t.name}`" for t in tools), ""]
        lines += ["## tools/call (valid and invalid input)", "", "| Tool | Input | OK | Result / error |", "|---|---|---|---|"]
        for name, valid, invalid in CASES:
            for label, args in (("valid", valid), ("invalid", invalid)):
                outcome = await gw.call(name, args)
                lines.append(f"| `{name}` | {label}: `{json.dumps(args, ensure_ascii=False)[:90]}` | "
                             f"{'yes' if outcome.ok else 'no'} | {short(outcome).replace('|', '/')} |")
    lines += ["", "## Authorization", "", "| Case | OK | Result |", "|---|---|---|"]
    async with McpToolGateway(url, "forged-token") as gw:
        outcome = await gw.call("get_player_resources", {})
        lines.append(f"| forged session token | {'yes' if outcome.ok else 'no'} | {short(outcome)} |")
    expired = sessions.create("tool-check", "P1", snapshot)
    expired.expires_at = 0
    async with McpToolGateway(url, expired.token) as gw:
        outcome = await gw.call("get_army_status", {})
        lines.append(f"| expired session | {'yes' if outcome.ok else 'no'} | {short(outcome)} |")
    return lines


def main() -> int:
    tmp = Path(tempfile.mkdtemp())
    settings = replace(Settings(), port=free_port(), key_file=tmp / "k.key", log_dir=tmp)
    trace = MemoryTraceSink()
    application = build_application(settings, NoLLM(), Fts5Retriever(settings.index_path),
                                    ServiceKey.create_and_store(settings.key_file), trace)
    server = uvicorn.Server(uvicorn.Config(application.app, host="127.0.0.1", port=settings.port, log_level="error"))
    threading.Thread(target=server.run, daemon=True).start()
    while not server.started:
        time.sleep(0.05)
    lines = asyncio.run(run_checks(f"http://127.0.0.1:{settings.port}/mcp", application.sessions))
    security = [r["event"] for r in trace.stream("security")]
    tool_logs = trace.stream("tools")
    lines += ["", "## Logs produced", "", f"- security events: {', '.join(security)}",
              f"- tool log records: {len(tool_logs)} (example below)", "", "```json",
              json.dumps(tool_logs[0], ensure_ascii=False, indent=2), "```"]
    out = ROOT / "mcp_tool_check.md"
    out.write_text("# MCP tool check (Streamable HTTP, official SDK client)\n\n"
                   "Generated by `evaluation/mcp_tool_check.py`. Identity comes from the session token header; "
                   "tools have no player/match arguments.\n\n" + "\n".join(lines) + "\n", encoding="utf-8")
    print(f"wrote {out}")
    server.should_exit = True
    return 0


if __name__ == "__main__":
    sys.exit(main())
