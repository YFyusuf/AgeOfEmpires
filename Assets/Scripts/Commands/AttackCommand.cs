
using UnityEngine;

public class AttackCommand : IUnitCommand
{
    private readonly UnitMovement movement;
    private readonly UnitCombat combat;
    private readonly UnitHealth target;

    public AttackCommand(
        UnitMovement movement,
        UnitCombat combat,
        UnitHealth target)
    {
        this.movement = movement;
        this.combat = combat;
        this.target = target;
    }

    public void Execute()
    {
        if (movement == null ||
            combat == null ||
            target == null)
            return;

        AttackTarget attackTarget =
            movement.GetComponent<AttackTarget>();

        if (attackTarget == null)
        {
            Debug.LogWarning(
                $"{movement.gameObject.name} üzerinde AttackTarget bulunamadı!"
            );
            return;
        }

        attackTarget.SetTarget(target);

        Debug.Log(
            $"Attack command: {movement.gameObject.name} -> {target.gameObject.name}"
        );
    }
}
