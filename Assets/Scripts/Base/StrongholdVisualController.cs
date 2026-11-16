
using UnityEngine;

public sealed class StrongholdVisualController : MonoBehaviour
{
    [Header("Existing Level 1 Building")]
    [SerializeField]
    private GameObject level1Building;

    [Header("Additional Buildings")]
    [SerializeField]
    private GameObject level2Additions;

    [SerializeField]
    private GameObject level3Additions;

    public bool CanActivateLevel(int level)
    {
        if (level < 1 || level > 3 || level1Building == null)
            return false;

        if (level >= 2 && level2Additions == null)
            return false;

        if (level >= 3 && level3Additions == null)
            return false;

        return true;
    }

    public bool ActivateUpToLevel(int level)
    {
        if (!CanActivateLevel(level))
        {
            Debug.LogError(
                $"StrongholdVisualController: " +
                $"Level {level} configuration is invalid.",
                this
            );

            return false;
        }

        // Level 1 binasi her zaman korunur.
        level1Building.SetActive(true);

        // Level 2'de yeni yapilar eklenir.
        if (level >= 2)
            level2Additions.SetActive(true);

        // Level 3'te onceki yapilar korunur.
        if (level >= 3)
            level3Additions.SetActive(true);

        return true;
    }
}
