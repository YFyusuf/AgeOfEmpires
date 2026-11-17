
using UnityEngine;
using Fusion;

public class UnitTeam : MonoBehaviour
{
    [SerializeField] private int teamId = 1;

    public int TeamId => teamId;

    public bool IsEnemy(UnitTeam other)
    {
        if (other == null)
            return false;

        NetworkObject mine = GetComponent<NetworkObject>();
        NetworkObject theirs = other.GetComponent<NetworkObject>();
        if (mine != null && theirs != null)
            return mine.IsValid && theirs.IsValid && mine.Runner == theirs.Runner &&
                   mine.InputAuthority != PlayerRef.None && theirs.InputAuthority != PlayerRef.None &&
                   mine.InputAuthority != theirs.InputAuthority;
        return teamId != other.teamId;
    }
}
