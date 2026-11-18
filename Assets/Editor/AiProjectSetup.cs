#if UNITY_EDITOR
using System.IO;
using Fusion;
using UnityEditor;
using UnityEngine;

public static class AiProjectSetup
{
    [MenuItem("RTS/AI/Prepare Core Building Combat")]
    public static void Prepare()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new System.InvalidOperationException("Stop Play mode first.");
        string[] prefabs={"NetworkStronghold","NetworkTownCenter","NetworkBarracks","NetworkHouse"};
        string[] names={"Stronghold","Town Center","Barracks","House"};
        int[] hp={1500,1000,800,400};
        for(int i=0;i<prefabs.Length;i++)
        {
            string path=$"Assets/Prefabs/MultiplayerBuildings/{prefabs[i]}.prefab";
            GameObject root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                if(root.GetComponent<UnitHealth>()==null)
                {
                    UnitHealth health=root.AddComponent<UnitHealth>();
                    SerializedObject serialized=new(health);serialized.FindProperty("maxHealth").intValue=hp[i];serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                if(root.GetComponent<UnitTeam>()==null)root.AddComponent<UnitTeam>();
                if(root.GetComponent<NetworkUnitState>()==null)root.AddComponent<NetworkUnitState>();
                Building building=root.GetComponent<Building>();
                if(building==null){building=root.AddComponent<Building>();building.buildingName=names[i];building.isBuilt=true;building.grantsPopulationCapacity=false;}
                // Fusion's prefab importer rebakes the NetworkedBehaviours table after saving.
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();AssetDatabase.Refresh();
        Debug.Log("AI setup: core buildings now use existing UnitHealth/UnitTeam/NetworkUnitState combat and replication.");
    }
}
#endif
