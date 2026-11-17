#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class StrongholdSystemsSetup
{
    public const string FenceAsset = "Assets/EmaceArt/Slavic World Free/Prefabs/Fence/Plank2/EA03_Fence_Plank_02a_PRE.prefab";
    public const string FencePrefab = "Assets/Prefabs/MultiplayerBuildings/BaseFenceSegment.prefab";
    private static T Ensure<T>(GameObject root) where T : Component => root.GetComponent<T>() ?? root.AddComponent<T>();
    private static void Reference(Object component, string field, Object value)
    { SerializedObject data = new SerializedObject(component); data.FindProperty(field).objectReferenceValue = value; data.ApplyModifiedPropertiesWithoutUndo(); }
    private static void Number(Object component, string field, float value)
    { SerializedObject data = new SerializedObject(component); data.FindProperty(field).floatValue = value; data.ApplyModifiedPropertiesWithoutUndo(); }
    private static Bounds BoundsOf(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }
    [MenuItem("RTS/Development/Inspect Fence Assets")]
    public static void InspectFences()
    {
        Directory.CreateDirectory(".work");
        string[] paths = { FenceAsset,
            "Assets/EmaceArt/Slavic World Free/Prefabs/Fence/Plank2/EA03_Village_Fence_01a_PRE.prefab",
            "Assets/EmaceArt/Slavic World Free/Prefabs/Fence/Wall/EA03_Fence_Wall_01b_PRE.prefab" };
        string report = "";
        for (int i = 0; i < paths.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
            PreviewRenderUtility preview = new PreviewRenderUtility();
            GameObject instance = Object.Instantiate(prefab); preview.AddSingleGO(instance);
            Bounds bounds = BoundsOf(instance);
            report += $"{paths[i]} | bounds={bounds.size} | colliders={instance.GetComponentsInChildren<Collider>().Length}\n";
            preview.camera.transform.position = bounds.center + new Vector3(1, 0.65f, -1.6f).normalized * bounds.size.magnitude * 1.5f;
            preview.camera.transform.LookAt(bounds.center);
            preview.camera.nearClipPlane = 0.01f; preview.camera.farClipPlane = 1000;
            preview.lights[0].intensity = 1.3f; preview.lights[0].transform.rotation = Quaternion.Euler(40, 30, 0);
            preview.lights[1].intensity = 0.8f; preview.ambientColor = Color.gray;
            preview.BeginStaticPreview(new Rect(0, 0, 512, 512));
            preview.camera.orthographic = true; preview.camera.orthographicSize = bounds.size.magnitude * 0.65f;
            preview.camera.transform.position = bounds.center + new Vector3(1, 0.65f, -1.6f).normalized * bounds.size.magnitude * 2f;
            preview.camera.transform.LookAt(bounds.center); preview.Render(true);
            Texture2D image = preview.EndStaticPreview(); File.WriteAllBytes($".work/fence-{i}.png", image.EncodeToPNG());
            Object.DestroyImmediate(image); preview.Cleanup();
        }
        File.WriteAllText(".work/fence-assets.txt", report); Debug.Log(report);
    }
    [MenuItem("RTS/Development/Configure Stronghold Systems")]
    public static void Configure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode before configuring assets.");
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.isDirty) throw new InvalidOperationException("Scene has unsaved changes; configuration stopped without overwriting them.");
        if (scene.path != "Assets/Scenes/MainWorld.unity") EditorSceneManager.OpenScene("Assets/Scenes/MainWorld.unity");
        BaseExpansionController sourceExpansion = Object.FindFirstObjectByType<BaseExpansionController>();
        StrongholdLevelController sourceLevel = Object.FindFirstObjectByType<StrongholdLevelController>();
        StrongholdUpgradeCosts costs = AssetDatabase.LoadAssetAtPath<StrongholdUpgradeCosts>("Assets/Data/StrongholdUpgradeCosts.asset");
        // Fix the original visual controller's prefab-asset reference to its actual nested instance.
        GameObject visual = PrefabUtility.LoadPrefabContents("Assets/Prefabs/StrongholdVisualRoot.prefab");
        try
        {
            Transform level1 = visual.GetComponentsInChildren<Transform>(true).First(t => t.name == "Level1MainBuild");
            Reference(visual.GetComponent<StrongholdVisualController>(), "level1Building", level1.gameObject);
            PrefabUtility.SaveAsPrefabAsset(visual, "Assets/Prefabs/StrongholdVisualRoot.prefab");
        }
        finally { PrefabUtility.UnloadPrefabContents(visual); }

        GameObject fence = new GameObject("BaseFenceSegment");
        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FenceAsset));
        model.transform.SetParent(fence.transform, false);
        Bounds measured = BoundsOf(fence);
        if (measured.size.z > measured.size.x) model.transform.rotation = Quaternion.Euler(0, 90, 0);
        measured = BoundsOf(fence); model.transform.localScale *= 1.6f / measured.size.y;
        measured = BoundsOf(fence); model.transform.position -= new Vector3(measured.center.x, measured.min.y, measured.center.z);
        foreach (Collider collider in fence.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(collider);
        foreach (UnityEngine.AI.NavMeshObstacle obstacle in fence.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>()) Object.DestroyImmediate(obstacle);
        foreach (Transform child in fence.GetComponentsInChildren<Transform>()) { child.gameObject.layer = 2; child.gameObject.isStatic = false; }
        ConfigureFenceLODs(fence);
        float length = BoundsOf(fence).size.x;
        GameObject fencePrefab = PrefabUtility.SaveAsPrefabAsset(fence, FencePrefab); Object.DestroyImmediate(fence);

        const string strongholdPath = "Assets/Prefabs/MultiplayerBuildings/NetworkStronghold.prefab";
        GameObject stronghold = PrefabUtility.LoadPrefabContents(strongholdPath);
        try
        {
            BaseBoundary outer = Ensure<BaseBoundary>(stronghold);
            StrongholdDefenseZone inner = Ensure<StrongholdDefenseZone>(stronghold);
            BaseExpansionController expansion = Ensure<BaseExpansionController>(stronghold);
            if (sourceExpansion != null) EditorUtility.CopySerialized(sourceExpansion, expansion);
            Reference(expansion, "outerBoundary", outer); Reference(expansion, "innerBoundary", inner);
            StrongholdLevelController level = Ensure<StrongholdLevelController>(stronghold);
            if (sourceLevel != null) EditorUtility.CopySerialized(sourceLevel, level);
            Reference(level, "visualController", stronghold.GetComponentInChildren<StrongholdVisualController>(true));
            Reference(level, "expansionController", expansion); Reference(level, "upgradeCosts", costs); Reference(level, "resourceManager", null);
            Ensure<BuildingSelection>(stronghold); Ensure<NetworkStrongholdUpgrade>(stronghold);
            BaseFenceController fences = Ensure<BaseFenceController>(stronghold);
            Reference(fences, "segmentPrefab", fencePrefab); Number(fences, "segmentLength", length);
            Ensure<StrongholdPatrolController>(stronghold);
            Number(Ensure<FogEntity>(stronghold), "sightRadius", 30f);
            BakeBehaviours(stronghold);
            PrefabUtility.SaveAsPrefabAsset(stronghold, strongholdPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(stronghold); }
        foreach (string type in new[] { "Worker", "Builder", "Soldier", "Archer" })
            AddFog($"Assets/Prefabs/Network{type}Unit.prefab", type == "Archer" ? 20 : type == "Soldier" ? 18 : 14);
        foreach (string type in new[] { "TownCenter", "Barracks", "House" }) AddFog($"Assets/Prefabs/MultiplayerBuildings/Network{type}.prefab", 26);
        foreach (string type in new[] { "Tree", "Rock" }) AddFog($"Assets/Prefabs/MultiplayerResources/Network{type}Resource.prefab", 0);
        FusionSessionLauncher launcher = Object.FindFirstObjectByType<FusionSessionLauncher>();
        RTSFogOfWar fog = Ensure<RTSFogOfWar>(launcher.gameObject);
        Reference(fog, "terrain", Terrain.activeTerrain);
        Reference(fog, "fogShader", AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/TerrainFog.shader"));
        EditorUtility.SetDirty(fog);
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
        Debug.Log($"Stronghold/Fog/fence setup complete. Fence height=1.6, segment length={length}, colliders removed. Costs loaded from {AssetDatabase.GetAssetPath(costs)}.");
    }
    private static void ConfigureFenceLODs(GameObject root)
    {
        foreach (LODGroup group in root.GetComponentsInChildren<LODGroup>(true))
        {
            LOD[] lods = group.GetLODs();
            for (int i = 0; i < lods.Length; i++)
                lods[i].screenRelativeTransitionHeight = i == lods.Length - 1 ? 0.005f : i == 0 ? 0.12f : 0.04f;
            group.SetLODs(lods); group.RecalculateBounds();
        }
    }
    [MenuItem("RTS/Development/Refresh Fence LOD Settings")]
    public static void RefreshFenceLOD()
    {
        GameObject fence = PrefabUtility.LoadPrefabContents(FencePrefab);
        try { ConfigureFenceLODs(fence); PrefabUtility.SaveAsPrefabAsset(fence, FencePrefab); }
        finally { PrefabUtility.UnloadPrefabContents(fence); }
        AssetDatabase.SaveAssets();
    }
    private static void AddFog(string path, float radius)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try { Number(Ensure<FogEntity>(root), "sightRadius", radius); PrefabUtility.SaveAsPrefabAsset(root, path); }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
    private static void BakeBehaviours(GameObject root)
    {
        SerializedObject data = new SerializedObject(root.GetComponent<NetworkObject>());
        SerializedProperty array = data.FindProperty("NetworkedBehaviours");
        NetworkBehaviour[] behaviours = root.GetComponents<NetworkBehaviour>(); array.arraySize = behaviours.Length;
        for (int i = 0; i < behaviours.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = behaviours[i];
        data.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
