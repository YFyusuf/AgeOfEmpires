
using UnityEngine;

public class UnitCommandDispatcher : MonoBehaviour
{
    public void ExecuteMove(
        UnitSelection unit,
        Vector3 destination)
    {
        if (unit == null)
            return;

        UnitMovement movement =
            unit.GetComponent<UnitMovement>();

        if (movement == null)
            return;

        CancelAttack(unit);

        IUnitCommand command =
            new MoveCommand(movement, destination);

        command.Execute();
    }

    public void ExecuteInteraction(
        UnitSelection unit,
        ResourceNode resource,
        UnitHealth target,
        Vector3 destination)
    {
        if (unit == null)
            return;

        UnitMovement movement =
            unit.GetComponent<UnitMovement>();

        ResourceGathering gathering =
            unit.GetComponent<ResourceGathering>();

        UnitCombat combat =
            unit.GetComponent<UnitCombat>();

        UnitTeam myTeam =
            unit.GetComponent<UnitTeam>();

        IUnitCommand command = null;

        if (target != null &&
            combat != null &&
            myTeam != null &&
            myTeam.IsEnemy(target.GetComponent<UnitTeam>()))
        {
            command = new AttackCommand(
                movement,
                combat,
                target
            );
        }
        else if (resource != null && gathering != null)
        {
            command = new GatherCommand(
                gathering,
                resource
            );
        }
        else if (movement != null)
        {
            CancelAttack(unit);

            command = new MoveCommand(
                movement,
                destination
            );
        }

        command?.Execute();
    }

    private void CancelAttack(UnitSelection unit)
    {
        AttackTarget attackTarget =
            unit.GetComponent<AttackTarget>();

        if (attackTarget != null)
            attackTarget.CancelAttack();
    }
}
