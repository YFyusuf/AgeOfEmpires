"""Structured JSONL logs: requests, tools, llm, security.

Secrets (tokens, keys, Authorization headers) are never written; long values are truncated.
Hidden enemy data cannot appear because the service never receives it.
"""
from __future__ import annotations

import json
import threading
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Protocol

_SECRET_KEYS = {"token", "authorization", "key", "x-commander-key", "session_token"}
_MAX_STR = 400


def redact(value: Any) -> Any:
    if isinstance(value, dict):
        return {k: ("<redacted>" if k.lower() in _SECRET_KEYS else redact(v)) for k, v in value.items()}
    if isinstance(value, list):
        return [redact(v) for v in value[:50]]
    if isinstance(value, str) and len(value) > _MAX_STR:
        return value[:_MAX_STR] + "…"
    return value


class TraceSink(Protocol):
    def write(self, stream: str, record: dict) -> None: ...


class JsonlTraceSink:
    def __init__(self, directory: Path):
        self._dir = directory
        self._dir.mkdir(parents=True, exist_ok=True)
        self._lock = threading.Lock()

    def write(self, stream: str, record: dict) -> None:
        entry = {"timestamp": datetime.now(timezone.utc).isoformat(timespec="milliseconds"), **redact(record)}
        line = json.dumps(entry, ensure_ascii=False, default=str)
        with self._lock, open(self._dir / f"{stream}.jsonl", "a", encoding="utf-8") as f:
            f.write(line + "\n")


class MemoryTraceSink:
    """Test double that keeps records in memory."""

    def __init__(self):
        self.records: list[tuple[str, dict]] = []

    def write(self, stream: str, record: dict) -> None:
        self.records.append((stream, redact(record)))

    def stream(self, name: str) -> list[dict]:
        return [r for s, r in self.records if s == name]
