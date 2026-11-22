using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fusion;
using UnityEngine;

// Main-menu only: a lightweight runner that joins the Photon Client/Server lobby to list open rooms.
// It never starts a game; it is shut down before the world scene loads (the world uses its own runner).
public sealed class LobbyBrowser : MonoBehaviour
{
    private NetworkRunner runner;
    private bool joining;
    private readonly List<SessionInfo> sessions = new();

    public IReadOnlyList<SessionInfo> Sessions => sessions;
    public bool IsConnected { get; private set; }
    public string Status { get; private set; } = "";
    public event Action Changed;

    // Finds an open room by name (case-insensitive) and returns its exact Photon session name.
    public bool TryFindOpenRoom(string name, out string exactName)
    {
        foreach (SessionInfo session in sessions)
            if (string.Equals(session.Name, name, StringComparison.OrdinalIgnoreCase)) { exactName = session.Name; return true; }
        exactName = null;
        return false;
    }

    public async void StartBrowsing()
    {
        if (runner != null || joining) return;
        joining = true;
        Status = "Searching for open rooms…";
        Changed?.Invoke();
        runner = gameObject.AddComponent<NetworkRunner>();
        NetworkEvents events = gameObject.AddComponent<NetworkEvents>();
        events.OnSessionListUpdate ??= new NetworkEvents.SessionListUpdateEvent();
        events.OnSessionListUpdate.AddListener((_, list) =>
        {
            sessions.Clear();
            foreach (SessionInfo session in list)
                if (session.IsValid && session.IsOpen && session.IsVisible && session.PlayerCount < session.MaxPlayers)
                    sessions.Add(session);
            Status = sessions.Count == 0 ? "No open rooms yet. Create one!" : $"{sessions.Count} open room(s)";
            Changed?.Invoke();
        });
        try
        {
            StartGameResult result = await runner.JoinSessionLobby(SessionLobby.ClientServer, null, null, MatchSettings.PhotonSettings());
            IsConnected = result.Ok;
            Status = result.Ok ? "No open rooms yet. Create one!" : $"Room list unavailable ({result.ShutdownReason}). You can still join by name.";
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Status = "Room list unavailable. You can still join by name.";
        }
        finally
        {
            joining = false;
            Changed?.Invoke();
        }
    }

    // Must complete before the world scene starts its own Photon connection.
    public async Task StopAsync()
    {
        NetworkRunner current = runner;
        runner = null;
        IsConnected = false;
        sessions.Clear();
        if (current == null) return;
        // Always shut down: a runner that only joined the lobby reports IsRunning == false, and leaving it
        // connected made the game's own Client connection drop right after it started.
        try { await current.Shutdown(); }
        catch (Exception exception) { Debug.LogException(exception); }
        if (current != null) Destroy(current);
        NetworkEvents events = GetComponent<NetworkEvents>();
        if (events != null) Destroy(events);
    }

    private void OnDestroy()
    {
        if (runner != null && runner.IsRunning) _ = runner.Shutdown();
    }
}
