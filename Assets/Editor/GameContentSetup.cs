#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

// Creates / updates the content added in the "vs AI + build menu" update. Safe to run more than once.
//   * Cavalry: CavalryData + NetworkCavalryUnit (rider from the Soldier prefab on a procedural horse)
//   * Buildings: NetworkStable (trains Cavalry), NetworkCatapultTower (SiegeEngine), NetworkFarm (PassiveIncome)
//   * Resources/BuildingCatalog (build menu order: House, Stable, Catapult Tower, Farm)
//   * Balance: stronger Soldier/Archer, every unit can fight, tougher Stronghold, every building +5 population
// Menu: RTS/Development/Configure Game Content   Batch: -executeMethod GameContentSetup.RunBatch
public static class GameContentSetup
{
    private const string Units = "Assets/Data/Units/";
    private const string Buildings = "Assets/Prefabs/MultiplayerBuildings/";
    private const string MaterialFolder = "Assets/Materials/Generated/";
    private const string CatalogPath = "Assets/Data/Resources/BuildingCatalog.asset";
    private const string CavalryPrefab = "Assets/Prefabs/NetworkCavalryUnit.prefab";
    private const string StablePrefab = Buildings + "NetworkStable.prefab";
    private const string CatapultPrefab = Buildings + "NetworkCatapultTower.prefab";
    private const string FarmPrefab = Buildings + "NetworkFarm.prefab";

    [MenuItem("RTS/Development/Configure Game Content")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        EnsureFolder("Assets/Materials"); EnsureFolder("Assets/Materials/Generated"); EnsureFolder("Assets/Data/Resources");

        UnitData cavalry = CreateCavalryData();
        NetworkObject cavalryUnit = BuildCavalryPrefab(cavalry);
        cavalry.unitPrefab = cavalryUnit.gameObject;
        EditorUtility.SetDirty(cavalry);

        NetworkObject stable = BuildStable(cavalry, cavalryUnit);
        NetworkObject catapult = BuildCatapultTower();
        NetworkObject farm = BuildFarm();
        ConfigureHouse();
        BuildCatalog(stable, catapult, farm);
        ApplyBalance();
        AssetDatabase.SaveAssets();
        Debug.Log("Game content configured (cavalry, stable, catapult tower, farm, catalog, balance).");
    }

    public static void RunBatch()
    {
        try { Run(); EditorApplication.Exit(0); }
        catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
    }

    // ---------------------------------------------------------------- cavalry
    private static UnitData CreateCavalryData()
    {
        string path = Units + "CavalryData.asset";
        UnitData data = AssetDatabase.LoadAssetAtPath<UnitData>(path);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<UnitData>();
            AssetDatabase.CreateAsset(data, path);
        }
        data.unitName = "Cavalry";
        Set(data, "displayName", "Cavalry");
        data.costType = ResourceType.Gold;
        data.costAmount = 100;
        data.productionTime = 3f;
        EditorUtility.SetDirty(data);
        return data;
    }

    private static NetworkObject BuildCavalryPrefab(UnitData cavalry)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(CavalryPrefab) == null &&
            !AssetDatabase.CopyAsset("Assets/Prefabs/NetworkSoldierUnit.prefab", CavalryPrefab))
            throw new InvalidOperationException("Could not copy the Soldier prefab.");
        AssetDatabase.ImportAsset(CavalryPrefab, ImportAssetOptions.ForceUpdate);
        GameObject root = PrefabUtility.LoadPrefabContents(CavalryPrefab);
        try
        {
            root.name = "NetworkCavalryUnit";
            Set(root.GetComponent<UnitSelection>(), "unitData", cavalry);
            Set(root.GetComponent<UnitHealth>(), "maxHealth", 260f);
            UnitCombat combat = root.GetComponent<UnitCombat>();
            Set(combat, "attackDamage", 28f); Set(combat, "attackRange", 2.9f); Set(combat, "attackCooldown", 1.3f);
            Set(root.GetComponent<AttackTarget>(), "attackRange", 2.9f);
            Set(root.GetComponent<AutoAttack>(), "detectionRange", 13f);
            Set(root.GetComponent<FogEntity>(), "sightRadius", 20f);
            NavMeshAgent agent = root.GetComponent<NavMeshAgent>();
            agent.speed = 5.2f; agent.acceleration = 14f; agent.angularSpeed = 240f; agent.radius = 0.7f; agent.height = 2.6f;
            // The rider keeps its idle pose; the horse animates instead (HorseGait).
            UnitAnimation walk = root.GetComponent<UnitAnimation>();
            if (walk != null) Object.DestroyImmediate(walk, true);

            Transform oldHorse = root.transform.Find("Horse");
            if (oldHorse != null) Object.DestroyImmediate(oldHorse.gameObject);
            SkinnedMeshRenderer riderMesh = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            float riderHeight = riderMesh != null ? Mathf.Max(1.2f, riderMesh.bounds.size.y) : 1.8f;
            float backHeight = riderHeight * 0.62f;
            float lift = backHeight - riderHeight * 0.47f; // hips sit on the horse's back
            // Lift the rider (mesh, skeleton, health bar) by the difference to the previous run's lift.
            float delta = lift - LiftOf(root);
            foreach (Transform child in root.transform.Cast<Transform>().ToArray())
                if (child.name != "Horse" && child.name != LiftMarker &&
                    (child.GetComponentInChildren<SkinnedMeshRenderer>(true) != null || child.name == "Armature" || child.GetComponentInChildren<Canvas>(true) != null))
                    child.localPosition += Vector3.up * delta;
            RecordLift(root, lift);
            BuildHorse(root.transform, riderHeight, backHeight);
            CapsuleCollider capsule = root.GetComponent<CapsuleCollider>();
            if (capsule != null) { capsule.height = riderHeight + lift; capsule.center = new Vector3(0, (riderHeight + lift) * 0.5f, 0); capsule.radius = 0.75f; }
            PrefabUtility.SaveAsPrefabAsset(root, CavalryPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return AssetDatabase.LoadAssetAtPath<GameObject>(CavalryPrefab).GetComponent<NetworkObject>();
    }

    // An empty child remembers the applied lift so repeated runs don't keep lifting the rider.
    private const string LiftMarker = "RiderLift";
    private static float LiftOf(GameObject root)
    {
        Transform marker = root.transform.Find(LiftMarker);
        return marker != null ? marker.localPosition.y : 0f;
    }
    private static void RecordLift(GameObject root, float lift)
    {
        Transform marker = root.transform.Find(LiftMarker);
        if (marker == null) { marker = new GameObject(LiftMarker).transform; marker.SetParent(root.transform, false); }
        marker.localPosition = new Vector3(0, lift, 0);
    }

    private static void BuildHorse(Transform root, float riderHeight, float backHeight)
    {
        Material coat = Mat("HorseCoat", new Color(0.42f, 0.27f, 0.16f));
        Material dark = Mat("HorseDark", new Color(0.12f, 0.09f, 0.07f));
        Material cloth = Mat("HorseCloth", new Color(0.70f, 0.66f, 0.58f));
        float s = riderHeight / 1.8f; // proportions tuned for a 1.8 m rider
        GameObject horse = new GameObject("Horse");
        horse.transform.SetParent(root, false);
        Transform body = Part(horse.transform, "Body", PrimitiveType.Capsule, coat, new Vector3(0, backHeight - 0.22f * s, 0),
            new Vector3(90, 0, 0), new Vector3(0.62f, 0.78f, 0.62f) * s);
        Part(body, "Saddle cloth", PrimitiveType.Cube, cloth, new Vector3(0, 0.0f, -0.30f), Vector3.zero, new Vector3(1.08f, 0.34f, 0.10f));
        Transform neck = Part(horse.transform, "Neck", PrimitiveType.Capsule, coat, new Vector3(0, backHeight + 0.10f * s, 0.66f * s),
            new Vector3(38, 0, 0), new Vector3(0.30f, 0.40f, 0.32f) * s);
        Part(neck, "Mane", PrimitiveType.Cube, dark, new Vector3(0, 0.05f, -0.42f), Vector3.zero, new Vector3(0.28f, 1.7f, 0.25f));
        Transform head = Part(horse.transform, "Head", PrimitiveType.Cube, coat, new Vector3(0, backHeight + 0.30f * s, 1.00f * s),
            new Vector3(50, 0, 0), new Vector3(0.22f, 0.24f, 0.55f) * s);
        Part(head, "Ear L", PrimitiveType.Cube, dark, new Vector3(-0.28f, 0.6f, -0.35f), Vector3.zero, new Vector3(0.18f, 0.5f, 0.12f));
        Part(head, "Ear R", PrimitiveType.Cube, dark, new Vector3(0.28f, 0.6f, -0.35f), Vector3.zero, new Vector3(0.18f, 0.5f, 0.12f));
        Part(horse.transform, "Tail", PrimitiveType.Capsule, dark, new Vector3(0, backHeight - 0.25f * s, -0.86f * s),
            new Vector3(-30, 0, 0), new Vector3(0.12f, 0.32f, 0.12f) * s);
        float legLength = backHeight - 0.32f * s;
        Transform[] legs = new Transform[4];
        Vector3[] hips =
        {
            new(-0.19f * s, legLength, 0.52f * s), new(0.19f * s, legLength, 0.52f * s),
            new(-0.19f * s, legLength, -0.52f * s), new(0.19f * s, legLength, -0.52f * s)
        };
        string[] names = { "Leg FL", "Leg FR", "Leg BL", "Leg BR" };
        for (int i = 0; i < 4; i++)
        {
            Transform pivot = new GameObject(names[i]).transform;
            pivot.SetParent(horse.transform, false);
            pivot.localPosition = hips[i];
            Part(pivot, "Upper", PrimitiveType.Cylinder, coat, new Vector3(0, -legLength * 0.5f, 0), Vector3.zero,
                new Vector3(0.14f * s, legLength * 0.5f, 0.14f * s));
            Part(pivot, "Hoof", PrimitiveType.Cube, dark, new Vector3(0, -legLength + 0.05f * s, 0.02f * s), Vector3.zero,
                new Vector3(0.17f, 0.10f, 0.20f) * s);
            legs[i] = pivot;
        }
        HorseGait gait = root.GetComponent<HorseGait>() ?? root.gameObject.AddComponent<HorseGait>();
        SerializedObject data = new SerializedObject(gait);
        SetArray(data.FindProperty("frontLegs"), legs[0], legs[1]);
        SetArray(data.FindProperty("backLegs"), legs[2], legs[3]);
        data.FindProperty("body").objectReferenceValue = body;
        data.FindProperty("head").objectReferenceValue = head;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------------------------------------------------------- buildings
    private static NetworkObject BuildStable(UnitData cavalry, NetworkObject cavalryUnit)
    {
        return BuildStructure(StablePrefab, "NetworkStable", "Stable", 750, 18f, new Vector2(4.2f, 4.2f),
            ResourceType.Wood, 200, new ResourceCost(0, 0, 75, 0), 22f,
            visual => Model(visual, "EA03_Village_AnimalBreeding_Hovel_01a_PRE", 8f),
            root =>
            {
                Transform spawn = new GameObject("SpawnPoint").transform;
                spawn.SetParent(root.transform, false);
                spawn.localPosition = new Vector3(0, 0, 8.5f);
                SpawnPositionProvider spawns = root.AddComponent<SpawnPositionProvider>();
                Set(spawns, "spawnPoint", spawn);
                Set(spawns, "spawnRadius", 2f);
                UnitProduction production = root.AddComponent<UnitProduction>();
                SerializedObject p = new SerializedObject(production);
                SetArray(p.FindProperty("availableUnits"), cavalry);
                p.FindProperty("spawnPositionProvider").objectReferenceValue = spawns;
                p.ApplyModifiedPropertiesWithoutUndo();
                NetworkBuildingProduction network = root.AddComponent<NetworkBuildingProduction>();
                SerializedObject n = new SerializedObject(network);
                SerializedProperty options = n.FindProperty("options");
                options.arraySize = 1;
                options.GetArrayElementAtIndex(0).FindPropertyRelative("unitData").objectReferenceValue = cavalry;
                options.GetArrayElementAtIndex(0).FindPropertyRelative("networkPrefab").objectReferenceValue = cavalryUnit;
                n.ApplyModifiedPropertiesWithoutUndo();
                root.AddComponent<BuildingSelection>();
            });
    }

    private static NetworkObject BuildCatapultTower()
    {
        return BuildStructure(CatapultPrefab, "NetworkCatapultTower", "CatapultTower", 650, 20f, new Vector2(2.8f, 2.8f),
            ResourceType.Wood, 150, new ResourceCost(0, 150, 50, 0), 24f,
            visual =>
            {
                Model(visual, "EA03_Village_platform_01a_PRE", 5f);
            },
            root =>
            {
                Transform visual = root.transform.Find("Visual");
                float top = TopOf(visual);
                Material wood = Mat("CatapultWood", new Color(0.45f, 0.31f, 0.18f));
                Material darkWood = Mat("CatapultDarkWood", new Color(0.28f, 0.19f, 0.11f));
                Material stone = Mat("CatapultStone", new Color(0.45f, 0.44f, 0.42f));
                Part(root.transform, "Plinth", PrimitiveType.Cube, stone, new Vector3(0, top + 0.45f, 0), Vector3.zero, new Vector3(3.2f, 0.9f, 3.2f));
                Part(root.transform, "Plinth cap", PrimitiveType.Cube, darkWood, new Vector3(0, top + 0.95f, 0), Vector3.zero, new Vector3(3.4f, 0.12f, 3.4f));
                top += 1.0f;
                Transform turret = new GameObject("Turret").transform;
                turret.SetParent(root.transform, false);
                turret.localPosition = new Vector3(0, top, 0);
                Part(turret, "Base", PrimitiveType.Cube, darkWood, new Vector3(0, 0.15f, 0), Vector3.zero, new Vector3(2.2f, 0.3f, 2.6f));
                Part(turret, "Upright L", PrimitiveType.Cube, wood, new Vector3(-0.8f, 0.95f, 0), Vector3.zero, new Vector3(0.22f, 1.5f, 0.22f));
                Part(turret, "Upright R", PrimitiveType.Cube, wood, new Vector3(0.8f, 0.95f, 0), Vector3.zero, new Vector3(0.22f, 1.5f, 0.22f));
                Part(turret, "Axle", PrimitiveType.Cylinder, darkWood, new Vector3(0, 1.55f, 0), new Vector3(0, 0, 90), new Vector3(0.16f, 0.9f, 0.16f));
                Part(turret, "Wheel L", PrimitiveType.Cylinder, darkWood, new Vector3(-1.15f, 0.45f, 0.8f), new Vector3(0, 0, 90), new Vector3(0.7f, 0.06f, 0.7f));
                Part(turret, "Wheel R", PrimitiveType.Cylinder, darkWood, new Vector3(1.15f, 0.45f, 0.8f), new Vector3(0, 0, 90), new Vector3(0.7f, 0.06f, 0.7f));
                Transform arm = new GameObject("Arm").transform;
                arm.SetParent(turret, false);
                arm.localPosition = new Vector3(0, 1.55f, 0);
                arm.localRotation = Quaternion.Euler(-35f, 0, 0); // rest: bucket low at the back
                Part(arm, "Beam", PrimitiveType.Cube, wood, new Vector3(0, 0, -0.6f), Vector3.zero, new Vector3(0.18f, 0.18f, 2.6f));
                Part(arm, "Bucket", PrimitiveType.Cube, darkWood, new Vector3(0, 0.12f, -1.85f), Vector3.zero, new Vector3(0.55f, 0.18f, 0.55f));
                Part(arm, "Stone", PrimitiveType.Sphere, stone, new Vector3(0, 0.33f, -1.85f), Vector3.zero, Vector3.one * 0.42f);
                Part(arm, "Counterweight", PrimitiveType.Cube, stone, new Vector3(0, -0.25f, 0.75f), Vector3.zero, new Vector3(0.6f, 0.6f, 0.6f));
                Transform launch = new GameObject("LaunchPoint").transform;
                launch.SetParent(turret, false);
                launch.localPosition = new Vector3(0, 3.3f, 0.4f);
                SiegeEngine engine = root.AddComponent<SiegeEngine>();
                Set(engine, "turret", turret);
                Set(engine, "arm", arm);
                Set(engine, "launchPoint", launch);
            });
    }

    private static NetworkObject BuildFarm()
    {
        return BuildStructure(FarmPrefab, "NetworkFarm", "Farm", 400, 12f, new Vector2(4f, 4f),
            ResourceType.Wood, 150, new ResourceCost(0, 0, 0, 0), 14f,
            visual =>
            {
                Model(visual, "EA03_Fence_VegetablePatch_02a_PRE", 7.5f);
                GameObject shed = Model(visual, "EA03_Village_OutBuilding_Shed_01a_PRE", 3.2f);
                if (shed != null) shed.transform.localPosition += new Vector3(2.6f, 0, 2.6f);
                Material soil = Mat("FarmSoil", new Color(0.36f, 0.25f, 0.16f));
                Material crop = Mat("FarmCrop", new Color(0.55f, 0.70f, 0.25f));
                Material wheat = Mat("FarmWheat", new Color(0.86f, 0.74f, 0.36f));
                Part(visual, "Soil", PrimitiveType.Cube, soil, new Vector3(-0.6f, 0.05f, -0.4f), Vector3.zero, new Vector3(5.6f, 0.1f, 5.2f));
                for (int row = 0; row < 5; row++)
                    for (int plant = 0; plant < 7; plant++)
                        Part(visual, "Crop", PrimitiveType.Cube, (row + plant) % 3 == 0 ? wheat : crop,
                            new Vector3(-3f + row * 1.1f, 0.3f, -2.7f + plant * 0.75f), new Vector3(0, plant * 17f, 0), new Vector3(0.45f, 0.5f, 0.45f));
            },
            root =>
            {
                PassiveIncome income = root.AddComponent<PassiveIncome>();
                Set(income, "amount", 6f);
                Set(income, "interval", 5f);
            });
    }

    private static NetworkObject BuildStructure(string path, string rootName, string buildingName, int health, float buildTime,
        Vector2 footprint, ResourceType costType, int cost, ResourceCost extra, float sight,
        Action<Transform> buildVisual, Action<GameObject> addRole)
    {
        GameObject root = new GameObject(rootName);
        try
        {
            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            root.AddComponent<UnitTeam>();
            Set(root.AddComponent<UnitHealth>(), "maxHealth", health);
            root.AddComponent<NetworkUnitState>();
            Transform visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            buildVisual(visual);
            FixLods(visual.gameObject);
            RemoveModelColliders(visual.gameObject);

            Building building = root.AddComponent<Building>();
            building.buildingName = buildingName;
            building.grantsPopulationCapacity = true;
            building.populationCapacityBonus = 5;
            building.costType = costType;
            building.buildCost = cost;
            building.extraCost = extra;
            building.buildTime = buildTime;
            building.footprintHalfSize = footprint;
            building.isBuilt = false;
            building.constructionStarted = false;
            root.AddComponent<NetworkHouseConstruction>();

            Bounds bounds = VisualBounds(visual);
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = bounds.center - root.transform.position;
            box.size = new Vector3(footprint.x * 2f, Mathf.Max(1.5f, bounds.size.y), footprint.y * 2f);
            box.center = new Vector3(0, box.size.y * 0.5f, 0);

            Set(root.AddComponent<FogEntity>(), "sightRadius", sight);
            StructureHealthBar bar = root.AddComponent<StructureHealthBar>();
            Set(bar, "width", Mathf.Clamp(footprint.x * 1.2f, 3f, 6f));
            Set(bar, "heightAboveTop", 0.8f);
            addRole(root);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
            if (!success || saved == null) throw new InvalidOperationException("Could not save " + path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<NetworkObject>();
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static void ConfigureHouse()
    {
        string path = Buildings + "NetworkHouse.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Building house = root.GetComponent<Building>();
            house.grantsPopulationCapacity = true;
            house.populationCapacityBonus = 5;
            house.footprintHalfSize = new Vector2(2.2f, 2.2f);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static void BuildCatalog(NetworkObject stable, NetworkObject catapult, NetworkObject farm)
    {
        BuildingCatalog catalog = AssetDatabase.LoadAssetAtPath<BuildingCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<BuildingCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }
        NetworkObject house = AssetDatabase.LoadAssetAtPath<GameObject>(Buildings + "NetworkHouse.prefab").GetComponent<NetworkObject>();
        SerializedObject data = new SerializedObject(catalog);
        SerializedProperty options = data.FindProperty("options");
        options.arraySize = 4;
        Option(options.GetArrayElementAtIndex(0), "house", "House", "Shelter for your people. Cheapest way to raise the population limit.",
            house, new Color(0.83f, 0.73f, 0.49f));
        Option(options.GetArrayElementAtIndex(1), "stable", "Stable", "Trains Cavalry: fast, tough riders for raids and flanking.",
            stable, new Color(0.62f, 0.45f, 0.30f));
        Option(options.GetArrayElementAtIndex(2), "catapult_tower", "Catapult Tower", "Defense. Hurls boulders at enemies in range; double damage to buildings.",
            catapult, new Color(0.85f, 0.42f, 0.32f));
        Option(options.GetArrayElementAtIndex(3), "farm", "Farm", "Economy. Grows Food on its own: +72 Food per minute.",
            farm, new Color(0.56f, 0.78f, 0.42f));
        data.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);
    }

    private static void Option(SerializedProperty option, string id, string name, string role, NetworkObject prefab, Color accent)
    {
        option.FindPropertyRelative("id").stringValue = id;
        option.FindPropertyRelative("displayName").stringValue = name;
        option.FindPropertyRelative("role").stringValue = role;
        option.FindPropertyRelative("prefab").objectReferenceValue = prefab;
        option.FindPropertyRelative("accent").colorValue = accent;
    }

    // ---------------------------------------------------------------- balance
    private static void ApplyBalance()
    {
        EditPrefab("Assets/Prefabs/NetworkSoldierUnit.prefab", root =>
        {
            Set(root.GetComponent<UnitCombat>(), "attackDamage", 32f); // main melee fighter hits hardest
        });
        EditPrefab("Assets/Prefabs/NetworkArcherUnit.prefab", root =>
        {
            Set(root.GetComponent<RangedCombat>(), "attackDamage", 22f);
        });
        EditPrefab("Assets/Prefabs/NetworkWorkerUnit.prefab", root => MakeFighter(root, 6, 1.6f, 6f));
        EditPrefab("Assets/Prefabs/NetworkBuilderUnit.prefab", root => MakeFighter(root, 8, 1.6f, 6f));
        EditPrefab(Buildings + "NetworkStronghold.prefab", root =>
        {
            Set(root.GetComponent<UnitHealth>(), "maxHealth", 3000f); // per Stronghold building (was 1500)
        });
    }

    // Workers and Builders defend themselves: weak melee, short auto-attack range.
    private static void MakeFighter(GameObject root, int damage, float cooldown, float detection)
    {
        UnitCombat combat = root.GetComponent<UnitCombat>() ?? root.AddComponent<UnitCombat>();
        Set(combat, "attackDamage", damage); Set(combat, "attackRange", 2.2f); Set(combat, "attackCooldown", cooldown);
        AttackTarget attack = root.GetComponent<AttackTarget>() ?? root.AddComponent<AttackTarget>();
        Set(attack, "attackRange", 2.2f);
        AutoAttack auto = root.GetComponent<AutoAttack>() ?? root.AddComponent<AutoAttack>();
        Set(auto, "detectionRange", detection);
    }

    private static void EditPrefab(string path, Action<GameObject> edit)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try { edit(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // ---------------------------------------------------------------- helpers
    private static GameObject Model(Transform parent, string prefabName, float width)
    {
        string guid = AssetDatabase.FindAssets(prefabName + " t:Prefab").FirstOrDefault(g =>
            System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)) == prefabName);
        if (guid == null) { Debug.LogWarning("Model not found: " + prefabName); return null; }
        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)));
        model.transform.SetParent(parent, false);
        model.transform.localPosition = Vector3.zero;
        Bounds bounds = VisualBounds(model.transform);
        float size = Mathf.Max(bounds.size.x, bounds.size.z);
        if (size > 0.01f) model.transform.localScale *= width / size;
        bounds = VisualBounds(model.transform);
        // Centre on the parent and stand on the ground.
        Vector3 offset = parent.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        model.transform.position += offset;
        return model;
    }

    private static Bounds VisualBounds(Transform root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(root.position, Vector3.zero);
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    private static float TopOf(Transform visual) => visual == null ? 1f : VisualBounds(visual).max.y - visual.root.position.y;

    private static void FixLods(GameObject visual)
    {
        foreach (LODGroup group in visual.GetComponentsInChildren<LODGroup>(true))
        {
            LOD[] lods = group.GetLODs();
            float[] thresholds = { 0.12f, 0.04f, 0.005f };
            for (int i = 0; i < lods.Length && i < thresholds.Length; i++) lods[i].screenRelativeTransitionHeight = thresholds[i];
            group.SetLODs(lods);
        }
    }

    // One BoxCollider on the root is the click/attack footprint; model colliders would block spawns oddly.
    private static void RemoveModelColliders(GameObject visual)
    {
        foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
    }

    private static Transform Part(Transform parent, string name, PrimitiveType type, Material material, Vector3 position, Vector3 euler, Vector3 scale)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localRotation = Quaternion.Euler(euler);
        part.transform.localScale = scale;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
        return part.transform;
    }

    private static Material Mat(string name, Color color)
    {
        string path = MaterialFolder + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        material.color = color;
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.15f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }

    private static void SetArray(SerializedProperty array, params Object[] values)
    {
        array.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static void Set(Object target, string field, Object value)
    {
        SerializedObject data = new SerializedObject(target);
        SerializedProperty property = data.FindProperty(field) ?? throw new InvalidOperationException($"{target.GetType().Name}.{field} not found");
        property.objectReferenceValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Set(Object target, string field, string value)
    {
        SerializedObject data = new SerializedObject(target);
        SerializedProperty property = data.FindProperty(field) ?? throw new InvalidOperationException($"{target.GetType().Name}.{field} not found");
        property.stringValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Set(Object target, string field, float value)
    {
        SerializedObject data = new SerializedObject(target);
        SerializedProperty property = data.FindProperty(field) ?? throw new InvalidOperationException($"{target.GetType().Name}.{field} not found");
        if (property.propertyType == SerializedPropertyType.Integer) property.intValue = Mathf.RoundToInt(value);
        else property.floatValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
