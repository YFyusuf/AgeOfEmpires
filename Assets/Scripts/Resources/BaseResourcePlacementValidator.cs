
using UnityEngine;

public class BaseResourcePlacementValidator :
    MonoBehaviour, IResourcePlacementValidator
{
    [Header("Dependencies")]
    [SerializeField]
    private BaseBoundary baseBoundary;

    [Header("Resource Protection")]
    [SerializeField, Min(0f)]
    private float clearance = 8f;

    public bool CanPlace(Vector3 position)
    {
        if (baseBoundary == null)
        {
            Debug.LogError(
                "BaseResourcePlacementValidator: BaseBoundary missing!",
                this
            );

            return false;
        }

        return !baseBoundary.Contains(position, clearance);
    }
}
