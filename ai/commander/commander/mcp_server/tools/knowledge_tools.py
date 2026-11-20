"""RAG tool (scope knowledge:read): static game knowledge with source ids."""
from __future__ import annotations

from typing import Annotated

from mcp.server.mcpserver import Context, MCPServer
from mcp_types import ToolAnnotations
from pydantic import Field

from commander.mcp_server.access import ToolAccess, ToolDependencies
from commander.mcp_server.tools.outputs import KnowledgeOut
from commander.session.store import KNOWLEDGE_READ, Session


def search(session: Session, deps: ToolDependencies, query: str, top_k: int) -> dict:
    hits = deps.retriever.search(query, top_k)
    session.retrieved_ids.update(h.source_id for h in hits)
    return {"result_count": len(hits),
            "results": [{"source_id": h.source_id, "type": h.type, "score": h.score, "text": h.text} for h in hits]}


def register(mcp: MCPServer, access: ToolAccess, deps: ToolDependencies) -> None:
    @mcp.tool(annotations=ToolAnnotations(read_only_hint=True))
    def search_game_knowledge(
        ctx: Context,
        query: Annotated[str, Field(min_length=2, max_length=200,
                                    description="Short English keywords, e.g. 'archer counter' or 'house cost'")],
        top_k: Annotated[int, Field(ge=1, le=5, description="Number of records (1-5)")] = 3,
    ) -> KnowledgeOut:
        """Search game rules, unit/building stats and Stronghold upgrades. Returns records with source ids."""
        return KnowledgeOut.model_validate(access.run(
            ctx, "search_game_knowledge", KNOWLEDGE_READ, {"query", "top_k"}, {"query": query, "top_k": top_k},
            lambda s: search(s, deps, query, top_k)))
