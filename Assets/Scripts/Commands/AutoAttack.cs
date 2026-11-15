
using UnityEngine;

[RequireComponent(typeof(UnitTeam))]
public class AutoAttack : MonoBehaviour
{
    [SerializeField] private float detectionRange = 10f;
    [SerializeField] private float scanInterval = 0.5f;

    private UnitCombat meleeCombat;
    private RangedCombat rangedCombat;
    private UnitTeam myTeam;
    private float nextScanTime;

    private void Awake()
    {
        meleeCombat = GetComponent<UnitCombat>();
        rangedCombat = GetComponent<RangedCombat>();
        myTeam = GetComponent<UnitTeam>();
    }

    private void Update()
    {
        if (Time.time < nextScanTime)
            return;

        nextScanTime = Time.time + scanInterval;

        UnitHealth target = FindNearestEnemy();

        if (target == null)
            return;

        if (rangedCombat != null)
        {
            rangedCombat.Attack(target);
        }
        else if (meleeCombat != null)
        {
            meleeCombat.Attack(target);
        }
    }

    private UnitHealth FindNearestEnemy()
    {
        UnitHealth[] units = FindObjectsByType<UnitHealth>(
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
