#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

// File-triggered local test entry for an already-open Editor. No runtime/game-agent capability.
// Write "gameplay", "army" or "ai" to ai/.local/validation.request, then refresh scripts.
[InitializeOnLoad] internal static class AiValidationBatch
{
    private static double nextPoll;
    static AiValidationBatch()
    {
        EditorApplication.delayCall+=RunRequested;
        EditorApplication.update+=()=>
        {
            if(EditorApplication.timeSinceStartup<nextPoll)return;
            nextPoll=EditorApplication.timeSinceStartup+1;
            RunRequested();
        };
    }
    private static void RunRequested()
    {
        const string path="ai/.local/validation.request";
        if(!File.Exists(path) || EditorApplication.isPlayingOrWillChangePlaymode)return;
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path!="Assets/Scenes/MainWorld.unity")return;
        string mode=File.ReadAllText(path).Trim();File.Delete(path);
        switch(mode)
        {
            case "gameplay":AiIntegrationValidation.StartGameplay();break;
            case "army":ArmyDemoValidation.Start();break;
            case "ai":AiIntegrationValidation.Start();break;
            case "offline":MultiplayerSystemsValidation.Start();break;
            case "stronghold":StrongholdWorldValidation.Start();break;
            default:Debug.LogWarning("Unknown local validation mode; no test started.");break;
        }
    }
}
#endif
