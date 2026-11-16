
using UnityEngine;

public class RockSpawner : MonoBehaviour
{
    [Header("Rock Settings")]
    public GameObject rockPrefab;
    public Terrain terrain;

    public int rockCount = 40;
    public float areaSize = 180f;
    public float minDistance = 5f;
    public float scaleMin = 0.8f;
    public float scaleMax = 1.5f;

    [Header("Placement Validation")]
    [SerializeField] private BaseResourcePlacementValidator placementValidator;

    private const int MaxAttempts = 2000;

    [ContextMenu("Generate Rocks")]
    public void GenerateRocks()
    {
        if (rockPrefab == null || terrain == null)
        {
            Debug.LogError("Rock Prefab veya Terrain atanmamis!", this);
            return;
        }

        IResourcePlacementValidator validator = placementValidator;

        if (validator == null)
        {
            Debug.LogError(
                "RockSpawner: IResourcePlacementValidator missing!",
                this
            );
            return;
        }

        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(transform.GetChild(i).gameObject);
        }

        Vector3 center = terrain.transform.position;
        Vector3 terrainSize = terrain.terrainData.size;

        int placed = 0;
        int attempts = 0;

        while (placed < rockCount && attempts < MaxAttempts)
        {
            attempts++;

            float x = Random.Range(
                center.x + 10f,
                center.x + terrainSize.x - 10f
            );

            float z = Random.Range(
                center.z + 10f,
                center.z + terrainSize.z - 10f
            );

            Vector3 position = new Vector3(x, 0f, z);

            position.y = terrain.SampleHeight(position)
                       + terrain.transform.position.y;

            if (!validator.CanPlace(position))
                continue;

            bool tooClose = false;

            foreach (Transform child in transform)
            {
                if (Vector3.Distance(
                    child.position,
                    position
                ) < minDistance)
                {
                    tooClose = true;
                    break;
                }
            }

            if (tooClose)
                continue;

            GameObject rock = Instantiate(
                rockPrefab,
                position,
                Quaternion.Euler(
                    0f,
                    Random.Range(0f, 360f),
                    0f
                ),
                transform
            );

            float scale = Random.Range(scaleMin, scaleMax);
            rock.transform.localScale *= scale;

            ResourceNode resource = rock.AddComponent<ResourceNode>();
            resource.resourceType = ResourceType.Stone;
            resource.amount = 100;

            BoxCollider box = rock.AddComponent<BoxCollider>();

            Renderer[] renderers =
                rock.GetComponentsInChildren<Renderer>();

            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;

                foreach (Renderer rend in renderers)
                    bounds.Encapsulate(rend.bounds);

                Vector3 localMin =
                    rock.transform.InverseTransformPoint(bounds.min);

                Vector3 localMax =
                    rock.transform.InverseTransformPoint(bounds.max);

                box.center = (localMin + localMax) * 0.5f;
                box.size = localMax - localMin;
            }
            else
            {
                box.size = Vector3.one;
            }

            placed++;
        }

        Debug.Log(placed + " kaya yerlestirildi.");
    }
}
