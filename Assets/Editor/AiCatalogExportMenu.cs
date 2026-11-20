using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Editor convenience: regenerates ai/commander/data/game_catalog.json from the current assets.
// The export logic lives in one place (commander.catalog_export) so Unity and the AI never diverge.
public static class AiCatalogExportMenu
{
    [MenuItem("Tools/AI Commander/Export Game Catalog")]
    public static void Export()
    {
        AssetDatabase.SaveAssets();
        string repo = Directory.GetParent(Application.dataPath).FullName;
        string workDir = Path.Combine(repo, "ai", "commander");
        string python = Path.Combine(workDir, ".venv", "Scripts", "python.exe");
        if (!File.Exists(python))
        {
            Debug.LogError($"Python venv not found at {python}. See docs/setup.md.");
            return;
        }
        var start = new ProcessStartInfo(python, "-m commander.catalog_export")
        {
            WorkingDirectory = workDir,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        using Process process = Process.Start(start);
        string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode == 0) Debug.Log($"AI catalog exported. {output}");
        else Debug.LogError($"AI catalog export failed ({process.ExitCode}): {output}");
    }
}
