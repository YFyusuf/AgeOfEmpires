
using UnityEngine;

public class BuildCommand : IUnitCommand
{
    private readonly BuildingConstruction builder;
    private readonly Building building;

    public BuildCommand(
        BuildingConstruction builder,
        Building building)
    {
        this.builder = builder;
        this.building = building;
    }

    public void Execute()
    {
        if (builder == null || building == null)
            return;

        if (building.isBuilt)
            return;

        builder.Build(building);
    }
}
