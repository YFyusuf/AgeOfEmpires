
using UnityEngine;
using Fusion;
using UnityEngine.InputSystem;

public class UnitCombat : MonoBehaviour
{
    [SerializeField] private int attackDamage = 20;
    [SerializeField] private float attackRange = 2.5f;
    [SerializeField] private float attackCooldown = 1.5f;

    [Header("Counter Bonus")]
    [SerializeField] private UnitData bonusAgainst;
    [SerializeField, Min(1f)] private float bonusDamageMultiplier = 1.25f;

    public float Range => attackRange;
    public int AttackDamage => attackDamage;
    public float AttackCooldown => attackCooldown;
    public UnitData BonusAgainst => bonusAgainst;
    public float BonusDamageMultiplier => bonusDamageMultiplier;

    // Data-driven counter: e.g. Soldier deals +25% against units whose UnitData is Archer.
    public int DamageAgainst(UnitHealth target)
    {
        UnitSelection selection = target != null ? target.GetComponent<UnitSelection>() : null;
        bool bonus = bonusAgainst != null && selection != null && selection.Data == bonusAgainst;
        return bonus ? Mathf.RoundToInt(attackDamage * bonusDamageMultiplier) : attackDamage;
    }
    private NetworkObject networkObject;
    private float nextAttackTime;
    private UnitTeam myTeam;
    private SwordAttackAnimation swordAnimation;

    private void Awake()
    {
        networkObject = GetComponent<NetworkObject>();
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
        if (networkObject != null && (!networkObject.IsValid || !networkObject.HasStateAuthority)) return;
        if (target == null || target.CurrentHealth <= 0 || myTeam == null)
            return;

        UnitTeam targetTeam = target.GetComponent<UnitTeam>();

        if (!myTeam.IsEnemy(targetTeam) || !RTSFogOfWar.CanSee(gameObject, target.gameObject))
            return;

        float distance = CombatGeometry.DistanceTo(transform.position, target);

        if (distance > attackRange)
            return;

        if (Time.time < nextAttackTime)
            return;

        // Kılıç sallama animasyonunu başlat
        if (swordAnimation != null)
            swordAnimation.PlayAttack();

        GetComponent<NetworkUnitState>()?.PlayMelee();
        int damage = DamageAgainst(target);
        target.TakeDamage(damage);

        nextAttackTime = Time.time + attackCooldown;

        Debug.Log(
            $"{gameObject.name} kılıçla saldırdı! Hasar: {damage}"
        );
    }
}
