using UnityEngine;
using Fusion;
using TMPro;

public class PopulationUI : MonoBehaviour
{
    public TextMeshProUGUI populationText;

    void Update()
    {
        NetworkRunner runner = FindFirstObjectByType<NetworkRunner>();
        if (populationText != null) populationText.enabled = runner == null || !runner.IsRunning;
        if (runner != null && runner.IsRunning) return;
        if (ResourceManager.Instance == null || populationText == null)
            return;

        populationText.text =
            $"Population: {ResourceManager.Instance.population}/" +
            $"{ResourceManager.Instance.populationCapacity}";
    }
}