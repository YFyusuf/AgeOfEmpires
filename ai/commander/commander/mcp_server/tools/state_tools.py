"""Live game-state tools (scope state:read). They read only the session's fog-filtered snapshot."""
from __future__ import annotations

from mcp.server.mcpserver import Context, MCPServer
from mcp_types import ToolAnnotations

from commander.mcp_server.access import ToolAccess, ToolDependencies
from commander.mcp_server.tools.outputs import ArmyOut, BuildingsOut, EnemiesOut, ResourcesOut
from commander.session.store import STATE_READ, Session

READ_ONLY = ToolAnnotations(read_only_hint=True)


def player_resources(session: Session) -> dict:
    s = session.snapshot
    return {**s.resources.as_dict(),
            "population": {"used": s.population.used, "capacity": s.population.capacity,
                           "free": max(0, s.population.capacity - s.population.used)}}


def army_status(session: Session) -> dict:
    s = session.snapshot
    return {"my_units_alive": s.units_alive.model_dump(), "my_units_in_production": s.units_queued.model_dump(),
            "military_alive": s.units_alive.soldier + s.units_alive.archer,
            "workers_gathering": s.workers.gathering, "workers_idle": s.workers.idle,
            "builders_constructing": s.builders.constructing, "builders_idle": s.builders.idle}


def buildings_and_tech(session: Session, deps: ToolDependencies) -> dict:
    s = session.snapshot
    upgrade = deps.catalog.upgrade_to(s.stronghold.level + 1) if s.stronghold.level < s.stronghold.max_level else None
    houses = [b for b in s.buildings if b.kind == "house"]
    return {
        "stronghold_level": s.stronghold.level,
        "stronghold_max_level": s.stronghold.max_level,
        "next_upgrade": ({"to_level": upgrade["to_level"], "cost": upgrade["cost"],
                          "population_bonus": upgrade["population_bonus"]} if upgrade else None),
        "houses_built": sum(1 for h in houses if not h.under_construction),
        "houses_under_construction": sum(1 for h in houses if h.under_construction),
        "my_buildings": [b.model_dump() for b in s.buildings if b.kind != "house"],
    }


def visible_enemies(session: Session) -> dict:
    enemies = session.snapshot.visible_enemies
    return {"any_visible": bool(enemies.units or enemies.buildings),
            "enemy_units": [u.model_dump() for u in enemies.units],
            "enemy_buildings": [b.model_dump() for b in enemies.buildings],
            "result_count": len(enemies.units) + len(enemies.buildings)}


def register(mcp: MCPServer, access: ToolAccess, deps: ToolDependencies) -> None:
    @mcp.tool(annotations=READ_ONLY)
    def get_player_resources(ctx: Context) -> ResourcesOut:
        """Current wood, stone, gold, food and population (used/capacity/free) of the player."""
        return ResourcesOut.model_validate(
            access.run(ctx, "get_player_resources", STATE_READ, set(), {}, player_resources))

    @mcp.tool(annotations=READ_ONLY)
    def get_army_status(ctx: Context) -> ArmyOut:
        """Player's units: alive and queued per type (worker, builder, soldier, archer), idle/busy workers and builders."""
        return ArmyOut.model_validate(access.run(ctx, "get_army_status", STATE_READ, set(), {}, army_status))

    @mcp.tool(annotations=READ_ONLY)
    def get_buildings_and_tech_status(ctx: Context) -> BuildingsOut:
        """Player's buildings (health, production queue), houses, Stronghold level and next upgrade cost."""
        return BuildingsOut.model_validate(access.run(
            ctx, "get_buildings_and_tech_status", STATE_READ, set(), {}, lambda s: buildings_and_tech(s, deps)))

    @mcp.tool(annotations=READ_ONLY)
    def get_visible_enemies(ctx: Context) -> EnemiesOut:
        """Enemy units/buildings the player can currently see (fog of war applied). Hidden enemies are never returned."""
        return EnemiesOut.model_validate(access.run(ctx, "get_visible_enemies", STATE_READ, set(), {}, visible_enemies))
