
using UnityEngine;
using Fusion;
using UnityEngine.InputSystem;

public class RTSBuildingController : MonoBehaviour
{
    public Camera mainCamera;

    [Header("Building Settings")]
    public GameObject housePrefab;
    [SerializeField] private NetworkObject networkHousePrefab;
    public NetworkObject NetworkHousePrefab => networkHousePrefab;
    public LayerMask groundLayer = ~0;

    private bool buildMode = false;

    public bool IsBuildModeActive => buildMode;

    private void Awake()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;
    }

    private void Update()
    {
        if (RTSDemoPanel.IsEditingText) return;
        if (UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) return;
        if (Mouse.current == null || mainCamera == null)
            return;

        // B: Toggle building mode
        if (Keyboard.current != null &&
            Keyboard.current.bKey.wasPressedThisFrame)
        {
            BuildingConstruction selectedBuilder =
                GetSelectedBuilder();

            if (selectedBuilder == null || housePrefab == null)
            {
                Debug.Log("Builder or house prefab missing!");
                buildMode = false;
                return;
            }

            buildMode = !buildMode;

            Debug.Log(
                buildMode
                    ? "Building mode ON"
                    : "Building mode OFF"
            );
        }

        // ESC: Cancel building mode
        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            buildMode = false;
        }

        // Left click: Place building
        if (!buildMode ||
            !Mouse.current.leftButton.wasPressedThisFrame)
            return;

        Ray ray = mainCamera.ScreenPointToRay(
            Mouse.current.position.ReadValue()
        );

        if (!Physics.Raycast(ray, out RaycastHit hit, 500f))
            return;

        if (!RTSFogOfWar.LocallyVisible(hit.collider.gameObject))
        {
            TerrainCollider terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain.GetComponent<TerrainCollider>() : null;
            if (terrain == null || !terrain.Raycast(ray, out hit, 1000f)) return;
        }
        if (!hit.collider.CompareTag("Ground"))
        {
            Debug.Log("You can only build on terrain!");
            return;
        }

        BuildingConstruction builder = GetSelectedBuilder();

        if (builder == null)
        {
            Debug.Log("Select a builder first!");
            return;
        }

        NetworkUnitMovement networkBuilder = builder.GetComponent<NetworkUnitMovement>();
        if (networkBuilder != null && networkBuilder.Object != null && networkBuilder.Object.IsValid)
        {
            networkBuilder.RequestHouse(hit.point);
            buildMode = false;
            return;
        }
        GameObject newHouse = Instantiate(
            housePrefab,
            hit.point,
            Quaternion.identity
        );

        Building building =
            newHouse.GetComponentInChildren<Building>();

        if (building == null || !building.CanBuild())
        {
            Debug.Log(
                "Not enough resources or Building component missing!"
            );

            Destroy(newHouse);
            buildMode = false;
            return;
        }

       IUnitCommand command = new BuildCommand(
    builder,
    building
);

command.Execute();

        Debug.Log("House construction started!");

        buildMode = false;
    }

    private BuildingConstruction GetSelectedBuilder()
    {
        foreach (UnitSelection unit in UnitSelection.SelectedUnits)
        {
            if (unit == null)
                continue;

            BuildingConstruction builder =
                unit.GetComponent<BuildingConstruction>();

            NetworkObject ownership = unit.GetComponent<NetworkObject>();
            if (builder != null && (ownership == null || (ownership.IsValid && ownership.HasInputAuthority)))
                return builder;
        }

        return null;
    }
}
