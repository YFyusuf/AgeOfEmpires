#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;

// Runs one of the menu-only validation suites from the command line and quits when it is done.
// Batch: -executeMethod ValidationBatchRunner.Run -suite Army|Stronghold|Offline
[InitializeOnLoad]
public static class ValidationBatchRunner
{
    private const string Key = "RTS.ValidationBatchRunner";

    static ValidationBatchRunner()
    {
        EditorApplication.playModeStateChanged += change =>
        {
            // Headless runs otherwise render thousands of frames per Fusion tick (NetworkTransform then undoes warps).
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
                UnityEngine.Application.targetFrameRate = 60;
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Key, false))
            {
                SessionState.SetBool(Key, false);
                EditorApplication.Exit(0);
            }
        };
    }

    public static void Run()
    {
        string suite = Argument("-suite");
        EditorSceneManager.OpenScene("Assets/Scenes/MainWorld.unity");
        SessionState.SetBool(Key, true);
        switch (suite)
        {
            case "Army": ArmyDemoValidation.Start(); break;
            case "Stronghold": StrongholdWorldValidation.Start(); break;
            case "Offline": MultiplayerSystemsValidation.Start(); break;
            default: SessionState.SetBool(Key, false); EditorApplication.Exit(2); break;
        }
    }

    private static string Argument(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
        return null;
    }
}
#endif
