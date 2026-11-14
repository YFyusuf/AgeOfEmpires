
using UnityEngine;

public class ProduceUnitCommand : IUnitCommand
{
    private readonly UnitProduction production;
    private readonly UnitData unitData;

    public ProduceUnitCommand(
        UnitProduction production,
        UnitData unitData)
    {
        this.production = production;
        this.unitData = unitData;
    }

    public void Execute()
    {
        if (production == null || unitData == null)
        {
            Debug.LogWarning("Invalid production command.");
            return;
        }

        bool success = production.TryQueueUnit(unitData);

        if (!success)
        {
            Debug.LogWarning(
                $"Could not queue {unitData.unitName}."
            );
        }
    }
}
