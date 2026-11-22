#if UNITY_EDITOR
using System;
using Fusion;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Builds Assets/Prefabs/MultiplayerBuildings/NetworkArcherTower.prefab from the Slavic World watchtower
// and wires the archer-tower + Stronghold-segment components into NetworkStronghold.prefab.
// Safe to run more than once (menu: RTS/Development/Configure Archer Towers, or -executeMethod ArcherTowerSetup.Run).
public static class ArcherTowerSetup
{
    public const string TowerModel = "Assets/EmaceArt/Slavic World Free/Prefabs/Village/Building/Other/EA03_Village_Tover_01a_PRE.prefab";
    public const string TowerPrefab = "Assets/Prefabs/MultiplayerBuildings/NetworkArcherTower.prefab";
    public const string StrongholdPrefab = "Assets/Prefabs/MultiplayerBuildings/NetworkStronghold.prefab";
    public const string ArcherData = "Assets/Data/Units/ArcherData.asset";
    private const float ModelScale = 0.55f;   // ~4.5 x 6 x 4.8 m, between a House and the Stronghold
    private const float SeatHeight = 2.0f;    // upper floor; arrows leave just under the roof

    [MenuItem("RTS/Development/Configure Archer Towers")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        NetworkObject tower = BuildTowerPrefab();
        ConfigureStronghold(tower);
        AssetDatabase.SaveAssets();
        Debug.Log("Archer towers configured.");
    }

    private static NetworkObject BuildTowerPrefab()
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(TowerModel);
        if (model == null) throw new InvalidOperationException("Tower model missing: " + TowerModel);

        GameObject root = new GameObject("NetworkArcherTower");
        try
        {
            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            root.AddComponent<UnitTeam>();
            UnitHealth health = root.AddComponent<UnitHealth>();
            Set(health, "maxHealth", 1); // real value = sum of the archers inside (GarrisonHealthPool)
            root.AddComponent<NetworkUnitState>();

            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
            visual.name = "Visual";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localScale = Vector3.one * ModelScale;
            // The original last LOD threshold makes small props vanish from the RTS camera height.
            foreach (LODGroup group in visual.GetComponentsInChildren<LODGroup>(true))
            {
                LOD[] lods = group.GetLODs();
                float[] thresholds = { 0.12f, 0.04f, 0.005f };
                for (int i = 0; i < lods.Length && i < thresholds.Length; i++) lods[i].screenRelativeTransitionHeight = thresholds[i];
                group.SetLODs(lods);
            }

            Transform seat = new GameObject("Seat").transform;
            seat.SetParent(root.transform, false);
            seat.localPosition = new Vector3(0f, SeatHeight, 0f);

            ArcherTower archerTower = root.AddComponent<ArcherTower>();
            Set(archerTower, "seat", seat);
            root.AddComponent<GarrisonHealthPool>();
            root.AddComponent<GarrisonVolley>();
            FogEntity fog = root.AddComponent<FogEntity>();
            Set(fog, "sightRadius", 24f);
            StructureHealthBar bar = root.AddComponent<StructureHealthBar>();
            Set(bar, "width", 4f);
            Set(bar, "heightAboveTop", 0.5f);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, TowerPrefab, out bool success);
            if (!success || saved == null) throw new InvalidOperationException("Could not save " + TowerPrefab);
            AssetDatabase.ImportAsset(TowerPrefab, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<GameObject>(TowerPrefab).GetComponent<NetworkObject>();
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static void ConfigureStronghold(NetworkObject tower)
    {
        UnitData archer = AssetDatabase.LoadAssetAtPath<UnitData>(ArcherData);
        if (archer == null) throw new InvalidOperationException("Archer data missing: " + ArcherData);
        GameObject root = PrefabUtility.LoadPrefabContents(StrongholdPrefab);
        try
        {
            if (root.GetComponent<StrongholdSegmentHealth>() == null) root.AddComponent<StrongholdSegmentHealth>();
            ArcherGarrisonController garrison = root.GetComponent<ArcherGarrisonController>() ?? root.AddComponent<ArcherGarrisonController>();
            Set(garrison, "towerPrefab", tower);
            Set(garrison, "garrisonUnit", archer);
            PrefabUtility.SaveAsPrefabAsset(root, StrongholdPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void Set(Object target, string field, Object value)
    {
        SerializedObject data = new SerializedObject(target);
        data.FindProperty(field).objectReferenceValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Set(Object target, string field, float value)
    {
        SerializedObject data = new SerializedObject(target);
        SerializedProperty property = data.FindProperty(field);
        if (property.propertyType == SerializedPropertyType.Integer) property.intValue = Mathf.RoundToInt(value);
        else property.floatValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
