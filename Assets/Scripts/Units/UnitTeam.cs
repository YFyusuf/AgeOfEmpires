
using UnityEngine;

public class UnitTeam : MonoBehaviour
{
    [SerializeField] private int teamId = 1;

    public int TeamId => teamId;

    public bool IsEnemy(UnitTeam other)
    {
        if (other == null)
            return false;

        return teamId != other.teamId;
    }
}
