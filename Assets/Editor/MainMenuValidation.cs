#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Main menu checks: MULTIPLAYER button, vs-computer screen, room screen and the Photon room list.
// Batch: -executeMethod MainMenuValidation.RunBatch   (report: MAIN_MENU_VALIDATION.txt)
[InitializeOnLoad]
public static class MainMenuValidation
{
    private const string Key = "RTS.MainMenuValidation";
    private const string BatchKey = "RTS.MainMenuValidation.Batch";
    private static IEnumerator routine, waiting;
    private static readonly List<string> results = new();
    private static bool failed;

    static MainMenuValidation()
    {
        EditorApplication.playModeStateChanged += change =>
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            { results.Clear(); failed = false; routine = Run(); EditorApplication.update += Tick; }
        };
    }

    [MenuItem("RTS/Validation/Run Main Menu Checks")]
    public static void Start()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        SessionState.SetBool(Key, true);
        MainMenuPlayModeStart.BypassNextPlay();
        EditorApplication.EnterPlaymode();
    }

    public static void RunBatch() { SessionState.SetBool(BatchKey, true); Start(); }

    private static void Tick()
    {
        try
        {
            if (waiting != null) { if (waiting.MoveNext()) return; waiting = null; }
            if (routine.MoveNext()) { if (routine.Current is IEnumerator nested) waiting = nested; return; }
        }
        catch (Exception exception) { failed = true; results.Add("FAIL " + exception.Message); Debug.LogException(exception); }
        EditorApplication.update -= Tick;
        File.WriteAllLines("MAIN_MENU_VALIDATION.txt", results);
        Debug.Log("Main menu validation:\n" + string.Join("\n", results));
        SessionState.SetBool(Key, false);
        if (SessionState.GetBool(BatchKey, false)) { SessionState.SetBool(BatchKey, false); EditorApplication.Exit(failed ? 1 : 0); }
        else EditorApplication.ExitPlaymode();
    }

    private static IEnumerator Wait(float seconds)
    { double deadline = EditorApplication.timeSinceStartup + seconds; while (EditorApplication.timeSinceStartup < deadline) yield return null; }

    private static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); results.Add("PASS " + message); }

    private static bool Visible(string screenPrefix) =>
        Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Any(r => r.name.StartsWith(screenPrefix) && r.gameObject.activeInHierarchy);

    private static IEnumerator Run()
    {
        yield return Wait(1f);
        GameObject multiplayer = GameObject.Find("MultiplayerButton");
        Check(multiplayer != null && multiplayer.activeInHierarchy, "Main menu shows a MULTIPLAYER button");
        string[] order = { "NewGameButton", "MultiplayerButton", "SettingsButton", "QuitButton" };
        float[] heights = order.Select(n => GameObject.Find(n).GetComponent<RectTransform>().anchoredPosition.y).ToArray();
        Check(heights.Zip(heights.Skip(1), (a, b) => a > b).All(x => x), "Buttons are stacked NEW GAME / MULTIPLAYER / SETTINGS / QUIT");

        MainMenuController menu = Object.FindFirstObjectByType<MainMenuController>();
        menu.NewGame();
        yield return Wait(0.2f);
        Check(Visible("NEW GAME"), "NEW GAME opens the vs-computer screen (difficulty + start)");
        menu.OpenMultiplayer();
        yield return Wait(0.2f);
        Check(Visible("MULTIPLAYER") && !Visible("NEW GAME"), "MULTIPLAYER opens the room screen");
        InputField roomField = Object.FindObjectsByType<InputField>(FindObjectsSortMode.None).FirstOrDefault();
        Check(roomField != null && roomField.text.StartsWith("Room-"), "Room screen suggests a room name");

        LobbyBrowser lobby = Object.FindFirstObjectByType<LobbyBrowser>();
        double deadline = EditorApplication.timeSinceStartup + 20;
        while (lobby != null && !lobby.IsConnected && !lobby.Status.Contains("unavailable") && EditorApplication.timeSinceStartup < deadline) yield return null;
        results.Add("INFO Room list status: " + (lobby != null ? lobby.Status : "no lobby") + (lobby != null && lobby.IsConnected ? " (connected to Photon lobby)" : ""));
        Check(lobby != null, "Room list browser is running");
        var stop = lobby.StopAsync();
        while (!stop.IsCompleted) yield return null;
        Check(MatchSettings.CleanRoomName("  My <Room>!! 42 ") == "My Room 42", "Room names are cleaned before use");

        // ---- Real Photon sessions in the world scene ----
        // CREATE ROOM first: after a failed Photon join, later connections in the same process time out
        // (known Fusion/Photon behaviour; the menu avoids it by checking the room list before joining).
        UnityEngine.SceneManagement.SceneManager.LoadScene("MainWorld");
        yield return Wait(3f);
        FusionSessionLauncher launcher = Object.FindFirstObjectByType<FusionSessionLauncher>();
        string room = "zz-test-" + Guid.NewGuid().ToString("N").Substring(0, 6);
        launcher.BeginRoom(true, room);
        double hostStarted = EditorApplication.timeSinceStartup;
        deadline = EditorApplication.timeSinceStartup + 60;
        while (!launcher.IsWaitingForOpponent && !launcher.Failed && EditorApplication.timeSinceStartup < deadline) yield return null;
        results.Add($"INFO Host start took {EditorApplication.timeSinceStartup - hostStarted:0.0} s, status: {launcher.StatusMessage}");
        Fusion.NetworkRunner runner = launcher.GetComponent<Fusion.NetworkRunner>();
        Check(launcher.IsWaitingForOpponent && runner != null && runner.IsServer && runner.SessionInfo.Name == room && runner.SessionInfo.IsVisible,
            $"CREATE ROOM hosts a visible Photon room \"{room}\" and waits for the opponent");
        var shutdown = runner.Shutdown();
        while (!shutdown.IsCompleted) yield return null;
        yield return Wait(2f); // the session-ended handler returns to the main menu first

        UnityEngine.SceneManagement.SceneManager.LoadScene("MainWorld");
        yield return Wait(3f);
        launcher = Object.FindFirstObjectByType<FusionSessionLauncher>();
        string missing = "zz-missing-" + Guid.NewGuid().ToString("N").Substring(0, 6);
        launcher.BeginRoom(false, missing);
        deadline = EditorApplication.timeSinceStartup + 30;
        while (!launcher.Failed && EditorApplication.timeSinceStartup < deadline) yield return null;
        Check(launcher.Failed && launcher.StatusMessage.Contains("not found"), "Joining a room that doesn't exist shows: " + launcher.StatusMessage);
    }
}
#endif
