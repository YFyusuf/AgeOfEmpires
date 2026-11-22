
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
        RTSBuildingController.Instance?.CancelPlacement();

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

        if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
            (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame))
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

    public void CancelFromOutside() => CancelSelection();

    private GUIStyle bannerTitle, bannerHint;

    // Large banner so the player clearly sees the game is waiting for a spawn point.
    private void OnGUI()
    {
        if (!isSelectingLocation)
            return;

        if (bannerTitle == null)
        {
            bannerTitle = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            bannerTitle.normal.textColor = new Color(1f, 0.88f, 0.55f);
            bannerHint = new GUIStyle(GUI.skin.label) { fontSize = 21, alignment = TextAnchor.MiddleCenter };
            bannerHint.normal.textColor = new Color(0.89f, 0.94f, 1f);
        }
        float scale = Screen.height / 1080f;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 4f);
        Rect banner = new Rect((width - 820f) / 2f, 96f, 820f, 108f);
        GUI.DrawTexture(banner, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
            new Color(0.035f, 0.065f, 0.10f, 0.94f), 0f, 16f);
        GUI.DrawTexture(banner, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
            new Color(0.95f, 0.78f, 0.35f, pulse), 3f, 16f);
        string unitName = pendingUnit != null ? pendingUnit.DisplayName.ToUpperInvariant() : "UNIT";
        GUI.Label(new Rect(banner.x, banner.y + 10f, banner.width, 50f), $"CHOOSE WHERE THE {unitName} APPEARS", bannerTitle);
        GUI.Label(new Rect(banner.x, banner.y + 60f, banner.width, 36f),
            "Left-click a visible, open spot near the building   ·   Right-click / ESC to cancel", bannerHint);
        GUI.matrix = Matrix4x4.identity;
    }
}
