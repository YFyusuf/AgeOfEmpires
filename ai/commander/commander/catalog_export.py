"""Export `data/game_catalog.json` straight from Unity's YAML assets.

This is the single source for every cost/stat the AI uses (MCP cost tool, plan validator, RAG
records), so the AI can never drift from the game data. It reads `.asset` / `.prefab` files
without Unity; the Editor menu `Tools/AI Commander/Export Game Catalog` simply runs this module.

Usage:  python -m commander.catalog_export [--check]
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

from commander.config import REPO_ROOT, Settings

ASSETS = REPO_ROOT / "Assets"
RESOURCE_TYPES = ["wood", "stone", "gold", "food"]  # order of the C# ResourceType enum

UNIT_PREFABS = {  # unit id -> network prefab (stats are read from the prefab actually spawned)
    "worker": "Prefabs/NetworkWorkerUnit.prefab",
    "builder": "Prefabs/NetworkBuilderUnit.prefab",
    "soldier": "Prefabs/NetworkSoldierUnit.prefab",
    "archer": "Prefabs/NetworkArcherUnit.prefab",
}
BUILDING_PREFABS = {  # building id -> (network prefab, display name)
    "stronghold": ("Prefabs/MultiplayerBuildings/NetworkStronghold.prefab", "Stronghold"),
    "town_center": ("Prefabs/MultiplayerBuildings/NetworkTownCenter.prefab", "Town Center"),
    "barracks": ("Prefabs/MultiplayerBuildings/NetworkBarracks.prefab", "Barracks"),
    "house": ("Prefabs/MultiplayerBuildings/NetworkHouse.prefab", "House"),
}
RESOURCE_NODE_PREFABS = {
    "tree": "Prefabs/MultiplayerResources/NetworkTreeResource.prefab",
    "rock": "Prefabs/MultiplayerResources/NetworkRockResource.prefab",
    "gold_rock": "Prefabs/MultiplayerResources/NetworkGoldResource.prefab",
    "fruit_tree": "Prefabs/MultiplayerResources/NetworkFoodResource.prefab",
}
NAVMESH_AGENT_TYPE = 195
# Facts that live in code rather than in assets (documented with their source).
CODE_FACTS = {
    "population_per_unit": 1,  # NetworkPlayerEconomy.TryReservePopulation increments by one
    "stronghold_upgrade_is_instant": True,  # NetworkStrongholdUpgrade.TryUpgradeOnHost
    "max_house_build_distance_from_builder": 40,  # NetworkUnitMovement.RPC_RequestHouse (1600 sq)
}


class UnityYamlFile:
    """Minimal reader for Unity's YAML: top-level fields of MonoBehaviour/component blocks."""

    def __init__(self, path: Path):
        self.path = path
        text = path.read_text(encoding="utf-8")
        self.blocks = re.split(r"(?m)^(?=--- !u!)", text)

    def _blocks_for(self, class_name: str) -> list[str]:
        # Match by script GUID (robust to renamed classes whose m_EditorClassIdentifier is stale);
        # fall back to the identifier for types without a project .cs file (e.g. Fusion).
        guid = _script_guids().get(class_name)
        if guid:
            return [b for b in self.blocks if f"guid: {guid}, type: 3}}" in b.split("m_Name:")[0]]
        pattern = re.compile(rf"m_EditorClassIdentifier: [\w.\-]*::{re.escape(class_name)}\r?$", re.M)
        return [b for b in self.blocks if pattern.search(b)]

    def component(self, class_name: str) -> dict[str, str] | None:
        blocks = self._blocks_for(class_name)
        return _fields(blocks[0]) if blocks else None

    def type_block(self, unity_type: int) -> dict[str, str] | None:
        for b in self.blocks:
            if b.startswith(f"--- !u!{unity_type} "):
                return _fields(b)
        return None

    def nested(self, class_name: str, field: str) -> dict[str, str]:
        """Fields of a nested struct (e.g. a ResourceCost) inside a component block."""
        block = self._blocks_for(class_name)[0]
        m = re.search(rf"(?m)^  {re.escape(field)}:\r?\n((?:    .*\r?\n?)+)", block)
        return {k: v for k, v in re.findall(r"(?m)^    (\w+): ?(.*?)\r?$", m.group(1))} if m else {}

    def guid_list(self, class_name: str, field: str) -> list[str]:
        block = self._blocks_for(class_name)[0]
        m = re.search(rf"(?m)^  {re.escape(field)}:\r?\n((?:  - .*\r?\n?)+)", block)
        return re.findall(r"guid: (\w+)", m.group(1)) if m else []


_SCRIPT_GUIDS: dict[str, str] = {}


def _script_guids() -> dict[str, str]:
    """Class name -> MonoScript GUID for the project's own scripts (file name == class name)."""
    if not _SCRIPT_GUIDS:
        for meta in (ASSETS / "Scripts").rglob("*.cs.meta"):
            m = re.search(r"(?m)^guid: (\w+)", meta.read_text(encoding="utf-8"))
            if m:
                _SCRIPT_GUIDS[meta.name[: -len(".cs.meta")]] = m.group(1)
    return _SCRIPT_GUIDS


def _fields(block: str) -> dict[str, str]:
    fields = dict(re.findall(r"(?m)^  (\w+): ?(.*?)\r?$", block))
    fields["_enabled"] = fields.get("m_Enabled", "1")
    return fields


def _guid(field_value: str) -> str | None:
    m = re.search(r"guid: (\w+)", field_value or "")
    return m.group(1) if m else None


def _num(value: str) -> float | int:
    f = float(value)
    return int(f) if f.is_integer() else f


def _cost(single_type: str, amount: str) -> dict[str, int]:
    return {RESOURCE_TYPES[int(single_type)]: int(amount)}


def _cost_struct(fields: dict[str, str]) -> dict[str, int]:
    return {k: int(v) for k, v in fields.items() if k in RESOURCE_TYPES and int(v) > 0}


def _asset_guid_index() -> dict[str, Path]:
    index = {}
    for meta in (ASSETS / "Data").rglob("*.asset.meta"):
        m = re.search(r"(?m)^guid: (\w+)", meta.read_text(encoding="utf-8"))
        if m:
            index[m.group(1)] = meta.with_suffix("")
    return index


def build_catalog() -> dict:
    guid_to_asset = _asset_guid_index()
    unit_data_guid_to_id: dict[str, str] = {}
    units = []
    for unit_id, rel in UNIT_PREFABS.items():
        prefab = UnityYamlFile(ASSETS / rel)
        data_guid = _guid(prefab.component("UnitSelection")["unitData"])
        unit_data_guid_to_id[data_guid] = unit_id
        data = UnityYamlFile(guid_to_asset[data_guid]).component("UnitData")
        agent = prefab.type_block(NAVMESH_AGENT_TYPE)
        stats: dict = {
            "max_health": int(prefab.component("UnitHealth")["maxHealth"]),
            "move_speed": _num(agent["m_Speed"]),
            "sight_radius": _num(prefab.component("FogEntity")["sightRadius"]),
        }
        ranged, melee = prefab.component("RangedCombat"), prefab.component("UnitCombat")
        if ranged and ranged["_enabled"] == "1":
            stats["attack"] = {"kind": "ranged", "damage": int(ranged["attackDamage"]),
                               "range": _num(ranged["attackRange"]), "cooldown_s": _num(ranged["attackCooldown"])}
        elif melee and melee["_enabled"] == "1":
            stats["attack"] = {"kind": "melee", "damage": int(melee["attackDamage"]),
                               "range": _num(melee["attackRange"]), "cooldown_s": _num(melee["attackCooldown"])}
        abilities = []
        gathering = prefab.component("ResourceGathering")
        if gathering:
            abilities.append({"id": "gather", "amount": int(gathering["gatherAmount"]),
                              "interval_s": _num(gathering["gatherInterval"])})
        if prefab.component("BuildingConstruction"):
            abilities.append({"id": "build", "buildings": ["house"]})
        units.append({
            "id": unit_id,
            "name": data["unitName"],
            "cost": _cost(data["costType"], data["costAmount"]),
            "production_time_s": _num(data["productionTime"]),
            "population": CODE_FACTS["population_per_unit"],
            "stats": stats,
            "abilities": abilities,
            "_melee": melee,
        })
    for unit in units:  # resolve counter bonuses now that every UnitData guid is known
        melee = unit.pop("_melee")
        bonus_guid = _guid(melee.get("bonusAgainst", "")) if melee else None
        unit["bonus_vs"] = ([{"target": unit_data_guid_to_id[bonus_guid],
                              "damage_multiplier": _num(melee["bonusDamageMultiplier"])}]
                            if bonus_guid in unit_data_guid_to_id else [])

    buildings = []
    progression = []
    for building_id, (rel, name) in BUILDING_PREFABS.items():
        prefab = UnityYamlFile(ASSETS / rel)
        entry: dict = {"id": building_id, "name": name,
                       "sight_radius": _num(prefab.component("FogEntity")["sightRadius"])}
        health = prefab.component("UnitHealth")
        entry["max_health"] = int(health["maxHealth"]) if health else None
        production = prefab.component("UnitProduction")
        entry["produces"] = ([unit_data_guid_to_id[g] for g in prefab.guid_list("UnitProduction", "availableUnits")]
                             if production else [])
        building = prefab.component("Building")
        if building:
            entry.update({"buildable": True, "built_by": "builder",
                          "cost": _cost(building["costType"], building["buildCost"]),
                          "build_time_s": _num(building["buildTime"]),
                          "population_bonus": int(building.get("populationCapacityBonus", 0))
                          if building.get("grantsPopulationCapacity") == "1" else 0})
        else:
            entry.update({"buildable": False, "starting_building": True})
        level = prefab.component("StrongholdLevelController")
        if level:
            entry["max_level"] = int(level["maxLevel"])
            costs = UnityYamlFile(guid_to_asset[_guid(level["upgradeCosts"])])
            expansion = prefab.component("BaseExpansionController")
            patrol = prefab.component("StrongholdPatrolController")
            entry["base_area"] = {"outer_size": _num(expansion["outerSize"]), "inner_size": _num(expansion["innerSize"]),
                                  "growth_per_level": _num(expansion["expansionMultiplier"])}
            entry["auto_patrol"] = {"min_soldiers": int(patrol["minimumSoldiers"]),
                                    "patrol_fraction": _num(patrol["patrolFraction"])}
            fields = costs.component("StrongholdUpgradeCosts")
            for to_level in range(2, entry["max_level"] + 1):
                progression.append({
                    "id": f"stronghold_level_{to_level}",
                    "name": f"Stronghold Level {to_level}",
                    "from_level": to_level - 1,
                    "to_level": to_level,
                    "cost": _cost_struct(costs.nested("StrongholdUpgradeCosts", f"level{to_level}Cost")),
                    "population_bonus": int(fields.get(f"level{to_level}PopulationBonus", 0)),
                    "base_area_multiplier": round(entry["base_area"]["growth_per_level"] ** (to_level - 1), 4),
                    "instant": CODE_FACTS["stronghold_upgrade_is_instant"],
                })
        buildings.append(entry)

    economy_prefab = UnityYamlFile(ASSETS / "Prefabs/NetworkPlayerEconomy.prefab").component("NetworkPlayerEconomy")
    nodes = []
    for node_id, rel in RESOURCE_NODE_PREFABS.items():
        path = ASSETS / rel
        if path.exists():
            node = UnityYamlFile(path).component("ResourceNode")
            nodes.append({"id": node_id, "resource": RESOURCE_TYPES[int(node["resourceType"])],
                          "amount": int(node["amount"])})
    return {
        "schema_version": 1,
        "resources": RESOURCE_TYPES,
        "units": units,
        "buildings": buildings,
        "progression": progression,
        "economy": {
            "starting_resources": {r: int(economy_prefab[f"initial{r.capitalize()}"]) for r in RESOURCE_TYPES},
            "starting_population_capacity": int(economy_prefab["initialPopulationCapacity"]),
            "resource_nodes": nodes,
        },
        "code_facts": CODE_FACTS,
    }


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="fail if the committed catalog is out of date")
    args = parser.parse_args(argv)
    target = Settings().catalog_path
    rendered = json.dumps(build_catalog(), indent=2, ensure_ascii=False) + "\n"
    if args.check:
        current = target.read_text(encoding="utf-8") if target.exists() else ""
        if current != rendered:
            print("game_catalog.json is out of date; run: python -m commander.catalog_export")
            return 1
        print("game_catalog.json is up to date")
        return 0
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(rendered, encoding="utf-8")
    print(f"wrote {target}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
