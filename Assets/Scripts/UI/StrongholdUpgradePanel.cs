using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class StrongholdUpgradePanel : MonoBehaviour
{
    [SerializeField] private BuildingSelection strongholdSelection;
    [SerializeField] private StrongholdLevelController levelController;
    [SerializeField] private ResourceManager resourceManager;
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text resourcesText;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Button upgradeButton;
    private NetworkPlayerEconomy economy;
    private NetworkStrongholdUpgrade network;
    private void Awake() { if (upgradeButton != null) upgradeButton.onClick.AddListener(OnUpgradeClicked); }
    private void OnEnable()
    {
        BuildingSelection.OnSelectionChanged += HandleSelectionChanged;
        NetworkPlayerEconomy.AvailabilityChanged += BindEconomy;
        if (resourceManager != null) resourceManager.OnResourcesChanged += Refresh;
    }
    private void Start() => HandleSelectionChanged(BuildingSelection.SelectedBuilding);
    private void OnDisable()
    {
        BuildingSelection.OnSelectionChanged -= HandleSelectionChanged;
        NetworkPlayerEconomy.AvailabilityChanged -= BindEconomy;
        if (resourceManager != null) resourceManager.OnResourcesChanged -= Refresh;
        Unbind();
    }
    private void OnDestroy() { if (upgradeButton != null) upgradeButton.onClick.RemoveListener(OnUpgradeClicked); }
    private void Unbind()
    {
        if (levelController != null) levelController.OnLevelChanged -= HandleLevelChanged;
        if (network != null) network.RequestChanged -= Refresh;
        if (economy != null) economy.ResourcesChanged -= Refresh;
        economy = null; network = null;
    }
    private void HandleSelectionChanged(BuildingSelection selected)
    {
        Unbind();
        strongholdSelection = selected;
        levelController = selected != null ? selected.GetComponentInParent<StrongholdLevelController>() : null;
        bool visible = selected != null && selected.CanLocalPlayerControl && levelController != null;
        if (panelRoot != null) panelRoot.SetActive(visible);
        if (!visible) return;
        levelController.OnLevelChanged += HandleLevelChanged;
        network = levelController.GetComponent<NetworkStrongholdUpgrade>();
        if (network != null) network.RequestChanged += Refresh;
        BindEconomy();
    }
    private void BindEconomy()
    {
        if (economy != null) economy.ResourcesChanged -= Refresh;
        economy = network != null && network.Object != null && network.Object.IsValid ?
            NetworkPlayerEconomy.Find(network.Runner, network.Object.InputAuthority) : null;
        if (economy != null) economy.ResourcesChanged += Refresh;
        Refresh();
    }
    private void HandleLevelChanged(int level) => Refresh();
    private void Refresh()
    {
        if (levelController == null) return;
        if (levelText != null) levelText.text = $"Stronghold · Level {levelController.CurrentLevel}";
        if (!levelController.TryGetNextUpgradeCost(out ResourceCost cost))
        {
            if (resourcesText != null) resourcesText.text = "Maximum level reached";
            if (statusText != null) statusText.text = "Fully upgraded";
            if (upgradeButton != null) upgradeButton.interactable = false;
            return;
        }
        bool online = network != null && network.Object != null && network.Object.IsValid;
        int wood = online ? economy?.Wood ?? 0 : resourceManager != null ? resourceManager.wood : 0;
        int stone = online ? economy?.Stone ?? 0 : resourceManager != null ? resourceManager.stone : 0;
        int gold = online ? economy?.Gold ?? 0 : resourceManager != null ? resourceManager.gold : 0;
        int food = online ? economy?.Food ?? 0 : resourceManager != null ? resourceManager.food : 0;
        if (resourcesText != null) resourcesText.text = $"Next: Level {levelController.CurrentLevel + 1}\nWood {wood}/{cost.Wood} · Stone {stone}/{cost.Stone}\nGold {gold}/{cost.Gold} · Food {food}/{cost.Food}";
        bool ready = levelController.CanUpgrade();
        if (statusText != null) statusText.text = online && network.RequestPending ? "Waiting for Host…" : ready ? "Ready to upgrade" : "Insufficient resources or upgrade unavailable";
        if (upgradeButton != null) upgradeButton.interactable = ready;
    }
    private void OnUpgradeClicked() { levelController?.TryUpgrade(); Refresh(); }
}
