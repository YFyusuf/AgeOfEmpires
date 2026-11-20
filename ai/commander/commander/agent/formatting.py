"""Render structured tool results as short 'key: value' lines for a small model.

Generic (no tool-specific code): JSON with nested objects is harder for a 7B model to read correctly
than labelled lines. The structured data itself is unchanged and is what gets logged.
"""
from __future__ import annotations

from typing import Any

_SKIP = {"snapshot_age_s", "result_count"}


def _scalar(value: Any) -> str:
    if isinstance(value, float):
        return f"{value:g}"
    return "none" if value is None else str(value)


def _inline(obj: dict) -> str:
    return ", ".join(f"{k}={_scalar(v) if not isinstance(v, dict) else '{' + _inline(v) + '}'}" for k, v in obj.items())


def render(tool: str, ok: bool, data: Any = None, error: str | None = None) -> str:
    if not ok:
        return f"[{tool}] FAILED: {error}"
    lines = [f"[{tool}]"]
    if not isinstance(data, dict):
        return f"[{tool}] {data}"
    for key, value in data.items():
        if key in _SKIP:
            continue
        if isinstance(value, dict):
            lines.append(f"{key}: {_inline(value) or 'none'}")
        elif isinstance(value, list):
            if not value:
                lines.append(f"{key}: none")
            else:
                lines.append(f"{key}:")
                lines.extend(f"- {_inline(item) if isinstance(item, dict) else _scalar(item)}" for item in value)
        else:
            lines.append(f"{key}: {_scalar(value)}")
    return "\n".join(lines)
