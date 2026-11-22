using UnityEngine;

// The Stronghold is one network object but is made of one building per level
// (Level 1 main building, Level 2 additions, Level 3 additions).
// Every building adds the same share of health (the prefab's UnitHealth maximum).
// When health drops below a building's share, that building collapses (highest level first);
// the Stronghold falls together with its last building, so a Level 3 Stronghold needs all three destroyed.
// Visuals are derived only from replicated data (level + health), so Host and Client always agree.
[RequireComponent(typeof(UnitHealth))]
[RequireComponent(typeof(StrongholdLevelController))]
public sealed class StrongholdSegmentHealth : MonoBehaviour
{
    private UnitHealth health;
    private StrongholdLevelController levels;
    private StrongholdVisualController visuals;
    private int healthPerBuilding;
    private int healthLevel = 1;
    private int shownStanding = -1;

    public int HealthPerBuilding => healthPerBuilding;
    public int StandingBuildings => StandingFor(health.CurrentHealth, levels.CurrentLevel);

    private void Awake()
    {
        health = GetComponent<UnitHealth>();
        levels = GetComponent<StrongholdLevelController>();
        visuals = GetComponentInChildren<StrongholdVisualController>(true);
        healthPerBuilding = Mathf.Max(1, health.MaxHealth);
    }

    private void OnEnable()
    {
        health.OnHealthChanged += HandleHealthChanged;
        levels.OnLevelChanged += HandleLevelChanged;
    }

    private void OnDisable()
    {
        health.OnHealthChanged -= HandleHealthChanged;
        levels.OnLevelChanged -= HandleLevelChanged;
    }

    private void HandleLevelChanged(int level)
    {
        // Host only (SetMaximum ignores replicas): the new building arrives at full health.
        int added = Mathf.Max(0, level - healthLevel) * healthPerBuilding;
        health.SetMaximum(level * healthPerBuilding, added);
        healthLevel = level;
        shownStanding = -1; // ActivateUpToLevel just re-enabled every level; re-apply collapsed buildings.
        Refresh();
    }

    private void HandleHealthChanged(int current, int maximum) => Refresh();

    private void Refresh()
    {
        if (visuals == null) return;
        int level = levels.CurrentLevel;
        int standing = StandingFor(health.CurrentHealth, level);
        if (standing == shownStanding) return;
        shownStanding = standing;
        visuals.ShowStanding(level, standing);
        FogEntity.NotifyStructureChanged(); // fences / footprints follow the remaining buildings
    }

    private int StandingFor(int current, int level) =>
        Mathf.Clamp(Mathf.CeilToInt(current / (float)healthPerBuilding), 0, level);
}
