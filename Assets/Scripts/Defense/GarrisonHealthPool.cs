using UnityEngine;

// A tower's health IS its garrison: maximum = sum of the sheltered archers' maximum health,
// current = sum of their current health (3 archers -> 3 archers' worth of health).
// Hits on the tower are passed to the archers inside, first archer first; leftover damage spills over.
// When the last archer dies the tower has no health left and ArcherTower removes it (destroyed).
[RequireComponent(typeof(ArcherTower))]
[RequireComponent(typeof(UnitHealth))]
public sealed class GarrisonHealthPool : MonoBehaviour, IDamageRedirect
{
    private ArcherTower tower;
    private UnitHealth health;

    private void Awake()
    {
        tower = GetComponent<ArcherTower>();
        health = GetComponent<UnitHealth>();
    }

    // Host only (UnitHealth calls redirects only on the state authority).
    public bool TryAbsorb(int damage)
    {
        int remaining = damage;
        // Copy: an archer may die (and leave the list) while we iterate.
        UnitHealth[] inside = new UnitHealth[tower.Occupants.Count];
        for (int i = 0; i < inside.Length; i++) inside[i] = tower.Occupants[i];
        foreach (UnitHealth archer in inside)
        {
            if (remaining <= 0) break;
            if (archer == null || archer.CurrentHealth <= 0) continue;
            int hit = Mathf.Min(remaining, archer.CurrentHealth);
            archer.TakeDamage(hit);
            remaining -= hit;
        }
        Refresh();
        return true; // the tower's own number is always derived, never reduced directly
    }

    private void LateUpdate() => Refresh();

    private void Refresh()
    {
        int current = 0, maximum = 0;
        foreach (UnitHealth archer in tower.Occupants)
        {
            if (archer == null || archer.CurrentHealth <= 0) continue;
            current += archer.CurrentHealth;
            maximum += archer.MaxHealth;
        }
        health.SetPool(current, maximum); // ignored on replicas; they receive the Host's numbers
    }
}
