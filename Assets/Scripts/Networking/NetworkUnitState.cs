using Fusion;
using UnityEngine;

[RequireComponent(typeof(UnitHealth))]
public sealed class NetworkUnitState : NetworkBehaviour
{
    [Networked] public int Health { get; private set; }
    [Networked] private NetworkBool Aiming { get; set; }
    private UnitHealth health;
    private RangedCombat ranged;
    private ArcherAim aim;
    public override void Spawned()
    {
        health = GetComponent<UnitHealth>();
        ranged = GetComponent<RangedCombat>();
        aim = GetComponent<ArcherAim>();
        if (HasStateAuthority) Health = health.CurrentHealth;
        else health.ApplyNetworkHealth(Health);
    }
    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority) return;
        Health = health.CurrentHealth;
        Aiming = ranged != null && ranged.IsAiming;
    }
    public override void Render()
    {
        if (HasStateAuthority) return;
        health.ApplyNetworkHealth(Health);
        aim?.SetAiming(Aiming);
    }
    public void PlayMelee()
    {
        if (HasStateAuthority) RPC_Melee();
    }
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_Melee()
    {
        if (!HasStateAuthority && RTSFogOfWar.LocallyVisible(gameObject)) GetComponent<SwordAttackAnimation>()?.PlayAttack();
    }
    public void PlayArrow(UnitHealth target, Vector3 position)
    {
        NetworkObject enemy = target.GetComponent<NetworkObject>();
        if (HasStateAuthority && enemy != null && enemy.IsValid) RPC_Arrow(enemy.Id, position);
    }
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_Arrow(NetworkId target, Vector3 position)
    {
        if (!HasStateAuthority && RTSFogOfWar.LocallyVisible(gameObject) && ranged != null && Runner.TryFindObject(target, out NetworkObject enemy))
            ranged.SpawnVisualArrow(enemy.GetComponent<UnitHealth>(), position);
    }
}
