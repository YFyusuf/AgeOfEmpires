
using UnityEngine;

public class HealthBarBillboard : MonoBehaviour
{
    [SerializeField] private Camera targetCamera;

    private void Awake()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;
    }

    private void LateUpdate()
    {
        if (targetCamera == null)
            return;

        // Match the camera's orientation.
        transform.rotation = targetCamera.transform.rotation;
    }
}
