"""Catalog freshness, knowledge generation and retrieval quality (recall@3)."""
from __future__ import annotations

import json
import re
from pathlib import Path

from commander import catalog_export
from commander.config import Settings
from commander.rag.build_knowledge import build_all
from commander.rag.retriever import Fts5Retriever

QUERIES = Path(__file__).parent / "data" / "rag_queries.json"


def test_catalog_matches_unity_assets():
    assert catalog_export.main(["--check"]) == 0


def test_catalog_reflects_game_design(catalog):
    assert catalog.unit_cost("archer") == {"gold": 75}
    assert catalog.unit("soldier")["bonus_vs"] == [{"target": "archer", "damage_multiplier": 1.25}]
    assert catalog.building("house")["population_bonus"] == 5
    assert catalog.upgrade_to(2)["population_bonus"] == 5


def test_rules_contain_no_hand_typed_numbers():
    text = (Settings().knowledge_dir / "rules.md").read_text(encoding="utf-8")
    body = text[text.index("\n## rule_"):]  # skip the explanatory header
    without_placeholders = re.sub(r"\{\{[^}]+\}\}", "", body)
    assert not re.search(r"\d", re.sub(r"(?m)^## rule_\w+$", "", without_placeholders))


def test_generated_records_have_ids_and_resolved_numbers():
    records = [r for group in build_all(Settings()).values() for r in group]
    assert len({r["id"] for r in records}) == len(records) >= 15
    assert all("{{" not in r["text"] for r in records)


def test_recall_at_3_meets_target():
    retriever = Fts5Retriever(Settings().index_path)
    queries = json.loads(QUERIES.read_text(encoding="utf-8"))
    hits = sum(bool({h.source_id for h in retriever.search(q["query"], 3)} & set(q["relevant"])) for q in queries)
    assert hits / len(queries) >= 0.9
