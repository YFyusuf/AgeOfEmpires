
using UnityEngine;

public class BaseBoundary : MonoBehaviour
{
    [Header("Base Area")]
    [SerializeField, Min(1f)]
    private float halfWidth = 25f;

    [SerializeField, Min(1f)]
    private float halfLength = 25f;

    public Vector2 HalfExtents => new Vector2(halfWidth, halfLength);
    public Vector3 Center => transform.position;

    public bool Contains(Vector3 position)
    {
        Vector3 center = transform.position;

        return Mathf.Abs(position.x - center.x) <= halfWidth
            && Mathf.Abs(position.z - center.z) <= halfLength;
    }

    public bool Contains(Vector3 position, float margin)
    {
        Vector3 center = transform.position;

        float width = halfWidth + Mathf.Max(0f, margin);
        float length = halfLength + Mathf.Max(0f, margin);

        return Mathf.Abs(position.x - center.x) <= width
            && Mathf.Abs(position.z - center.z) <= length;
    }

    public void SetDimensions(float width, float length)
    {
        if (width <= 0f || length <= 0f)
        {
            Debug.LogWarning(
                "BaseBoundary: Dimensions must be positive.",
                this
            );
            return;
        }

        halfWidth = width / 2f;
        halfLength = length / 2f;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;

        Gizmos.DrawWireCube(
            transform.position,
            new Vector3(halfWidth * 2f, 0.2f, halfLength * 2f)
        );
    }
}
