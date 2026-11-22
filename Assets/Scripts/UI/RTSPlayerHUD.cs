using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;
using UnityEngine.UI;

// Scene-owned HUD. Its Canvas, labels and icons are created together; no Inspector wiring.
public sealed class RTSPlayerHUD : MonoBehaviour
{
    private GameObject canvasObject;
    private GameObject selectedPanel;
    private GameObject resourcePanel;
    private GameObject armyPanel;
    private readonly Text[] armyAmounts = new Text[5];
    private Text population;
    private FusionSessionLauncher sessionLauncher;
    private float nextArmyRefresh;
    private Text selectedTitle;
    private Text selectedNames;
    private Text toggleText;
    private readonly Text[] amounts = new Text[4];
    private NetworkPlayerEconomy economy;
    private ResourceManager offline;
    private NetworkRunner runner;
    private Font font;
    private Sprite rounded;
    private Texture2D roundedTexture;
    private readonly List<Sprite> iconSprites = new();
    private readonly List<Texture2D> iconTextures = new();
    private readonly Color ink = new Color(0.89f, 0.94f, 1f);
    private readonly Color muted = new Color(0.53f, 0.66f, 0.77f);

    private void Awake()
    {
        font = UnityEngine.Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        rounded = MakeRounded();
        canvasObject = new GameObject("Player HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        RectTransform root = canvasObject.GetComponent<RectTransform>();
        selectedPanel = Panel(root, "Selected units", new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(390f, 94f), new Vector2(0.5f, 0f));
        selectedTitle = Label(selectedPanel.transform, "SELECTED UNIT", new Vector2(18, -14), new Vector2(354, 20), 13, muted);
        selectedNames = Label(selectedPanel.transform, "", new Vector2(18, -39), new Vector2(354, 42), 23, ink);
        selectedNames.resizeTextForBestFit = true;
        selectedNames.resizeTextMinSize = 15;
        selectedNames.resizeTextMaxSize = 23;
        selectedPanel.SetActive(false);

        resourcePanel = Panel(root, "Resources", Vector2.one, new Vector2(-24, -80), new Vector2(254, 286), Vector2.one);
        Label(resourcePanel.transform, "RESOURCES", new Vector2(20, -20), new Vector2(190, 24), 15, muted);
        string[] names = { "Wood", "Stone", "Gold", "Food" };
        Color[] colors = { new Color(0.56f, 0.78f, 0.52f), new Color(0.60f, 0.72f, 0.83f), new Color(0.95f, 0.75f, 0.30f), new Color(0.93f, 0.53f, 0.39f) };
        for (int i = 0; i < 4; i++)
        {
            float y = -66 - i * 51;
            Image icon = ImageAt(resourcePanel.transform, "Resource icon", new Vector2(20, y), new Vector2(24, 24));
            icon.sprite = MakeIcon(i);
            icon.color = colors[i];
            icon.raycastTarget = false;
            Label(resourcePanel.transform, names[i], new Vector2(57, y), new Vector2(94, 24), 18, ink);
            amounts[i] = Label(resourcePanel.transform, "—", new Vector2(148, y), new Vector2(86, 24), 20, ink);
            amounts[i].alignment = TextAnchor.MiddleRight;
        }
        GameObject toggle = Panel(root, "Toggle resources", Vector2.one, new Vector2(-24, -24), new Vector2(48, 42), Vector2.one);
        Button button = toggle.AddComponent<Button>();
        button.targetGraphic = toggle.GetComponent<Image>();
        button.onClick.AddListener(ToggleResources);
        Image bag = ImageAt(toggle.transform, "Bag icon", new Vector2(11, -9), new Vector2(26, 24));
        bag.sprite = MakeIcon(4);
        bag.color = new Color(0.83f, 0.73f, 0.49f);
        bag.raycastTarget = false;
        toggleText = Label(toggle.transform, "", new Vector2(0, 0), new Vector2(48, 42), 20, ink);
        toggleText.alignment = TextAnchor.MiddleCenter;
        BuildArmyPanel(root);
    }

    private void Start()
    {
        sessionLauncher = FindFirstObjectByType<FusionSessionLauncher>();
        runner = sessionLauncher != null ? sessionLauncher.GetComponent<NetworkRunner>() : FindFirstObjectByType<NetworkRunner>();
        if (sessionLauncher != null)
        {
            DemoSessionControls controls = sessionLauncher.GetComponent<DemoSessionControls>();
            if (controls == null) controls = sessionLauncher.gameObject.AddComponent<DemoSessionControls>();
            RTSDemoPanel view = gameObject.AddComponent<RTSDemoPanel>();
            view.Initialize(this, canvasObject.GetComponent<RectTransform>(), controls);
            gameObject.AddComponent<AiCommanderPanel>().Initialize(this, canvasObject.GetComponent<RectTransform>());
        }
        gameObject.AddComponent<BuildMenuPanel>().Initialize(canvasObject.GetComponent<RectTransform>());
        gameObject.AddComponent<FieldGuidePanel>().Initialize(canvasObject.GetComponent<RectTransform>());
        offline = ResourceManager.Instance;
        if (offline != null) offline.OnResourcesChanged += RefreshResources;
        UnitSelection.SelectionChanged += RefreshSelection;
        NetworkPlayerEconomy.AvailabilityChanged += BindEconomy;
        BindEconomy();
        RefreshSelection();
        RefreshArmy();
    }
    private void BuildArmyPanel(RectTransform root)
    {
        armyPanel = Panel(root, "Army and population", Vector2.one, new Vector2(-24, -440), new Vector2(254, 328), Vector2.one);
        Label(armyPanel.transform, "ARMY & POPULATION", new Vector2(20, -20), new Vector2(214, 24), 15, muted);
        string[] names = { "Worker", "Builder", "Soldier", "Archer", "Cavalry" };
        for (int i = 0; i < names.Length; i++)
        {
            float y = -61 - i * 42;
            Image badge = ImageAt(armyPanel.transform, names[i] + " icon", new Vector2(20, y), new Vector2(24, 26));
            badge.sprite = MakeIcon(6 + i); badge.color = new Color(0.83f, 0.73f, 0.49f); badge.raycastTarget = false;
            Label(armyPanel.transform, names[i], new Vector2(57, y), new Vector2(110, 26), 18, ink);
            armyAmounts[i] = Label(armyPanel.transform, "0", new Vector2(166, y), new Vector2(68, 26), 20, ink);
            armyAmounts[i].alignment = TextAnchor.MiddleRight;
        }
        population = Label(armyPanel.transform, "Population: —", new Vector2(20, -284), new Vector2(214, 28), 17, ink);
        population.resizeTextForBestFit = true; population.resizeTextMinSize = 12; population.resizeTextMaxSize = 17;
        GameObject toggle = Panel(root, "Toggle army", Vector2.one, new Vector2(-24, -384), new Vector2(48, 42), Vector2.one);
        Button button = toggle.AddComponent<Button>(); button.targetGraphic = toggle.GetComponent<Image>();
        button.onClick.AddListener(() => armyPanel.SetActive(!armyPanel.activeSelf));
        Image icon = ImageAt(toggle.transform, "Group icon", new Vector2(11, -9), new Vector2(26, 24));
        icon.sprite = MakeIcon(5); icon.color = new Color(0.66f, 0.79f, 0.94f); icon.raycastTarget = false;
    }
    private void Update()
    {
        if (Time.unscaledTime < nextArmyRefresh) return;
        nextArmyRefresh = Time.unscaledTime + 0.2f;
        RefreshArmy();
    }
    private void RefreshArmy()
    {
        if (runner == null && sessionLauncher != null) runner = sessionLauncher.GetComponent<NetworkRunner>();
        bool online = runner != null && runner.IsRunning;
        UnitRoster counts = UnitRoster.Capture(runner, online ? runner.LocalPlayer : PlayerRef.None);
        for (int i = 0; i < armyAmounts.Length; i++) armyAmounts[i].text = counts[(RTSUnitKind)i].ToString();
        if (online)
        {
            NetworkPlayerEconomy local = NetworkPlayerEconomy.Local;
            population.text = local == null ? "Population: —" : $"Population: {local.Population} / {local.PopulationCapacity}";
        }
        else population.text = offline == null ? "Population: —" : $"Population: {offline.population} / {offline.populationCapacity}";
    }
    private void BindEconomy()
    {
        if (economy != null) economy.ResourcesChanged -= RefreshResources;
        economy = NetworkPlayerEconomy.Local;
        if (economy != null) economy.ResourcesChanged += RefreshResources;
        RefreshResources();
    }
    private void RefreshResources()
    {
        bool connected = runner != null && runner.IsRunning;
        int[] values;
        if (economy != null && economy.Object != null && economy.Object.IsValid)
            values = new[] { economy.Wood, economy.Stone, economy.Gold, economy.Food };
        else if (!connected && offline != null)
            values = new[] { offline.wood, offline.stone, offline.gold, offline.food };
        else { foreach (Text label in amounts) label.text = "—"; return; }
        for (int i = 0; i < 4; i++) amounts[i].text = values[i].ToString("N0");
    }
    private void RefreshSelection()
    {
        List<UnitSelection> units = UnitSelection.SelectedUnits.Where(unit => unit != null && unit.CanLocalPlayerControl).ToList();
        selectedPanel.SetActive(units.Count > 0);
        if (units.Count == 0) return;
        selectedTitle.text = units.Count == 1 ? "SELECTED UNIT" : $"{units.Count} UNITS SELECTED";
        selectedNames.text = units.Count == 1 ? units[0].DisplayName :
            string.Join(" · ", units.GroupBy(unit => unit.DisplayName).OrderBy(group => group.Key).Select(group => $"{group.Count()} {group.Key}"));
    }
    private void ToggleResources() => resourcePanel.SetActive(!resourcePanel.activeSelf);
    internal GameObject Panel(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
    {
        GameObject panel = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
        panel.transform.SetParent(parent, false);
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot; rect.anchoredPosition = position; rect.sizeDelta = size;
        Image image = panel.GetComponent<Image>();
        image.sprite = rounded; image.type = Image.Type.Sliced;
        image.color = new Color(0.035f, 0.065f, 0.10f, 0.94f);
        Outline outline = panel.GetComponent<Outline>();
        outline.effectColor = new Color(0.31f, 0.44f, 0.55f, 0.6f);
        outline.effectDistance = new Vector2(1, -1);
        return panel;
    }
    internal Text Label(Transform parent, string text, Vector2 position, Vector2 size, int fontSize, Color color)
    {
        GameObject obj = new GameObject("Label", typeof(RectTransform), typeof(Text));
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = position; rect.sizeDelta = size;
        Text label = obj.GetComponent<Text>();
        label.font = font; label.text = text; label.fontSize = fontSize; label.color = color;
        label.alignment = TextAnchor.MiddleLeft; label.raycastTarget = false;
        return label;
    }
    private Image ImageAt(Transform parent, string name, Vector2 position, Vector2 size)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = position; rect.sizeDelta = size;
        return obj.GetComponent<Image>();
    }
    private Sprite MakeRounded()
    {
        roundedTexture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        roundedTexture.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
        {
            float dx = Mathf.Max(0, Mathf.Abs(x - 15.5f) - 7.5f);
            float dy = Mathf.Max(0, Mathf.Abs(y - 15.5f) - 7.5f);
            roundedTexture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(8f - Mathf.Sqrt(dx * dx + dy * dy))));
        }
        roundedTexture.Apply();
        return Sprite.Create(roundedTexture, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(10, 10, 10, 10));
    }
    private Sprite MakeIcon(int kind)
    {
        Texture2D texture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
        {
            float dx = x - 15.5f; float dy = y - 15.5f;
            bool fill = kind == 0 ? ((Mathf.Abs(dx) < 3 && y < 14) || (y >= 10 && y < 29 && Mathf.Abs(dx) < (30 - y) * 0.63f)) :
                kind == 1 ? (y > 5 && y < 25 && Mathf.Abs(dx) < 13 - Mathf.Abs(dy) * 0.45f) :
                kind == 2 ? (dx * dx + dy * dy < 155 && dx * dx + dy * dy > 65) :
                kind == 3 ? (Mathf.Abs(dx) < 2 && y > 3 && y < 29 || (Mathf.Abs(dx) < 9 && y > 10 && y < 26 && ((x + y) % 8 < 4))) :
                (Mathf.Abs(dx) < 11 && y > 3 && y < 22 || (dx * dx + (y - 22) * (y - 22) < 49 && y >= 22 && (Mathf.Abs(dx) > 3 || y > 25)));
            if (kind == 5)
                fill = ((x - 16) * (x - 16) + (y - 23) * (y - 23) < 20) ||
                       ((x - 6) * (x - 6) + (y - 20) * (y - 20) < 12) ||
                       ((x - 26) * (x - 26) + (y - 20) * (y - 20) < 12) ||
                       (Mathf.Abs(x - 16) < 6 && y > 3 && y < 17) ||
                       (Mathf.Abs(x - 6) < 4 && y > 4 && y < 14) || (Mathf.Abs(x - 26) < 4 && y > 4 && y < 14);
            // Pickaxe, hammer, sword and bow silhouettes share the resource icon palette.
            if (kind == 6) fill = (Mathf.Abs(x - 14) < 2 && y > 3 && y < 24) ||
                (y > 20 && y < 25 && x > 4 && x < 28) || (x > 24 && y > 15 && y < 23);
            if (kind == 7) fill = (x > 13 && x < 18 && y > 3 && y < 23) || (x > 5 && x < 26 && y > 20 && y < 28);
            if (kind == 8) fill = (Mathf.Abs(dx) < 2 && y > 3 && y < 28) ||
                (Mathf.Abs(dx) < 9 && y > 9 && y < 13) || (y >= 24 && y < 31 && Mathf.Abs(dx) < (32 - y) * 0.6f);
            if (kind == 9) fill = (Mathf.Abs(x - (21 - dy * dy / 38f)) < 2 && y > 3 && y < 29) ||
                (x == 12 && y > 3 && y < 29) || (y > 14 && y < 17 && x > 4 && x < 29) ||
                (x > 23 && Mathf.Abs(dy) < (30 - x) * 0.7f);
            if (kind == 10) fill = (x > 8 && x < 20 && y > 3 && y < 16) || (x > 12 && x < 24 && y >= 14 && y < 24 && x - 12 > (y - 14) * 0.4f) ||
                (x > 18 && x < 29 && y > 20 && y < 27) || (x > 13 && x < 17 && y >= 24 && y < 30);
            texture.SetPixel(x, y, fill ? Color.white : Color.clear);
        }
        texture.Apply();
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f));
        iconTextures.Add(texture); iconSprites.Add(sprite);
        return sprite;
    }
    private void OnDestroy()
    {
        UnitSelection.SelectionChanged -= RefreshSelection;
        NetworkPlayerEconomy.AvailabilityChanged -= BindEconomy;
        if (economy != null) economy.ResourcesChanged -= RefreshResources;
        if (offline != null) offline.OnResourcesChanged -= RefreshResources;
        if (canvasObject != null) Destroy(canvasObject);
        foreach (Sprite sprite in iconSprites) Destroy(sprite);
        foreach (Texture2D texture in iconTextures) Destroy(texture);
        if (rounded != null) Destroy(rounded);
        if (roundedTexture != null) Destroy(roundedTexture);
    }
}
