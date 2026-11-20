"""Adapter: LLMClient -> Ollama /api/chat (native tool calling)."""
from __future__ import annotations

import json
import time

import httpx

from commander.llm.base import ChatMessage, LLMError, LLMResponse, ToolCall, ToolSpec


class OllamaClient:
    def __init__(self, base_url: str, model: str, num_ctx: int, keep_alive: str, timeout_s: float,
                 http: httpx.AsyncClient | None = None):
        self._url = base_url.rstrip("/") + "/api/chat"
        self._model = model
        # temperature 0: reproducible evaluation; num_predict caps runaway (e.g. whitespace) generation.
        self._options = {"num_ctx": num_ctx, "temperature": 0, "num_predict": 320}
        self._keep_alive = keep_alive
        self._timeout = timeout_s
        self._http = http or httpx.AsyncClient()

    @staticmethod
    def _message(m: ChatMessage) -> dict:
        out: dict = {"role": m.role, "content": m.content}
        if m.tool_calls:
            out["tool_calls"] = [{"function": {"name": c.name, "arguments": c.arguments}} for c in m.tool_calls]
        if m.tool_name:
            out["tool_name"] = m.tool_name
        return out

    async def chat(self, messages: list[ChatMessage], tools: list[ToolSpec],
                   response_format: dict | None = None, max_tokens: int | None = None) -> LLMResponse:
        options = dict(self._options)
        if max_tokens is not None:
            options["num_predict"] = max_tokens
        payload = {
            "model": self._model,
            "messages": [self._message(m) for m in messages],
            "stream": False,
            "keep_alive": self._keep_alive,
            "options": options,
        }
        if tools:
            payload["tools"] = [{"type": "function", "function": {"name": t.name, "description": t.description,
                                                                  "parameters": t.parameters}} for t in tools]
        if response_format is not None:
            payload["format"] = response_format
        started = time.perf_counter()
        try:
            response = await self._http.post(self._url, json=payload, timeout=self._timeout)
            response.raise_for_status()
        except httpx.TimeoutException as exc:
            raise LLMError("LLM_TIMEOUT") from exc
        except httpx.HTTPError as exc:
            raise LLMError(f"LLM_UNAVAILABLE: {exc}") from exc
        body = response.json()
        message = body.get("message", {})
        calls = []
        for call in message.get("tool_calls") or []:
            fn = call.get("function", {})
            args = fn.get("arguments") or {}
            if isinstance(args, str):
                try:
                    args = json.loads(args)
                except json.JSONDecodeError:
                    args = {"__unparsed__": args}
            calls.append(ToolCall(name=fn.get("name", ""), arguments=args))
        return LLMResponse(
            content=message.get("content") or "",
            tool_calls=calls,
            prompt_tokens=body.get("prompt_eval_count", 0),
            completion_tokens=body.get("eval_count", 0),
            duration_ms=round((time.perf_counter() - started) * 1000, 1),
        )

    async def warm_up(self) -> None:
        """Load the model into memory (keep_alive) so the first question is not a cold start."""
        payload = {"model": self._model, "messages": [], "keep_alive": self._keep_alive, "stream": False}
        try:  # separate client: warm-up runs on a different event loop than the server
            async with httpx.AsyncClient() as http:
                await http.post(self._url, json=payload, timeout=120)
        except httpx.HTTPError:
            pass
