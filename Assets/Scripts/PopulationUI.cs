using UnityEngine;
using TMPro;

public class PopulationUI : MonoBehaviour
{
    public TextMeshProUGUI populationText;

    void Update()
    {
        if (ResourceManager.Instance == null || populationText == null)
            return;

        populationText.text =
            $"Nüfus: {ResourceManager.Instance.population}/" +
            $"{ResourceManager.Instance.populationCapacity}";
    }
}