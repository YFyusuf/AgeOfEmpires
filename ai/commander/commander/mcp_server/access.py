"""Per-call authorization, logging and session binding shared by every MCP tool.

Identity comes from the `Authorization: Bearer <session token>` header of the MCP HTTP request,
never from tool arguments. Each tool declares a scope; calls outside the session's scopes, without a
valid token, or with arguments outside the tool's schema are rejected and logged as security events.
"""
from __future__ import annotations

import time
from dataclasses import dataclass
from typing import Any, Callable

from mcp.server.mcpserver import Context
from mcp.server.mcpserver.exceptions import ToolError

from commander.domain.catalog import GameCatalog
from commander.observability.trace import TraceSink
from commander.planning.remediator import PlanRemediator
from commander.rag.retriever import KnowledgeRetriever
from commander.session.store import Session, SessionError, SessionStore


@dataclass
class ToolDependencies:
    sessions: SessionStore
    catalog: GameCatalog
    retriever: KnowledgeRetriever
    remediator: PlanRemediator
    trace: TraceSink
    stale_after_s: float
    clock: Callable[[], float] = time.monotonic


def _bearer(ctx: Context) -> str | None:
    try:
        request = ctx.request_context.request
    except ValueError:
        return None
    header = request.headers.get("authorization") if request is not None else None
    if header and header.lower().startswith("bearer "):
        return header[7:].strip()
    return None


def _raw_arguments(ctx: Context) -> dict | None:
    try:
        params = ctx.request_context.params
    except ValueError:
        return None
    return dict(params.get("arguments") or {}) if params else None


class ToolAccess:
    def __init__(self, deps: ToolDependencies):
        self._d = deps

    def run(self, ctx: Context, tool: str, scope: str, allowed_args: set[str], args: dict[str, Any],
            handler: Callable[[Session], dict]) -> dict:
        started = time.perf_counter()
        session: Session | None = None
        try:
            raw = _raw_arguments(ctx)
            unexpected = sorted(set(raw or {}) - allowed_args)
            if unexpected:
                self._security(tool, "UNEXPECTED_ARGUMENT", {"arguments": unexpected})
                raise ToolError(f"UNEXPECTED_ARGUMENT: {', '.join(unexpected)} is not accepted; "
                                "identity is taken from the authenticated session.")
            try:
                session = self._d.sessions.resolve(_bearer(ctx))
            except SessionError as exc:
                self._security(tool, exc.code, {})
                raise ToolError(f"{exc.code}: {exc}") from exc
            if scope not in session.scopes:
                self._security(tool, "SCOPE_DENIED", {"scope": scope})
                raise ToolError(f"SCOPE_DENIED: {tool} requires {scope}")
            result = handler(session)
            age = round(self._d.clock() - session.created_at, 2)
            result.setdefault("snapshot_age_s", age)
            result.setdefault("stale", age > self._d.stale_after_s)
            session.called_tools.append(tool)
            self._log(session, tool, args, started, "OK", result.get("result_count"))
            return result
        except ToolError as exc:
            if session is not None:
                session.tool_errors.append(tool)
            self._log(session, tool, args, started, "ERROR", None, str(exc))
            raise

    def _log(self, session, tool, args, started, status, result_count, error=None) -> None:
        self._d.trace.write("tools", {
            "session_player": session.player if session else None,
            "match_session": session.match_id if session else None,
            "tool": tool, "arguments": args, "duration_ms": round((time.perf_counter() - started) * 1000, 2),
            "status": status, "result_count": result_count, "error": error,
        })

    def _security(self, tool: str, code: str, details: dict) -> None:
        self._d.trace.write("security", {"event": code, "tool": tool, **details})
