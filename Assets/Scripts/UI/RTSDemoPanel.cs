using System;
using System.Globalization;
using Fusion;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class RTSDemoPanel : MonoBehaviour
{
    private DemoSessionControls controls;
    private RTSPlayerHUD hud;
    private RectTransform root;
    private GameObject panel, toggle;
    private readonly InputField[] resourceInputs = new InputField[4];
    private readonly InputField[] unitInputs = new InputField[4];
    private InputField capacityInput;
    private Button resourceButton, capacityButton, spawnButton, targetButton;
    private Text targetText, modeText, populationText, statusText;
    private PlayerRef target = PlayerRef.None;
    private bool add;
    private int sequence;
    private float nextRefresh;
    private bool open;
    public void ClosePanel() { open = false; if (panel != null) panel.SetActive(false); }
    private readonly Color ink = new Color(0.89f, 0.94f, 1f);
    public static bool IsEditingText
    {
        get
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return selected != null && selected.GetComponent<InputField>() != null && selected.GetComponent<InputField>().isFocused;
        }
    }
    public void Initialize(RTSPlayerHUD owner, RectTransform canvas, DemoSessionControls backend)
    {
        hud = owner; root = canvas; controls = backend;
        panel = hud.Panel(root, "Demo controls", new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(420, 640), new Vector2(0, 0.5f));
        hud.Label(panel.transform, "DEMO / TEST CONTROLS", new Vector2(20, -18), new Vector2(380, 28), 21, ink);
        hud.Label(panel.transform, "DEVELOPMENT HOST ONLY · SESSION VALUES", new Vector2(20, -48), new Vector2(380, 20), 12, new Color(0.67f, 0.74f, 0.83f));
        targetButton = ButtonAt(panel.transform, "Target player", new Vector2(20, -78), new Vector2(380, 34), "Target player", CycleTarget, out targetText);
        hud.Label(panel.transform, "RESOURCE EDITOR", new Vector2(20, -123), new Vector2(380, 20), 14, ink);
        string[] resources = { "Wood", "Stone", "Gold", "Food" };
        for (int i = 0; i < 4; i++) resourceInputs[i] = Field(resources[i], 20 + i % 2 * 195, -153 - i / 2 * 41, "5000");
        ButtonAt(panel.transform, "Resource mode", new Vector2(20, -240), new Vector2(140, 32), "Mode: Set", () => { add = !add; modeText.text = add ? "Mode: Add" : "Mode: Set"; }, out modeText);
        resourceButton = ButtonAt(panel.transform, "Apply resources", new Vector2(174, -240), new Vector2(226, 32), "Apply Resources", ApplyResources, out _);
        hud.Label(panel.transform, "UNIT SPAWNER · MAX 50 PER ACTION", new Vector2(20, -287), new Vector2(380, 20), 14, ink);
        string[] units = { "Worker", "Builder", "Soldier", "Archer" };
        for (int i = 0; i < 4; i++) unitInputs[i] = Field(units[i], 20 + i % 2 * 195, -317 - i / 2 * 41, i == 2 ? "10" : "0");
        spawnButton = ButtonAt(panel.transform, "Spawn demo units", new Vector2(20, -403), new Vector2(380, 34), "Spawn Units", SpawnUnits, out _);
        hud.Label(panel.transform, "POPULATION CAPACITY", new Vector2(20, -452), new Vector2(380, 20), 14, ink);
        populationText = hud.Label(panel.transform, "Current: —", new Vector2(20, -478), new Vector2(380, 20), 15, ink);
        capacityInput = Field("Capacity", 20, -508, "50");
        capacityButton = ButtonAt(panel.transform, "Apply capacity", new Vector2(235, -508), new Vector2(165, 32), "Apply Capacity", ApplyCapacity, out _);
        statusText = hud.Label(panel.transform, "Values affect this session only.", new Vector2(20, -558), new Vector2(380, 66), 14, new Color(0.66f, 0.79f, 0.94f));
        statusText.verticalOverflow = VerticalWrapMode.Truncate;
        toggle = hud.Panel(root, "Toggle demo", new Vector2(0, 0.5f), new Vector2(24, 350), new Vector2(106, 36), new Vector2(0, 0.5f));
        Button toggleButton = toggle.AddComponent<Button>(); toggleButton.targetGraphic = toggle.GetComponent<Image>();
        Text label = hud.Label(toggle.transform, "DEMO", Vector2.zero, new Vector2(106, 36), 15, ink); label.alignment = TextAnchor.MiddleCenter;
        toggleButton.onClick.AddListener(() => { open = !open; if (open) GetComponent<AiCommanderPanel>()?.ClosePanel(); panel.SetActive(open && controls.CanUse); });
        controls.StatusChanged += ShowStatus;
        panel.SetActive(false); toggle.SetActive(false);
    }
    private InputField Field(string label, float x, float y, string initial)
    {
        hud.Label(panel.transform, label, new Vector2(x, y), new Vector2(75, 32), 15, ink);
        GameObject box = hud.Panel(panel.transform, label + " input", new Vector2(0, 1), new Vector2(x + 76, y), new Vector2(109, 32), new Vector2(0, 1));
        box.GetComponent<Image>().color = new Color(0.12f, 0.17f, 0.23f, 1);
        InputField input = box.AddComponent<InputField>();
        Text text = hud.Label(box.transform, initial, new Vector2(8, 0), new Vector2(93, 32), 16, ink);
        input.textComponent = text; input.targetGraphic = box.GetComponent<Image>();
        input.contentType = InputField.ContentType.IntegerNumber; input.characterLimit = 10; input.text = initial;
        return input;
    }
    private Button ButtonAt(Transform parent, string name, Vector2 position, Vector2 size, string text, UnityEngine.Events.UnityAction action, out Text label)
    {
        GameObject box = hud.Panel(parent, name, new Vector2(0, 1), position, size, new Vector2(0, 1));
        box.GetComponent<Image>().color = new Color(0.11f, 0.23f, 0.31f, 1);
        Button button = box.AddComponent<Button>(); button.targetGraphic = box.GetComponent<Image>(); button.onClick.AddListener(action);
        label = hud.Label(box.transform, text, new Vector2(6, 0), new Vector2(size.x - 12, size.y), 15, ink); label.alignment = TextAnchor.MiddleCenter;
        return button;
    }
    private void Update()
    {
        if (controls == null || panel == null) return;
        bool allowed = controls.CanUse;
        toggle.SetActive(allowed); panel.SetActive(allowed && open);
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.2f;
        float scale = root.GetComponent<Canvas>().scaleFactor;
        float x = Mathf.Max(24, 240f / Mathf.Max(0.1f, scale));
        panel.GetComponent<RectTransform>().anchoredPosition = new Vector2(x, 0);
        toggle.GetComponent<RectTransform>().anchoredPosition = new Vector2(x, 350);
        if (!allowed) return;
        PlayerRef[] players = controls.Targets;
        if (Array.IndexOf(players, target) < 0) target = players.Length > 0 ? players[0] : PlayerRef.None;
        int index = Array.IndexOf(players, target);
        targetText.text = index < 0 ? "Waiting for player economy…" : $"Target: Player {index + 1}{(target == controls.Runner.LocalPlayer ? " (Host)" : "")}   ›";
        NetworkPlayerEconomy economy = NetworkPlayerEconomy.Find(controls.Runner, target);
        populationText.text = economy == null ? "Current: —" : $"Current: {economy.Population} / {economy.PopulationCapacity}";
        bool ready = controls.CanSubmit && economy != null;
        resourceButton.interactable = capacityButton.interactable = spawnButton.interactable = ready;
        targetButton.interactable = !controls.IsBusy && players.Length > 1;
    }
    private void CycleTarget()
    {
        PlayerRef[] players = controls.Targets;
        if (players.Length > 0) target = players[(Array.IndexOf(players, target) + 1) % players.Length];
    }
    public static bool TryAmount(string text, out int value) => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value >= 0;
    private bool Read(InputField[] fields, out int[] values)
    {
        values = new int[fields.Length];
        for (int i = 0; i < fields.Length; i++)
            if (!TryAmount(fields[i].text, out values[i])) { ShowStatus("Enter valid non-negative integers (maximum 2147483647)."); return false; }
        return true;
    }
    private void ApplyResources()
    {
        if (!Read(resourceInputs, out int[] values)) return;
        controls.ApplyResources(++sequence, target, new ResourceCost(values[0], values[1], values[2], values[3]), add, out string status); ShowStatus(status);
    }
    private void ApplyCapacity()
    {
        if (!TryAmount(capacityInput.text, out int capacity)) { ShowStatus("Enter a valid non-negative capacity."); return; }
        controls.ApplyCapacity(++sequence, target, capacity, out string status); ShowStatus(status);
    }
    private void SpawnUnits()
    {
        if (!Read(unitInputs, out int[] values)) return;
        controls.SpawnUnits(++sequence, target, values, out string status); ShowStatus(status);
    }
    private void ShowStatus(string status) { if (statusText != null) statusText.text = status; }
    private void OnDestroy() { if (controls != null) controls.StatusChanged -= ShowStatus; }
}
