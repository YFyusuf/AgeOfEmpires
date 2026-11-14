
using UnityEngine;
using UnityEngine.InputSystem;

public class RTSCameraController : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 500f;
    public float dragSpeed = 0.05f;

    [Header("Zoom")]
    public float zoomSpeed = 15f;
    public float minHeight = 8f;
    public float maxHeight = 60f;

    [Header("Map Bounds")]
    public float mapSize = 200f;

    void Update()
    {
        if (Keyboard.current == null || Mouse.current == null)
            return;

        // WASD Movement
        Vector3 forward = transform.forward;
        Vector3 right = transform.right;

        forward.y = 0f;
        right.y = 0f;

        forward.Normalize();
        right.Normalize();

        Vector3 movement = Vector3.zero;

        if (Keyboard.current.wKey.isPressed)
            movement += forward;

        if (Keyboard.current.sKey.isPressed)
            movement -= forward;

        if (Keyboard.current.dKey.isPressed)
            movement += right;

        if (Keyboard.current.aKey.isPressed)
            movement -= right;

        transform.position +=
            movement.normalized * moveSpeed * Time.deltaTime;

        // Check Shift
        bool shiftPressed =
            Keyboard.current.leftShiftKey.isPressed ||
            Keyboard.current.rightShiftKey.isPressed;

        // Left Mouse Drag
        // Shift basiliyken kamera suruklenmez.
        if (Mouse.current.leftButton.isPressed && !shiftPressed)
        {
            Vector2 mouseDelta =
                Mouse.current.delta.ReadValue();

            Vector3 dragMovement =
                (-transform.right * mouseDelta.x
                -transform.up * mouseDelta.y) * dragSpeed;

            transform.position += dragMovement;
        }

        // Mouse Zoom Towards Cursor
        // Only inside Game view
        Camera cam = Camera.main;

        Vector2 mousePosition =
            Mouse.current.position.ReadValue();

        if (cam != null && cam.pixelRect.Contains(mousePosition))
        {
            float scroll =
                Mouse.current.scroll.ReadValue().y;

            if (Mathf.Abs(scroll) > 0.01f)
            {
                Ray ray =
                    cam.ScreenPointToRay(mousePosition);

                Plane groundPlane =
                    new Plane(Vector3.up, Vector3.zero);

                if (groundPlane.Raycast(ray, out float distance))
                {
                    Vector3 targetPoint =
                        ray.GetPoint(distance);

                    float oldHeight =
                        transform.position.y;

                    float zoomAmount =
                        scroll * zoomSpeed * Time.deltaTime;

                    float newHeight = Mathf.Clamp(
                        oldHeight - zoomAmount,
                        minHeight,
                        maxHeight
                    );

                    float actualZoom =
                        oldHeight - newHeight;

                    Vector3 zoomDirection =
                        targetPoint - transform.position;

                    transform.position +=
                        zoomDirection * (actualZoom / oldHeight);
                }
            }
        }

        // Map Boundaries
        Vector3 pos = transform.position;

        pos.y = Mathf.Clamp(
            pos.y, minHeight, maxHeight);

        pos.x = Mathf.Clamp(
            pos.x, 0f, mapSize);

        pos.z = Mathf.Clamp(
            pos.z, 0f, mapSize);

        transform.position = pos;
    }
}
