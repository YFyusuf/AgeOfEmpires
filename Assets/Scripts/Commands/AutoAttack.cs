
using UnityEngine;
using Fusion;

[RequireComponent(typeof(UnitTeam))]
public class AutoAttack : MonoBehaviour
{
    [SerializeField] private float detectionRange = 10f;
    [SerializeField] private float scanInterval = 0.5f;

    private UnitCombat meleeCombat;
    private RangedCombat rangedCombat;
    private AttackTarget attackTarget;
    private UnitMovement movement;
    private UnitTeam myTeam;
    private ResourceGathering gathering;
    private BuildingConstruction construction;

    private NetworkObject networkObject;
    private float nextScanTime;

    private void Awake()
    {
        networkObject = GetComponent<NetworkObject>();
        meleeCombat = GetComponent<UnitCombat>();
        rangedCombat = GetComponent<RangedCombat>();
        attackTarget = GetComponent<AttackTarget>();
        movement = GetComponent<UnitMovement>();
        myTeam = GetComponent<UnitTeam>();
        gathering = GetComponent<ResourceGathering>();
        construction = GetComponent<BuildingConstruction>();
    }

    private void Update()
    {
        if (networkObject != null && (!networkObject.IsValid || !networkObject.HasStateAuthority)) return;
        if (GetComponent<UnitHealth>()?.CurrentHealth <= 0) return;
        if (Time.time < nextScanTime)
            return;

        nextScanTime = Time.time + scanInterval;

        if ((meleeCombat == null && rangedCombat == null) ||
            attackTarget == null ||
            movement == null)
            return;

        // Keep the current target while a manual or automatic attack is running.
        if (attackTarget.HasTarget)
            return;

        // Workers and Builders can fight, but they don't drop their job to look for one.
        if ((gathering != null && gathering.IsGathering) || (construction != null && construction.IsConstructing))
            return;

        // Do not interrupt a move order given by the player.
        if (!movement.IsWithinStoppingDistance() && !(GetComponent<NetworkUnitMovement>()?.IsAutoPatrolling ?? false))
            return;

        UnitHealth target = FindNearestEnemy();

        if (target != null)
        {
            attackTarget.SetTarget(target);
        }
    }

    // Nearest enemy element: soldier, archer tower, Stronghold or any other building.
    private UnitHealth FindNearestEnemy()
    {
        NetworkUnitMovement network = GetComponent<NetworkUnitMovement>();
        return CombatTargeting.FindNearestEnemy(gameObject, transform.position, detectionRange,
            candidate => network == null || network.CanPursue(candidate));
    }
}
