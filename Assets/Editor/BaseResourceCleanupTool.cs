
using UnityEditor;
using UnityEngine;

public static class BaseResourceCleanupTool
{
    [MenuItem("Tools/RTS/Clear Resources From Base Areas")]
    private static void ClearResources()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning(
                "Resource cleanup must run outside Play Mode."
            );
            return;
        }

        BaseResourcePlacementValidator validator =
            Object.FindFirstObjectByType<
                BaseResourcePlacementValidator>();

        if (validator == null)
        {
            Debug.LogError(
                "BaseResourcePlacementValidator not found."
            );
            return;
        }

        bool confirmed = EditorUtility.DisplayDialog(
            "Base Resource Cleanup",
            "Remove existing trees and rocks inside " +
            "protected base areas? This operation supports Undo.",
            "Remove",
            "Cancel"
        );

        if (!confirmed)
            return;

        ResourceNode[] resources =
            Object.FindObjectsByType<ResourceNode>(
                FindObjectsSortMode.None
            );

        int removedCount = 0;

        foreach (ResourceNode resource in resources)
        {
            if (resource == null)
                continue;

            if (validator.CanPlace(resource.transform.position))
                continue;

            Undo.DestroyObjectImmediate(resource.gameObject);
            removedCount++;
        }

        Debug.Log(
            $"Base cleanup completed. Removed {removedCount} resources."
        );
    }
}
