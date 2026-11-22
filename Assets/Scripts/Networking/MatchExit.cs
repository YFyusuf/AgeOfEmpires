using System;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;

// Single way out of a match: shut the Fusion session down cleanly, then load the main menu.
// Used by the Victory/Defeat screen, the pause menu and the "session ended" callback.
public static class MatchExit
{
    public const string MainMenuScene = "MainMenu";
    private static bool leaving;

    public static async void ReturnToMainMenu()
    {
        if (leaving) return;
        leaving = true;
        Time.timeScale = 1f;
        try
        {
            NetworkRunner runner = UnityEngine.Object.FindAnyObjectByType<NetworkRunner>();
            if (runner != null && runner.IsRunning) await runner.Shutdown();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            leaving = false;
            MatchPlayers.Clear();
            SceneManager.LoadScene(MainMenuScene);
        }
    }
}
