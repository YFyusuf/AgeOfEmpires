
using UnityEngine;

public class AttackCommand : IUnitCommand
{
    private readonly UnitMovement movement;
    private readonly UnitHealth target;

    public AttackCommand(UnitMovement movement, UnitHealth target)
    {
        this.movement = movement;
        this.target = target;
    }

    public AttackCommand(
        UnitMovement movement,
        UnitCombat combat,
        UnitHealth target) : this(movement, target)
    {
    }

    public void Execute()
    {
        if (movement == null ||
            target == null)
            return;

        AttackTarget attackTarget =
            movement.GetComponent<AttackTarget>();

        if (attackTarget == null)
        {
            Debug.LogWarning(
                $"{movement.gameObject.name} has no AttackTarget component."
            );
            return;
        }

        attackTarget.SetTarget(target);

        Debug.Log(
            $"Attack command: {movement.gameObject.name} -> {target.gameObject.name}"
        );
    }
}
