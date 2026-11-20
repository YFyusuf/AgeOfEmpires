"""Generate knowledge records from the Unity catalog + hand-written rules.md.

Records are written to `knowledge/generated/*.json` ({id, type, name, aliases_tr, text}).
Unit/building/technology texts are produced from catalog data only; rule texts get their numbers
from catalog placeholders, so the knowledge base can never disagree with the game.
Usage: python -m commander.rag.build_knowledge
"""
from __future__ import annotations

import json
import re
from pathlib import Path

from commander.config import Settings
from commander.domain.catalog import GameCatalog

ALIASES_TR = {  # Turkish search vocabulary per entity (retrieval synonyms, not answers)
    "worker": "işçi, isci, köylü, toplayıcı, kaynak toplayan",
    "builder": "inşaatçı, insaatci, yapıcı, usta, ev yapan",
    "soldier": "asker, askerler, piyade, kılıçlı, savaşçı",
    "archer": "okçu, okçular, okcu, menzilli, yay",
    "stronghold": "kale, ana kale, merkez, üs",
    "town_center": "şehir merkezi, kasaba merkezi, merkez bina",
    "barracks": "kışla, kisla, asker binası",
    "house": "ev, konut, nüfus binası",
    "stronghold_level_2": "kale seviye 2, yükseltme, gelişim, teknoloji, araştırma",
    "stronghold_level_3": "kale seviye 3, yükseltme, gelişim, teknoloji, araştırma",
}


def _fmt(value) -> str:
    if isinstance(value, float):
        return f"{value:g}"
    return str(value)


def _cost_text(cost: dict[str, int]) -> str:
    return ", ".join(f"{amount} {resource}" for resource, amount in cost.items()) or "free"


class PlaceholderResolver:
    def __init__(self, catalog: dict):
        self._c = catalog

    def __call__(self, match: re.Match) -> str:
        kind, path = match.group(1), match.group(2).split(".")
        if kind == "unit":
            node = next(u for u in self._c["units"] if u["id"] == path[0])
        elif kind == "building":
            node = next(b for b in self._c["buildings"] if b["id"] == path[0])
        elif kind == "progression":
            node = next(p for p in self._c["progression"] if p["id"] == path[0])
        elif kind == "node":
            node = next(n for n in self._c["economy"]["resource_nodes"] if n["id"] == path[0])
        elif kind == "economy":
            node, path = self._c["economy"], [""] + path
        elif kind == "code":
            node, path = self._c["code_facts"], [""] + path
        else:
            raise KeyError(f"unknown placeholder kind {kind}")
        for key in path[1:]:
            node = node[int(key)] if isinstance(node, list) else node[key]
        return _fmt(node)


def unit_records(catalog: GameCatalog) -> list[dict]:
    records = []
    data = catalog.data
    for unit in data["units"]:
        stats = unit["stats"]
        producer = catalog.producer_of(unit["id"])
        parts = [
            f"{unit['name']} is a unit trained at the {catalog.building(producer)['name'] if producer else 'unknown building'}.",
            f"Cost: {_cost_text(unit['cost'])}. Production time: {_fmt(unit['production_time_s'])} s. "
            f"Population: {unit['population']}.",
            f"Health {stats['max_health']}, move speed {_fmt(stats['move_speed'])}, sight {_fmt(stats['sight_radius'])}.",
        ]
        attack = stats.get("attack")
        parts.append(
            f"Attack: {attack['kind']}, {attack['damage']} damage, range {_fmt(attack['range'])}, every {_fmt(attack['cooldown_s'])} s."
            if attack else "Cannot attack.")
        for ability in unit["abilities"]:
            if ability["id"] == "gather":
                parts.append(f"Gathers {ability['amount']} resource every {_fmt(ability['interval_s'])} s "
                             "from trees, rocks, gold rocks and fruit trees.")
            if ability["id"] == "build":
                parts.append("Builds Houses.")
        for bonus in unit["bonus_vs"]:
            parts.append(f"Strong against {catalog.unit(bonus['target'])['name']}: "
                         f"x{_fmt(bonus['damage_multiplier'])} damage.")
        for other in data["units"]:
            for bonus in other["bonus_vs"]:
                if bonus["target"] == unit["id"]:
                    parts.append(f"Weak against {other['name']} (takes x{_fmt(bonus['damage_multiplier'])} damage).")
        records.append({"id": f"unit_{unit['id']}", "type": "unit", "name": unit["name"],
                        "aliases_tr": ALIASES_TR.get(unit["id"], ""), "text": " ".join(parts)})
    return records


def building_records(catalog: GameCatalog) -> list[dict]:
    records = []
    for b in catalog.data["buildings"]:
        parts = [f"{b['name']} is a building."]
        if b.get("produces"):
            parts.append("Trains: " + ", ".join(catalog.unit(u)["name"] for u in b["produces"]) + ".")
        if b.get("buildable"):
            parts.append(f"Built by a Builder. Cost: {_cost_text(b['cost'])}. Build time: {_fmt(b['build_time_s'])} s.")
            if b.get("population_bonus"):
                parts.append(f"Adds {b['population_bonus']} population capacity when completed.")
        else:
            parts.append("Every player starts with one; it cannot be built.")
        if b.get("max_health"):
            parts.append(f"Health {b['max_health']}.")
        if b.get("max_level"):
            parts.append(f"Can be upgraded up to level {b['max_level']} (see Stronghold Level records).")
        parts.append(f"Sight {_fmt(b['sight_radius'])}.")
        records.append({"id": f"building_{b['id']}", "type": "building", "name": b["name"],
                        "aliases_tr": ALIASES_TR.get(b["id"], ""), "text": " ".join(parts)})
    return records


def technology_records(catalog: GameCatalog) -> list[dict]:
    records = []
    for p in catalog.data["progression"]:
        text = (f"{p['name']} is a Stronghold upgrade (technology/progression) from level {p['from_level']} to "
                f"{p['to_level']}. Prerequisite: Stronghold at level {p['from_level']}. Cost: {_cost_text(p['cost'])}. "
                f"Effect: +{p['population_bonus']} population capacity, base area x{_fmt(p['base_area_multiplier'])} "
                f"of level 1, larger Stronghold vision and patrol area. "
                f"{'Applied instantly.' if p['instant'] else ''}")
        records.append({"id": f"tech_{p['id']}", "type": "technology", "name": p["name"],
                        "aliases_tr": ALIASES_TR.get(p["id"], ""), "text": text.strip()})
    return records


def rule_records(rules_path: Path, catalog: dict) -> list[dict]:
    resolver = PlaceholderResolver(catalog)
    records = []
    for section in re.split(r"(?m)^## ", rules_path.read_text(encoding="utf-8"))[1:]:
        lines = section.strip().splitlines()
        record_id = lines[0].strip()
        title = next(l.split(":", 1)[1].strip() for l in lines if l.startswith("title:"))
        aliases = next((l.split(":", 1)[1].strip() for l in lines if l.startswith("aliases_tr:")), "")
        body = " ".join(l.strip() for l in lines[1:] if not l.startswith(("title:", "aliases_tr:")) and l.strip())
        text = re.sub(r"\{\{(\w+):([\w.]+)\}\}", resolver, body)
        if re.search(r"\{\{|\}\}", text):
            raise ValueError(f"unresolved placeholder in {record_id}")
        records.append({"id": record_id, "type": "rule", "name": title, "aliases_tr": aliases, "text": text})
    return records


def build_all(settings: Settings) -> dict[str, list[dict]]:
    catalog = GameCatalog.load(settings.catalog_path)
    return {
        "units": unit_records(catalog),
        "buildings": building_records(catalog),
        "technologies": technology_records(catalog),
        "rules": rule_records(settings.knowledge_dir / "rules.md", catalog.data),
    }


def main() -> None:
    settings = Settings()
    out = settings.knowledge_dir / "generated"
    out.mkdir(parents=True, exist_ok=True)
    for name, records in build_all(settings).items():
        (out / f"{name}.json").write_text(json.dumps(records, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
        print(f"{name}: {len(records)} records")


if __name__ == "__main__":
    main()
