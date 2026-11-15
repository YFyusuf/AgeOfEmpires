
using System;
using UnityEngine;

public class UnitHealth : MonoBehaviour
{
    [SerializeField] private int maxHealth = 100;

    private int currentHealth;

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;

    public event Action<int, int> OnHealthChanged;

    private void Awake()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = maxHealth;
    }

    public void TakeDamage(int damage)
    {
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

    private void Die()
    {
        Debug.Log($"{gameObject.name} öldü!");
        Destroy(gameObject);
    }
}
