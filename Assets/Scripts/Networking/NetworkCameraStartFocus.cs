
using Fusion;
using UnityEngine;

public sealed class NetworkCameraStartFocus : MonoBehaviour
{
    [Header("Spawn Points")]
    [SerializeField] private Transform player1BaseSpawn;
    [SerializeField] private Transform player2BaseSpawn;

    [Header("Camera")]
    [SerializeField] private RTSCameraController cameraController;

    private NetworkRunner runner;
    private bool cameraPositioned;

    private void Update()
    {
        if (cameraPositioned)
            return;

        if (runner == null)
            runner = GetComponent<NetworkRunner>();

        if (runner == null || !runner.IsRunning)
            return;

        if (player1BaseSpawn == null || player2BaseSpawn == null)
        {
            Debug.LogError("Base spawn references are missing.");
            return;
        }

        if (cameraController == null)
            cameraController =
                FindFirstObjectByType<RTSCameraController>();

        if (cameraController == null)
            return;

        // Host keeps its original camera position.
        if (runner.IsServer)
        {
            cameraPositioned = true;
            return;
        }

        // Client camera moves from Player 1 base to Player 2 base.
        Vector3 offset =
            player2BaseSpawn.position - player1BaseSpawn.position;

        offset.y = 0f;

        cameraController.transform.position += offset;

        cameraPositioned = true;

        Debug.Log("Client camera positioned at Player 2 base.");
    }
}
