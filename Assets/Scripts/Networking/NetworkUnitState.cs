using Fusion;
using UnityEngine;

[RequireComponent(typeof(UnitHealth))]
public sealed class NetworkUnitState : NetworkBehaviour
{
    [Networked] public int Health { get; private set; }
    [Networked] public int MaxHealth { get; private set; }
    [Networked] private NetworkBool Aiming { get; set; }
    private UnitHealth health;
    private RangedCombat ranged;
    private ArcherAim aim;
    public override void Spawned()
    {
        health = GetComponent<UnitHealth>();
        ranged = GetComponent<RangedCombat>();
        aim = GetComponent<ArcherAim>();
        if (HasStateAuthority) { Health = health.CurrentHealth; MaxHealth = health.MaxHealth; }
        else ApplyReplicatedHealth();
    }
    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority) return;
        Health = health.CurrentHealth;
        MaxHealth = health.MaxHealth;
        Aiming = ranged != null && ranged.IsAiming;
    }
    public override void Render()
    {
        if (HasStateAuthority) return;
        ApplyReplicatedHealth();
        aim?.SetAiming(Aiming);
    }
    // MaxHealth is 0 until the first host tick; keep the prefab maximum until then.
    private void ApplyReplicatedHealth() => health.ApplyNetworkHealth(Health, MaxHealth > 0 ? MaxHealth : health.MaxHealth);
    public void PlayMelee()
    {
        if (HasStateAuthority) RPC_Melee();
    }
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_Melee()
    {
        if (!HasStateAuthority && RTSFogOfWar.LocallyVisible(gameObject)) GetComponent<SwordAttackAnimation>()?.PlayAttack();
    }
    public void PlayGather(ResourceType type)
    {
        if (HasStateAuthority) RPC_Gather((byte)type);
    }
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_Gather(byte type) => GameAudio.PlayGather((ResourceType)type, transform.position, gameObject);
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
