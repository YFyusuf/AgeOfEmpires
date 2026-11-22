
using UnityEngine;
using Fusion;
using System.Collections;

public class Building : MonoBehaviour
{
    [Header("Building Settings")]
    public string buildingName;
    public bool grantsPopulationCapacity = false;
    [Min(0)] public int populationCapacityBonus = 5;
    public ResourceType costType = ResourceType.Wood;
    public int buildCost = 100;
    [Tooltip("Resources paid on top of buildCost (e.g. Stone for a Catapult Tower).")]
    public ResourceCost extraCost;
    public float buildTime = 10f;
    [Tooltip("Half size (x, z) of the ground area that must be free when this building is placed.")]
    public Vector2 footprintHalfSize = new(2.5f, 2.5f);

    // Full price of a network placement: the main resource plus any extra resources.
    public ResourceCost Cost => ResourceCost.FromSingle(costType, Mathf.Max(0, buildCost)).Plus(extraCost);

    [Header("Construction")]
    public bool isBuilt = true;
    public bool constructionStarted = false;

    private Renderer[] visualRenderers;
    private Vector3 originalScale;
    private Coroutine constructionAnimation;
    private bool populationCapacityGranted;

    void Awake()
    {
        visualRenderers = GetComponentsInChildren<Renderer>(true);
        originalScale = transform.localScale;

        if (!isBuilt)
        {
            foreach (Renderer visual in visualRenderers)
                visual.enabled = false;
        }
    }

    public Bounds GetVisualBounds()
    {
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        bool hasBounds = false;

        foreach (Renderer visual in visualRenderers)
        {
            if (visual == null) continue;
            if (!hasBounds)
            {
                bounds = visual.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(visual.bounds);
            }
        }

        return bounds;
    }

    public void BeginConstructionAnimation()
    {
        if (constructionAnimation != null)
            StopCoroutine(constructionAnimation);

        foreach (Renderer visual in visualRenderers)
            if (visual != null) visual.enabled = true;

        transform.localScale = originalScale * 0.08f;
        constructionAnimation = StartCoroutine(AnimateConstruction());
    }

    IEnumerator AnimateConstruction()
    {
        float duration = Mathf.Max(0.1f, buildTime);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float easedProgress = 1f - Mathf.Pow(1f - progress, 3f);
            transform.localScale = Vector3.Lerp(originalScale * 0.08f, originalScale, easedProgress);
            yield return null;
        }

        transform.localScale = originalScale;
        constructionAnimation = null;
    }

    public bool CanBuild()
    {
        if (ResourceManager.Instance == null)
            return false;

        switch (costType)
        {
            case ResourceType.Wood:
                return ResourceManager.Instance.wood >= buildCost;

            case ResourceType.Stone:
                return ResourceManager.Instance.stone >= buildCost;

            case ResourceType.Gold:
                return ResourceManager.Instance.gold >= buildCost;

            case ResourceType.Food:
                return ResourceManager.Instance.food >= buildCost;

            default:
                return false;
        }
    }

    public bool StartConstruction()
    {
        NetworkObject networkObject = GetComponent<NetworkObject>();
        // Network placement pays through the owner's economy before issuing BuildCommand.
        if (networkObject != null && networkObject.IsValid) return false;
        if (isBuilt || constructionStarted || !CanBuild())
            return false;

        if (!ResourceManager.Instance.SpendResource(costType, buildCost))
            return false;

        constructionStarted = true;
        return true;
    }

    public void ApplyCompletedVisuals()
    {
        if (constructionAnimation != null) StopCoroutine(constructionAnimation);
        constructionAnimation = null;
        transform.localScale = originalScale;
        foreach (Renderer visual in visualRenderers)
            if (visual != null) visual.enabled = true;
    }

    // Host-side: a destroyed House takes its population capacity with it.
    public void HandleDestroyed()
    {
        if (!populationCapacityGranted) return;
        NetworkObject networkObject = GetComponent<NetworkObject>();
        if (networkObject != null && networkObject.IsValid)
            NetworkPlayerEconomy.Find(networkObject.Runner, networkObject.InputAuthority)?.DecreasePopulationCapacity(populationCapacityBonus);
        populationCapacityGranted = false;
    }

    public void CompleteConstruction()
    {
        NetworkObject networkObject = GetComponent<NetworkObject>();
        if (networkObject != null && networkObject.IsValid && !networkObject.HasStateAuthority) return;
        if (isBuilt) return;

        if (constructionAnimation != null)
        {
            StopCoroutine(constructionAnimation);
            constructionAnimation = null;
        }
        transform.localScale = originalScale;
        foreach (Renderer visual in visualRenderers)
            if (visual != null) visual.enabled = true;
        isBuilt = true;
        constructionStarted = false;
        if (grantsPopulationCapacity && !populationCapacityGranted)
        {
            if (networkObject != null && networkObject.IsValid)
            {
                NetworkPlayerEconomy economy = NetworkPlayerEconomy.Find(networkObject.Runner, networkObject.InputAuthority);
                if (economy != null)
                {
                    economy.IncreasePopulationCapacity(populationCapacityBonus);
                    populationCapacityGranted = true;
                }
            }
            else if (ResourceManager.Instance != null)
            {
                ResourceManager.Instance.IncreasePopulationCapacity(ResourceManager.Instance.populationPerHouse);
                populationCapacityGranted = true;
            }
        }
        GetComponent<FogEntity>()?.RefreshVisuals();
        FogEntity.NotifyStructureChanged();
        Debug.Log(buildingName + " construction completed!");
    }
}
