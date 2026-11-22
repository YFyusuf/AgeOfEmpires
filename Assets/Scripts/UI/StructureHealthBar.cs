using UnityEngine;
using UnityEngine.UI;

// World-space health bar for buildings, built at runtime (no prefab wiring needed).
// Always visible (with "current / max" text) so building health can be read at a glance; respects fog of war via FogEntity.
[RequireComponent(typeof(UnitHealth))]
public sealed class StructureHealthBar : MonoBehaviour
{
    [SerializeField, Min(0.5f)] private float heightAboveTop = 2f;
    [SerializeField, Min(1f)] private float width = 6f;

    private UnitHealth health;
    private Canvas canvas;
    private RectTransform fill;
    private Image fillImage;
    private Text valueText;
    private Camera viewCamera;

    private void Awake() => health = GetComponent<UnitHealth>();

    private void OnEnable() => health.OnHealthChanged += Refresh;
    private void OnDisable() => health.OnHealthChanged -= Refresh;

    // Built in Start so Building/FogEntity have finished their own Awake.
    private void Start()
    {
        BuildBar();
        GetComponent<FogEntity>()?.RefreshVisuals(); // register the new canvas for fog hiding
        Refresh(health.CurrentHealth, health.MaxHealth);
    }

    private void BuildBar()
    {
        GameObject root = new GameObject("StructureHealthBar", typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        RectTransform rect = root.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(width, 0.45f);
        Building building = GetComponent<Building>();
        float top = building != null ? building.GetVisualBounds().max.y - transform.position.y : 8f;
        rect.localPosition = Vector3.up * (Mathf.Max(3f, top) + heightAboveTop);
        Image background = CreateImage(root.transform, "Background", new Color(0f, 0f, 0f, 0.7f));
        Stretch(background.rectTransform);
        fillImage = CreateImage(root.transform, "Fill", Color.green);
        fill = fillImage.rectTransform;
        Stretch(fill);
        valueText = CreateText(root.transform);
        fill.pivot = new Vector2(0f, 0.5f);
    }

    private static Image CreateImage(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Text CreateText(Transform parent)
    {
        GameObject go = new GameObject("Value", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        Text text = go.GetComponent<Text>();
        text.font = UnityEngine.Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 32;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(400f, 40f);
        rect.anchoredPosition = new Vector2(0f, 0.05f);
        rect.localScale = Vector3.one * 0.02f;
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private void Refresh(int current, int maximum)
    {
        if (fill == null) return;
        float percent = maximum > 0 ? Mathf.Clamp01((float)current / maximum) : 0f;
        fill.anchorMax = new Vector2(percent, 1f);
        fillImage.color = percent > 0.6f ? Color.green : percent > 0.3f ? Color.yellow : Color.red;
        valueText.text = $"{current} / {maximum}";
    }

    private void LateUpdate()
    {
        if (canvas == null || !canvas.gameObject.activeSelf) return;
        if (viewCamera == null) viewCamera = Camera.main;
        if (viewCamera != null) canvas.transform.rotation = viewCamera.transform.rotation;
    }
}
