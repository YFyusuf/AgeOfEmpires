
using UnityEngine;

[RequireComponent(typeof(UnitMovement))]
[RequireComponent(typeof(UnitCombat))]
[RequireComponent(typeof(UnitTeam))]
public class AttackTarget : MonoBehaviour
{
    [SerializeField] private float attackRange = 2.5f;
    [SerializeField] private float updateInterval = 0.2f;

    private UnitMovement movement;
    private UnitCombat combat;
    private UnitTeam myTeam;

    private UnitHealth target;
    public bool HasTarget => target != null;
    private float nextUpdateTime;

    private void Awake()
    {
        movement = GetComponent<UnitMovement>();
        combat = GetComponent<UnitCombat>();
        myTeam = GetComponent<UnitTeam>();
    }

    public void SetTarget(UnitHealth newTarget)
    {
        if (newTarget == null)
            return;

        UnitTeam targetTeam = newTarget.GetComponent<UnitTeam>();

        if (!myTeam.IsEnemy(targetTeam))
            return;

        target = newTarget;
        nextUpdateTime = 0f;

        Debug.Log($"{gameObject.name} hedef aldı: {target.name}");
    }

    public void CancelAttack()
    {
        target = null;
    }

    private void Update()
    {
        if (target == null)
            return;

        if (Time.time < nextUpdateTime)
            return;

        nextUpdateTime = Time.time + updateInterval;

        float distance = Vector3.Distance(
            transform.position,
            target.transform.position
        );

        if (distance > attackRange)
        {
            movement.MoveTo(
                target.transform.position,
                attackRange * 0.8f
            );
        }
        else
        {
            movement.Stop();
            combat.Attack(target);
        }
    }
}
