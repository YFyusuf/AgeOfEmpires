using Fusion;
using UnityEngine;

// Attaches TeamColorVisual to every owned network object (units, buildings, towers) at runtime,
// so no prefab needs manual wiring. Resource nodes have no owner and are skipped.
public sealed class TeamColorService : MonoBehaviour
{
    private const float ScanInterval = 0.25f;
    private float nextScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (FindAnyObjectByType<TeamColorService>() != null) return;
        GameObject host = new GameObject(nameof(TeamColorService));
        DontDestroyOnLoad(host);
        host.AddComponent<TeamColorService>();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + ScanInterval;
        foreach (FogEntity entity in FogEntity.Instances)
        {
            if (entity == null || !entity.IsValid || entity.Owner == PlayerRef.None) continue;
            if (entity.TryGetComponent(out TeamColorVisual _) || entity.TryGetComponent(out ResourceNode _)) continue;
            entity.gameObject.AddComponent<TeamColorVisual>();
        }
    }
}
