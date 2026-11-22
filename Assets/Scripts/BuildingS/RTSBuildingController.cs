using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// Building placement for Builders.
//   Select a Builder -> the build menu (BuildMenuPanel) opens. Pick a building there or press 1..n
//   (B = House, as before). A translucent preview follows the mouse: green = can be placed, red = not.
//   Left click places it, right click / ESC cancels. The Host re-checks everything (TryStartStructureOnHost).
public class RTSBuildingController : MonoBehaviour
{
    public Camera mainCamera;

    [Header("Building Settings")]
    public GameObject housePrefab; // offline scenes only
    [SerializeField] private NetworkObject networkHousePrefab;
    public NetworkObject NetworkHousePrefab => networkHousePrefab;
    public LayerMask groundLayer = ~0;

    private const float MaxBuilderDistance = 40f;
    private int placingOption = -1;
    private bool offlinePlacing;
    private bool consumeRelease;
    private GameObject ghost;
    private Material ghostMaterial;
    private int ghostOption = -2;
    private string invalidReason = "";
    private bool ghostValid;

    public static RTSBuildingController Instance { get; private set; }
    public bool IsBuildModeActive => placingOption >= 0 || offlinePlacing || consumeRelease;
    public int PlacingOption => placingOption;
    public string InvalidReason => invalidReason;
    public bool PreviewValid => ghostValid;

    private void Awake()
    {
        Instance = this;
        if (mainCamera == null) mainCamera = Camera.main;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (ghost != null) Destroy(ghost);
        if (ghostMaterial != null) Destroy(ghostMaterial);
    }

    public void BeginPlacement(int option)
    {
        BuildingCatalog catalog = BuildingCatalog.Instance;
        if (catalog == null || catalog.Get(option) == null || GetSelectedBuilder() == null) return;
        placingOption = option;
        offlinePlacing = false;
        SpawnLocationSelectionController.Instance?.CancelFromOutside();
    }

    public void CancelPlacement()
    {
        placingOption = -1;
        offlinePlacing = false;
        if (ghost != null) ghost.SetActive(false);
    }

    private void Update()
    {
        if (RTSDemoPanel.IsEditingText || Mouse.current == null || mainCamera == null) return;

        BuildingConstruction builder = GetSelectedBuilder();
        if (builder == null) { if (placingOption >= 0 || offlinePlacing) CancelPlacement(); return; }
        HandleHotkeys(builder);

        if (placingOption < 0 && !offlinePlacing) return;
        if (Mouse.current.rightButton.wasPressedThisFrame) { CancelPlacement(); return; }

        bool hasPoint = TryGetGroundPoint(out Vector3 point);
        if (placingOption >= 0) UpdateGhost(builder, hasPoint, point);

        if (!Mouse.current.leftButton.wasPressedThisFrame) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
        if (!hasPoint) return;
        consumeRelease = true;

        if (placingOption >= 0)
        {
            NetworkUnitMovement networkBuilder = builder.GetComponent<NetworkUnitMovement>();
            if (!ghostValid) { ProductionWarningUI.Instance?.ShowWarning(invalidReason); return; }
            if (networkBuilder != null && networkBuilder.Object != null && networkBuilder.Object.IsValid)
                networkBuilder.RequestBuild(placingOption, point);
            CancelPlacement();
            return;
        }
        PlaceOffline(builder, point);
    }

    // ESC is handled late so the pause menu (Update) still sees an active placement and ignores the key.
    private void LateUpdate()
    {
        // The click that placed a building must not also (de)select something when the button is released.
        if (consumeRelease && Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame) consumeRelease = false;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && (placingOption >= 0 || offlinePlacing))
            CancelPlacement();
    }

    private void HandleHotkeys(BuildingConstruction builder)
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;
        bool network = builder.GetComponent<NetworkUnitMovement>() is { Object: { IsValid: true } };
        BuildingCatalog catalog = BuildingCatalog.Instance;
        if (keyboard.bKey.wasPressedThisFrame)
        {
            if (network && catalog != null) BeginPlacement(Mathf.Max(0, catalog.IndexOf(networkHousePrefab)));
            else if (!network && housePrefab != null) offlinePlacing = !offlinePlacing;
        }
        if (!network || catalog == null) return;
        Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6 };
        for (int i = 0; i < keys.Length && i < catalog.Options.Count; i++)
            if (keyboard[keys[i]].wasPressedThisFrame) BeginPlacement(i);
    }

    private bool TryGetGroundPoint(out Vector3 point)
    {
        point = default;
        Ray ray = mainCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
        TerrainCollider terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain.GetComponent<TerrainCollider>() : null;
        if (terrain != null && terrain.Raycast(ray, out RaycastHit terrainHit, 1000f)) { point = terrainHit.point; return true; }
        if (Physics.Raycast(ray, out RaycastHit hit, 1000f) && hit.collider.CompareTag("Ground")) { point = hit.point; return true; }
        return false;
    }

    // Client-side preview check (the Host repeats the authoritative version).
    private bool CheckPlacement(BuildingConstruction builder, BuildingCatalog.Option option, Vector3 point, out string reason)
    {
        Building settings = option.Settings;
        NetworkRunner runner = builder.GetComponent<NetworkObject>()?.Runner;
        if (runner != null && !RTSFogOfWar.CanSee(runner, runner.LocalPlayer, point)) { reason = "Choose a visible location."; return false; }
        Vector3 delta = point - builder.transform.position; delta.y = 0f;
        if (delta.sqrMagnitude > MaxBuilderDistance * MaxBuilderDistance) { reason = "Too far from the Builder. Place it closer."; return false; }
        if (settings != null && BaseFenceController.OverlapsBuilding(point, settings.footprintHalfSize, BaseFenceController.BuildingFootprints()))
        { reason = "Something is in the way. Choose an open spot."; return false; }
        NetworkPlayerEconomy economy = NetworkPlayerEconomy.Local;
        ResourceCost cost = option.Cost;
        if (economy != null && (economy.Wood < cost.Wood || economy.Stone < cost.Stone || economy.Gold < cost.Gold || economy.Food < cost.Food))
        { reason = $"Not enough resources! {option.displayName} costs {UiFactory.CostText(cost)}."; return false; }
        reason = "";
        return true;
    }

    private float nextFootprintCheck;
    private void UpdateGhost(BuildingConstruction builder, bool hasPoint, Vector3 point)
    {
        BuildingCatalog.Option option = BuildingCatalog.Instance.Get(placingOption);
        if (option == null || option.prefab == null) { CancelPlacement(); return; }
        if (ghostOption != placingOption) BuildGhost(option);
        if (!hasPoint) { ghost.SetActive(false); return; }
        ghost.SetActive(true);
        ghost.transform.position = point;
        if (Time.unscaledTime >= nextFootprintCheck)
        {
            nextFootprintCheck = Time.unscaledTime + 0.1f;
            ghostValid = CheckPlacement(builder, option, point, out invalidReason);
        }
        Color color = ghostValid ? new Color(0.35f, 1f, 0.45f, 0.42f) : new Color(1f, 0.3f, 0.25f, 0.42f);
        ghostMaterial.color = color;
    }

    // Preview = the prefab's own meshes (first LOD) drawn with one translucent material, plus a footprint plate.
    private void BuildGhost(BuildingCatalog.Option option)
    {
        if (ghost != null) Destroy(ghost);
        if (ghostMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            ghostMaterial = new Material(shader) { renderQueue = 3100 };
        }
        ghostOption = placingOption;
        ghost = new GameObject("Build preview");
        Transform root = option.prefab.transform;
        HashSet<Renderer> skipped = new();
        foreach (LODGroup group in root.GetComponentsInChildren<LODGroup>(true))
        {
            LOD[] lods = group.GetLODs();
            for (int i = 1; i < lods.Length; i++) foreach (Renderer r in lods[i].renderers) if (r != null) skipped.Add(r);
        }
        Matrix4x4 toRoot = Matrix4x4.Translate(-root.position);
        foreach (MeshRenderer source in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            MeshFilter filter = source.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || skipped.Contains(source) || !source.enabled) continue;
            Matrix4x4 m = toRoot * source.transform.localToWorldMatrix;
            GameObject part = new GameObject("Part", typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(ghost.transform, false);
            part.transform.localPosition = m.GetColumn(3);
            part.transform.localRotation = m.rotation;
            part.transform.localScale = m.lossyScale;
            part.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            MeshRenderer renderer = part.GetComponent<MeshRenderer>();
            Material[] materials = new Material[filter.sharedMesh.subMeshCount];
            for (int i = 0; i < materials.Length; i++) materials[i] = ghostMaterial;
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        Building settings = option.Settings;
        Vector2 half = settings != null ? settings.footprintHalfSize : Vector2.one * 2.5f;
        GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(plate.GetComponent<Collider>());
        plate.name = "Footprint";
        plate.transform.SetParent(ghost.transform, false);
        plate.transform.localPosition = Vector3.up * 0.08f;
        plate.transform.localScale = new Vector3(half.x * 2f, 0.08f, half.y * 2f);
        plate.GetComponent<MeshRenderer>().sharedMaterial = ghostMaterial;
    }

    private void PlaceOffline(BuildingConstruction builder, Vector3 point)
    {
        GameObject newHouse = Instantiate(housePrefab, point, Quaternion.identity);
        Building building = newHouse.GetComponentInChildren<Building>();
        if (building == null || !building.CanBuild())
        {
            Debug.Log("Not enough resources or Building component missing!");
            Destroy(newHouse);
            offlinePlacing = false;
            return;
        }
        new BuildCommand(builder, building).Execute();
        offlinePlacing = false;
    }

    public static BuildingConstruction GetSelectedBuilder()
    {
        foreach (UnitSelection unit in UnitSelection.SelectedUnits)
        {
            if (unit == null) continue;
            BuildingConstruction builder = unit.GetComponent<BuildingConstruction>();
            NetworkObject ownership = unit.GetComponent<NetworkObject>();
            if (builder != null && (ownership == null || (ownership.IsValid && ownership.HasInputAuthority)))
                return builder;
        }
        return null;
    }
}
