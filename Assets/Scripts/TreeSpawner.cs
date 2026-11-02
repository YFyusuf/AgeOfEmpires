
using UnityEngine;

public class TreeSpawner : MonoBehaviour
{
    [Header("Forest Settings")]
    public GameObject treePrefab;
    public int treeCount = 100;
    public float areaSize = 60f;
    public float minDistance = 3f;

    [Header("Terrain")]
    public Terrain terrain;

    [ContextMenu("Generate Forest")]
    public void GenerateForest()
    {
        if (treePrefab == null || terrain == null)
        {
            Debug.LogError("Tree Prefab veya Terrain atanmamis!");
            return;
        }

        // Önce eski ağaçları temizle.
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(transform.GetChild(i).gameObject);
        }

        Vector3 center = transform.position;
        int placedTrees = 0;
        int attempts = 0;

        while (placedTrees < treeCount && attempts < treeCount * 20)
        {
            attempts++;

            float x = Random.Range(
                center.x - areaSize / 2f,
                center.x + areaSize / 2f
            );

            float z = Random.Range(
                center.z - areaSize / 2f,
                center.z + areaSize / 2f
            );

            Vector3 position = new Vector3(x, 0f, z);

            float y = terrain.SampleHeight(position)
                    + terrain.transform.position.y;

            position.y = y;

            if (Vector3.Distance(
                new Vector3(x, 0f, z),
                new Vector3(center.x, 0f, center.z)
            ) < 35f)
            {
                continue;
            }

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

            GameObject tree = Instantiate(
                treePrefab,
                position,
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f),
                transform
            );
            ResourceNode resource = tree.AddComponent<ResourceNode>();
            resource.resourceType = ResourceType.Wood;
            resource.amount = 100;

            float scale = Random.Range(0.85f, 1.2f);
            tree.transform.localScale *= scale;

            placedTrees++;
        }

        Debug.Log(placedTrees + " agac yerlestirildi.");
    }
}
