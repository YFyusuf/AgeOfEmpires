#if UNITY_EDITOR
using UnityEditor;

// The AI service started by CommanderServiceLauncher stays up between Play sessions (the model stays warm);
// it is stopped when the Editor closes.
[InitializeOnLoad]
public static class CommanderServiceEditorCleanup
{
    static CommanderServiceEditorCleanup() => EditorApplication.quitting += CommanderServiceLauncher.StopStartedService;
}
#endif
