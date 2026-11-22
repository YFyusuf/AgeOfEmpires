using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// AI Strategic Commander chat panel (runtime-built uGUI, same style as RTSPlayerHUD).
// F1 or the "AI COMMANDER" button toggles it. Plain answers have no buttons; a currently executable plan is
// shown as a card with cost, reasons, confidence and [Approve] [Reject] [Why?].
public sealed class AiCommanderPanel : MonoBehaviour
{
    private const float ClientTimeoutSeconds = 40f;
    private static readonly Color Ink = new(0.89f, 0.94f, 1f);
    private static readonly Color Muted = new(0.60f, 0.70f, 0.80f);
    private static readonly Color Warn = new(0.98f, 0.80f, 0.42f);
    private static readonly Color Bad = new(0.95f, 0.50f, 0.45f);
    private static readonly Color Good = new(0.55f, 0.85f, 0.55f);

    private RTSPlayerHUD hud;
    private Font font;
    private GameObject panel;
    private RectTransform content;
    private ScrollRect scroll;
    private InputField input;
    private Text status;
    private AiCommanderBridge bridge;
    private bool waiting;
    private float waitStarted;
    private readonly Dictionary<string, PlanCard> cards = new();

    private sealed class PlanCard
    {
        public readonly List<Button> Buttons = new();
        public Text Result;
        public GameObject Details;
    }

    public void Initialize(RTSPlayerHUD owner, RectTransform canvas)
    {
        hud = owner;
        font = UnityEngine.Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        GameObject toggle = hud.Panel(canvas, "Toggle AI", new Vector2(0, 0.5f), new Vector2(24, 110), new Vector2(190, 36), new Vector2(0, 0.5f));
        Button toggleButton = toggle.AddComponent<Button>();
        toggleButton.targetGraphic = toggle.GetComponent<Image>();
        toggleButton.onClick.AddListener(Toggle);
        Text toggleLabel = hud.Label(toggle.transform, "AI COMMANDER (F1)", Vector2.zero, new Vector2(190, 36), 14, Ink);
        toggleLabel.alignment = TextAnchor.MiddleCenter;

        panel = hud.Panel(canvas, "AI Commander", Vector2.zero, new Vector2(24, 24), new Vector2(480, 600), Vector2.zero);
        hud.Label(panel.transform, "AI STRATEGIC COMMANDER", new Vector2(16, -12), new Vector2(300, 24), 15, Muted);
        status = hud.Label(panel.transform, "Connecting…", new Vector2(250, -12), new Vector2(214, 24), 13, Muted);
        status.alignment = TextAnchor.MiddleRight;

        GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        viewport.transform.SetParent(panel.transform, false);
        viewport.GetComponent<Image>().color = new Color(0, 0, 0, 0.15f);
        RectTransform viewRect = viewport.GetComponent<RectTransform>();
        viewRect.anchorMin = Vector2.zero; viewRect.anchorMax = Vector2.one;
        viewRect.offsetMin = new Vector2(12, 64); viewRect.offsetMax = new Vector2(-12, -44);

        GameObject contentObject = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentObject.transform.SetParent(viewport.transform, false);
        content = contentObject.GetComponent<RectTransform>();
        content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
        content.offsetMin = content.offsetMax = Vector2.zero;
        VerticalLayoutGroup layout = contentObject.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(8, 8, 8, 8); layout.spacing = 8;
        layout.childControlHeight = true; layout.childControlWidth = true;
        layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
        contentObject.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll = panel.AddComponent<ScrollRect>();
        scroll.viewport = viewRect; scroll.content = content; scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 30f;

        BuildInputRow();
        panel.SetActive(false);
        AddBlock(new Color(1, 1, 1, 0.05f), "Hi! Ask about your army, economy or strategy.\n" +
                 "Examples: \"How many soldiers do I have?\", \"How should I develop?\", \"What counters archers?\"", Muted);
    }

    private void BuildInputRow()
    {
        GameObject box = hud.Panel(panel.transform, "Question", Vector2.zero, new Vector2(12, 12), new Vector2(362, 42), Vector2.zero);
        input = box.AddComponent<InputField>();
        Text text = hud.Label(box.transform, "", new Vector2(10, 0), new Vector2(342, 42), 15, Ink);
        Text placeholder = hud.Label(box.transform, "Ask the commander…", new Vector2(10, 0), new Vector2(342, 42), 15, Muted);
        placeholder.fontStyle = FontStyle.Italic;
        input.textComponent = text; input.placeholder = placeholder;
        input.characterLimit = 300; input.lineType = InputField.LineType.SingleLine;
        input.onEndEdit.AddListener(_ =>
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) Send();
        });
        GameObject send = hud.Panel(panel.transform, "Send", Vector2.zero, new Vector2(382, 12), new Vector2(86, 42), Vector2.zero);
        Button button = send.AddComponent<Button>();
        button.targetGraphic = send.GetComponent<Image>();
        button.onClick.AddListener(Send);
        Text label = hud.Label(send.transform, "Send", Vector2.zero, new Vector2(86, 42), 15, Ink);
        label.alignment = TextAnchor.MiddleCenter;
    }

    private void Toggle()
    {
        panel.SetActive(!panel.activeSelf);
        if (panel.activeSelf) input.ActivateInputField();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f1Key.wasPressedThisFrame && !RTSDemoPanel.IsEditingText) Toggle();
        if (bridge == null)
        {
            bridge = AiCommanderBridge.Local;
            if (bridge != null)
            {
                bridge.AnswerReceived += OnAnswer;
                bridge.PlanResultReceived += OnPlanResult;
            }
        }
        if (waiting)
        {
            float elapsed = Time.unscaledTime - waitStarted;
            status.text = "Thinking" + new string('.', 1 + (int)(elapsed * 2f) % 3) + $" {elapsed:0} s";
            if (elapsed > ClientTimeoutSeconds)
            {
                waiting = false;
                AddBlock(new Color(0.6f, 0.15f, 0.12f, 0.35f), "No answer received (timeout). Please try again.", Bad);
            }
        }
        else if (bridge == null) status.text = "Available after joining a game";
        else if (bridge.Object.HasStateAuthority && CommanderServiceLauncher.State != CommanderServiceLauncher.ServiceState.Running &&
                 CommanderServiceLauncher.State != CommanderServiceLauncher.ServiceState.Unknown)
            status.text = CommanderServiceLauncher.StatusText; // the Host runs the AI service locally
        else status.text = "Ready";
    }

    private void Send()
    {
        string question = input.text.Trim();
        if (question.Length == 0) return;
        if (bridge == null) { AddBlock(new Color(0.6f, 0.15f, 0.12f, 0.35f), "Start a game first (NEW GAME or MULTIPLAYER).", Bad); return; }
        if (waiting) { status.text = "Still answering the previous question…"; return; }
        AddBlock(new Color(0.20f, 0.35f, 0.55f, 0.45f), question, Ink, TextAnchor.UpperRight);
        if (bridge.Ask(question)) { waiting = true; waitStarted = Time.unscaledTime; }
        input.text = "";
        input.ActivateInputField();
    }

    private void OnAnswer(AiAskResponse response)
    {
        waiting = false;
        RectTransform block = AddBlock(response.ok ? new Color(1, 1, 1, 0.07f) : new Color(0.6f, 0.15f, 0.12f, 0.35f),
                                       response.answer, response.ok ? Ink : Bad);
        foreach (string note in response.notes ?? new string[0]) AddText(block, "! " + note, 13, Warn);
        if (response.tools_used != null && response.tools_used.Length > 0)
        {
            List<string> tools = new();
            foreach (AiToolUse tool in response.tools_used) tools.Add(tool.ok ? tool.name : tool.name + " (error)");
            AddText(block, $"Tools: {string.Join(", ", tools)} · {response.latency_ms / 1000f:0.0} s · {response.llm_calls} model call(s)", 11, Muted);
        }
        if (response.has_plan) AddPlanCard(response);
        StartCoroutine(ScrollToBottom());
    }

    private void AddPlanCard(AiAskResponse response)
    {
        AiPlanView plan = response.plan;
        RectTransform card = AddBlock(new Color(0.85f, 0.70f, 0.30f, 0.14f), "SUGGESTED PLAN", Warn);
        AddText(card, plan.summary, 15, Ink);
        foreach (AiPlanActionView action in plan.actions)
        {
            AddText(card, $"• {Describe(action)}  —  {CostText(action.cost)}", 14, Ink);
            if (!string.IsNullOrEmpty(action.reason)) AddText(card, "   " + action.reason, 12, Muted);
        }
        AddText(card, $"Total cost: {CostText(plan.total_cost)}", 13, Ink);
        AddText(card, $"Confidence: {Mathf.RoundToInt(plan.confidence * 100)}%{(plan.confidence_limited ? " (limited)" : "")}", 13,
                plan.confidence_limited ? Warn : Ink);

        PlanCard state = new PlanCard();
        GameObject row = new GameObject("Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        row.transform.SetParent(card, false);
        row.GetComponent<LayoutElement>().preferredHeight = 34;
        HorizontalLayoutGroup rowLayout = row.GetComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 8; rowLayout.childControlWidth = true; rowLayout.childForceExpandWidth = true;
        rowLayout.childControlHeight = true; rowLayout.childForceExpandHeight = true;
        string planId = response.plan_id;
        state.Buttons.Add(AddButton(row.transform, "Approve", new Color(0.25f, 0.55f, 0.30f, 0.95f), () => Decide(planId, true)));
        state.Buttons.Add(AddButton(row.transform, "Reject", new Color(0.55f, 0.22f, 0.20f, 0.95f), () => Decide(planId, false)));
        AddButton(row.transform, "Why?", new Color(0.25f, 0.32f, 0.42f, 0.95f), () =>
        {
            state.Details.SetActive(!state.Details.activeSelf);
            StartCoroutine(ScrollToBottom());
        });

        GameObject details = new GameObject("Details", typeof(RectTransform), typeof(VerticalLayoutGroup));
        details.transform.SetParent(card, false);
        VerticalLayoutGroup detailLayout = details.GetComponent<VerticalLayoutGroup>();
        detailLayout.childControlHeight = true; detailLayout.childControlWidth = true; detailLayout.childForceExpandHeight = false;
        AddText(details.transform, "Evidence: " + (plan.evidence.Length > 0 ? string.Join(", ", plan.evidence) : "—"), 12, Muted);
        AddText(details.transform, $"Plan status: {response.plan_status}. If you approve, the Host re-validates the plan against the CURRENT game state " +
                                   "and executes it with the normal game commands.", 12, Muted);
        details.SetActive(false);
        state.Details = details;
        state.Result = AddText(card, "", 13, Muted);
        state.Result.gameObject.SetActive(false);
        cards[planId] = state;
    }

    private void Decide(string planId, bool approve)
    {
        if (bridge == null || !cards.TryGetValue(planId, out PlanCard card)) return;
        foreach (Button button in card.Buttons) button.interactable = false;
        card.Result.gameObject.SetActive(true);
        card.Result.text = approve ? "Host is validating…" : "Rejecting…";
        bridge.Decide(planId, approve);
    }

    private void OnPlanResult(AiPlanResult result)
    {
        if (!cards.TryGetValue(result.plan_id ?? "", out PlanCard card)) return;
        card.Result.gameObject.SetActive(true);
        card.Result.text = (result.approved ? (result.executed ? "Executed: " : "Could not execute: ") : "Rejected: ")
                           + string.Join(" ", result.messages ?? new string[0]);
        card.Result.color = result.approved ? (result.executed ? Good : Bad) : Muted;
        StartCoroutine(ScrollToBottom());
    }

    private static string Describe(AiPlanActionView action) => action.action_type switch
    {
        "TRAIN_UNIT" => $"Train {action.count} × {action.unit_type}",
        "BUILD" => $"Build {action.count} × House",
        "RESEARCH" => $"Upgrade Stronghold to level {action.target_level}",
        _ => action.action_type
    };

    private static string CostText(AiResourceAmounts cost)
    {
        List<string> parts = new();
        if (cost.wood > 0) parts.Add($"{cost.wood} wood");
        if (cost.stone > 0) parts.Add($"{cost.stone} stone");
        if (cost.gold > 0) parts.Add($"{cost.gold} gold");
        if (cost.food > 0) parts.Add($"{cost.food} food");
        return parts.Count > 0 ? string.Join(", ", parts) : "free";
    }

    // ---------- small UI builders ----------
    private RectTransform AddBlock(Color background, string text, Color color, TextAnchor alignment = TextAnchor.UpperLeft)
    {
        GameObject block = new GameObject("Message", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
        block.transform.SetParent(content, false);
        block.GetComponent<Image>().color = background;
        VerticalLayoutGroup layout = block.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(10, 10, 8, 8); layout.spacing = 4;
        layout.childControlHeight = true; layout.childControlWidth = true;
        layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
        AddText(block.transform, text, 15, color).alignment = alignment;
        StartCoroutine(ScrollToBottom());
        return block.GetComponent<RectTransform>();
    }

    private Text AddText(Transform parent, string value, int size, Color color)
    {
        Text text = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        text.transform.SetParent(parent, false);
        text.font = font; text.fontSize = size; text.color = color; text.text = value;
        text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Overflow;
        text.supportRichText = false; text.raycastTarget = false;
        return text;
    }

    private Button AddButton(Transform parent, string label, Color color, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        Button button = go.GetComponent<Button>();
        button.onClick.AddListener(onClick);
        Text text = AddText(go.transform, label, 14, Ink);
        text.alignment = TextAnchor.MiddleCenter;
        RectTransform rect = text.rectTransform;
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
        return button;
    }

    private IEnumerator ScrollToBottom()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 0f;
    }

    private void OnDestroy()
    {
        if (bridge != null)
        {
            bridge.AnswerReceived -= OnAnswer;
            bridge.PlanResultReceived -= OnPlanResult;
        }
    }
}
