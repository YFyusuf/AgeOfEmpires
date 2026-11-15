
using UnityEngine;
using UnityEngine.AI;

public class SpawnPositionProvider : MonoBehaviour
{
    [Header("Spawn Settings")]
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private float spawnRadius = 4f;
    [SerializeField] private float minimumDistance = 1.5f;
    [SerializeField] private int maxAttempts = 30;

    [Header("Collision Settings")]
    [SerializeField] private LayerMask obstacleLayers;

    public bool TryGetSpawnPosition(out Vector3 position)
    {
        Vector3 center = spawnPoint != null
            ? spawnPoint.position
            : transform.position;

        for (int i = 0; i < maxAttempts; i++)
        {
            Vector2 offset = Random.insideUnitCircle * spawnRadius;

            Vector3 candidate = center +
                new Vector3(offset.x, 0f, offset.y);

            if (!NavMesh.SamplePosition(
                candidate,
                out NavMeshHit navHit,
                1.5f,
                NavMesh.AllAreas))
                continue;

            Vector3 checkPosition =
                navHit.position + Vector3.up * 0.75f;

            bool isBlocked = Physics.CheckSphere(
                checkPosition,
                minimumDistance * 0.5f,
                obstacleLayers,
                QueryTriggerInteraction.Ignore
            );

            if (isBlocked)
                continue;

            position = navHit.position;
            return true;
        }

        position = Vector3.zero;
        return false;
    }
}
