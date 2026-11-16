
using Fusion;
using UnityEngine;
using UnityEngine.AI;

public sealed class NetworkWorkerSpawnTest : MonoBehaviour
{
    [Header("Dependencies")]
    [SerializeField] private NetworkObject workerPrefab;
    [SerializeField] private Transform spawnReference;

    private bool hasSpawned;
    private bool hasClientSpawned;

    [ContextMenu("Spawn Network Worker")]
    private void SpawnWorker()
    {
        NetworkRunner runner = GetReadyHost();

        if (runner == null || hasSpawned)
            return;

        if (!TryGetSpawnPosition(3f, out Vector3 position))
            return;

        NetworkObject worker = runner.Spawn(
            workerPrefab,
            position,
            spawnReference.rotation,
            runner.LocalPlayer
        );

        if (worker == null)
        {
            Debug.LogError("Host Worker spawn failed.");
            return;
        }

        hasSpawned = true;
        Debug.Log("Host Worker spawned successfully!");
    }

    [ContextMenu("Spawn Client Worker")]
    private void SpawnClientWorker()
    {
        NetworkRunner runner = GetReadyHost();

        if (runner == null || hasClientSpawned)
            return;

        PlayerRef clientPlayer = PlayerRef.None;

        foreach (PlayerRef player in runner.ActivePlayers)
        {
            if (player != runner.LocalPlayer)
            {
                clientPlayer = player;
                break;
            }
        }

        if (clientPlayer == PlayerRef.None)
        {
            Debug.LogWarning(
                "No Client connected. Connect Player 2 first."
            );
            return;
        }

        if (!TryGetSpawnPosition(6f, out Vector3 position))
            return;

        NetworkObject worker = runner.Spawn(
            workerPrefab,
            position,
            spawnReference.rotation,
            clientPlayer
        );

        if (worker == null)
        {
            Debug.LogError("Client Worker spawn failed.");
            return;
        }

        hasClientSpawned = true;

        Debug.Log(
            $"Client Worker spawned successfully! " +
            $"Input Authority: {clientPlayer}"
        );
    }

    private NetworkRunner GetReadyHost()
    {
        if (!Application.isPlaying)
            return null;

        NetworkRunner runner = GetComponent<NetworkRunner>();

        if (runner == null ||
            !runner.IsRunning ||
            !runner.IsServer)
        {
            Debug.LogWarning(
                "A running Photon Host is required."
            );
            return null;
        }

        if (workerPrefab == null || spawnReference == null)
        {
            Debug.LogError(
                "Worker Prefab or Spawn Reference missing."
            );
            return null;
        }

        return runner;
    }

    private bool TryGetSpawnPosition(
        float offset,
        out Vector3 position)
    {
        Vector3 candidate =
            spawnReference.position + Vector3.right * offset;

        if (NavMesh.SamplePosition(
            candidate,
            out NavMeshHit hit,
            3f,
            NavMesh.AllAreas))
        {
            position = hit.position;
            return true;
        }

        Debug.LogWarning(
            "No valid NavMesh spawn position found."
        );

        position = default;
        return false;
    }
}
