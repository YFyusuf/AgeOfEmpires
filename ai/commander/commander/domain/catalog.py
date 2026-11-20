"""Read-only access to the Unity-exported game catalog (costs, stats, progression)."""
from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path

RESOURCE_KEYS = ("wood", "stone", "gold", "food")
PLAN_UNIT_NAMES = {"Worker": "worker", "Builder": "builder", "Soldier": "soldier", "Archer": "archer"}
PLAN_BUILDING_NAMES = {"House": "house"}


def add_costs(a: dict[str, int], b: dict[str, int], times: int = 1) -> dict[str, int]:
    total = dict(a)
    for key, value in b.items():
        total[key] = total.get(key, 0) + value * times
    return total


@dataclass(frozen=True)
class GameCatalog:
    data: dict

    @staticmethod
    def load(path: Path) -> "GameCatalog":
        return GameCatalog(json.loads(path.read_text(encoding="utf-8")))

    def unit(self, unit_id: str) -> dict:
        return next(u for u in self.data["units"] if u["id"] == unit_id)

    def building(self, building_id: str) -> dict:
        return next(b for b in self.data["buildings"] if b["id"] == building_id)

    def producer_of(self, unit_id: str) -> str | None:
        return next((b["id"] for b in self.data["buildings"] if unit_id in b.get("produces", [])), None)

    def upgrade_to(self, level: int) -> dict | None:
        return next((p for p in self.data["progression"] if p["to_level"] == level), None)

    @property
    def max_stronghold_level(self) -> int:
        return self.building("stronghold")["max_level"]

    def unit_cost(self, unit_id: str) -> dict[str, int]:
        return dict(self.unit(unit_id)["cost"])

    def building_cost(self, building_id: str) -> dict[str, int]:
        return dict(self.building(building_id).get("cost") or {})
