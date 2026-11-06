
using UnityEngine;

public class MoveCommand : IUnitCommand
{
    private readonly UnitMovement movement;
    private readonly Vector3 destination;

    public MoveCommand(
        UnitMovement movement,
        Vector3 destination)
    {
        this.movement = movement;
        this.destination = destination;
    }

    public void Execute()
    {
        if (movement == null)
            return;

        ResourceGathering gathering =
            movement.GetComponent<ResourceGathering>();

        if (gathering != null)
        {
            gathering.MoveTo(destination);
        }
        else
        {
            movement.MoveTo(destination);
        }
    }
}
