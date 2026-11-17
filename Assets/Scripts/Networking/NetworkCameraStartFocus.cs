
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

        Vector3 ownBase = runner.IsServer ? player1BaseSpawn.position : player2BaseSpawn.position;
        Vector3 enemyBase = runner.IsServer ? player2BaseSpawn.position : player1BaseSpawn.position;
        cameraController.FocusBase(ownBase, enemyBase);
        cameraPositioned = true;
    }
}
