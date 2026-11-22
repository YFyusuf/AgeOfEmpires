using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// "Field guide" on the right side of the screen: what every unit and building is for, plus the controls.
// Open when the match starts; G or the GUIDE button toggles it.
public sealed class FieldGuidePanel : MonoBehaviour
{
    private GameObject panel;

    private const string Content =
        "<color=#F2D27F><b>GOAL</b></color>\n" +
        "Destroy every building of the enemy <b>Stronghold</b> and keep yours standing.\n\n" +
        "<color=#F2D27F><b>UNITS</b></color>\n" +
        "<b>Worker</b> <color=#9FB3C8>(Town Center)</color>\nGathers Wood, Stone, Gold and Food: right-click a tree, rock, gold vein or fruit tree. Fights weakly if attacked.\n\n" +
        "<b>Builder</b> <color=#9FB3C8>(Town Center)</color>\nConstructs buildings. Select it and the BUILD menu opens at the bottom. Fights weakly.\n\n" +
        "<b>Soldier</b> <color=#9FB3C8>(Barracks)</color>\nHeavy-hitting melee warrior. +25% damage against Archers. Idle soldiers patrol your base.\n\n" +
        "<b>Archer</b> <color=#9FB3C8>(Barracks)</color>\nShoots from range. Idle archers garrison Archer Towers next to the Stronghold.\n\n" +
        "<b>Cavalry</b> <color=#9FB3C8>(Stable)</color>\nFast and tough mounted warrior. Great for raids and for running down archers.\n\n" +
        "<color=#F2D27F><b>BUILDINGS</b></color>\n" +
        "<b>Stronghold</b> – your capital. Lose it and you lose the match. Upgrade it for more population, towers and a bigger base.\n" +
        "<b>Town Center</b> – trains Workers and Builders.\n" +
        "<b>Barracks</b> – trains Soldiers and Archers.\n" +
        "<b>House</b> – cheap, +5 population.\n" +
        "<b>Stable</b> – trains Cavalry. +5 population.\n" +
        "<b>Catapult Tower</b> – hurls boulders at enemies in range, extra damage to buildings. +5 population.\n" +
        "<b>Farm</b> – produces Food by itself over time. +5 population.\n\n" +
        "<color=#F2D27F><b>HOW TO</b></color>\n" +
        "<b>Train units:</b> click Town Center / Barracks / Stable → pick a unit → click the spot where it should appear.\n" +
        "<b>Build:</b> select a Builder → pick a building (or press 1–4, B = House) → green preview = left-click to build.\n" +
        "<b>Population full?</b> Build any building (+5 each) or upgrade the Stronghold.\n\n" +
        "<color=#F2D27F><b>CONTROLS</b></color>\n" +
        "Left-click: select · Shift + drag: box select\n" +
        "Right-click: move / attack / gather\n" +
        "WASD or left-drag: move camera · Mouse wheel: zoom\n" +
        "F1: AI Commander · G: this guide · ESC: cancel / pause";

    public void Initialize(RectTransform canvas)
    {
        GameObject toggle = UiFactory.Panel(canvas, "Toggle guide", Vector2.one, Vector2.one, new Vector2(-88, -24), new Vector2(112, 42));
        Button toggleButton = toggle.AddComponent<Button>();
        toggleButton.targetGraphic = toggle.GetComponent<Image>();
        toggleButton.onClick.AddListener(Toggle);
        UiFactory.FillLabel(toggle.transform, "GUIDE (G)", 15, UiFactory.Gold);

        panel = UiFactory.Panel(canvas, "Field guide", Vector2.one, Vector2.one, new Vector2(-292, -80), new Vector2(430, 760));
        UiFactory.Label(panel.transform, "FIELD GUIDE", new Vector2(18, -12), new Vector2(300, 30), 20, UiFactory.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
        UiFactory.Button(panel.transform, "X", Vector2.one, Vector2.one, new Vector2(-10, -10), new Vector2(34, 30), Toggle, null, 16);

        GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        viewport.transform.SetParent(panel.transform, false);
        viewport.GetComponent<Image>().color = new Color(0, 0, 0, 0.12f);
        RectTransform viewRect = viewport.GetComponent<RectTransform>();
        viewRect.anchorMin = Vector2.zero; viewRect.anchorMax = Vector2.one;
        viewRect.offsetMin = new Vector2(12, 12); viewRect.offsetMax = new Vector2(-12, -50);

        GameObject textObject = new GameObject("Content", typeof(RectTransform), typeof(Text), typeof(ContentSizeFitter));
        textObject.transform.SetParent(viewport.transform, false);
        RectTransform content = textObject.GetComponent<RectTransform>();
        content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
        content.offsetMin = new Vector2(8, 0); content.offsetMax = new Vector2(-8, 0);
        Text text = textObject.GetComponent<Text>();
        text.font = UiFactory.Font; text.fontSize = 15; text.color = UiFactory.Ink; text.supportRichText = true;
        text.lineSpacing = 1.05f; text.raycastTarget = false; text.text = Content;
        text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Overflow;
        textObject.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scroll = panel.AddComponent<ScrollRect>();
        scroll.viewport = viewRect; scroll.content = content; scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 30f;
        panel.SetActive(true);
    }

    private void Toggle() { if (panel != null) panel.SetActive(!panel.activeSelf); }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.gKey.wasPressedThisFrame && !RTSDemoPanel.IsEditingText) Toggle();
    }
}
