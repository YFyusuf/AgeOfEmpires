"""AiSafeSnapshot: the only game data the AI service ever receives.

It is built on the Unity Host *after* fog-of-war filtering (VisibilityService.FilterFor) for one
player. `extra="forbid"` makes the contract strict: an unexpected field (e.g. a hidden enemy
economy) is rejected instead of silently reaching the model.
"""
from __future__ import annotations

from typing import Literal

from pydantic import BaseModel, ConfigDict, Field

UnitType = Literal["worker", "builder", "soldier", "archer"]
BuildingType = Literal["stronghold", "town_center", "barracks", "house"]
Zone = str  # e.g. "north_near", "east_far", "my_base" (computed by Unity, never coordinates)


class _Strict(BaseModel):
    model_config = ConfigDict(extra="forbid")


class Resources(_Strict):
    wood: int = Field(ge=0)
    stone: int = Field(ge=0)
    gold: int = Field(ge=0)
    food: int = Field(ge=0)

    def as_dict(self) -> dict[str, int]:
        return self.model_dump()


class Population(_Strict):
    used: int = Field(ge=0)
    capacity: int = Field(ge=0)


class UnitCounts(_Strict):
    worker: int = Field(0, ge=0)
    builder: int = Field(0, ge=0)
    soldier: int = Field(0, ge=0)
    archer: int = Field(0, ge=0)


class WorkerActivity(_Strict):
    gathering: int = Field(0, ge=0)
    idle: int = Field(0, ge=0)


class BuilderActivity(_Strict):
    constructing: int = Field(0, ge=0)
    idle: int = Field(0, ge=0)


class OwnBuilding(_Strict):
    kind: BuildingType
    health: int = Field(ge=0)
    max_health: int = Field(ge=0)
    under_construction: bool = False
    queue_length: int = Field(0, ge=0)


class StrongholdStatus(_Strict):
    level: int = Field(ge=1, le=3)
    max_level: int = Field(ge=1, le=3)


class VisibleEnemyUnits(_Strict):
    type: UnitType
    count: int = Field(ge=1)
    zone: Zone = Field(max_length=32)


class VisibleEnemyBuilding(_Strict):
    type: BuildingType
    zone: Zone = Field(max_length=32)
    health_pct: int = Field(ge=0, le=100)


class VisibleEnemies(_Strict):
    units: list[VisibleEnemyUnits] = Field(default_factory=list, max_length=32)
    buildings: list[VisibleEnemyBuilding] = Field(default_factory=list, max_length=16)


class AiSafeSnapshot(_Strict):
    schema_version: Literal[1] = 1
    game_time_s: float = Field(ge=0)
    resources: Resources
    population: Population
    units_alive: UnitCounts
    units_queued: UnitCounts
    workers: WorkerActivity
    builders: BuilderActivity
    buildings: list[OwnBuilding] = Field(max_length=64)
    stronghold: StrongholdStatus
    visible_enemies: VisibleEnemies
