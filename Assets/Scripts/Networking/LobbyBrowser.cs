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
    private NetworkEvents events;
    private bool joining;
    private readonly List<SessionInfo> sessions = new();

    public IReadOnlyList<SessionInfo> Sessions => sessions;
    public bool IsConnected { get; private set; }
    // True once Photon has sent at least one room list. Until then an empty list means "unknown", not "no rooms".
    public bool HasReceivedList { get; private set; }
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
        HasReceivedList = false;
        Status = "Searching for open rooms…";
        Changed?.Invoke();

        // Register the room-list callback explicitly. A runner that only joins the lobby (never StartGame)
        // is not guaranteed to pick up callback components on its GameObject by itself; without this
        // OnSessionListUpdated never fired, so rooms created by a Host never appeared on the client.
        events = gameObject.GetComponent<NetworkEvents>();
        if (events == null) events = gameObject.AddComponent<NetworkEvents>();
        events.OnSessionListUpdate ??= new NetworkEvents.SessionListUpdateEvent();
        events.OnSessionListUpdate.RemoveListener(OnSessionListUpdated);
        events.OnSessionListUpdate.AddListener(OnSessionListUpdated);
        runner = gameObject.AddComponent<NetworkRunner>();
        runner.AddCallbacks(events);

        try
        {
            StartGameResult result = await runner.JoinSessionLobby(SessionLobby.ClientServer, null, null, MatchSettings.PhotonSettings());
            IsConnected = result.Ok;
            if (result.Ok)
            {
                Debug.Log($"[Lobby] Joined the room list (region {MatchSettings.PhotonRegion}).");
                // The first room list can arrive before this await returns: keep its result instead of resetting.
                Status = StatusFromList();
            }
            else
            {
                Debug.LogWarning($"[Lobby] Joining the room list failed: {result.ShutdownReason} {result.ErrorMessage}");
                Status = $"Room list unavailable ({result.ShutdownReason}). You can still join by name.";
            }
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

    private void OnSessionListUpdated(NetworkRunner _, List<SessionInfo> list)
    {
        sessions.Clear();
        foreach (SessionInfo session in list)
            if (session.IsValid && session.IsOpen && session.IsVisible && session.PlayerCount < session.MaxPlayers)
                sessions.Add(session);
        HasReceivedList = true;
        Debug.Log($"[Lobby] Room list update: {list.Count} room(s) from Photon, {sessions.Count} joinable.");
        Status = StatusFromList();
        Changed?.Invoke();
    }

    private string StatusFromList() =>
        sessions.Count == 0 ? "No open rooms yet. Create one!" : $"{sessions.Count} open room(s)";

    // Must complete before the world scene starts its own Photon connection.
    public async Task StopAsync()
    {
        NetworkRunner current = runner;
        runner = null;
        IsConnected = false;
        HasReceivedList = false;
        sessions.Clear();
        if (current == null) return;
        // Always shut down: a runner that only joined the lobby reports IsRunning == false, and leaving it
        // connected made the game's own Client connection drop right after it started.
        try { await current.Shutdown(); }
        catch (Exception exception) { Debug.LogException(exception); }
        if (current != null) Destroy(current);
        if (events != null) Destroy(events);
        events = null;
    }

    private void OnDestroy()
    {
        if (runner != null && runner.IsRunning) _ = runner.Shutdown();
    }
}
