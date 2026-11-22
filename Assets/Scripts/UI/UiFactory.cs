using UnityEngine;
using UnityEngine.UI;

// Small runtime uGUI builder shared by the menu screens, build menu and field guide.
// Same visual language as RTSPlayerHUD (dark rounded panels, legacy font), no Inspector wiring.
public static class UiFactory
{
    public static readonly Color Ink = new(0.89f, 0.94f, 1f);
    public static readonly Color Muted = new(0.60f, 0.70f, 0.80f);
    public static readonly Color Gold = new(0.95f, 0.82f, 0.50f);
    public static readonly Color PanelColor = new(0.035f, 0.065f, 0.10f, 0.95f);
    public static readonly Color ButtonColor = new(0.13f, 0.20f, 0.28f, 1f);
    public static readonly Color AccentButton = new(0.55f, 0.40f, 0.16f, 1f);
    public static readonly Color Good = new(0.55f, 0.85f, 0.55f);
    public static readonly Color Bad = new(0.95f, 0.50f, 0.45f);

    private static Font font;
    private static Sprite rounded;

    public static Font Font => font != null ? font : font = UnityEngine.Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    public static Sprite Rounded
    {
        get
        {
            if (rounded != null) return rounded;
            Texture2D texture = new Texture2D(32, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            {
                float dx = Mathf.Max(0, Mathf.Abs(x - 15.5f) - 7.5f);
                float dy = Mathf.Max(0, Mathf.Abs(y - 15.5f) - 7.5f);
                texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(8f - Mathf.Sqrt(dx * dx + dy * dy))));
            }
            texture.Apply();
            rounded = Sprite.Create(texture, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(10, 10, 10, 10));
            rounded.hideFlags = HideFlags.DontSave;
            return rounded;
        }
    }

    public static Canvas Canvas(string name, int sortingOrder, Transform parent = null)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        if (parent != null) obj.transform.SetParent(parent, false);
        Canvas canvas = obj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        CanvasScaler scaler = obj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    public static RectTransform Rect(GameObject obj, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    public static GameObject Panel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, Color? color = null)
    {
        GameObject panel = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
        Rect(panel, parent, anchor, pivot, position, size);
        Image image = panel.GetComponent<Image>();
        image.sprite = Rounded; image.type = Image.Type.Sliced;
        image.color = color ?? PanelColor;
        Outline outline = panel.GetComponent<Outline>();
        outline.effectColor = new Color(0.31f, 0.44f, 0.55f, 0.6f);
        outline.effectDistance = new Vector2(1, -1);
        return panel;
    }

    // Label positioned from the parent's top-left corner.
    public static Text Label(Transform parent, string text, Vector2 position, Vector2 size, int fontSize, Color color,
        TextAnchor alignment = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
    {
        GameObject obj = new GameObject("Label", typeof(RectTransform), typeof(Text));
        Rect(obj, parent, new Vector2(0, 1), new Vector2(0, 1), position, size);
        Text label = obj.GetComponent<Text>();
        label.font = Font; label.text = text; label.fontSize = fontSize; label.color = color;
        label.alignment = alignment; label.fontStyle = style; label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
        return label;
    }

    // Label that fills its parent (with padding), e.g. button captions.
    public static Text FillLabel(Transform parent, string text, int fontSize, Color color, TextAnchor alignment = TextAnchor.MiddleCenter,
        FontStyle style = FontStyle.Bold, float padding = 6f)
    {
        GameObject obj = new GameObject("Label", typeof(RectTransform), typeof(Text));
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, padding * 0.5f); rect.offsetMax = new Vector2(-padding, -padding * 0.5f);
        Text label = obj.GetComponent<Text>();
        label.font = Font; label.text = text; label.fontSize = fontSize; label.color = color;
        label.alignment = alignment; label.fontStyle = style; label.raycastTarget = false;
        return label;
    }

    public static Button Button(Transform parent, string caption, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size,
        UnityEngine.Events.UnityAction onClick, Color? color = null, int fontSize = 20)
    {
        GameObject obj = Panel(parent, caption + " button", anchor, pivot, position, size, color ?? ButtonColor);
        Button button = obj.AddComponent<Button>();
        button.targetGraphic = obj.GetComponent<Image>();
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        colors.colorMultiplier = 1.2f;
        button.colors = colors;
        if (onClick != null) button.onClick.AddListener(onClick);
        FillLabel(obj.transform, caption, fontSize, Ink);
        return button;
    }

    public static InputField Input(Transform parent, string placeholder, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, int fontSize = 22)
    {
        GameObject obj = Panel(parent, "Input", anchor, pivot, position, size, new Color(0.08f, 0.12f, 0.17f, 1f));
        InputField input = obj.AddComponent<InputField>();
        Text text = FillLabel(obj.transform, "", fontSize, Ink, TextAnchor.MiddleLeft, FontStyle.Normal, 14f);
        text.supportRichText = false;
        Text hint = FillLabel(obj.transform, placeholder, fontSize, Muted, TextAnchor.MiddleLeft, FontStyle.Italic, 14f);
        input.textComponent = text;
        input.placeholder = hint;
        input.targetGraphic = obj.GetComponent<Image>();
        return input;
    }

    public static string CostText(ResourceCost cost)
    {
        System.Collections.Generic.List<string> parts = new();
        if (cost.Wood > 0) parts.Add($"{cost.Wood} Wood");
        if (cost.Stone > 0) parts.Add($"{cost.Stone} Stone");
        if (cost.Gold > 0) parts.Add($"{cost.Gold} Gold");
        if (cost.Food > 0) parts.Add($"{cost.Food} Food");
        return parts.Count == 0 ? "Free" : string.Join(" · ", parts);
    }
}
