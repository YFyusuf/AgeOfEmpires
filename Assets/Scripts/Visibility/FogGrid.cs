using UnityEngine;

// Per-player memory. No shared exploration array and no network replication of exploration.
public sealed class FogGrid
{
    public int Resolution { get; }
    public Vector2 Origin { get; }
    public Vector2 Size { get; }
    private readonly bool[] visible;
    private readonly bool[] explored;
    public FogGrid(int resolution, Vector2 origin, Vector2 size)
    {
        Resolution = Mathf.Max(8, resolution); Origin = origin; Size = size;
        visible = new bool[Resolution * Resolution]; explored = new bool[visible.Length];
    }
    public void BeginUpdate() => System.Array.Clear(visible, 0, visible.Length);
    public void Reveal(Vector3 center, float radius)
    {
        int minX = Mathf.Clamp(Mathf.FloorToInt((center.x - radius - Origin.x) / Size.x * Resolution), 0, Resolution - 1);
        int maxX = Mathf.Clamp(Mathf.CeilToInt((center.x + radius - Origin.x) / Size.x * Resolution), 0, Resolution - 1);
        int minZ = Mathf.Clamp(Mathf.FloorToInt((center.z - radius - Origin.y) / Size.y * Resolution), 0, Resolution - 1);
        int maxZ = Mathf.Clamp(Mathf.CeilToInt((center.z + radius - Origin.y) / Size.y * Resolution), 0, Resolution - 1);
        for (int z = minZ; z <= maxZ; z++) for (int x = minX; x <= maxX; x++)
        {
            float dx = Origin.x + (x + 0.5f) / Resolution * Size.x - center.x;
            float dz = Origin.y + (z + 0.5f) / Resolution * Size.y - center.z;
            if (dx * dx + dz * dz > radius * radius) continue;
            int index = z * Resolution + x; visible[index] = true; explored[index] = true;
        }
    }
    private int Index(Vector3 position)
    {
        float x = (position.x - Origin.x) / Size.x, z = (position.z - Origin.y) / Size.y;
        if (x < 0 || z < 0 || x >= 1 || z >= 1) return -1;
        return Mathf.FloorToInt(z * Resolution) * Resolution + Mathf.FloorToInt(x * Resolution);
    }
    public bool IsVisible(Vector3 position) { int i = Index(position); return i >= 0 && visible[i]; }
    public bool IsExplored(Vector3 position) { int i = Index(position); return i >= 0 && explored[i]; }
    public void WriteMask(Color32[] pixels)
    {
        for (int i = 0; i < visible.Length; i++) pixels[i] = new Color32(0, 0, 0, visible[i] ? (byte)0 : explored[i] ? (byte)155 : (byte)250);
    }
}
