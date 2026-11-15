
using UnityEngine;
using UnityEngine.InputSystem;

public class UnitCombat : MonoBehaviour
{
    [SerializeField] private int attackDamage = 20;
    [SerializeField] private float attackRange = 2.5f;
    [SerializeField] private float attackCooldown = 1.5f;

    private float nextAttackTime;
    private UnitTeam myTeam;
    private SwordAttackAnimation swordAnimation;

    private void Awake()
    {
        myTeam = GetComponent<UnitTeam>();
        swordAnimation = GetComponent<SwordAttackAnimation>();
    }

    private void Update()
    {
        // Temporary J test
        if (gameObject.name != "Soldier")
            return;

        if (Keyboard.current != null &&
            Keyboard.current.jKey.wasPressedThisFrame)
        {
            GameObject enemy = GameObject.Find("EnemySoldier");

            if (enemy != null &&
                enemy.TryGetComponent(out UnitHealth health))
            {
                Attack(health);
            }
        }
    }

    public void Attack(UnitHealth target)
    {
        if (target == null || myTeam == null)
            return;

        UnitTeam targetTeam = target.GetComponent<UnitTeam>();

        if (!myTeam.IsEnemy(targetTeam))
            return;

        float distance = Vector3.Distance(
            transform.position,
            target.transform.position
        );

        if (distance > attackRange)
            return;

        if (Time.time < nextAttackTime)
            return;

        // Kılıç sallama animasyonunu başlat
        if (swordAnimation != null)
            swordAnimation.PlayAttack();

        target.TakeDamage(attackDamage);

        nextAttackTime = Time.time + attackCooldown;

        Debug.Log(
            $"{gameObject.name} kılıçla saldırdı! Hasar: {attackDamage}"
        );
    }
}
