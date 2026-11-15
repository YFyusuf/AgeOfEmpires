
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ProductionUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject productionPanel;
    [SerializeField] private RectTransform buttonContainer;
    [SerializeField] private Button unitButtonPrefab;

    [Header("Button Layout")]
    [SerializeField] private float buttonWidth = 250f;
    [SerializeField] private float buttonHeight = 50f;
    [SerializeField] private float buttonSpacing = 10f;

    private UnitProduction selectedProduction;
    private readonly List<Button> spawnedButtons = new();

    private void Awake()
    {
        if (productionPanel != null)
            productionPanel.SetActive(false);
    }

    private void Update()
    {
        BuildingSelection selectedBuilding =
            BuildingSelection.SelectedBuilding;

        UnitProduction production = selectedBuilding != null
            ? selectedBuilding.GetComponent<UnitProduction>()
            : null;

        if (production == selectedProduction)
            return;

        selectedProduction = production;
        RefreshPanel();
    }

    private void RefreshPanel()
    {
        ClearButtons();

        if (productionPanel == null ||
            buttonContainer == null ||
            unitButtonPrefab == null)
        {
            Debug.LogError("ProductionUI references are missing!");
            return;
        }

        if (selectedProduction == null)
        {
            productionPanel.SetActive(false);
            return;
        }

        productionPanel.SetActive(true);

        var units = selectedProduction.AvailableUnits;

        float totalHeight =
            units.Count * buttonHeight +
            Mathf.Max(0, units.Count - 1) * buttonSpacing;

        for (int i = 0; i < units.Count; i++)
        {
            UnitData unit = units[i];

            if (unit == null)
                continue;

            Button button = Instantiate(
                unitButtonPrefab,
                buttonContainer,
                false
            );

            spawnedButtons.Add(button);

            RectTransform rect =
                button.GetComponent<RectTransform>();

            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            rect.sizeDelta = new Vector2(buttonWidth, buttonHeight);

            float y =
                totalHeight / 2f -
                buttonHeight / 2f -
                i * (buttonHeight + buttonSpacing);

            rect.anchoredPosition = new Vector2(0f, y);

            TMP_Text label =
                button.GetComponentInChildren<TMP_Text>();

            if (label != null)
            {
                label.text =
                    $"{unit.DisplayName} ({unit.costAmount} {unit.costType})";

                label.alignment = TextAlignmentOptions.Center;
                label.enableAutoSizing = true;
                label.fontSizeMin = 14;
                label.fontSizeMax = 22;
            }

            UnitData selectedUnit = unit;
            UnitProduction targetProduction = selectedProduction;

            button.onClick.RemoveAllListeners();

            button.onClick.AddListener(() =>
            {
                SpawnLocationSelectionController controller =
                    SpawnLocationSelectionController.Instance;

                if (controller == null)
                {
                    Debug.LogError(
                        "SpawnLocationSelectionController is missing!"
                    );
                    return;
                }

                controller.BeginSelection(
                    targetProduction,
                    selectedUnit
                );
            });
        }
    }

    private void ClearButtons()
    {
        foreach (Button button in spawnedButtons)
        {
            if (button != null)
                Destroy(button.gameObject);
        }

        spawnedButtons.Clear();
    }
}
