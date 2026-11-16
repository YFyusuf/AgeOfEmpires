
using UnityEngine;
using System.Collections.Generic;

public class BaseResourcePlacementValidator :
    MonoBehaviour, IResourcePlacementValidator
{
    [Header("Existing Player Base")]
    [SerializeField]
    private BaseBoundary baseBoundary;

    [Header("Additional Base Boundaries")]
    [SerializeField]
    private List<BaseBoundary> additionalBaseBoundaries =
        new List<BaseBoundary>();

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

        // Protect the existing player base.
        if (baseBoundary.Contains(position, clearance))
            return false;

        // Protect all additional player bases.
        foreach (BaseBoundary boundary in additionalBaseBoundaries)
        {
            if (boundary == null)
                continue;

            if (boundary.Contains(position, clearance))
                return false;
        }

        return true;
    }
}
