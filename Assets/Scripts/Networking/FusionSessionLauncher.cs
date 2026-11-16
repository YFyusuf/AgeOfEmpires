
using System;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
public sealed class FusionSessionLauncher : MonoBehaviour
{
    private const string SessionName = "AgeOfEmpiresTest";

    private NetworkRunner runner;
    private bool isConnecting;
    private string connectionStatus = "Not connected";

    private void OnGUI()
    {
        GUI.Box(
            new Rect(15, 85, 210, 145),
            "Photon Multiplayer"
        );

        GUI.Label(
            new Rect(25, 110, 190, 25),
            connectionStatus
        );

        GUI.enabled = !isConnecting && runner == null;

        if (GUI.Button(new Rect(25, 140, 90, 35), "Host"))
            StartSession(GameMode.Host);

        if (GUI.Button(new Rect(125, 140, 90, 35), "Join"))
            StartSession(GameMode.Client);

        GUI.enabled = true;
    }

    private async void StartSession(GameMode mode)
    {
        if (isConnecting || runner != null)
            return;

        isConnecting = true;
        connectionStatus = "Connecting...";

        runner = gameObject.AddComponent<NetworkRunner>();

        try
        {
            StartGameResult result = await runner.StartGame(
                new StartGameArgs
                {
                    GameMode = mode,
                    SessionName = SessionName,
                    PlayerCount = 2,
                    EnableClientSessionCreation = false
                }
            );

            if (result.Ok)
            {
                connectionStatus =
                    mode == GameMode.Host
                        ? "Host connected"
                        : "Client connected";

                Debug.Log(
                    $"Photon connected! Mode: {mode}, " +
                    $"Room: {SessionName}"
                );
            }
            else
            {
                connectionStatus = "Connection failed";

                Debug.LogError(
                    $"Photon connection failed: {result.ShutdownReason}"
                );

                await runner.Shutdown();
                Destroy(runner);
                runner = null;
            }
        }
        catch (Exception exception)
        {
            connectionStatus = "Connection error";

            Debug.LogException(exception);

            if (runner != null)
            {
                Destroy(runner);
                runner = null;
            }
        }
        finally
        {
            isConnecting = false;
        }
    }

    private void Update()
    {
        if (Keyboard.current == null ||
            isConnecting ||
            runner != null)
            return;

        if (Keyboard.current.f9Key.wasPressedThisFrame)
            StartSession(GameMode.Host);

        if (Keyboard.current.f10Key.wasPressedThisFrame)
            StartSession(GameMode.Client);
    }

    [ContextMenu("Test Photon Host")]
    private void TestHost()
    {
        StartSession(GameMode.Host);
    }
}
