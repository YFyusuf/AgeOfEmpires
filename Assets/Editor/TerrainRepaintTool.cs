using UnityEditor;
using UnityEngine;

// Tools → RTS → Repaint Terrain: repaints the open scene's terrain procedurally with realistic
// CC0 textures (ambientCG): dry earth base, darker soil patches, sparse grassy patches and rock on
// steep slopes. Grass detail is kept only inside the grassy patches. Heights, trees and the NavMesh
// are untouched. Deterministic, so running it again gives the same result. Undo is supported.
public static class TerrainRepaintTool
{
    private const string LayerFolder = GameAssetImportSettings.TerrainTextureFolder + "/Layers";

    // id, tile size in metres (larger = less visible repetition from the RTS camera)
    private static readonly (string id, float tile)[] LayerDefs =
    {
        ("Ground103", 14f), // 0: dry earth (base)
        ("Ground048", 10f), // 1: dark soil
        ("Ground013", 12f), // 2: earth with sparse grass
        ("Rock061", 16f),   // 3: rock (steep slopes)
    };

    [MenuItem("Tools/RTS/Repaint Terrain")]
    public static void Repaint()
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null || terrain.terrainData == null)
        {
            EditorUtility.DisplayDialog("Repaint Terrain", "Open the MainWorld scene first (no active terrain found).", "OK");
            return;
        }
        GameAssetImportSettings.Apply(); // normal maps must be imported as normal maps first

        TerrainData data = terrain.terrainData;
        TerrainLayer[] layers = new TerrainLayer[LayerDefs.Length];
        for (int i = 0; i < layers.Length; i++)
        {
            layers[i] = CreateOrUpdateLayer(LayerDefs[i].id, LayerDefs[i].tile);
            if (layers[i] == null) return;
        }

        Undo.RegisterCompleteObjectUndo(data, "Repaint Terrain");
        data.terrainLayers = layers;
        float[,,] weights = PaintWeights(data);
        data.SetAlphamaps(0, 0, weights);
        ThinGrassDetails(data, weights);
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        Debug.Log($"Terrain repainted ({data.alphamapResolution}² splat map, {layers.Length} layers).");
    }

    private static TerrainLayer CreateOrUpdateLayer(string id, float tile)
    {
        string folder = $"{GameAssetImportSettings.TerrainTextureFolder}/{id}";
        Texture2D color = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{id}_1K-JPG_Color.jpg");
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{id}_1K-JPG_NormalGL.jpg");
        if (color == null)
        {
            EditorUtility.DisplayDialog("Repaint Terrain", $"Missing texture: {folder}/{id}_1K-JPG_Color.jpg", "OK");
            return null;
        }
        if (!AssetDatabase.IsValidFolder(LayerFolder))
            AssetDatabase.CreateFolder(GameAssetImportSettings.TerrainTextureFolder, "Layers");
        string path = $"{LayerFolder}/{id}.terrainlayer";
        TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (layer == null)
        {
            layer = new TerrainLayer();
            AssetDatabase.CreateAsset(layer, path);
        }
        layer.diffuseTexture = color;
        layer.normalMapTexture = normal;
        layer.normalScale = 1f;
        layer.tileSize = new Vector2(tile, tile);
        layer.metallic = 0f;
        layer.smoothness = 0f;
        EditorUtility.SetDirty(layer);
        return layer;
    }

    private static float[,,] PaintWeights(TerrainData data)
    {
        int res = data.alphamapResolution;
        float[,,] weights = new float[res, res, LayerDefs.Length];
        for (int y = 0; y < res; y++)
        for (int x = 0; x < res; x++)
        {
            float u = x / (res - 1f), v = y / (res - 1f);
            float wx = u * data.size.x, wz = v * data.size.z;
            float rock = SmoothStep(28f, 42f, data.GetSteepness(u, v)); // degrees
            float grass = GrassMask(wx, wz) * (1f - rock);
            float dark = SmoothStep(0.56f, 0.72f, Fbm(wx * 0.03f + 51.3f, wz * 0.03f + 17.9f)) * 0.8f * (1f - rock) * (1f - grass);
            float baseEarth = Mathf.Max(0f, 1f - rock - grass - dark);
            float sum = baseEarth + dark + grass + rock;
            weights[y, x, 0] = baseEarth / sum;
            weights[y, x, 1] = dark / sum;
            weights[y, x, 2] = grass / sum;
            weights[y, x, 3] = rock / sum;
        }
        return weights;
    }

    // ~25% of the map: irregular grassy patches.
    private static float GrassMask(float wx, float wz) =>
        SmoothStep(0.58f, 0.72f, Fbm(wx * 0.016f + 137.1f, wz * 0.016f + 91.7f));

    // Grass detail meshes only survive inside grassy patches and are tinted to a dry, olive green.
    private static void ThinGrassDetails(TerrainData data, float[,,] weights)
    {
        int layerCount = data.detailPrototypes.Length;
        if (layerCount == 0) return;
        int w = data.detailWidth, h = data.detailHeight, res = data.alphamapResolution;
        for (int layer = 0; layer < layerCount; layer++)
        {
            int[,] density = data.GetDetailLayer(0, 0, w, h, layer);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int ax = Mathf.Min(res - 1, x * res / w), ay = Mathf.Min(res - 1, y * res / h);
                if (weights[ay, ax, 2] < 0.5f) density[y, x] = 0;
            }
            data.SetDetailLayer(0, 0, layer, density);
        }
        DetailPrototype[] prototypes = data.detailPrototypes;
        foreach (DetailPrototype prototype in prototypes)
        {
            prototype.healthyColor = new Color(0.55f, 0.6f, 0.32f);
            prototype.dryColor = new Color(0.62f, 0.52f, 0.3f);
        }
        data.detailPrototypes = prototypes;
    }

    private static float Fbm(float x, float y)
    {
        float sum = 0f, amplitude = 0.5f, frequency = 1f, norm = 0f;
        for (int octave = 0; octave < 4; octave++)
        {
            sum += Mathf.PerlinNoise(x * frequency, y * frequency) * amplitude;
            norm += amplitude;
            amplitude *= 0.5f;
            frequency *= 2.1f;
        }
        return sum / norm;
    }

    private static float SmoothStep(float edge0, float edge1, float value)
    {
        float t = Mathf.Clamp01((value - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }
}
