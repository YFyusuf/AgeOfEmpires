
using UnityEngine;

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

    private float nextScanTime;

    private void Awake()
    {
        meleeCombat = GetComponent<UnitCombat>();
        rangedCombat = GetComponent<RangedCombat>();
        attackTarget = GetComponent<AttackTarget>();
        movement = GetComponent<UnitMovement>();
        myTeam = GetComponent<UnitTeam>();
    }

    private void Update()
    {
        if (Time.time < nextScanTime)
            return;

        nextScanTime = Time.time + scanInterval;

        // Archer: mevcut menzilli saldiri davranisini koru.
        if (rangedCombat != null)
        {
            UnitHealth rangedTarget = FindNearestEnemy();

            if (rangedTarget != null)
                rangedCombat.Attack(rangedTarget);

            return;
        }

        if (meleeCombat == null ||
            attackTarget == null ||
            movement == null)
            return;

        // Manuel veya otomatik bir saldiri zaten suruyorsa
        // mevcut hedefi degistirme.
        if (attackTarget.HasTarget)
            return;

        // Oyuncunun verdigi hareket emrini bozma.
        if (!movement.IsWithinStoppingDistance())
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
            if (unit == null || unit.gameObject == gameObject)
                continue;

            UnitTeam otherTeam = unit.GetComponent<UnitTeam>();

            if (!myTeam.IsEnemy(otherTeam))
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
