
using UnityEngine;
using System.Collections;

[RequireComponent(typeof(UnitTeam))]
public class RangedCombat : MonoBehaviour
{
    [SerializeField] private GameObject arrowPrefab;
    [SerializeField] private int attackDamage = 15;
    [SerializeField] private float attackRange = 10f;
    [SerializeField] private float attackCooldown = 2f;
    [SerializeField] private float arrowSpawnHeight = 1.5f;
    [SerializeField] private float aimDuration = 0.4f;

    private UnitTeam myTeam;
    private ArcherAim archerAim;
    private float nextAttackTime;
    private bool isAttacking;

    private void Awake()
    {
        myTeam = GetComponent<UnitTeam>();
        archerAim = GetComponent<ArcherAim>();
    }

    public void Attack(UnitHealth target)
    {
        if (target == null || arrowPrefab == null || isAttacking)
            return;

        UnitTeam targetTeam = target.GetComponent<UnitTeam>();

        if (!myTeam.IsEnemy(targetTeam))
            return;

        float distance = Vector3.Distance(
            transform.position,
            target.transform.position
        );

        if (distance > attackRange || Time.time < nextAttackTime)
            return;

        StartCoroutine(ShootArrow(target));
    }

    private IEnumerator ShootArrow(UnitHealth target)
    {
        isAttacking = true;

        // Düşmana dön
        Vector3 direction =
            target.transform.position - transform.position;

        direction.y = 0f;

        if (direction.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(direction);

        // Yayı kaldır
        if (archerAim != null)
            archerAim.SetAiming(true);

        // Kolun kalkmasını bekle
        yield return new WaitForSeconds(aimDuration);

        if (target != null)
        {
            UnitTeam targetTeam = target.GetComponent<UnitTeam>();

            float distance = Vector3.Distance(
                transform.position,
                target.transform.position
            );

            if (myTeam.IsEnemy(targetTeam) && distance <= attackRange)
            {
                Vector3 spawnPosition =
                    transform.position + Vector3.up * arrowSpawnHeight;

                GameObject arrow = Instantiate(
                    arrowPrefab,
                    spawnPosition,
                    Quaternion.identity
                );

                ArrowProjectile projectile =
                    arrow.GetComponent<ArrowProjectile>();

                if (projectile != null)
                {
                    projectile.Initialize(target, attackDamage);
                    Debug.Log($"{gameObject.name} ok fırlattı!");
                }
                else
                {
                    Debug.LogError(
                        "Arrow prefab üzerinde ArrowProjectile bulunamadı!"
                    );
                    Destroy(arrow);
                }
            }
        }

        // Yayı indir
        if (archerAim != null)
            archerAim.SetAiming(false);

        nextAttackTime = Time.time + attackCooldown;
        isAttacking = false;
    }
}
