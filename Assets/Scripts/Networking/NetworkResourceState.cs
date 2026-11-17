using Fusion;
using UnityEngine;

[RequireComponent(typeof(ResourceNode))]
public sealed class NetworkResourceState : NetworkBehaviour
{
    [Networked] public int Remaining { get; private set; }
    private ResourceNode node;
    public override void Spawned()
    {
        node = GetComponent<ResourceNode>();
        if (HasStateAuthority) Remaining = node.amount;
        else node.amount = Remaining;
    }
    public override void FixedUpdateNetwork() { if (HasStateAuthority) Remaining = node.amount; }
    public override void Render() { if (!HasStateAuthority) node.amount = Remaining; }
}
