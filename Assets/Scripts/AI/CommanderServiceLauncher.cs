using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

// Starts the local AI Commander service (ai/commander) together with the game, so nobody has to run
// start_commander.bat by hand. Order: is the gateway already healthy? -> make sure Ollama answers ->
// start the service hidden from the existing virtual environment (first run: the setup .bat in a window).
// No secret is involved here: the service still writes its own key to %LOCALAPPDATA% at start-up.
// Service folder: env COMMANDER_DIR, otherwise the first "ai/commander" found walking up from the game folder.
public sealed class CommanderServiceLauncher : MonoBehaviour
{
    public enum ServiceState { Unknown, Checking, Starting, Running, Unavailable }

    public const string PidPrefKey = "RTS.CommanderPid";
    private const float StartupTimeoutSeconds = 150f;
    private const string OllamaUrl = "http://127.0.0.1:11434/api/tags";

    public static ServiceState State { get; private set; } = ServiceState.Unknown;
    public static string Detail { get; private set; } = "";
    private static CommanderServiceLauncher instance;
    private Process started;

    public static string StatusText => State switch
    {
        ServiceState.Checking => "Checking AI service…",
        ServiceState.Starting => "Starting AI service…",
        ServiceState.Running => "Ready",
        ServiceState.Unavailable => "AI service unavailable",
        _ => ""
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null || Application.platform != RuntimePlatform.WindowsPlayer && Application.platform != RuntimePlatform.WindowsEditor) return;
        if (Environment.GetEnvironmentVariable("COMMANDER_AUTOSTART") == "0" || Application.isBatchMode) return;
        GameObject host = new GameObject("AI Commander Service") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(host);
        instance = host.AddComponent<CommanderServiceLauncher>();
        instance.StartCoroutine(instance.EnsureRunning());
    }

    // Lets the AI panel retry after the service was closed.
    public static void Retry()
    {
        if (instance != null && (State == ServiceState.Unavailable || State == ServiceState.Running)) instance.StartCoroutine(instance.EnsureRunning());
    }

    private IEnumerator EnsureRunning()
    {
        State = ServiceState.Checking;
        bool healthy = false;
        yield return Probe(CommanderGatewayClient.BaseUrl + "/v1/health", 2, ok => healthy = ok);
        if (healthy) { State = ServiceState.Running; yield break; }

        string folder = FindServiceFolder();
        if (folder == null)
        {
            Unavailable("ai/commander folder not found (set COMMANDER_DIR).");
            yield break;
        }

        bool ollama = false;
        yield return Probe(OllamaUrl, 2, ok => ollama = ok);
        if (!ollama) TryStartHidden("ollama", "serve", folder); // installed but not running (tray app closed)

        State = ServiceState.Starting;
        string python = Path.Combine(folder, ".venv", "Scripts", "python.exe");
        if (File.Exists(python))
        {
            Directory.CreateDirectory(Path.Combine(folder, "logs"));
            // Same steps as start_commander.bat (index refresh, then the service), without a console window.
            string command = $"/c \"(\"{python}\" -m commander.rag.build_index && \"{python}\" -m commander) > logs\\unity_autostart.log 2>&1\"";
            started = TryStartHidden("cmd.exe", command, folder);
        }
        else
        {
            // First run: the .bat creates the virtual environment (pip output must be visible).
            try
            {
                started = Process.Start(new ProcessStartInfo(Path.Combine(folder, "start_commander.bat"))
                { WorkingDirectory = folder, UseShellExecute = true });
            }
            catch (Exception exception) { Debug.LogWarning($"AI service setup could not start: {exception.Message}"); }
        }
        if (started == null) { Unavailable("Could not start the AI service process."); yield break; }
        PlayerPrefs.SetInt(PidPrefKey, started.Id);
        PlayerPrefs.Save();

        float deadline = Time.realtimeSinceStartup + StartupTimeoutSeconds;
        while (Time.realtimeSinceStartup < deadline)
        {
            yield return new WaitForSecondsRealtime(2f);
            yield return Probe(CommanderGatewayClient.BaseUrl + "/v1/health", 2, ok => healthy = ok);
            if (healthy) { State = ServiceState.Running; Debug.Log("AI Commander service started automatically."); yield break; }
            if (started.HasExited && !File.Exists(python)) break; // setup window closed / failed
        }
        Unavailable(File.Exists(Path.Combine(folder, "logs", "unity_autostart.log"))
            ? "See ai/commander/logs/unity_autostart.log (is Ollama with qwen2.5:7b installed?)."
            : "The AI service did not answer in time.");
    }

    private void Unavailable(string reason)
    {
        State = ServiceState.Unavailable;
        Detail = reason;
        Debug.LogWarning("AI Commander auto-start: " + reason);
    }

    private static IEnumerator Probe(string url, int timeout, Action<bool> done)
    {
        using UnityWebRequest web = UnityWebRequest.Get(url);
        web.timeout = timeout;
        yield return web.SendWebRequest();
        done(web.result == UnityWebRequest.Result.Success);
    }

    private static Process TryStartHidden(string file, string arguments, string workingDirectory)
    {
        try
        {
            Process process = Process.Start(new ProcessStartInfo(file, arguments)
            {
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });
            LowerPriority(process);
            return process;
        }
        catch (Exception exception)
        {
            Debug.Log($"Could not start {file}: {exception.Message}");
            return null;
        }
    }

    // The service starts while the player sits in the main menu: the RAG index build, then loading the
    // Ollama model (several GB from disk into memory). At normal priority this competed with the game and made
    // the menu stutter. Below-normal keeps it in the background; processes it starts later (Ollama's model
    // runner, python under cmd.exe) inherit the lower priority on Windows.
    private static void LowerPriority(Process process)
    {
        if (process == null) return;
        try { process.PriorityClass = ProcessPriorityClass.BelowNormal; }
        catch (Exception exception) { Debug.Log($"Could not lower priority of {process.StartInfo.FileName}: {exception.Message}"); }
    }

    private static string FindServiceFolder()
    {
        string configured = Environment.GetEnvironmentVariable("COMMANDER_DIR");
        if (!string.IsNullOrEmpty(configured) && File.Exists(Path.Combine(configured, "pyproject.toml"))) return configured;
        DirectoryInfo directory = new DirectoryInfo(Application.dataPath);
        for (int depth = 0; directory != null && depth < 6; depth++, directory = directory.Parent)
        {
            string candidate = Path.Combine(directory.FullName, "ai", "commander");
            if (File.Exists(Path.Combine(candidate, "pyproject.toml"))) return candidate;
        }
        return null;
    }

    // Builds: stop the service we started when the game closes. The Editor keeps it running between
    // Play sessions (warm model) and stops it when the Editor itself quits (CommanderServiceEditorCleanup).
    private void OnApplicationQuit()
    {
        if (Application.isEditor) return;
        StopStartedService();
    }

    public static void StopStartedService()
    {
        int pid = PlayerPrefs.GetInt(PidPrefKey, 0);
        if (pid <= 0) return;
        PlayerPrefs.DeleteKey(PidPrefKey);
        PlayerPrefs.Save();
        TryStartHidden("taskkill", $"/PID {pid} /T /F", Environment.CurrentDirectory)?.WaitForExit(3000);
    }
}
