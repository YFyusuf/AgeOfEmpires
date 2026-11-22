
using UnityEngine;
using Fusion;

[RequireComponent(typeof(UnitMovement))]
[RequireComponent(typeof(UnitCombat))]
[RequireComponent(typeof(UnitTeam))]
public class AttackTarget : MonoBehaviour
{
    [SerializeField] private float attackRange = 2.5f;
    [SerializeField] private float updateInterval = 0.2f;

    private UnitMovement movement;
    private UnitCombat combat;
    private RangedCombat ranged;
    private NetworkObject networkObject;
    private bool HasAuthority => networkObject == null || (networkObject.IsValid && networkObject.HasStateAuthority);
    private float EffectiveRange => ranged != null ? ranged.Range : (combat != null ? combat.Range : attackRange);
    private UnitTeam myTeam;

    private UnitHealth target;
    private bool pursuing;
    public bool HasTarget => target != null;
    public UnitHealth Target => target;
    private float nextUpdateTime;

    private void Awake()
    {
        networkObject = GetComponent<NetworkObject>();
        ranged = GetComponent<RangedCombat>();
        movement = GetComponent<UnitMovement>();
        combat = GetComponent<UnitCombat>();
        myTeam = GetComponent<UnitTeam>();
    }

    public void SetTarget(UnitHealth newTarget)
    {
        newTarget = CombatTargeting.Resolve(newTarget); // a garrisoned archer is attacked through its tower
        if (!HasAuthority || newTarget == null || newTarget.CurrentHealth <= 0)
            return;

        UnitTeam targetTeam = newTarget.GetComponent<UnitTeam>();

        if (!myTeam.IsEnemy(targetTeam) || !RTSFogOfWar.CanSee(gameObject, newTarget.gameObject))
            return;

        GetComponent<ResourceGathering>()?.CancelGathering();
        if (target != newTarget) ranged?.CancelAttack();
        target = newTarget;
        pursuing = true;
        nextUpdateTime = 0f;

        Debug.Log($"{gameObject.name} targeted: {target.name}");
    }

    public void CancelAttack()
    {
        if (pursuing && HasAuthority) movement.Stop();
        pursuing = false;
        target = null;
        ranged?.CancelAttack();
    }

    private void Update()
    {
        if (!HasAuthority) return;
        // Nothing to do (also lets other systems, e.g. a tower volley, use this unit's bow without being cancelled).
        if (target == null && !pursuing) return;
        if (target != null) target = CombatTargeting.Resolve(target); // the target may have entered a tower
        if (target == null || target.CurrentHealth <= 0 || !myTeam.IsEnemy(target.GetComponent<UnitTeam>()) ||
            !RTSFogOfWar.CanSee(gameObject, target.gameObject) || (GetComponent<NetworkUnitMovement>() != null && !GetComponent<NetworkUnitMovement>().CanPursue(target)))
        { if (target != null) movement.Stop(); CancelAttack(); return; }

        if (Time.time < nextUpdateTime)
            return;

        nextUpdateTime = Time.time + updateInterval;

        float distance = CombatGeometry.DistanceTo(transform.position, target);

        if (distance > EffectiveRange)
        {
            // Buildings: walk to the nearest edge (the centre is inside the building).
            movement.MoveTo(
                CombatGeometry.ApproachPoint(transform.position, target),
                target.IsStructure ? 0.3f : EffectiveRange * 0.8f
            );
        }
        else
        {
            movement.Stop();
            if (ranged != null) ranged.Attack(target);
            else combat.Attack(target);
        }
    }
}
