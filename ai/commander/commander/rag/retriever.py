"""Top-k BM25 retrieval over the FTS5 knowledge index."""
from __future__ import annotations

import sqlite3
from dataclasses import dataclass
from pathlib import Path
from typing import Protocol

from commander.rag.text import fts_query


@dataclass(frozen=True)
class KnowledgeHit:
    source_id: str
    type: str
    score: float
    text: str


class KnowledgeRetriever(Protocol):
    def search(self, query: str, top_k: int) -> list[KnowledgeHit]: ...


class Fts5Retriever:
    # Column weights for bm25(): name and aliases count more than the body text.
    _WEIGHTS = "0, 0, 4.0, 3.0, 1.0, 0"

    def __init__(self, index_path: Path):
        if not index_path.exists():
            raise FileNotFoundError(f"{index_path} missing; run python -m commander.rag.build_index")
        self._path = index_path

    def search(self, query: str, top_k: int) -> list[KnowledgeHit]:
        expression = fts_query(query)
        if expression is None:
            return []
        with sqlite3.connect(f"file:{self._path}?mode=ro", uri=True) as db:
            rows = db.execute(
                f"SELECT id, type, bm25(records, {self._WEIGHTS}) AS rank, display FROM records "
                "WHERE records MATCH ? ORDER BY rank LIMIT ?",
                (expression, top_k),
            ).fetchall()
        # bm25() is lower-is-better; expose a positive relevance score.
        return [KnowledgeHit(source_id=r[0], type=r[1], score=round(-r[2], 3), text=r[3]) for r in rows]
