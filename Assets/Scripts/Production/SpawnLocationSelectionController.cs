
using Fusion;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class SpawnLocationSelectionController : MonoBehaviour
{
    public static SpawnLocationSelectionController Instance
    {
        get;
        private set;
    }

    [Header("References")]
    [SerializeField] private Camera mainCamera;

    [Header("Placement Settings")]
    [SerializeField] private LayerMask obstacleLayers;
    [SerializeField] private float collisionRadius = 0.75f;

    private UnitProduction pendingProduction;
    private UnitData pendingUnit;
    private bool isSelectingLocation;

    private bool consumePlacementRelease;
    public bool IsSelectingLocation => isSelectingLocation || consumePlacementRelease;

    private void Awake()
    {
        Instance = this;

        if (mainCamera == null)
            mainCamera = Camera.main;
    }

    public void BeginSelection(UnitProduction production, UnitData unit)
    {
        if (production == null || unit == null)
            return;

        // Prevent production from enemy network buildings.
        if (!CanControlProduction(production))
        {
            Debug.LogWarning(
                "You cannot produce units from an enemy building."
            );

            CancelSelection();
            return;
        }

        pendingProduction = production;
        pendingUnit = unit;
        isSelectingLocation = true;

        Debug.Log("Select a spawn location. Press ESC to cancel.");
    }

    private bool CanControlProduction(UnitProduction production)
    {
        if (production == null)
            return false;

        NetworkObject networkObject =
            production.GetComponentInParent<NetworkObject>();

        // Keep the existing offline behaviour.
        if (networkObject == null)
            return true;

        return networkObject.IsValid &&
               networkObject.HasInputAuthority;
    }

    private void LateUpdate()
    {
        if (consumePlacementRelease && Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame)
            consumePlacementRelease = false;
        if (!isSelectingLocation)
            return;

        if (pendingProduction == null ||
            pendingUnit == null ||
            !CanControlProduction(pendingProduction))
        {
            CancelSelection();
            return;
        }

        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CancelSelection();
            return;
        }

        if (Mouse.current == null ||
            !Mouse.current.leftButton.wasPressedThisFrame)
            return;

        if (EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject())
            return;

        if (mainCamera == null)
            return;

        Ray ray = mainCamera.ScreenPointToRay(
            Mouse.current.position.ReadValue()
        );

        if (!Physics.Raycast(ray, out RaycastHit hit, 1000f))
            return;

        NetworkObject producer = pendingProduction.GetComponent<NetworkObject>();
        if (producer != null && producer.IsValid && !RTSFogOfWar.CanSee(producer.Runner, producer.InputAuthority, hit.point))
        {
            consumePlacementRelease = true;
            CancelSelection();
            ProductionWarningUI.Instance?.ShowWarning("Choose a visible production location.");
            return;
        }
        if (!NavMesh.SamplePosition(
                hit.point,
                out NavMeshHit navHit,
                1.5f,
                NavMesh.AllAreas))
        {
            Debug.LogWarning("Select a walkable location.");
            return;
        }

        Vector3 checkPosition =
            navHit.position + Vector3.up * 0.75f;

        if (Physics.CheckSphere(
                checkPosition,
                collisionRadius,
                obstacleLayers,
                QueryTriggerInteraction.Ignore))
        {
            Debug.LogWarning("Spawn location is blocked.");
            return;
        }

        consumePlacementRelease = true;
        bool queued = pendingProduction.TryQueueUnit(
            pendingUnit,
            navHit.position
        );

        // Always exit placement mode after a production attempt.
        CancelSelection();

        if (queued)
        {
            Debug.Log(
                "Spawn location selected: " + navHit.position
            );
        }
        else
        {
            Debug.LogWarning(
                "Production request failed. Placement cancelled."
            );
        }
    }

    private void CancelSelection()
    {
        isSelectingLocation = false;
        pendingProduction = null;
        pendingUnit = null;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void OnGUI()
    {
        if (!isSelectingLocation)
            return;

        GUI.Box(
            new Rect(Screen.width / 2f - 170f, 20f, 340f, 45f),
            "Select a spawn location (ESC to cancel)"
        );
    }
}
