"""Shared secret between the Unity Host and the gateway.

The key is generated at service start and written outside the repository
(`%LOCALAPPDATA%\\AgeOfEmpires\\commander.key`). Unity reads the same file. Nothing secret is committed.
"""
from __future__ import annotations

import secrets
from pathlib import Path


class ServiceKey:
    def __init__(self, value: str):
        self._value = value

    @staticmethod
    def create_and_store(path: Path) -> "ServiceKey":
        value = secrets.token_urlsafe(32)
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(value, encoding="utf-8")
        return ServiceKey(value)

    def matches(self, presented: str | None) -> bool:
        return presented is not None and secrets.compare_digest(presented, self._value)

    @property
    def value(self) -> str:
        return self._value
