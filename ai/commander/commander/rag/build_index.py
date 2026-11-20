"""Reproducible indexing: knowledge/generated/*.json -> SQLite FTS5 (BM25) at index/knowledge.sqlite.

Usage: python -m commander.rag.build_index   (runs build_knowledge first)
"""
from __future__ import annotations

import hashlib
import json
import sqlite3

from commander.config import Settings
from commander.rag import build_knowledge
from commander.rag.text import fold


def build(settings: Settings) -> int:
    records = [r for group in build_knowledge.build_all(settings).values() for r in group]
    settings.index_path.parent.mkdir(parents=True, exist_ok=True)
    if settings.index_path.exists():
        settings.index_path.unlink()
    with sqlite3.connect(settings.index_path) as db:
        db.execute("CREATE VIRTUAL TABLE records USING fts5(id UNINDEXED, type UNINDEXED, name, aliases, body, "
                   "display UNINDEXED, tokenize='unicode61 remove_diacritics 2')")
        db.executemany(
            "INSERT INTO records(id, type, name, aliases, body, display) VALUES (?, ?, ?, ?, ?, ?)",
            [(r["id"], r["type"], fold(r["name"]), fold(r["aliases_tr"]), fold(r["text"]), r["text"]) for r in records],
        )
        digest = hashlib.sha256(json.dumps(records, sort_keys=True).encode()).hexdigest()[:16]
        db.execute("CREATE TABLE meta(key TEXT PRIMARY KEY, value TEXT)")
        db.execute("INSERT INTO meta VALUES ('records', ?), ('content_sha256', ?)", (str(len(records)), digest))
    return len(records)


def main() -> None:
    settings = Settings()
    build_knowledge.main()
    print(f"indexed {build(settings)} records -> {settings.index_path}")


if __name__ == "__main__":
    main()
