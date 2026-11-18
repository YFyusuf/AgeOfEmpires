#if UNITY_EDITOR
using UnityEditor;

[InitializeOnLoad]
public static class DemoControlsMenu
{
    private const string Key = "RTS.EnableDemoControls";
    static DemoControlsMenu() => DemoMode.SetEditorEnabled(SessionState.GetBool(Key, false));
    [MenuItem("RTS/Demo/Enable Test Controls")]
    private static void Toggle()
    {
        bool enabled = !SessionState.GetBool(Key, false);
        SessionState.SetBool(Key, enabled);
        DemoMode.SetEditorEnabled(enabled);
    }
    [MenuItem("RTS/Demo/Enable Test Controls", true)]
    private static bool Validate()
    { Menu.SetChecked("RTS/Demo/Enable Test Controls", SessionState.GetBool(Key, false)); return true; }
}
#endif
