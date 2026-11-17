using Fusion;
using UnityEngine;

[RequireComponent(typeof(Building))]
public sealed class NetworkHouseConstruction : NetworkBehaviour
{
    [Networked] private NetworkBool Built { get; set; }
    [Networked] private NetworkBool Started { get; set; }
    private Building building;
    private bool animationStarted;
    public override void Spawned() { building = GetComponent<Building>(); }
    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority) return;
        Built = building.isBuilt;
        Started = building.constructionStarted;
    }
    public override void Render()
    {
        if (HasStateAuthority) return;
        if (Built)
        {
            bool completedNow = !building.isBuilt;
            building.ApplyCompletedVisuals();
            building.isBuilt = true;
            building.constructionStarted = false;
            if (completedNow) { GetComponent<FogEntity>()?.RefreshVisuals(); FogEntity.NotifyStructureChanged(); }
        }
        else if (Started && !animationStarted)
        {
            building.constructionStarted = true;
            building.BeginConstructionAnimation();
            animationStarted = true;
        }
    }
}
