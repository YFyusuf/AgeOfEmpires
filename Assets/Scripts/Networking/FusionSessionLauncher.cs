using System;
using System.Linq;
using Fusion;
using UnityEngine;

// Starts the Fusion session the main menu asked for (MatchSettings):
//   vs AI      -> GameMode.Single (offline) + a computer opponent (AiOpponentController)
//   Host room  -> GameMode.Host   (creates a visible Photon room; the creator is the Host)
//   Join room  -> GameMode.Client (joins an existing room by name; never creates one)
// While connecting / waiting for the opponent a status card is shown with a way back to the menu.
public sealed class FusionSessionLauncher : MonoBehaviour
{
    private const string SinglePlayerSession = "vs-ai";

    private NetworkRunner runner;
    private bool isConnecting;
    private bool connected;
    private bool failed;
    private string connectionStatus = "";
    private string roomName = "";
    private MatchMode mode = MatchMode.None;
    private GUIStyle titleStyle, textStyle, buttonStyle;

    public MatchMode Mode => mode;
    public string RoomName => roomName;

    private void Start()
    {
        if (!MatchSettings.HasRequest) return; // e.g. validation harnesses start their own runner
        roomName = MatchSettings.RoomName;
        mode = MatchSettings.Consume();
        switch (mode)
        {
            case MatchMode.VersusAI: StartSession(GameMode.Single, SinglePlayerSession); break;
            case MatchMode.HostRoom: StartSession(GameMode.Host, roomName); break;
            case MatchMode.JoinRoom: StartSession(GameMode.Client, roomName); break;
        }
    }

    // Automation entry points (validation harnesses): same as the main menu choices.
    public void BeginVersusAI(AiDifficulty difficulty)
    {
        MatchSettings.RequestVersusAI(difficulty);
        roomName = "";
        mode = MatchSettings.Consume();
        StartSession(GameMode.Single, SinglePlayerSession);
    }

    public void BeginRoom(bool host, string room)
    {
        if (host) MatchSettings.RequestHost(room); else MatchSettings.RequestJoin(room);
        roomName = MatchSettings.RoomName;
        mode = MatchSettings.Consume();
        StartSession(host ? GameMode.Host : GameMode.Client, roomName);
    }

    public bool Failed => failed;
    public string StatusMessage => connectionStatus;
    public bool IsWaitingForOpponent => WaitingForOpponent;

    private async void StartSession(GameMode gameMode, string sessionName)
    {
        if (isConnecting || runner != null) return;
        if (string.IsNullOrEmpty(sessionName)) { Fail("Room name is empty."); return; }

        isConnecting = true;
        failed = false;
        connectionStatus = gameMode switch
        {
            GameMode.Single => "Preparing the battlefield…",
            GameMode.Host => "Creating room…",
            _ => "Joining room…"
        };

        runner = gameObject.AddComponent<NetworkRunner>();
        // Session ended (host left, connection lost, or we left): go back to the main menu.
        if (!TryGetComponent(out NetworkEvents events))
        {
            events = gameObject.AddComponent<NetworkEvents>();
            events.OnShutdown ??= new NetworkEvents.ShutdownEvent();
            events.OnShutdown.AddListener((_, reason) =>
            {
                MatchPlayers.Clear();
                if (!connected) return; // failed connection attempts stay in this scene with an error
                Debug.Log($"Photon session ended: {reason}");
                MatchExit.ReturnToMainMenu();
            });
        }

        try
        {
            StartGameResult result = await runner.StartGame(new StartGameArgs
            {
                GameMode = gameMode,
                SessionName = sessionName,
                PlayerCount = 2,
                IsVisible = true,
                IsOpen = true,
                EnableClientSessionCreation = false,
                CustomPhotonAppSettings = gameMode == GameMode.Single ? null : MatchSettings.PhotonSettings()
            });

            // Fusion can report Ok for a start that was cut off (runner already shut down): check both.
            if (result.Ok && runner != null && runner.IsRunning)
            {
                connected = true;
                connectionStatus = runner.IsServer ? "Room created" : "Connected";
                if (gameMode == GameMode.Single)
                {
                    PlayerRef bot = MatchPlayers.RegisterBot(runner);
                    AiOpponentController opponent = gameObject.AddComponent<AiOpponentController>();
                    opponent.Initialize(runner, bot, MatchSettings.Difficulty);
                }
                Debug.Log($"Fusion session started. Mode: {gameMode}, Session: {sessionName}");
            }
            else
            {
                Debug.LogError($"Photon connection failed: {result.ShutdownReason} {result.ErrorMessage}");
                Fail(result.ShutdownReason switch
                {
                    ShutdownReason.GameIdAlreadyExists => $"A room named \"{sessionName}\" already exists. Pick another name.",
                    ShutdownReason.GameNotFound => $"Room \"{sessionName}\" was not found.",
                    ShutdownReason.GameIsFull => $"Room \"{sessionName}\" is full.",
                    ShutdownReason.GameClosed => $"Room \"{sessionName}\" is closed.",
                    ShutdownReason.Ok => "The connection was interrupted. Please try again.",
                    _ => $"Connection failed ({result.ShutdownReason})."
                });
                // A failed StartGame has already shut the runner down; a second Shutdown() here left the
                // Photon client in a state where the next CREATE ROOM timed out (ConnectUsingSettings).
                // The dead runner is discarded with this scene when the player goes back to the menu.
                runner = null;
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            if (!connected) Fail("Connection error. Check your internet connection.");
            if (runner != null && !connected) { Destroy(runner); runner = null; }
        }
        finally
        {
            isConnecting = false;
        }
    }

    private void Fail(string message)
    {
        failed = true;
        connectionStatus = message;
        isConnecting = false;
    }

    private bool WaitingForOpponent => connected && runner != null && runner.IsRunning &&
                                       runner.IsServer && mode == MatchMode.HostRoom && runner.ActivePlayers.Count() < 2;

    private void OnGUI()
    {
        bool show = isConnecting || failed || WaitingForOpponent;
        if (!show) return;
        EnsureStyles();
        float scale = Screen.height / 1080f;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        Rect card = new Rect((width - 620f) / 2f, 300f, 620f, 250f);
        GUI.DrawTexture(card, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
            new Color(0.035f, 0.065f, 0.10f, 0.96f), 0f, 16f);
        GUI.DrawTexture(card, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
            new Color(0.83f, 0.73f, 0.49f, 0.9f), 2f, 16f);

        string title = failed ? "COULD NOT START" : WaitingForOpponent ? "WAITING FOR OPPONENT" : "CONNECTING";
        GUI.Label(new Rect(card.x, card.y + 22f, card.width, 44f), title, titleStyle);
        string body = WaitingForOpponent
            ? $"Room: \"{roomName}\"\nYou are the Host. Your friend chooses MULTIPLAYER → this room to join."
            : connectionStatus;
        GUI.Label(new Rect(card.x + 30f, card.y + 76f, card.width - 60f, 90f), body, textStyle);

        if (GUI.Button(new Rect(card.x + (card.width - 260f) / 2f, card.y + 176f, 260f, 50f),
                failed ? "BACK TO MENU" : "CANCEL", buttonStyle))
            MatchExit.ReturnToMainMenu();
        GUI.matrix = Matrix4x4.identity;
    }

    private void EnsureStyles()
    {
        if (titleStyle != null) return;
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 32, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        titleStyle.normal.textColor = new Color(0.95f, 0.85f, 0.55f);
        textStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        textStyle.normal.textColor = new Color(0.89f, 0.94f, 1f);
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 22, fontStyle = FontStyle.Bold };
    }
}
