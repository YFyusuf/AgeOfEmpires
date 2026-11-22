using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Where archer towers may stand: on the Stronghold's inner fence line, corners first, then the
// quarter points of each side (the middle of each side is a fence entrance and stays free).
// A site is usable when it is on walkable terrain and does not overlap a building or another tower.
public sealed class TowerSiteLayout
{
    private static readonly Vector2[] Pattern =
    {
        new(-1, -1), new(1, -1), new(1, 1), new(-1, 1),                   // corners
        new(-0.5f, -1), new(0.5f, -1), new(1, -0.5f), new(1, 0.5f),       // quarter points
        new(0.5f, 1), new(-0.5f, 1), new(-1, 0.5f), new(-1, -0.5f)
    };

    private readonly float halfSize;
    private readonly float entranceDistance;

    public TowerSiteLayout(float towerHalfSize, float entranceDistance)
    {
        halfSize = towerHalfSize;
        this.entranceDistance = entranceDistance;
    }

    public bool TryFindSite(StrongholdDefenseZone zone, out Vector3 position, out Quaternion rotation)
    {
        List<Bounds> footprints = BaseFenceController.BuildingFootprints();
        Terrain terrain = Terrain.activeTerrain;
        foreach (Vector2 offset in Pattern)
        {
            Vector3 site = zone.Center + new Vector3(offset.x * zone.HalfExtents.x, 0f, offset.y * zone.HalfExtents.y);
            if (terrain != null) site.y = terrain.SampleHeight(site) + terrain.transform.position.y;
            if (BaseFenceController.OverlapsBuilding(site, Vector2.one * halfSize, footprints)) continue;
            Vector3 inward = zone.Center - site;
            inward.y = 0f;
            if (inward.sqrMagnitude < 0.01f) continue;
            rotation = Quaternion.LookRotation(inward.normalized); // the tower faces the base: entrance on the inside
            Vector3 entrance = site + inward.normalized * entranceDistance;
            if (!NavMesh.SamplePosition(site, out _, halfSize + 1f, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(entrance, out _, 1.5f, NavMesh.AllAreas)) continue;
            position = site;
            return true;
        }
        position = default;
        rotation = Quaternion.identity;
        return false;
    }
}
