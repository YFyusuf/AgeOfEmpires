"""Agent-side tool port and its MCP client adapter."""
from __future__ import annotations

import json
from contextlib import AsyncExitStack
from dataclasses import dataclass
from typing import Any, Protocol

from mcp.client.session import ClientSession
from mcp.client.streamable_http import streamable_http_client
from mcp.shared._httpx_utils import create_mcp_http_client

from commander.agent.schema import compact
from commander.llm.base import ToolSpec


@dataclass(frozen=True)
class ToolOutcome:
    ok: bool
    data: Any = None
    error: str | None = None


class ToolGateway(Protocol):
    async def list_tools(self) -> list[ToolSpec]: ...
    async def call(self, name: str, arguments: dict[str, Any]) -> ToolOutcome: ...


class McpToolGateway:
    """Opens one MCP session per question. The session token is sent only as an HTTP header."""

    def __init__(self, url: str, session_token: str):
        self._url = url
        self._token = session_token
        self._stack = AsyncExitStack()
        self._session: ClientSession | None = None

    async def __aenter__(self) -> "McpToolGateway":
        http = await self._stack.enter_async_context(
            create_mcp_http_client(headers={"Authorization": f"Bearer {self._token}"}))
        streams = await self._stack.enter_async_context(streamable_http_client(self._url, http_client=http))
        read, write = streams[0], streams[1]
        self._session = await self._stack.enter_async_context(ClientSession(read, write))
        await self._session.initialize()
        return self

    async def __aexit__(self, *exc) -> None:
        await self._stack.aclose()

    async def list_tools(self) -> list[ToolSpec]:
        result = await self._session.list_tools()
        return [ToolSpec(t.name, (t.description or "").strip(), compact(t.input_schema)) for t in result.tools]

    async def call(self, name: str, arguments: dict[str, Any]) -> ToolOutcome:
        result = await self._session.call_tool(name, arguments)
        text = " ".join(getattr(c, "text", "") for c in result.content).strip()
        if result.is_error:
            return ToolOutcome(False, error=text or "tool error")
        if result.structured_content is not None:
            return ToolOutcome(True, data=result.structured_content)
        try:
            return ToolOutcome(True, data=json.loads(text))
        except json.JSONDecodeError:
            return ToolOutcome(True, data=text)
