using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// HTTP client used ONLY by the Host to reach the local AI service (127.0.0.1:8770).
// The shared key is read from %LOCALAPPDATA%\AgeOfEmpires\commander.key, written by the service at
// start-up, so no secret lives in the project. Requests time out after 30 s.
public static class CommanderGatewayClient
{
    private const int TimeoutSeconds = 30;

    public static string BaseUrl =>
        Environment.GetEnvironmentVariable("COMMANDER_URL") is { Length: > 0 } url ? url.TrimEnd('/') : "http://127.0.0.1:8770";

    private static string KeyPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AgeOfEmpires", "commander.key");

    public static IEnumerator Ask(AiAskRequest request, Action<AiAskResponse> done)
    {
        string key = ReadKey();
        if (key == null)
        {
            CommanderServiceLauncher.Retry();
            done(Failure(request.request_id, "SERVICE_KEY_MISSING", CommanderServiceLauncher.State == CommanderServiceLauncher.ServiceState.Starting
                ? "The AI service is still starting (the model is warming up). Try again in a moment."
                : "The AI service is not running. " + CommanderServiceLauncher.Detail));
            yield break;
        }
        using UnityWebRequest web = Post("/v1/ask", JsonUtility.ToJson(request), key);
        yield return web.SendWebRequest();
        if (web.result == UnityWebRequest.Result.Success)
        {
            AiAskResponse response = null;
            try { response = JsonUtility.FromJson<AiAskResponse>(web.downloadHandler.text); }
            catch (Exception exception) { Debug.LogException(exception); }
            done(response ?? Failure(request.request_id, "BAD_RESPONSE", "Could not read the AI response."));
            yield break;
        }
        string code = web.responseCode switch
        {
            401 => "UNAUTHORIZED",
            400 => "INVALID_REQUEST",
            0 => web.error != null && web.error.Contains("timed out") ? "TIMEOUT" : "SERVICE_UNAVAILABLE",
            _ => $"HTTP_{web.responseCode}"
        };
        Debug.LogWarning($"AI gateway request failed: {code} {web.error} {web.downloadHandler?.text}");
        if (code == "SERVICE_UNAVAILABLE") CommanderServiceLauncher.Retry();
        done(Failure(request.request_id, code, code switch
        {
            "SERVICE_UNAVAILABLE" => CommanderServiceLauncher.State == CommanderServiceLauncher.ServiceState.Starting
                ? "The AI service is still starting (the model is warming up). Try again in a moment."
                : "Cannot reach the AI service; trying to start it again.",
            "TIMEOUT" => "The AI response timed out (30 s).",
            "UNAUTHORIZED" => "AI service key mismatch; restart the service.",
            _ => "The AI request failed."
        }));
    }

    // Fire-and-forget audit log of approve/reject decisions (stored in the service's logs/decisions.jsonl).
    public static IEnumerator LogDecision(string json)
    {
        string key = ReadKey();
        if (key == null) yield break;
        using UnityWebRequest web = Post("/v1/decision", json, key);
        yield return web.SendWebRequest();
    }

    private static UnityWebRequest Post(string path, string json, string key)
    {
        UnityWebRequest web = new UnityWebRequest(BaseUrl + path, UnityWebRequest.kHttpVerbPOST)
        {
            uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
            downloadHandler = new DownloadHandlerBuffer(),
            timeout = TimeoutSeconds
        };
        web.SetRequestHeader("Content-Type", "application/json");
        web.SetRequestHeader("X-Commander-Key", key);
        return web;
    }

    private static string ReadKey()
    {
        try { return File.Exists(KeyPath) ? File.ReadAllText(KeyPath).Trim() : null; }
        catch (IOException) { return null; }
    }

    private static AiAskResponse Failure(string requestId, string code, string message) =>
        new AiAskResponse { request_id = requestId, ok = false, error_code = code, answer = message };
}
