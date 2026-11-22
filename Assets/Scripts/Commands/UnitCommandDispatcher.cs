
using UnityEngine;

public class UnitCommandDispatcher : MonoBehaviour
{
    public void ExecuteMove(
        UnitSelection unit,
        Vector3 destination)
    {
        if (unit == null || !unit.CanLocalPlayerControl)
            return;

        // Network birimleri hareket istegini
        // yetkili oyuncu uzerinden Host'a gonderir.
        NetworkUnitMovement networkMovement =
            unit.GetComponent<NetworkUnitMovement>();

        if (networkMovement != null)
        {
            networkMovement.RequestMove(destination);
            return;
        }

        // Normal tek oyunculu birimler eskisi gibi calisir.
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
        if (unit == null || !unit.CanLocalPlayerControl)
            return;

        if (resource != null && !RTSFogOfWar.LocallyVisible(resource.gameObject)) return;
        if (target != null && !RTSFogOfWar.LocallyVisible(target.gameObject)) return;
        NetworkUnitMovement network = unit.GetComponent<NetworkUnitMovement>();
        if (network != null && network.Object != null && network.Object.IsValid)
        {
            if (resource != null) network.RequestGather(resource);
            else if (target != null) network.RequestAttack(target);
            else network.RequestMove(destination);
            return;
        }

        UnitMovement movement =
            unit.GetComponent<UnitMovement>();

        ResourceGathering gathering =
            unit.GetComponent<ResourceGathering>();

        UnitCombat combat =
            unit.GetComponent<UnitCombat>();

        RangedCombat ranged =
            unit.GetComponent<RangedCombat>();

        UnitTeam myTeam =
            unit.GetComponent<UnitTeam>();

        IUnitCommand command = null;

        if (target != null &&
            (combat != null || ranged != null) &&
            myTeam != null &&
            myTeam.IsEnemy(target.GetComponent<UnitTeam>()))
        {
            command = new AttackCommand(
                movement,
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
        else
        {
            ExecuteMove(unit, destination);
            return;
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
