from __future__ import annotations

import json
import socket
import threading
import time
from dataclasses import dataclass, replace
from pathlib import Path
from typing import Callable

import pytest
import uvicorn

from commander.config import Settings
from commander.domain.catalog import GameCatalog
from commander.domain.snapshot import AiSafeSnapshot
from commander.gateway.app import build_application
from commander.llm.base import ChatMessage, LLMResponse, ToolCall, ToolSpec
from commander.observability.trace import MemoryTraceSink
from commander.rag.retriever import Fts5Retriever
from commander.session.auth import ServiceKey

FIXTURES = Path(__file__).parent / "fixtures"


def load_snapshot(name: str) -> AiSafeSnapshot:
    return AiSafeSnapshot.model_validate_json((FIXTURES / f"{name}.json").read_text(encoding="utf-8"))


def snapshot_json(name: str) -> dict:
    return json.loads((FIXTURES / f"{name}.json").read_text(encoding="utf-8"))


@pytest.fixture(scope="session")
def catalog() -> GameCatalog:
    return GameCatalog.load(Settings().catalog_path)


class ScriptedLLM:
    """Fake LLM: each turn returns the next scripted response (or a callable's result)."""

    def __init__(self, script: list[LLMResponse | Callable[[list[ChatMessage]], LLMResponse]]):
        self.script = list(script)
        self.seen: list[list[ChatMessage]] = []
        self.tools_seen: list[list[ToolSpec]] = []

    async def chat(self, messages, tools, response_format=None, max_tokens=None):
        self.seen.append(list(messages))
        self.tools_seen.append(list(tools))
        step = self.script[0] if self.script else final("done")
        if getattr(step, "is_final_turn", False):  # duck-typed: conftest may be imported twice
            if response_format is None:  # a tool turn: the model simply stops calling tools
                return LLMResponse("", [])
            if self.script:
                self.script.pop(0)
            return step.response
        self.script.pop(0)
        return step(messages) if callable(step) else step


@dataclass(frozen=True)
class FinalTurn:
    response: LLMResponse
    is_final_turn: bool = True


def calls(*pairs) -> LLMResponse:
    return LLMResponse("", [ToolCall(name, args) for name, args in pairs])


def final(answer: str, actions: list | None = None, summary: str = "", confidence: float = 0.8,
          evidence: list | None = None) -> "FinalTurn":
    """Structured final turn as the grammar-constrained model would return it."""
    return FinalTurn(LLMResponse(json.dumps({"answer": answer, "plan_requested": bool(actions), "plan_summary": summary, "confidence": confidence,
                                   "evidence": evidence or [], "actions": actions or []}), []))


@dataclass
class LiveServer:
    url: str
    key: str
    trace: MemoryTraceSink
    llm: ScriptedLLM
    sessions: object

    @property
    def mcp_url(self) -> str:
        return self.url + "/mcp"


def _free_port() -> int:
    with socket.socket() as s:
        s.bind(("127.0.0.1", 0))
        return s.getsockname()[1]


@pytest.fixture()
def live_server(tmp_path) -> Callable[[list], LiveServer]:
    servers: list[uvicorn.Server] = []

    def start(script: list) -> LiveServer:
        port = _free_port()
        settings = replace(Settings(), port=port, key_file=tmp_path / "commander.key", log_dir=tmp_path / "logs")
        key = ServiceKey.create_and_store(settings.key_file)
        trace, llm = MemoryTraceSink(), ScriptedLLM(script)
        application = build_application(settings, llm, Fts5Retriever(settings.index_path), key, trace)
        server = uvicorn.Server(uvicorn.Config(application.app, host="127.0.0.1", port=port, log_level="error"))
        threading.Thread(target=server.run, daemon=True).start()
        deadline = time.time() + 10
        while not server.started and time.time() < deadline:
            time.sleep(0.05)
        servers.append(server)
        return LiveServer(f"http://127.0.0.1:{port}", key.value, trace, llm, application.sessions)

    yield start
    for server in servers:
        server.should_exit = True
