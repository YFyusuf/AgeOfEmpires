using UnityEngine;
using UnityEngine.UI;

// Full-screen victory/defeat overlay built at runtime. It blocks further UI/world clicks.
public sealed class MatchOutcomeScreen : MonoBehaviour
{
    private static MatchOutcomeScreen instance;

    public static void Show(bool defeated)
    {
        if (instance != null) return;
        GameObject root = new GameObject("Match Outcome", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(MatchOutcomeScreen));
        instance = root.GetComponent<MatchOutcomeScreen>();
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        Image shade = new GameObject("Shade", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        shade.transform.SetParent(root.transform, false);
        shade.color = new Color(0.02f, 0.04f, 0.07f, 0.82f);
        RectTransform rect = shade.rectTransform;
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;

        Font font = UnityEngine.Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        AddLabel(root.transform, font, defeated ? "YENİLGİ" : "ZAFER", 96,
            defeated ? new Color(0.93f, 0.42f, 0.36f) : new Color(0.95f, 0.78f, 0.3f), 40f);
        AddLabel(root.transform, font, defeated
            ? "Kale, Şehir Merkezi ve Kışla yıkıldı."
            : "Rakibin Kale, Şehir Merkezi ve Kışlası yıkıldı.", 30, new Color(0.89f, 0.94f, 1f), -50f);
    }

    private static void AddLabel(Transform parent, Font font, string value, int size, Color color, float y)
    {
        Text label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(parent, false);
        label.font = font; label.text = value; label.fontSize = size; label.color = color;
        label.alignment = TextAnchor.MiddleCenter; label.raycastTarget = false;
        label.rectTransform.sizeDelta = new Vector2(1400, size * 1.6f);
        label.rectTransform.anchoredPosition = new Vector2(0, y);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
