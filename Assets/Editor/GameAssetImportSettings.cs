using UnityEditor;
using UnityEngine;

// Applies import settings to the downloaded audio and terrain textures once, after scripts load.
// Deliberately not an AssetPostprocessor: a new postprocessor can force a reimport of every
// texture/audio file in the project. This only touches our own folders and is idempotent.
// - Music: streamed (a 4-minute track would otherwise take ~40 MB of RAM decompressed).
// - Sound effects: mono, decompressed on load for zero-latency playback.
// - Terrain *_NormalGL textures: imported as normal maps.
[InitializeOnLoad]
public static class GameAssetImportSettings
{
    private const string MusicFolder = "Assets/Audio/Resources/Music";
    private const string SfxFolder = "Assets/Audio/Resources/Sfx";
    public const string TerrainTextureFolder = "Assets/Textures/Terrain";

    static GameAssetImportSettings() => EditorApplication.delayCall += Apply;

    [MenuItem("Tools/RTS/Apply Audio + Texture Import Settings")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        int changed = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            changed += ApplyAudio(MusicFolder, music: true);
            changed += ApplyAudio(SfxFolder, music: false);
            changed += ApplyTerrainTextures();
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        if (changed > 0) Debug.Log($"Import settings applied to {changed} new audio/texture assets.");
    }

    private static int ApplyAudio(string folder, bool music)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return 0;
        int changed = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (AssetImporter.GetAtPath(path) is not AudioImporter importer) continue;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            AudioClipLoadType loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            float quality = music ? 0.6f : 0.7f;
            bool mono = !music;
            if (settings.loadType == loadType && settings.compressionFormat == AudioCompressionFormat.Vorbis &&
                Mathf.Approximately(settings.quality, quality) && importer.forceToMono == mono)
                continue;
            settings.loadType = loadType;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = quality;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = mono;
            importer.loadInBackground = music;
            importer.SaveAndReimport();
            changed++;
        }
        return changed;
    }

    private static int ApplyTerrainTextures()
    {
        if (!AssetDatabase.IsValidFolder(TerrainTextureFolder)) return 0;
        int changed = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TerrainTextureFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) continue;
            TextureImporterType type = path.Contains("_NormalGL") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType == type && importer.maxTextureSize == 1024 && importer.wrapMode == TextureWrapMode.Repeat)
                continue;
            importer.textureType = type;
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
            changed++;
        }
        return changed;
    }
}
