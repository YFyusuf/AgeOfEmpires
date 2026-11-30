using System.Collections.Generic;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Main menu. The scene's buttons call NewGame / OpenSettings / CloseSettings / QuitGame.
// A MULTIPLAYER button and two runtime-built screens are added on Start:
//   NEW GAME    -> "vs Computer" screen (difficulty) -> world scene in single-player mode against the AI opponent
//   MULTIPLAYER -> room screen: create a room (you become the Host) or join an open room / a room by name (Client)
public class MainMenuController : MonoBehaviour
{
    private const string WorldScene = "MainWorld";

    [SerializeField] private GameObject settingsPanel;

    private Canvas overlay;
    private GameObject versusScreen;
    private GameObject multiplayerScreen;
    private InputField roomInput;
    private Text lobbyStatus;
    private RectTransform roomList;
    private readonly List<GameObject> roomRows = new();
    private readonly Button[] difficultyButtons = new Button[3];
    private Text difficultyInfo;
    private AiDifficulty difficulty = AiDifficulty.Normal;
    private LobbyBrowser lobby;
    private bool loading;
    private int previousVSync;
    private int previousFrameRate;

    private void Start()
    {
        MusicCredits.Show();
        Time.timeScale = 1f;
        CapMenuFrameRate();
        AddMultiplayerButton();
        BuildScreens();
        StartCoroutine(CommandLineShortcut());
    }

    // Testing two copies on one PC:  AgeOfEmpires.exe -rts-host MyRoom   /   AgeOfEmpires.exe -rts-join MyRoom
    // -rts-join goes through the normal room screen: it waits until the room appears in the list, then joins.
    private System.Collections.IEnumerator CommandLineShortcut()
    {
        string host = Argument("-rts-host"), join = Argument("-rts-join");
        if (host == null && join == null) yield break;
        yield return null;
        OpenMultiplayer();
        roomInput.text = host ?? join;
        if (host != null) { HostRoom(); yield break; }
        float deadline = Time.realtimeSinceStartup + 60f;
        while (Time.realtimeSinceStartup < deadline && !(lobby.IsConnected && lobby.TryFindOpenRoom(join, out _)))
            yield return new WaitForSecondsRealtime(0.5f);
        Debug.Log($"[Menu] -rts-join {join}: room listed = {lobby.TryFindOpenRoom(join, out _)}");
        JoinRoom(join);
    }

    // The menu draws almost nothing, and both quality levels have VSync off with no frame cap, so it ran at
    // hundreds/thousands of FPS: GPU and one CPU core pinned at 100%, uneven frame pacing (felt as stutter),
    // and less headroom for the AI service that starts in the background at the same time.
    // Restored in OnDestroy so the match keeps the project's own settings.
    private void CapMenuFrameRate()
    {
        previousVSync = QualitySettings.vSyncCount;
        previousFrameRate = Application.targetFrameRate;
        QualitySettings.vSyncCount = 1;      // follow the monitor refresh rate
        Application.targetFrameRate = 60;    // fallback when the driver forces VSync off
    }

    private static string Argument(string name)
    {
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
        return null;
    }

    // Scene button: opens the vs-computer screen.
    public void NewGame()
    {
        if (loading) return;
        multiplayerScreen.SetActive(false);
        versusScreen.SetActive(true);
        SelectDifficulty(difficulty);
    }

    public void OpenMultiplayer()
    {
        if (loading) return;
        versusScreen.SetActive(false);
        multiplayerScreen.SetActive(true);
        if (string.IsNullOrEmpty(roomInput.text)) roomInput.text = $"Room-{Random.Range(100, 1000)}";
        if (lobby == null) lobby = new GameObject("Lobby Browser").AddComponent<LobbyBrowser>();
        lobby.Changed -= RefreshRooms;
        lobby.Changed += RefreshRooms;
        lobby.StartBrowsing();
        RefreshRooms();
    }

    public void OpenSettings() => settingsPanel.SetActive(true);
    public void CloseSettings() => settingsPanel.SetActive(false);
    public void QuitGame() => Application.Quit();

    private void CloseScreens()
    {
        versusScreen.SetActive(false);
        multiplayerScreen.SetActive(false);
    }

    private void StartVersusAI()
    {
        MatchSettings.RequestVersusAI(difficulty);
        LoadWorld();
    }

    private void HostRoom()
    {
        string room = MatchSettings.CleanRoomName(roomInput.text);
        if (room.Length < 3) { lobbyStatus.text = "Room name needs at least 3 letters or digits."; return; }
        MatchSettings.RequestHost(room);
        LoadWorld();
    }

    private void JoinRoom(string name)
    {
        string room = MatchSettings.CleanRoomName(name);
        if (room.Length == 0) { lobbyStatus.text = "Type the room name your friend created."; return; }
        // With the room list available, check it first: a failed Photon join leaves the connection unusable
        // for the rest of the session, so don't even try when the room is known not to be open.
        // Only trust the list once Photon has actually sent one; before that, let "join by name" try anyway.
        if (lobby != null && lobby.IsConnected && lobby.HasReceivedList)
        {
            if (!lobby.TryFindOpenRoom(room, out string exact))
            {
                lobbyStatus.text = $"No open room named \"{room}\". Check the name or pick one from the list.";
                return;
            }
            room = exact;
        }
        MatchSettings.RequestJoin(room);
        LoadWorld();
    }

    private async void LoadWorld()
    {
        if (loading) return;
        loading = true;
        if (lobbyStatus != null) lobbyStatus.text = "Loading…";
        if (lobby != null) await lobby.StopAsync(); // one Photon connection at a time
        SceneManager.LoadScene(WorldScene);
    }

    // ---------------- scene button layout ----------------
    private void AddMultiplayerButton()
    {
        GameObject newGame = GameObject.Find("NewGameButton");
        if (newGame == null) { Debug.LogWarning("NewGameButton not found; MULTIPLAYER button not added."); return; }
        GameObject multiplayer = Instantiate(newGame, newGame.transform.parent);
        multiplayer.name = "MultiplayerButton";
        Button button = multiplayer.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent(); // drop the copied NewGame listener
        button.onClick.AddListener(OpenMultiplayer);
        TMP_Text caption = multiplayer.GetComponentInChildren<TMP_Text>();
        if (caption != null) caption.text = "MULTIPLAYER";

        // NEW GAME / MULTIPLAYER / SETTINGS / QUIT. CONTINUE had no action, so it is hidden.
        GameObject continueButton = GameObject.Find("ContinueButton");
        if (continueButton != null) continueButton.SetActive(false);
        Place(newGame, 80f);
        Place(multiplayer, 0f);
        Place(GameObject.Find("SettingsButton"), -80f);
        Place(GameObject.Find("QuitButton"), -160f);
    }

    private static void Place(GameObject button, float y)
    {
        if (button == null) return;
        RectTransform rect = button.GetComponent<RectTransform>();
        rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, y);
    }

    // ---------------- runtime screens ----------------
    private void BuildScreens()
    {
        overlay = UiFactory.Canvas("Menu Screens", 50);
        versusScreen = CreateScreen("NEW GAME — VS COMPUTER", new Vector2(720, 520));
        Transform v = versusScreen.transform.GetChild(0);
        UiFactory.Label(v, "Play against the computer. Choose a difficulty:", new Vector2(40, -90), new Vector2(640, 30), 21, UiFactory.Ink);
        string[] names = { "EASY", "NORMAL", "HARD" };
        for (int i = 0; i < 3; i++)
        {
            AiDifficulty value = (AiDifficulty)i;
            difficultyButtons[i] = UiFactory.Button(v, names[i], new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(40 + i * 220, -140), new Vector2(200, 60), () => SelectDifficulty(value), null, 22);
        }
        difficultyInfo = UiFactory.Label(v, "", new Vector2(40, -220), new Vector2(640, 130), 19, UiFactory.Muted, TextAnchor.UpperLeft);
        UiFactory.Button(v, "START BATTLE", new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -410), new Vector2(400, 70),
            StartVersusAI, UiFactory.AccentButton, 26);
        UiFactory.Button(v, "BACK", new Vector2(0, 1), new Vector2(0, 1), new Vector2(460, -410), new Vector2(220, 70), CloseScreens, null, 22);

        multiplayerScreen = CreateScreen("MULTIPLAYER", new Vector2(760, 640));
        Transform m = multiplayerScreen.transform.GetChild(0);
        UiFactory.Label(m, "ROOM NAME", new Vector2(40, -82), new Vector2(300, 26), 17, UiFactory.Muted);
        roomInput = UiFactory.Input(m, "e.g. Room-123", new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -112), new Vector2(680, 54));
        roomInput.characterLimit = MatchSettings.MaxRoomNameLength;
        UiFactory.Button(m, "CREATE ROOM (HOST)", new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -182), new Vector2(330, 62),
            HostRoom, UiFactory.AccentButton, 21);
        UiFactory.Button(m, "JOIN BY NAME", new Vector2(0, 1), new Vector2(0, 1), new Vector2(390, -182), new Vector2(330, 62),
            () => JoinRoom(roomInput.text), null, 21);
        UiFactory.Label(m, "OPEN ROOMS", new Vector2(40, -262), new Vector2(300, 26), 17, UiFactory.Muted);
        GameObject list = UiFactory.Panel(m, "Room list", new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -292), new Vector2(680, 230),
            new Color(0, 0, 0, 0.25f));
        roomList = list.GetComponent<RectTransform>();
        lobbyStatus = UiFactory.Label(m, "", new Vector2(40, -530), new Vector2(460, 40), 18, UiFactory.Muted);
        UiFactory.Button(m, "BACK", new Vector2(0, 1), new Vector2(0, 1), new Vector2(520, -540), new Vector2(200, 60), CloseScreens, null, 21);
        CloseScreens();
    }

    // Full-screen dimmer + centred card. The card is child 0 of the returned object.
    private GameObject CreateScreen(string title, Vector2 size)
    {
        GameObject dim = new GameObject(title + " screen", typeof(RectTransform), typeof(Image));
        dim.transform.SetParent(overlay.transform, false);
        RectTransform rect = dim.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
        dim.GetComponent<Image>().color = new Color(0, 0, 0, 0.6f);
        GameObject card = UiFactory.Panel(dim.transform, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        UiFactory.Label(card.transform, title, new Vector2(40, -24), new Vector2(size.x - 80, 44), 30, UiFactory.Gold,
            TextAnchor.MiddleLeft, FontStyle.Bold);
        return dim;
    }

    private void SelectDifficulty(AiDifficulty value)
    {
        difficulty = value;
        for (int i = 0; i < difficultyButtons.Length; i++)
            difficultyButtons[i].GetComponent<Image>().color = i == (int)value ? UiFactory.AccentButton : UiFactory.ButtonColor;
        difficultyInfo.text = value switch
        {
            AiDifficulty.Easy => "Easy — the computer expands slowly and attacks with small groups late in the game. Good for learning.",
            AiDifficulty.Hard => "Hard — the computer gathers faster, builds a bigger army and attacks early and often.",
            _ => "Normal — a balanced opponent that builds an economy, defends its base and sends regular attack waves."
        };
    }

    private void RefreshRooms()
    {
        if (roomList == null || lobby == null) return;
        foreach (GameObject row in roomRows) Destroy(row);
        roomRows.Clear();
        if (!loading) lobbyStatus.text = lobby.Status;
        int index = 0;
        foreach (SessionInfo session in lobby.Sessions)
        {
            if (index >= 4) break;
            string name = session.Name;
            GameObject row = UiFactory.Panel(roomList, "Room " + name, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(10, -10 - index * 54), new Vector2(660, 48), new Color(0.10f, 0.16f, 0.22f, 1f));
            UiFactory.Label(row.transform, $"{name}   ({session.PlayerCount}/{session.MaxPlayers})", new Vector2(16, 0), new Vector2(460, 48), 20, UiFactory.Ink);
            UiFactory.Button(row.transform, "JOIN", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(140, 38),
                () => JoinRoom(name), UiFactory.AccentButton, 19);
            roomRows.Add(row);
            index++;
        }
    }

    private void OnDestroy()
    {
        if (lobby != null) lobby.Changed -= RefreshRooms;
        QualitySettings.vSyncCount = previousVSync;
        Application.targetFrameRate = previousFrameRate;
    }
}
