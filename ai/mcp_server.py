"""One stdio MCP subprocess per authenticated request. No cross-player state store.

The gateway provides a private temporary snapshot path in the subprocess environment.
It is never a model-visible tool and cannot be invoked through MCP.
"""
import json
import sys
import os
from pathlib import Path
from typing import Annotated, Literal
from pydantic import Field, BaseModel, ConfigDict
from mcp.server.fastmcp import FastMCP
from jsonschema import Draft202012Validator
from ai.rag.retrieval import search

class StrictMCP(FastMCP):
    async def list_tools(self):
        tools = await super().list_tools()
        for tool in tools: tool.inputSchema['additionalProperties'] = False
        return tools

    async def call_tool(self, name, arguments):
        tools = {tool.name: tool for tool in await self.list_tools()}
        if name not in tools: raise ValueError('Unknown tool')
        Draft202012Validator(tools[name].inputSchema).validate(arguments)
        return await super().call_tool(name, arguments)

mcp = StrictMCP('RTS Strategic Commander')
state = {}

@mcp.tool()
def get_player_resources() -> dict:
    """Read the authenticated player's live resources and used/reserved population."""
    return state['resources']

@mcp.tool()
def get_army_status() -> dict:
    """Read owned living unit counts and owned unit IDs/positions for legal group orders."""
    return {'counts': state['army'], 'units': state['own_units']}

@mcp.tool()
def get_visible_enemies() -> dict:
    """Only currently visible enemies; hidden positions/economy are never available."""
    return {'enemies': state['visible_enemies'], 'visibility': 'Host filtered, current visibility only'}

@mcp.tool()
def get_stronghold_status() -> dict:
    """Read own Stronghold progression, next upgrade cost, and own production buildings."""
    return {'stronghold': state['stronghold'], 'buildings': state['buildings']}

class CostItem(BaseModel):
    model_config = ConfigDict(extra='forbid', strict=True)
    unit_type: Literal['Worker', 'Builder', 'Soldier', 'Archer']
    count: Annotated[int, Field(ge=1, le=20)]

@mcp.tool()
def estimate_plan_cost(items: Annotated[list[CostItem], Field(min_length=1, max_length=8)]) -> dict:
    """Compute real UnitData training costs and population for a proposed production plan."""
    total = dict(wood=0, stone=0, gold=0, food=0)
    population = 0
    for item in items:
        entry = next(x for x in state['catalog'] if x['unit_type'] == item.unit_type)
        total[entry['cost_type'].lower()] += entry['cost_amount'] * item.count
        population += item.count
    resources = state['resources']
    shortage = {key: max(0, amount-resources[key]) for key, amount in total.items()}
    return {'total': total, 'shortage': shortage, 'population': population,
            'affordable': not any(shortage.values()),
            'population_available': resources['population_capacity']-resources['population'] >= population}

@mcp.tool()
def search_game_knowledge(query: Annotated[str, Field(min_length=1, max_length=300)], top_k: Annotated[int, Field(ge=1, le=6)] = 4) -> dict:
    """Retrieve real game rules/costs/counters with stable source IDs. Accept English or Turkish keywords."""
    return {'records': search(query, top_k)}

def main():
    global state
    path = Path(os.environ['RTS_SNAPSHOT_PATH'])
    if path.stat().st_size > 262144: raise ValueError('Snapshot too large')
    line = path.read_text(encoding='utf-8')
    state = json.loads(line)
    mcp.run(transport='stdio')

if __name__ == '__main__': main()
