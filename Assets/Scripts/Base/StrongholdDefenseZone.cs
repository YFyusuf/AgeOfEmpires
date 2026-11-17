
using UnityEngine;

public sealed class StrongholdDefenseZone : MonoBehaviour
{
    [Header("Defense Zone Dimensions")]
    [SerializeField, Min(1f)]
    private float halfWidth = 10f;

    [SerializeField, Min(1f)]
    private float halfLength = 10f;

    public Vector2 HalfExtents => new Vector2(halfWidth, halfLength);
    public Vector3 Center => transform.position;

    public bool Contains(Vector3 position)
    {
        Vector3 center = transform.position;

        return Mathf.Abs(position.x - center.x) <= halfWidth
            && Mathf.Abs(position.z - center.z) <= halfLength;
    }

    public void SetDimensions(float width, float length)
    {
        if (width <= 0f || length <= 0f)
        {
            Debug.LogWarning(
                "StrongholdDefenseZone: Dimensions must be positive.",
                this
            );
            return;
        }

        halfWidth = width / 2f;
        halfLength = length / 2f;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;

        Vector3 center = transform.position;
        Vector3 size = new Vector3(
            halfWidth * 2f,
            0.2f,
            halfLength * 2f
        );

        Gizmos.DrawCube(center, size);
    }
    [ContextMenu("Test Defense Zone")]
    private void TestDefenseZone()
    {
        Vector3 center = transform.position;

        Debug.Log($"Center inside: {Contains(center)}");
        Debug.Log($"5 units away: {Contains(center + Vector3.right * 5f)}");
        Debug.Log($"15 units away: {Contains(center + Vector3.right * 15f)}");
    }
}
