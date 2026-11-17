
using UnityEngine;

public sealed class BaseExpansionController : MonoBehaviour
{
    [Header("Boundaries")]
    [SerializeField] private BaseBoundary outerBoundary;
    [SerializeField] private StrongholdDefenseZone innerBoundary;

    [Header("Level 1 Dimensions")]
    [SerializeField, Min(1f)] private float outerSize = 50f;
    [SerializeField, Min(1f)] private float innerSize = 20f;

    [Header("Expansion Settings")]
    [SerializeField, Min(1f)] private float expansionMultiplier = 1.5f;

    private int currentLevel = 1;

    public int CurrentLevel => currentLevel;
    public BaseBoundary OuterBoundary => outerBoundary;
    public StrongholdDefenseZone InnerBoundary => innerBoundary;
    public bool IsConfigured => outerBoundary != null && innerBoundary != null;
    public event System.Action BoundariesChanged;

    public void ExpandToLevel(int level)
    {
        if (level < 1 || level > 3)
        {
            Debug.LogWarning(
                "BaseExpansionController: Invalid level.",
                this
            );
            return;
        }

        if (outerBoundary == null || innerBoundary == null)
        {
            Debug.LogError(
                "BaseExpansionController: Boundary references missing!",
                this
            );
            return;
        }

        float multiplier = Mathf.Pow(
            expansionMultiplier,
            level - 1
        );

        outerBoundary.SetDimensions(
            outerSize * multiplier,
            outerSize * multiplier
        );

        innerBoundary.SetDimensions(
            innerSize * multiplier,
            innerSize * multiplier
        );

        currentLevel = level;
        BoundariesChanged?.Invoke();

        Debug.Log(
            $"Base expanded to level {currentLevel}.",
            this
        );
    }

    [ContextMenu("Test Expansion Level 2")]
    private void TestExpansionLevel2()
    {
        ExpandToLevel(2);
    }

    [ContextMenu("Reset Expansion To Level 1")]
    private void ResetExpansionToLevel1()
    {
        ExpandToLevel(1);
    }


}
