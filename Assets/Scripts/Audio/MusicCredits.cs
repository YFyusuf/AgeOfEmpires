using UnityEngine;
using UnityEngine.UI;

// CC BY 4.0 requires visible attribution for the music; shown small in the main menu corner.
public static class MusicCredits
{
    private const string Text =
        "Music: \"Thatched Villagers\", \"Five Armies\" by Kevin MacLeod (incompetech.com) — CC BY 4.0\n" +
        "Sound effects: Kenney (CC0) · Terrain textures: ambientCG (CC0)";

    public static void Show()
    {
        GameObject root = new GameObject("Music Credits", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        Text label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(root.transform, false);
        label.font = UnityEngine.Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.text = Text;
        label.fontSize = 18;
        label.color = new Color(1f, 1f, 1f, 0.6f);
        label.alignment = TextAnchor.LowerRight;
        label.raycastTarget = false;
        RectTransform rect = label.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
        rect.sizeDelta = new Vector2(1200, 60);
        rect.anchoredPosition = new Vector2(-16, 12);
    }
}
