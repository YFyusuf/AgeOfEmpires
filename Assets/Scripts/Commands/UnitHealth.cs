using System;
using UnityEngine;
using Fusion;

public class UnitHealth : MonoBehaviour
{
    [SerializeField] private int maxHealth = 100;

    private int currentHealth;
    private NetworkObject networkObject;
    private bool structure;
    private IDamageRedirect damageRedirect;

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;
    // Buildings reuse this component for health/damage/death; they have no UnitSelection.
    public bool IsStructure => structure;

    public event Action<int, int> OnHealthChanged;

    private bool HasAuthority => networkObject == null || (networkObject.IsValid && networkObject.HasStateAuthority);

    private void Awake()
    {
        networkObject = GetComponent<NetworkObject>();
        structure = GetComponent<UnitSelection>() == null;
        damageRedirect = GetComponent<IDamageRedirect>();
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = maxHealth;
    }

    public void TakeDamage(int damage)
    {
        if (networkObject != null && (!networkObject.IsValid || !networkObject.HasStateAuthority)) return;
        if (damage <= 0 || currentHealth <= 0)
            return;

        // e.g. an archer tower passes the hit on to the archers garrisoned inside it.
        if (damageRedirect != null && damageRedirect.TryAbsorb(damage))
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

    // Host-side: changes the maximum (e.g. a Stronghold level adds a building). healBy restores the new part.
    public void SetMaximum(int newMaximum, int healBy)
    {
        if (!HasAuthority || currentHealth <= 0) return;
        maxHealth = Mathf.Max(1, newMaximum);
        currentHealth = Mathf.Clamp(currentHealth + Mathf.Max(0, healBy), 0, maxHealth);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    // Host-side: health owned by another model (e.g. a tower = sum of its garrison). Never kills by itself;
    // the owner of the pool decides when the object is removed.
    public void SetPool(int current, int maximum)
    {
        if (!HasAuthority) return;
        maximum = Mathf.Max(1, maximum);
        current = Mathf.Clamp(current, 0, maximum);
        if (current == currentHealth && maximum == maxHealth) return;
        maxHealth = maximum;
        currentHealth = current;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void ApplyNetworkHealth(int value) => ApplyNetworkHealth(value, maxHealth);

    public void ApplyNetworkHealth(int value, int maximum)
    {
        if (networkObject == null || !networkObject.IsValid || networkObject.HasStateAuthority) return;
        maximum = Mathf.Max(1, maximum);
        value = Mathf.Clamp(value, 0, maximum);
        if (currentHealth == value && maxHealth == maximum) return;
        currentHealth = value;
        maxHealth = maximum;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void Die()
    {
        Debug.Log($"{gameObject.name} died.");
        GetComponent<ResourceGathering>()?.CancelGathering();
        GetComponent<AttackTarget>()?.CancelAttack();
        GetComponent<RangedCombat>()?.CancelAttack();
        GetComponent<BuildingConstruction>()?.CancelConstruction();
        GetComponent<UnitSelection>()?.Deselect();
        if (structure)
        {
            BuildingSelection selection = GetComponentInChildren<BuildingSelection>();
            if (selection != null && selection.IsSelected) selection.Deselect();
            GetComponent<Building>()?.HandleDestroyed();
        }
        if (networkObject != null && networkObject.IsValid)
        {
            if (!structure)
                NetworkPlayerEconomy.Find(networkObject.Runner, networkObject.InputAuthority)?.ReleasePopulation();
            networkObject.Runner.Despawn(networkObject);
        }
        else Destroy(gameObject);
    }
}
