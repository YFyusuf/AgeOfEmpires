"""Composition root + HTTP transport.

One process serves:
- `POST /v1/ask`     Unity Host -> gateway (X-Commander-Key), runs the agent for one player question
- `GET  /v1/health`  liveness
- `/mcp`             the custom RTS MCP server (Streamable HTTP), used by the agent and MCP Inspector
"""
from __future__ import annotations

from dataclasses import dataclass

from pydantic import ValidationError
from starlette.applications import Starlette
from starlette.requests import Request
from starlette.responses import JSONResponse

from commander.agent.runner import AgentRunner
from commander.agent.tools import McpToolGateway
from commander.config import Settings
from commander.domain.catalog import GameCatalog
from commander.gateway.contracts import AskRequest, AskResponse, DecisionLog
from commander.gateway.scheduler import RequestScheduler, SchedulerBusy
from commander.llm.base import LLMClient
from commander.mcp_server.access import ToolDependencies
from commander.mcp_server.server import create_mcp_server
from commander.messages import detect_language, text
from commander.observability.trace import TraceSink
from commander.planning.remediator import PlanRemediator
from commander.planning.validator import PlanRuleValidator
from commander.rag.retriever import KnowledgeRetriever
from commander.service import CommanderService
from commander.session.auth import ServiceKey
from commander.session.store import InMemorySessionStore


@dataclass
class Application:
    app: Starlette
    service: CommanderService
    sessions: InMemorySessionStore


def build_application(settings: Settings, llm: LLMClient, retriever: KnowledgeRetriever, key: ServiceKey,
                      trace: TraceSink, mcp_url: str | None = None) -> Application:
    catalog = GameCatalog.load(settings.catalog_path)
    sessions = InMemorySessionStore(settings.session_ttl_s)
    remediator = PlanRemediator(catalog, PlanRuleValidator(catalog))
    deps = ToolDependencies(sessions, catalog, retriever, remediator, trace, settings.stale_after_s)
    mcp = create_mcp_server(deps)
    url = mcp_url or f"http://{settings.host}:{settings.port}/mcp"
    service = CommanderService(sessions, AgentRunner(llm, settings.max_agent_steps, settings.max_tool_rounds),
                               lambda token: McpToolGateway(url, token), remediator, trace, settings.request_deadline_s)
    scheduler = RequestScheduler(settings.max_queue)

    @mcp.custom_route("/v1/health", methods=["GET"])
    async def health(_: Request) -> JSONResponse:
        return JSONResponse({"status": "ok", "model": settings.ollama_model})

    @mcp.custom_route("/v1/ask", methods=["POST"])
    async def ask(request: Request) -> JSONResponse:
        if not key.matches(request.headers.get("x-commander-key")):
            trace.write("security", {"event": "BAD_SERVICE_KEY", "path": "/v1/ask",
                                     "client": request.client.host if request.client else None})
            return JSONResponse({"error_code": "UNAUTHORIZED"}, status_code=401)
        try:
            body = AskRequest.model_validate_json(await request.body())
        except ValidationError as exc:
            trace.write("security", {"event": "INVALID_REQUEST", "errors": [e["msg"] for e in exc.errors()][:5]})
            return JSONResponse({"error_code": "INVALID_REQUEST", "errors": [
                f"{'.'.join(map(str, e['loc']))}: {e['msg']}" for e in exc.errors()][:10]}, status_code=400)
        try:
            result = await scheduler.run(f"{body.match_id}:{body.player}", lambda: service.ask(body))
        except SchedulerBusy as busy:
            lang = detect_language(body.question)
            result = AskResponse(request_id=body.request_id, ok=False, error_code=busy.code, language=lang,
                                 answer=text(lang, "busy"))
        return JSONResponse(result.model_dump())

    @mcp.custom_route("/v1/decision", methods=["POST"])
    async def decision(request: Request) -> JSONResponse:
        if not key.matches(request.headers.get("x-commander-key")):
            trace.write("security", {"event": "BAD_SERVICE_KEY", "path": "/v1/decision"})
            return JSONResponse({"error_code": "UNAUTHORIZED"}, status_code=401)
        try:
            record = DecisionLog.model_validate_json(await request.body())
        except ValidationError:
            return JSONResponse({"error_code": "INVALID_REQUEST"}, status_code=400)
        trace.write("decisions", record.model_dump())
        return JSONResponse({"ok": True})

    app = mcp.streamable_http_app(host=settings.host)
    return Application(app=app, service=service, sessions=sessions)
