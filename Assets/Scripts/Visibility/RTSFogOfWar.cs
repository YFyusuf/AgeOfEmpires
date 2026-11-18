using System.Collections.Generic;
using Fusion;
using UnityEngine;

public sealed class RTSFogOfWar : MonoBehaviour
{
    public static RTSFogOfWar Instance { get; private set; }
    public static bool IsRunning => Instance != null && Instance.runner != null && Instance.runner.IsRunning;
    private readonly List<StrongholdLevelController> legacyStrongholds = new();
    [SerializeField] private Terrain terrain;
    [SerializeField] private Shader fogShader;
    [SerializeField, Range(32, 256)] private int resolution = 128;
    [SerializeField, Min(0.05f)] private float updateInterval = 0.2f;
    private readonly Dictionary<PlayerRef, FogGrid> grids = new();
    private NetworkRunner runner;
    private float nextUpdate;
    private GameObject overlay;
    private Mesh mesh;
    private Material material;
    private Texture2D mask;
    private Color32[] pixels;
    private bool active;
    private void Awake()
    {
        Instance = this;
        foreach (StrongholdLevelController legacy in FindObjectsByType<StrongholdLevelController>(FindObjectsSortMode.None))
            if (legacy.GetComponent<NetworkObject>() == null) legacyStrongholds.Add(legacy);
        runner = GetComponent<NetworkRunner>();
        if (runner == null) runner = FindFirstObjectByType<NetworkRunner>();
        if (terrain == null) terrain = Terrain.activeTerrain;
    }
    public FogGrid GetGrid(PlayerRef owner)
    {
        if (terrain == null) return null;
        if (!grids.TryGetValue(owner, out FogGrid grid))
        {
            grid = new FogGrid(resolution, new Vector2(terrain.transform.position.x, terrain.transform.position.z),
                new Vector2(terrain.terrainData.size.x, terrain.terrainData.size.z));
            grids.Add(owner, grid);
        }
        return grid;
    }
    private void Update()
    {
        if (runner == null) runner = GetComponent<NetworkRunner>();
        if (runner == null || !runner.IsRunning || terrain == null)
        {
            if (active)
            {
                grids.Clear(); active = false;
                foreach (StrongholdLevelController legacy in legacyStrongholds) if (legacy != null) legacy.SetOfflineVisualsVisible(true);
                if (overlay != null) overlay.SetActive(false);
                foreach (FogEntity entity in FogEntity.Instances) entity.SetVisible(true);
            }
            return;
        }
        if (!active) foreach (StrongholdLevelController legacy in legacyStrongholds) if (legacy != null) legacy.SetOfflineVisualsVisible(false);
        active = true;
        if (Time.unscaledTime < nextUpdate) return;
        nextUpdate = Time.unscaledTime + updateInterval;
        if (runner.IsServer)
            foreach (PlayerRef player in runner.ActivePlayers) UpdatePlayer(player);
        else UpdatePlayer(runner.LocalPlayer);
        FogGrid local = GetGrid(runner.LocalPlayer);
        if (overlay == null) CreateOverlay();
        if (overlay != null)
        {
            overlay.SetActive(true); local.WriteMask(pixels);
            mask.SetPixels32(pixels); mask.Apply(false, false);
        }
        foreach (FogEntity entity in FogEntity.Instances)
        {
            if (!entity.IsValid || entity.NetworkObject.Runner != runner) continue;
            entity.SetVisible(entity.Owner == runner.LocalPlayer || local.IsVisible(entity.transform.position));
        }
    }
    private void UpdatePlayer(PlayerRef player)
    {
        FogGrid grid = GetGrid(player); grid.BeginUpdate();
        foreach (FogEntity entity in FogEntity.Instances)
            if (entity.IsValid && entity.NetworkObject.Runner == runner && entity.Owner == player && entity.SightRadius > 0f)
                grid.Reveal(entity.transform.position, entity.SightRadius);
    }
    // AI uses exactly the existing reveal rules, freshly evaluated and fail-closed.
    public bool RefreshAuthoritativeVisibility(NetworkRunner source, PlayerRef owner)
    {
        if (runner == null) runner = GetComponent<NetworkRunner>();
        if (terrain == null) terrain = Terrain.activeTerrain;
        if (source == null || source != runner || !source.IsRunning || !source.IsServer || terrain == null) return false;
        UpdatePlayer(owner);
        return true;
    }
    public static bool CanSee(GameObject observer, GameObject target)
    {
        if (target == null) return false;
        NetworkObject source = observer != null ? observer.GetComponentInParent<NetworkObject>() : null;
        if (source == null || !source.IsValid || Instance == null || Instance.runner == null || !Instance.runner.IsRunning) return true;
        NetworkObject subject = target.GetComponentInParent<NetworkObject>();
        if (subject != null && subject.IsValid && subject.InputAuthority == source.InputAuthority) return true;
        return CanSee(source.Runner, source.InputAuthority, target.transform.position);
    }
    public static bool CanSee(NetworkRunner sourceRunner, PlayerRef owner, Vector3 position)
    {
        if (sourceRunner == null || !sourceRunner.IsRunning || Instance == null || Instance.runner == null || !Instance.runner.IsRunning) return true;
        if (Instance.runner != sourceRunner) return false;
        FogGrid grid = Instance.GetGrid(owner);
        return grid != null && grid.IsVisible(position);
    }
    public static bool LocallyVisible(GameObject target)
    {
        if (target == null) return false;
        FogEntity entity = target.GetComponentInParent<FogEntity>();
        return entity == null || entity.IsLocallyVisible;
    }
    private void CreateOverlay()
    {
        if (fogShader == null) { Debug.LogError("Fog shader is not assigned.", this); return; }
        mask = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        pixels = new Color32[resolution * resolution];
        material = new Material(fogShader); material.SetTexture("_FogMask", mask);
        int count = resolution + 1;
        Vector3[] vertices = new Vector3[count * count]; Vector2[] uv = new Vector2[vertices.Length];
        int[] triangles = new int[resolution * resolution * 6];
        for (int z = 0; z < count; z++) for (int x = 0; x < count; x++)
        {
            int index = z * count + x; uv[index] = new Vector2((float)x / resolution, (float)z / resolution);
            Vector3 point = terrain.transform.position + new Vector3(uv[index].x * terrain.terrainData.size.x, 0, uv[index].y * terrain.terrainData.size.z);
            point.y = terrain.SampleHeight(point) + terrain.transform.position.y + 0.18f; vertices[index] = point;
            if (x == resolution || z == resolution) continue;
            int t = (z * resolution + x) * 6;
            triangles[t] = index; triangles[t + 1] = index + count; triangles[t + 2] = index + 1;
            triangles[t + 3] = index + 1; triangles[t + 4] = index + count; triangles[t + 5] = index + count + 1;
        }
        mesh = new Mesh { name = "Local fog terrain", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles; mesh.RecalculateBounds();
        overlay = new GameObject("Local Fog of War", typeof(MeshFilter), typeof(MeshRenderer));
        overlay.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = overlay.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows = false;
        // No Collider or Canvas: the fog cannot intercept pointer input.
    }
    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        foreach (StrongholdLevelController legacy in legacyStrongholds) if (legacy != null) legacy.SetOfflineVisualsVisible(true);
        foreach (FogEntity entity in FogEntity.Instances) entity.SetVisible(true);
        if (overlay != null) Destroy(overlay); if (mask != null) Destroy(mask);
        if (material != null) Destroy(material); if (mesh != null) Destroy(mesh);
    }
}
