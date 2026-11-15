
using UnityEngine;

[CreateAssetMenu(
    fileName = "NewUnitData",
    menuName = "RTS/Unit Data"
)]
public class UnitData : ScriptableObject
{
    [Header("Unit Information")]
    public string unitName;

    [SerializeField] private string displayName;

    public string DisplayName =>
        string.IsNullOrWhiteSpace(displayName)
            ? unitName
            : displayName;

    [Header("Production")]
    public GameObject unitPrefab;
    public ResourceType costType;
    [Min(0)] public int costAmount = 50;
    [Min(0.1f)] public float productionTime = 5f;
}
