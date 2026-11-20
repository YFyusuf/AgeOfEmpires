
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
    }

    private void Update()
    {
        if (networkObject != null && (!networkObject.IsValid || !networkObject.HasStateAuthority)) return;
        if (GetComponent<UnitHealth>()?.CurrentHealth <= 0) return;
        if (Time.time < nextScanTime)
            return;

        nextScanTime = Time.time + scanInterval;

        if (meleeCombat == null ||
            attackTarget == null ||
            movement == null)
            return;

        // Manuel veya otomatik bir saldiri zaten suruyorsa
        // mevcut hedefi degistirme.
        if (attackTarget.HasTarget)
            return;

        // Oyuncunun verdigi hareket emrini bozma.
        if (!movement.IsWithinStoppingDistance() && !(GetComponent<NetworkUnitMovement>()?.IsAutoPatrolling ?? false))
            return;

        UnitHealth target = FindNearestEnemy();

        if (target != null)
        {
            attackTarget.SetTarget(target);
        }
    }

    private UnitHealth FindNearestEnemy()
    {
        UnitHealth[] units =
            FindObjectsByType<UnitHealth>(
                FindObjectsSortMode.None
            );

        UnitHealth nearestEnemy = null;
        float nearestDistance = detectionRange;

        foreach (UnitHealth unit in units)
        {
            // Only a GameObject's primary health component counts (guards against stray duplicates).
            if (unit == null || unit.CurrentHealth <= 0 || unit.gameObject == gameObject ||
                unit.GetComponent<UnitHealth>() != unit || unit.IsStructure) // buildings only on explicit orders
                continue;

            UnitTeam otherTeam = unit.GetComponent<UnitTeam>();

            if (!myTeam.IsEnemy(otherTeam) || !RTSFogOfWar.CanSee(gameObject, unit.gameObject) ||
                (GetComponent<NetworkUnitMovement>() != null && !GetComponent<NetworkUnitMovement>().CanPursue(unit)))
                continue;

            float distance = Vector3.Distance(
                transform.position,
                unit.transform.position
            );

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestEnemy = unit;
            }
        }

        return nearestEnemy;
    }
}
