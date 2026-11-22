using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Build menu shown at the bottom of the screen while one of your Builders is selected.
// One card per BuildingCatalog entry: hotkey, name, role, price (red when you cannot afford it).
// Clicking a card (or pressing its number) starts placement in RTSBuildingController.
public sealed class BuildMenuPanel : MonoBehaviour
{
    private const float CardWidth = 250f, CardHeight = 150f, Gap = 12f;

    private GameObject root;
    private Text hint;
    private readonly List<Card> cards = new();
    private float nextRefresh;

    private sealed class Card
    {
        public Image Background;
        public Text Cost;
        public Color Accent;
        public ResourceCost Price;
    }

    public void Initialize(RectTransform canvas)
    {
        BuildingCatalog catalog = BuildingCatalog.Instance;
        if (catalog == null || catalog.Options.Count == 0) { Debug.LogWarning("BuildingCatalog not found in Resources; build menu disabled."); return; }
        int count = catalog.Options.Count;
        float width = count * CardWidth + (count - 1) * Gap + 32f;
        root = UiFactory.Panel(canvas, "Build menu", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 132f),
            new Vector2(width, CardHeight + 86f));
        UiFactory.Label(root.transform, "BUILD", new Vector2(16, -10), new Vector2(120, 26), 18, UiFactory.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
        hint = UiFactory.Label(root.transform, "", new Vector2(100, -10), new Vector2(width - 116, 26), 16, UiFactory.Muted);
        for (int i = 0; i < count; i++)
        {
            BuildingCatalog.Option option = catalog.Options[i];
            int index = i;
            GameObject card = UiFactory.Panel(root.transform, option.displayName, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(16 + i * (CardWidth + Gap), -44), new Vector2(CardWidth, CardHeight), UiFactory.ButtonColor);
            Button button = card.AddComponent<Button>();
            button.targetGraphic = card.GetComponent<Image>();
            button.onClick.AddListener(() => RTSBuildingController.Instance?.BeginPlacement(index));
            Image stripe = new GameObject("Accent", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            UiFactory.Rect(stripe.gameObject, card.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0), new Vector2(CardWidth, 5));
            stripe.color = option.accent; stripe.raycastTarget = false;
            UiFactory.Label(card.transform, $"[{i + 1}]  {option.displayName.ToUpperInvariant()}", new Vector2(12, -12), new Vector2(CardWidth - 24, 26),
                19, UiFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Label(card.transform, option.role, new Vector2(12, -40), new Vector2(CardWidth - 24, 62), 14, UiFactory.Muted, TextAnchor.UpperLeft);
            Building settings = option.Settings;
            int population = settings != null && settings.grantsPopulationCapacity ? settings.populationCapacityBonus : 0;
            Text cost = UiFactory.Label(card.transform, "", new Vector2(12, -104), new Vector2(CardWidth - 24, 22), 15, UiFactory.Ink);
            UiFactory.Label(card.transform, population > 0 ? $"+{population} population" : "", new Vector2(12, -124), new Vector2(CardWidth - 24, 20), 14, UiFactory.Good);
            cards.Add(new Card { Background = card.GetComponent<Image>(), Cost = cost, Accent = option.accent, Price = option.Cost });
        }
        root.SetActive(false);
    }

    private void Update()
    {
        if (root == null) return;
        bool show = RTSBuildingController.GetSelectedBuilder() != null && RTSBuildingController.Instance != null &&
                    NetworkPlayerEconomy.Local != null;
        if (root.activeSelf != show) root.SetActive(show);
        if (!show || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.15f;

        RTSBuildingController controller = RTSBuildingController.Instance;
        NetworkPlayerEconomy economy = NetworkPlayerEconomy.Local;
        int placing = controller.PlacingOption;
        for (int i = 0; i < cards.Count; i++)
        {
            Card card = cards[i];
            ResourceCost p = card.Price;
            bool affordable = economy.Wood >= p.Wood && economy.Stone >= p.Stone && economy.Gold >= p.Gold && economy.Food >= p.Food;
            card.Cost.text = UiFactory.CostText(p);
            card.Cost.color = affordable ? UiFactory.Ink : UiFactory.Bad;
            card.Background.color = i == placing ? Color.Lerp(UiFactory.ButtonColor, card.Accent, 0.45f) : UiFactory.ButtonColor;
        }
        if (placing >= 0)
        {
            string name = BuildingCatalog.Instance.Get(placing)?.displayName ?? "building";
            hint.text = controller.PreviewValid
                ? $"Placing {name}: left-click to build · right-click / ESC to cancel"
                : $"{controller.InvalidReason}  (right-click / ESC to cancel)";
            hint.color = controller.PreviewValid ? UiFactory.Good : UiFactory.Bad;
        }
        else
        {
            hint.text = "Pick a building or press its number (B = House). Every building adds +5 population.";
            hint.color = UiFactory.Muted;
        }
    }
}
