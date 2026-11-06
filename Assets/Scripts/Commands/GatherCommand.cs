
using UnityEngine;

public class GatherCommand : IUnitCommand
{
    private readonly ResourceGathering gathering;
    private readonly ResourceNode resource;

    public GatherCommand(
        ResourceGathering gathering,
        ResourceNode resource)
    {
        this.gathering = gathering;
        this.resource = resource;
    }

    public void Execute()
    {
        if (gathering == null || resource == null)
            return;

        gathering.GatherResource(resource);
    }
}
