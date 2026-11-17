
using UnityEngine;
using Fusion;
using UnityEngine.InputSystem;

public class UnitCombat : MonoBehaviour
{
    [SerializeField] private int attackDamage = 20;
    [SerializeField] private float attackRange = 2.5f;
    [SerializeField] private float attackCooldown = 1.5f;

    public float Range => attackRange;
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

        GetComponent<NetworkUnitState>()?.PlayMelee();
        target.TakeDamage(attackDamage);

        nextAttackTime = Time.time + attackCooldown;

        Debug.Log(
            $"{gameObject.name} kılıçla saldırdı! Hasar: {attackDamage}"
        );
    }
}
