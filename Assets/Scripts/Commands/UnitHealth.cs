
using System;
using UnityEngine;
using Fusion;

public class UnitHealth : MonoBehaviour
{
    [SerializeField] private int maxHealth = 100;

    private int currentHealth;
    private NetworkObject networkObject;

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;

    public event Action<int, int> OnHealthChanged;

    private void Awake()
    {
        networkObject = GetComponent<NetworkObject>();
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = maxHealth;
    }

    public void TakeDamage(int damage)
    {
        if (networkObject != null && (!networkObject.IsValid || !networkObject.HasStateAuthority)) return;
        if (damage <= 0 || currentHealth <= 0)
            return;

        currentHealth = Mathf.Max(
            0,
            currentHealth - damage
        );

        OnHealthChanged?.Invoke(
            currentHealth,
            maxHealth
        );

        Debug.Log(
            $"{gameObject.name}: {currentHealth}/{maxHealth} HP"
        );

        if (currentHealth == 0)
            Die();
    }
    [ContextMenu("Test Damage -25")]
    private void TestDamage()
    {
        TakeDamage(25);
    }

    public void ApplyNetworkHealth(int value)
    {
        if (networkObject == null || !networkObject.IsValid || networkObject.HasStateAuthority) return;
        value = Mathf.Clamp(value, 0, maxHealth);
        if (currentHealth == value) return;
        currentHealth = value;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void Die()
    {
        Debug.Log($"{gameObject.name} öldü!");
        GetComponent<ResourceGathering>()?.CancelGathering();
        GetComponent<AttackTarget>()?.CancelAttack();
        GetComponent<RangedCombat>()?.CancelAttack();
        GetComponent<BuildingConstruction>()?.CancelConstruction();
        GetComponent<UnitSelection>()?.Deselect();
        if (networkObject != null && networkObject.IsValid)
        {
            NetworkPlayerEconomy.Find(networkObject.Runner, networkObject.InputAuthority)?.ReleasePopulation();
            networkObject.Runner.Despawn(networkObject);
        }
        else Destroy(gameObject);
    }
}
