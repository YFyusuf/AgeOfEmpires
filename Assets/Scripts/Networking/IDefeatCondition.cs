using Fusion;

// Strategy for "has this player lost?". NetworkMatchOutcome only asks the question, so the rule
// can change (e.g. back to "all core buildings") without touching the networking/UI code.
public interface IDefeatCondition
{
    // True once the player still owns what keeps them in the game.
    bool IsAlive(NetworkRunner runner, PlayerRef player);
    // Shown on the result screen.
    string DefeatReason { get; }
    string VictoryReason { get; }
}
