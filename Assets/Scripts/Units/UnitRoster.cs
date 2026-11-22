using Fusion;

public enum RTSUnitKind { Worker, Builder, Soldier, Archer, Cavalry }

// Counts existing living instances only; never reads the production queue or fog visibility.
public readonly struct UnitRoster
{
    public readonly int Workers, Builders, Soldiers, Archers, Cavalry;
    public int Total => Workers + Builders + Soldiers + Archers + Cavalry;
    public int Military => Soldiers + Archers + Cavalry;
    public UnitRoster(int workers, int builders, int soldiers, int archers, int cavalry = 0)
    { Workers = workers; Builders = builders; Soldiers = soldiers; Archers = archers; Cavalry = cavalry; }
    public int this[RTSUnitKind kind] => kind switch
    {
        RTSUnitKind.Worker => Workers, RTSUnitKind.Builder => Builders, RTSUnitKind.Soldier => Soldiers,
        RTSUnitKind.Archer => Archers, RTSUnitKind.Cavalry => Cavalry, _ => 0
    };
    public static UnitRoster Capture(NetworkRunner runner, PlayerRef owner, int offlineTeamId = 1)
    {
        int workers = 0, builders = 0, soldiers = 0, archers = 0, cavalry = 0;
        bool online = runner != null && runner.IsRunning;
        foreach (UnitSelection unit in UnitSelection.ActiveUnits)
        {
            if (unit == null || !unit.isActiveAndEnabled || unit.Data == null) continue;
            UnitHealth health = unit.GetComponent<UnitHealth>();
            if (health == null || health.CurrentHealth <= 0) continue;
            NetworkObject network = unit.NetworkObject;
            if (online)
            {
                if (network == null || !network.IsValid || network.Runner != runner || network.InputAuthority != owner) continue;
            }
            else
            {
                if (network != null) continue;
                UnitTeam team = unit.GetComponent<UnitTeam>();
                if (team != null && team.TeamId != offlineTeamId) continue;
            }
            switch (unit.Data.unitName)
            {
                case "Worker": workers++; break;
                case "Builder": builders++; break;
                case "Soldier": soldiers++; break;
                case "Archer": archers++; break;
                case "Cavalry": cavalry++; break;
            }
        }
        return new UnitRoster(workers, builders, soldiers, archers, cavalry);
    }
}
