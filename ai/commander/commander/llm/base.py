"""Provider-neutral LLM port. The agent depends on this, never on a concrete provider."""
from __future__ import annotations

from dataclasses import dataclass, field
from typing import Any, Protocol


@dataclass(frozen=True)
class ToolSpec:
    name: str
    description: str
    parameters: dict[str, Any]


@dataclass(frozen=True)
class ToolCall:
    name: str
    arguments: dict[str, Any]


@dataclass
class ChatMessage:
    role: str  # system | user | assistant | tool
    content: str = ""
    tool_calls: list[ToolCall] = field(default_factory=list)
    tool_name: str | None = None


@dataclass(frozen=True)
class LLMResponse:
    content: str
    tool_calls: list[ToolCall]
    prompt_tokens: int = 0
    completion_tokens: int = 0
    duration_ms: float = 0.0


class LLMError(Exception):
    """The model backend failed or timed out."""


class LLMClient(Protocol):
    async def chat(self, messages: list[ChatMessage], tools: list[ToolSpec],
                   response_format: dict[str, Any] | None = None, max_tokens: int | None = None) -> LLMResponse:
        """`response_format` = JSON schema for grammar-constrained output (used without tools)."""
        ...
