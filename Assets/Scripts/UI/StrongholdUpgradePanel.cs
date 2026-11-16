
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class StrongholdUpgradePanel : MonoBehaviour
{
    [Header("Dependencies")]
    [SerializeField] private BuildingSelection strongholdSelection;
    [SerializeField] private StrongholdLevelController levelController;
    [SerializeField] private ResourceManager resourceManager;

    [Header("UI References")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text resourcesText;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Button upgradeButton;

    private void Awake()
    {
        if (upgradeButton != null)
            upgradeButton.onClick.AddListener(OnUpgradeClicked);
    }

    private void OnEnable()
    {
        BuildingSelection.OnSelectionChanged += HandleSelectionChanged;

        if (resourceManager != null)
            resourceManager.OnResourcesChanged += Refresh;

        if (levelController != null)
            levelController.OnLevelChanged += HandleLevelChanged;
    }

    private void Start()
    {
        HandleSelectionChanged(BuildingSelection.SelectedBuilding);
    }

    private void OnDisable()
    {
        BuildingSelection.OnSelectionChanged -= HandleSelectionChanged;

        if (resourceManager != null)
            resourceManager.OnResourcesChanged -= Refresh;

        if (levelController != null)
            levelController.OnLevelChanged -= HandleLevelChanged;
    }

    private void OnDestroy()
    {
        if (upgradeButton != null)
            upgradeButton.onClick.RemoveListener(OnUpgradeClicked);
    }

    private void HandleSelectionChanged(BuildingSelection selected)
    {
        bool isStrongholdSelected =
            strongholdSelection != null &&
            selected == strongholdSelection;

        if (panelRoot != null)
            panelRoot.SetActive(isStrongholdSelected);

        if (isStrongholdSelected)
            Refresh();
    }

    private void HandleLevelChanged(int newLevel)
    {
        Refresh();
    }

    private void Refresh()
    {
        if (levelController == null || resourceManager == null)
            return;

        if (levelText != null)
        {
            levelText.text =
                $"Stronghold - Level {levelController.CurrentLevel}";
        }

        if (!levelController.TryGetNextUpgradeCost(
                out ResourceCost cost))
        {
            if (resourcesText != null)
                resourcesText.text = "Maximum level reached";

            if (statusText != null)
                statusText.text = "Fully upgraded";

            if (upgradeButton != null)
                upgradeButton.interactable = false;

            return;
        }

        if (resourcesText != null)
        {
            resourcesText.text =
                $"Wood: {resourceManager.wood} / {cost.Wood}\n" +
                $"Stone: {resourceManager.stone} / {cost.Stone}\n" +
                $"Gold: {resourceManager.gold} / {cost.Gold}\n" +
                $"Food: {resourceManager.food} / {cost.Food}";
        }

        bool canUpgrade = levelController.CanUpgrade();

        if (statusText != null)
        {
            statusText.text = canUpgrade
                ? "Ready to upgrade"
                : "Insufficient resources or upgrade unavailable";
        }

        if (upgradeButton != null)
            upgradeButton.interactable = canUpgrade;
    }

    private void OnUpgradeClicked()
    {
        if (levelController == null)
            return;

        levelController.TryUpgrade();
        Refresh();
    }
}
