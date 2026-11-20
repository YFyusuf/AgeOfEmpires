using System.Collections.Generic;
using Fusion;
using UnityEngine;

// Picks (idle Builder, House site) pairs for an approved BUILD action, deterministically.
// Sites are searched on rings around the player's Stronghold with the existing spawn helper and then
// must satisfy the same rules RPC_RequestHouse enforces (visible, <= 40 m from the builder, clear).
public static class HouseSiteSelector
{
    private const float MaxBuilderDistance = 38f; // RPC_RequestHouse allows 40 m
    private static readonly float[] Radii = { 22f, 28f, 16f };

    public struct Assignment
    {
        public NetworkUnitMovement Builder;
        public Vector3 Site;
    }

    public static bool TrySelect(NetworkRunner runner, PlayerRef player, int count, out List<Assignment> result, out string error)
    {
        result = new List<Assignment>();
        error = null;
        Vector3? basePosition = AiPlayerQueries.BasePosition(runner, player);
        RTSBuildingController controller = Object.FindFirstObjectByType<RTSBuildingController>();
        NetworkObject housePrefab = controller != null ? controller.NetworkHousePrefab : null;
        Terrain terrain = Terrain.activeTerrain;
        if (basePosition == null || housePrefab == null || terrain == null)
        { error = "House placement is not available (no base, prefab or terrain)."; return false; }

        List<BuildingConstruction> builders = AiPlayerQueries.IdleBuilders(runner, player);
        if (builders.Count < count) { error = "Not enough idle Builders."; return false; }

        List<Bounds> footprints = BaseFenceController.BuildingFootprints();
        List<Vector3> taken = new();
        for (int i = 0; i < count; i++)
        {
            bool placed = false;
            foreach (float radius in Radii)
            {
                for (int step = 0; step < 12 && !placed; step++)
                {
                    float angle = (step * 30f + i * 15f) * Mathf.Deg2Rad;
                    Vector3 desired = basePosition.Value + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    if (!NetworkSpawnPosition.TryFindNearBase(housePrefab, desired, basePosition.Value, terrain, taken,
                            out Vector3 site, point => !BaseFenceController.OverlapsBuilding(point, Vector2.one * 4f, footprints)))
                        continue;
                    if (!RTSFogOfWar.CanSee(runner, player, site)) continue;
                    BuildingConstruction builder = Nearest(builders, site);
                    if (builder == null) continue;
                    builders.Remove(builder);
                    taken.Add(site);
                    footprints.Add(new Bounds(site, new Vector3(8f, 4f, 8f)));
                    result.Add(new Assignment { Builder = builder.GetComponent<NetworkUnitMovement>(), Site = site });
                    placed = true;
                }
                if (placed) break;
            }
            if (!placed) { error = "No valid House location near the Stronghold."; return false; }
        }
        return true;
    }

    private static BuildingConstruction Nearest(List<BuildingConstruction> builders, Vector3 site)
    {
        BuildingConstruction best = null;
        float bestDistance = MaxBuilderDistance;
        foreach (BuildingConstruction builder in builders)
        {
            float distance = Vector3.Distance(builder.transform.position, site);
            if (distance <= bestDistance && builder.GetComponent<NetworkUnitMovement>() != null)
            { best = builder; bestDistance = distance; }
        }
        return best;
    }
}
