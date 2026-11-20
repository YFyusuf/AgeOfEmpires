"""Deterministic cost/affordability arithmetic. All prices come from the Unity catalog."""
from __future__ import annotations

from dataclasses import asdict, dataclass, field

from commander.domain.catalog import RESOURCE_KEYS, GameCatalog, add_costs
from commander.domain.snapshot import AiSafeSnapshot


@dataclass(frozen=True)
class CostItem:
    kind: str  # "unit" | "building" | "upgrade"
    id: str    # unit id, building id, or "stronghold" for the next level
    count: int = 1


@dataclass
class CostEstimate:
    total: dict[str, int]
    available: dict[str, int]
    shortage: dict[str, int]
    affordable: bool
    population_needed: int
    population_free: int
    population_ok: bool
    issues: list[str] = field(default_factory=list)

    def to_dict(self) -> dict:
        return asdict(self)


class CostCalculator:
    def __init__(self, catalog: GameCatalog):
        self._catalog = catalog

    def estimate(self, items: list[CostItem], snapshot: AiSafeSnapshot) -> CostEstimate:
        total: dict[str, int] = {}
        population = 0
        issues: list[str] = []
        next_level = snapshot.stronghold.level + 1
        for item in items:
            if item.kind == "unit":
                try:
                    total = add_costs(total, self._catalog.unit_cost(item.id), item.count)
                    population += self._catalog.unit(item.id)["population"] * item.count
                except StopIteration:
                    issues.append(f"UNKNOWN_UNIT:{item.id}")
            elif item.kind == "building":
                try:
                    building = self._catalog.building(item.id)
                except StopIteration:
                    issues.append(f"UNKNOWN_BUILDING:{item.id}")
                    continue
                if not building.get("buildable"):
                    issues.append(f"NOT_BUILDABLE:{item.id}")
                    continue
                total = add_costs(total, self._catalog.building_cost(item.id), item.count)
            elif item.kind == "upgrade":
                upgrade = self._catalog.upgrade_to(next_level)
                if upgrade is None:
                    issues.append("STRONGHOLD_MAX_LEVEL")
                    continue
                total = add_costs(total, upgrade["cost"])
                next_level += 1
            else:
                issues.append(f"UNKNOWN_KIND:{item.kind}")
        available = snapshot.resources.as_dict()
        shortage = {k: total.get(k, 0) - available[k] for k in RESOURCE_KEYS if total.get(k, 0) > available[k]}
        free = max(0, snapshot.population.capacity - snapshot.population.used)
        return CostEstimate(
            total={k: v for k, v in total.items() if v},
            available=available,
            shortage=shortage,
            affordable=not shortage,
            population_needed=population,
            population_free=free,
            population_ok=population <= free,
            issues=issues,
        )
