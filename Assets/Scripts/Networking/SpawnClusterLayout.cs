using UnityEngine;

// Groups a batch of spawned units by type: every unit type gets its own small square block,
// blocks are placed side by side in front of the base. Units of the same type therefore appear
// next to each other instead of being mixed in one long row.
public sealed class SpawnClusterLayout
{
    private const int MaxColumns = 8;
    private readonly float spacing;
    private readonly float gap;
    private readonly float forwardOffset;
    private readonly int[] columns;
    private readonly float[] blockCenterX;

    public SpawnClusterLayout(int[] countsPerType, float spacing = 2.6f, float gap = 4f, float forwardOffset = -13f)
    {
        this.spacing = spacing;
        this.gap = gap;
        this.forwardOffset = forwardOffset;
        columns = new int[countsPerType.Length];
        blockCenterX = new float[countsPerType.Length];

        float totalWidth = 0f;
        int blocks = 0;
        for (int type = 0; type < countsPerType.Length; type++)
        {
            if (countsPerType[type] <= 0) continue;
            columns[type] = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(countsPerType[type])), 1, MaxColumns);
            totalWidth += BlockWidth(type);
            blocks++;
        }
        totalWidth += Mathf.Max(0, blocks - 1) * gap;

        float cursor = -totalWidth / 2f;
        for (int type = 0; type < countsPerType.Length; type++)
        {
            if (countsPerType[type] <= 0) continue;
            blockCenterX[type] = cursor + BlockWidth(type) / 2f;
            cursor += BlockWidth(type) + gap;
        }
    }

    // Desired world position of the index-th unit of a type, relative to the base centre.
    public Vector3 Position(Vector3 baseCenter, int type, int index)
    {
        int column = index % columns[type];
        int row = index / columns[type];
        float x = blockCenterX[type] + (column - (columns[type] - 1) / 2f) * spacing;
        float z = forwardOffset - row * spacing;
        return baseCenter + new Vector3(x, 0f, z);
    }

    private float BlockWidth(int type) => (columns[type] - 1) * spacing;
}
