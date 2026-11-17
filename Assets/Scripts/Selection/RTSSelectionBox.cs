using Fusion;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class RTSSelectionBox : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private RTSBuildingController buildingController;

    [Header("Selection Settings")]
    [SerializeField] private int playerTeamId = 1;
    [SerializeField] private float dragThreshold = 10f;

    private Vector2 startPosition;
    private Vector2 currentPosition;

    private bool isDragging;
    private bool isMouseDown;

    public bool IsDragging => isDragging;
    public bool DidDragThisFrame { get; private set; }

    private void Awake()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

        if (buildingController == null)
            buildingController =
                FindFirstObjectByType<RTSBuildingController>();
    }

    private void Update()
    {
        DidDragThisFrame = false;

        if (Mouse.current == null || mainCamera == null)
            return;

        bool shiftPressed =
            Keyboard.current != null &&
            (Keyboard.current.leftShiftKey.isPressed ||
             Keyboard.current.rightShiftKey.isPressed);

        if (buildingController != null &&
            buildingController.IsBuildModeActive)
        {
            ResetDrag();
            return;
        }

        SpawnLocationSelectionController spawnController =
            SpawnLocationSelectionController.Instance;

        if (spawnController != null &&
            spawnController.IsSelectingLocation)
        {
            ResetDrag();
            return;
        }

        Vector2 mousePosition =
            Mouse.current.position.ReadValue();

        // Selection Box yalnızca Shift basılıyken çalışır.
        if (!shiftPressed)
        {
            ResetDrag();
            return;
        }

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject())
                return;

            startPosition = mousePosition;
            currentPosition = mousePosition;
            isMouseDown = true;
        }

        if (isMouseDown &&
            Mouse.current.leftButton.isPressed)
        {
            currentPosition = mousePosition;

            if (Vector2.Distance(
                    startPosition,
                    currentPosition) > dragThreshold)
            {
                isDragging = true;
            }
        }

        if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            if (isDragging)
            {
                SelectUnitsInRectangle();
                DidDragThisFrame = true;
            }

            ResetDrag();
        }
    }

    private void SelectUnitsInRectangle()
    {
        // Shift ile sürükleme mevcut seçimi korur.
        BuildingSelection.SelectedBuilding?.Deselect();

        Rect selectionRect = GetScreenRect();

        UnitSelection[] allUnits =
            FindObjectsByType<UnitSelection>(
                FindObjectsSortMode.None);

        foreach (UnitSelection unit in allUnits)
        {
            if (unit == null)
                continue;

            UnitTeam team = unit.GetComponent<UnitTeam>();

            if (!unit.CanLocalPlayerControl || (unit.GetComponent<NetworkObject>() == null &&
                team != null && team.TeamId != playerTeamId))
                continue;

            Vector3 screenPosition =
                mainCamera.WorldToScreenPoint(
                    unit.transform.position);

            if (screenPosition.z <= 0)
                continue;

            if (selectionRect.Contains(
                new Vector2(
                    screenPosition.x,
                    screenPosition.y)))
            {
                unit.Select(true);
            }
        }
    }

    private Rect GetScreenRect()
    {
        float xMin = Mathf.Min(
            startPosition.x,
            currentPosition.x);

        float xMax = Mathf.Max(
            startPosition.x,
            currentPosition.x);

        float yMin = Mathf.Min(
            startPosition.y,
            currentPosition.y);

        float yMax = Mathf.Max(
            startPosition.y,
            currentPosition.y);

        return Rect.MinMaxRect(
            xMin, yMin, xMax, yMax);
    }

    private void OnGUI()
    {
        if (!isDragging)
            return;

        Rect screenRect = GetScreenRect();

        Rect guiRect = new Rect(
            screenRect.xMin,
            Screen.height - screenRect.yMax,
            screenRect.width,
            screenRect.height);

        Color previousColor = GUI.color;

        GUI.color = new Color(0f, 1f, 0f, 0.15f);
        GUI.DrawTexture(guiRect, Texture2D.whiteTexture);

        GUI.color = Color.green;
        DrawBorder(guiRect, 2f);

        GUI.color = previousColor;
    }

    private void DrawBorder(Rect rect, float thickness)
    {
        GUI.DrawTexture(
            new Rect(rect.xMin, rect.yMin,
                rect.width, thickness),
            Texture2D.whiteTexture);

        GUI.DrawTexture(
            new Rect(rect.xMin, rect.yMax - thickness,
                rect.width, thickness),
            Texture2D.whiteTexture);

        GUI.DrawTexture(
            new Rect(rect.xMin, rect.yMin,
                thickness, rect.height),
            Texture2D.whiteTexture);

        GUI.DrawTexture(
            new Rect(rect.xMax - thickness, rect.yMin,
                thickness, rect.height),
            Texture2D.whiteTexture);
    }

    private void ResetDrag()
    {
        isDragging = false;
        isMouseDown = false;
    }
}
