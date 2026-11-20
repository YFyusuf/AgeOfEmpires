"""Per-question sessions.

A session binds a random token to (match_id, player, snapshot, scopes). The token is only ever
carried in the MCP transport's Authorization header; MCP tools resolve identity from it and never
accept player/match identifiers as arguments.
"""
from __future__ import annotations

import secrets
import threading
import time
from dataclasses import dataclass, field
from typing import Callable, Protocol

from commander.domain.snapshot import AiSafeSnapshot

STATE_READ = "state:read"
KNOWLEDGE_READ = "knowledge:read"
PLAN_ESTIMATE = "plan:estimate"
PLAN_PROPOSE = "plan:propose"
DEFAULT_SCOPES = frozenset({STATE_READ, KNOWLEDGE_READ, PLAN_ESTIMATE, PLAN_PROPOSE})


class SessionError(Exception):
    """Raised when a tool call cannot be bound to a valid session."""

    def __init__(self, code: str, message: str):
        super().__init__(message)
        self.code = code


@dataclass
class Session:
    token: str
    match_id: str
    player: str
    snapshot: AiSafeSnapshot
    created_at: float
    expires_at: float
    scopes: frozenset[str] = DEFAULT_SCOPES
    # Server-side record of what really happened (used to verify plan evidence).
    called_tools: list[str] = field(default_factory=list)
    retrieved_ids: set[str] = field(default_factory=set)
    tool_errors: list[str] = field(default_factory=list)
    proposal: dict | None = None


class SessionStore(Protocol):
    def create(self, match_id: str, player: str, snapshot: AiSafeSnapshot) -> Session: ...
    def resolve(self, token: str | None) -> Session: ...
    def discard(self, token: str) -> None: ...


class InMemorySessionStore:
    def __init__(self, ttl_s: float, clock: Callable[[], float] = time.monotonic):
        self._ttl = ttl_s
        self._clock = clock
        self._sessions: dict[str, Session] = {}
        self._lock = threading.Lock()

    def now(self) -> float:
        return self._clock()

    def create(self, match_id: str, player: str, snapshot: AiSafeSnapshot) -> Session:
        now = self._clock()
        session = Session(token=secrets.token_urlsafe(32), match_id=match_id, player=player,
                          snapshot=snapshot, created_at=now, expires_at=now + self._ttl)
        with self._lock:
            self._purge(now)
            self._sessions[session.token] = session
        return session

    def resolve(self, token: str | None) -> Session:
        if not token:
            raise SessionError("MISSING_TOKEN", "No session token on the MCP request.")
        with self._lock:
            session = self._sessions.get(token)
        if session is None:
            raise SessionError("UNKNOWN_SESSION", "Unknown or finished session.")
        if self._clock() > session.expires_at:
            raise SessionError("SESSION_EXPIRED", "The game snapshot for this question has expired.")
        return session

    def discard(self, token: str) -> None:
        with self._lock:
            self._sessions.pop(token, None)

    def _purge(self, now: float) -> None:
        for token in [t for t, s in self._sessions.items() if now > s.expires_at]:
            del self._sessions[token]
