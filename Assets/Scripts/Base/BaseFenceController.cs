using System.Collections.Generic;
using Fusion;
using UnityEngine;

[RequireComponent(typeof(BaseExpansionController))]
public sealed class BaseFenceController : MonoBehaviour
{
    [SerializeField] private GameObject segmentPrefab;
    [SerializeField, Min(0.1f)] private float segmentLength = 2f;
    [SerializeField, Min(3f)] private float gateWidth = 6f;
    private BaseExpansionController expansion;
    private GameObject generated;
    private int seenRevision = -1;
    private float nextRefresh;
    public bool IsConfigured => segmentPrefab != null && expansion != null && expansion.IsConfigured;
    private readonly List<Vector3> gateCenters = new();
    public IReadOnlyList<Vector3> GateCenters => gateCenters;
    public int SegmentCount { get; private set; }
    public float GateWidth => gateWidth;
    private void Awake() => expansion = GetComponent<BaseExpansionController>();
    private void OnEnable() { if (expansion == null) expansion = GetComponent<BaseExpansionController>(); expansion.BoundariesChanged += Rebuild; }
    private void OnDisable() { if (expansion != null) expansion.BoundariesChanged -= Rebuild; }
    private void Start() => Rebuild();
    public static List<Bounds> BuildingFootprints()
    {
        List<Bounds> footprints = new();
        foreach (FogEntity entity in FogEntity.Instances)
        {
            if (entity.GetComponent<UnitSelection>() != null || entity.GetComponent<ResourceNode>() != null) continue;
            StrongholdVisualController stronghold = entity.GetComponentInChildren<StrongholdVisualController>(true);
            Transform visualRoot = stronghold != null ? stronghold.transform : entity.transform;
            foreach (Renderer renderer in visualRoot.GetComponentsInChildren<Renderer>())
                if (renderer.enabled && renderer.gameObject.activeInHierarchy) footprints.Add(renderer.bounds);
        }
        return footprints;
    }
    public static bool OverlapsBuilding(Vector3 position, Vector2 halfSize, List<Bounds> footprints)
    {
        foreach (Bounds bounds in footprints)
            if (Mathf.Abs(position.x - bounds.center.x) < bounds.extents.x + halfSize.x &&
                Mathf.Abs(position.z - bounds.center.z) < bounds.extents.z + halfSize.y) return true;
        return false;
    }
    private void Update()
    {
        if (seenRevision != FogEntity.StructureRevision && Time.time >= nextRefresh) Rebuild();
    }
    // Read-only geometry access for safe placement in demo tooling.
    public void CollectSegmentBounds(List<Bounds> output)
    {
        if (generated == null) return;
        foreach (Transform segment in generated.transform)
        {
            Renderer[] renderers = segment.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) continue;
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            output.Add(bounds);
        }
    }

    public void Rebuild()
    {
        seenRevision = FogEntity.StructureRevision; nextRefresh = Time.time + 0.5f;
        if (!IsConfigured) return;
        if (generated != null) { generated.SetActive(false); Destroy(generated); }
        generated = new GameObject("Boundary fences (visual only)"); generated.transform.SetParent(transform, false);
        SegmentCount = 0; gateCenters.Clear();
        List<Bounds> footprints = BuildingFootprints();
        AddRing(expansion.InnerBoundary.Center, expansion.InnerBoundary.HalfExtents, footprints);
        AddRing(expansion.OuterBoundary.Center, expansion.OuterBoundary.HalfExtents, footprints);
        GetComponent<FogEntity>()?.RefreshVisuals();
    }
    private void AddRing(Vector3 center, Vector2 extents, List<Bounds> footprints)
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null)
        {
            Vector3 origin = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            // Intersect an expanding boundary with the walkable map inset. Bases near
            // the map edge retain four usable entrances instead of fences outside terrain.
            float minX = Mathf.Max(center.x - extents.x, origin.x + 4f);
            float maxX = Mathf.Min(center.x + extents.x, origin.x + size.x - 4f);
            float minZ = Mathf.Max(center.z - extents.y, origin.z + 4f);
            float maxZ = Mathf.Min(center.z + extents.y, origin.z + size.z - 4f);
            center.x = (minX + maxX) * 0.5f; center.z = (minZ + maxZ) * 0.5f;
            extents = new Vector2((maxX - minX) * 0.5f, (maxZ - minZ) * 0.5f);
        }
        if (extents.x <= gateWidth || extents.y <= gateWidth) return;
        gateCenters.Add(center + Vector3.forward * extents.y); gateCenters.Add(center - Vector3.forward * extents.y);
        gateCenters.Add(center + Vector3.right * extents.x); gateCenters.Add(center - Vector3.right * extents.x);
        float gap = gateWidth * 0.5f;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            AddSpan(center + Vector3.forward * extents.y * sign, Vector3.right, -extents.x, -gap, footprints);
            AddSpan(center + Vector3.forward * extents.y * sign, Vector3.right, gap, extents.x, footprints);
            AddSpan(center + Vector3.right * extents.x * sign, Vector3.forward, -extents.y, -gap, footprints);
            AddSpan(center + Vector3.right * extents.x * sign, Vector3.forward, gap, extents.y, footprints);
        }
    }
    private void AddSpan(Vector3 center, Vector3 direction, float start, float end, List<Bounds> footprints)
    {
        if (end <= start) return;
        int count = Mathf.CeilToInt((end - start) / segmentLength);
        float step = (end - start) / count;
        Terrain terrain = Terrain.activeTerrain;
        for (int i = 0; i < count; i++)
        {
            Vector3 position = center + direction * (start + (i + 0.5f) * step);
            Vector2 halfSize = direction.x > 0 ? new Vector2(step * 0.5f + 0.3f, 0.5f) : new Vector2(0.5f, step * 0.5f + 0.3f);
            if (OverlapsBuilding(position, halfSize, footprints)) continue;
            if (terrain != null)
            {
                Vector3 delta = position - terrain.transform.position;
                if (delta.x < 0 || delta.z < 0 || delta.x > terrain.terrainData.size.x || delta.z > terrain.terrainData.size.z) continue;
                position.y = terrain.SampleHeight(position) + terrain.transform.position.y;
            }
            GameObject segment = Instantiate(segmentPrefab, position,
                Quaternion.LookRotation(Vector3.Cross(direction, Vector3.up)), generated.transform);
            Vector3 scale = segment.transform.localScale; scale.x *= step / segmentLength; segment.transform.localScale = scale;
            // Deliberately visual: no collision carving, no blocked production paths.
            foreach (Collider collider in segment.GetComponentsInChildren<Collider>()) collider.enabled = false;
            foreach (UnityEngine.AI.NavMeshObstacle obstacle in segment.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>()) obstacle.enabled = false;
            SegmentCount++;
        }
    }
}
