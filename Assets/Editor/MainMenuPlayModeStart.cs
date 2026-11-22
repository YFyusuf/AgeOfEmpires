#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Pressing Play always starts from the main menu (like the built game), whatever scene is open.
// Toggle: RTS/Always Start From Main Menu. Validation harnesses call BypassNextPlay() so they still
// enter Play mode in the scene they opened; batch mode is never redirected.
[InitializeOnLoad]
public static class MainMenuPlayModeStart
{
    private const string ScenePath = "Assets/Scenes/MainMenu.unity";
    private const string MenuPath = "RTS/Always Start From Main Menu";
    private const string PrefKey = "RTS.AlwaysStartFromMainMenu";
    private const string BypassKey = "RTS.BypassMainMenuStart";

    static MainMenuPlayModeStart()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.delayCall += () => { Menu.SetChecked(MenuPath, Enabled); Apply(); };
    }

    private static bool Enabled
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    // The start scene is read when Play is pressed, so it is kept assigned while in Edit mode.
    private static void Apply()
    {
        bool bypass = SessionState.GetBool(BypassKey, false) || Application.isBatchMode || !Enabled;
        SceneAsset menu = bypass ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        if (!bypass && menu == null) Debug.LogWarning($"Main menu scene not found at {ScenePath}; Play starts in the open scene.");
        EditorSceneManager.playModeStartScene = menu;
    }

    public static void BypassNextPlay()
    {
        SessionState.SetBool(BypassKey, true);
        EditorSceneManager.playModeStartScene = null;
    }

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        Enabled = !Enabled;
        Menu.SetChecked(MenuPath, Enabled);
        Apply();
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredEditMode) return;
        SessionState.SetBool(BypassKey, false);
        Apply();
    }
}
#endif
