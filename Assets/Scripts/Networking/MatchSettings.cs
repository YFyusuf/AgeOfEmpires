using System.Collections.Generic;
using Fusion;

public enum MatchMode { None, VersusAI, HostRoom, JoinRoom }
public enum AiDifficulty { Easy, Normal, Hard }

// What the main menu asked for; consumed once by FusionSessionLauncher when the world scene starts.
public static class MatchSettings
{
    public const int MaxRoomNameLength = 24;

    // Every player must use the SAME Photon region, otherwise rooms are invisible to each other
    // (with an empty FixedRegion each game picks its own "best" region by ping).
    public const string PhotonRegion = "eu";

    public static Fusion.Photon.Realtime.FusionAppSettings PhotonSettings()
    {
        Fusion.Photon.Realtime.FusionAppSettings settings = Fusion.Photon.Realtime.PhotonAppSettings.Global.AppSettings.GetCopy();
        settings.FixedRegion = PhotonRegion;
        return settings;
    }

    public static MatchMode Mode { get; private set; }
    public static string RoomName { get; private set; } = "";
    public static AiDifficulty Difficulty { get; private set; } = AiDifficulty.Normal;
    public static bool HasRequest => Mode != MatchMode.None;

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Mode = MatchMode.None; RoomName = ""; Difficulty = AiDifficulty.Normal; }

    public static void RequestVersusAI(AiDifficulty difficulty) { Mode = MatchMode.VersusAI; Difficulty = difficulty; RoomName = ""; }
    public static void RequestHost(string room) { Mode = MatchMode.HostRoom; RoomName = CleanRoomName(room); }
    public static void RequestJoin(string room) { Mode = MatchMode.JoinRoom; RoomName = CleanRoomName(room); }

    // Called by the launcher once it has read the request.
    public static MatchMode Consume()
    {
        MatchMode mode = Mode;
        Mode = MatchMode.None;
        return mode;
    }

    // Room names are shown to other players and used as the Photon session name: keep them short and plain.
    public static string CleanRoomName(string room)
    {
        if (string.IsNullOrWhiteSpace(room)) return "";
        System.Text.StringBuilder clean = new();
        foreach (char c in room.Trim())
            if (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_')
                if (clean.Length < MaxRoomNameLength) clean.Append(c);
        return clean.ToString().Trim();
    }
}

// Everyone taking part in the match: connected players plus the computer opponent in a vs-AI game.
// The bot is a PlayerRef that never connects; it owns its objects through InputAuthority exactly like a
// human player, so ownership, fog, combat and defeat rules need no special cases.
public static class MatchPlayers
{
    public static PlayerRef Bot { get; private set; } = PlayerRef.None;
    public static bool HasBot => Bot != PlayerRef.None;

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Bot = PlayerRef.None;

    public static PlayerRef RegisterBot(NetworkRunner runner)
    {
        PlayerRef bot = PlayerRef.FromIndex(1);
        if (bot == runner.LocalPlayer) bot = PlayerRef.FromIndex(2);
        Bot = bot;
        return bot;
    }

    public static void Clear() => Bot = PlayerRef.None;

    public static bool IsBot(PlayerRef player) => HasBot && player == Bot;

    public static IEnumerable<PlayerRef> All(NetworkRunner runner)
    {
        if (runner == null) yield break;
        foreach (PlayerRef player in runner.ActivePlayers) yield return player;
        if (HasBot && runner.IsServer) yield return Bot;
    }

    public static int Count(NetworkRunner runner)
    {
        int count = 0;
        foreach (PlayerRef _ in All(runner)) count++;
        return count;
    }
}
