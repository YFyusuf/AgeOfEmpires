using Fusion;
using UnityEngine;

// The release player always rejects demo commands, even when passed the launch flag.
public static class DemoMode
{
    private static bool editorEnabled;
    private static readonly bool launchFlag = System.Array.Exists(System.Environment.GetCommandLineArgs(), arg => arg == "-rts-demo");
    public static bool SupportedBuild
    {
        get
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            return true;
#else
            return false;
#endif
        }
    }
    public static bool Enabled
    {
        get
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            return (Application.isEditor && editorEnabled) || launchFlag;
#else
            return false;
#endif
        }
    }
    public static void SetEditorEnabled(bool enabled)
    {
#if UNITY_EDITOR
        editorEnabled = enabled;
#endif
    }
    public static bool CanMutate(NetworkRunner runner) => Enabled && runner != null && runner.IsRunning &&
        runner.IsServer && runner.LocalPlayer != PlayerRef.None;
}
