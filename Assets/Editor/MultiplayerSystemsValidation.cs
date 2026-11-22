#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Runs only when explicitly requested from the Editor menu. Never starts Photon or builds an EXE.
[InitializeOnLoad]
public static class MultiplayerSystemsValidation
{
    private const string RunningKey = "RTS.OfflineValidation";
    private static IEnumerator routine;
    private static readonly List<GameObject> fixtures = new();
    private static readonly List<string> results = new();
    static MultiplayerSystemsValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(RunningKey, false))
            {
                results.Clear();
                routine = Run();
                EditorApplication.update += Tick;
            }
        };
    }
    [MenuItem("RTS/Validation/Run Offline Systems Checks")]
    public static void Start()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != "Assets/Scenes/MainWorld.unity")
            throw new InvalidOperationException("Open MainWorld before running validation.");
        SessionState.SetBool(RunningKey, true);
        MainMenuPlayModeStart.BypassNextPlay(); EditorApplication.EnterPlaymode();
    }
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        results.Add("PASS " + message);
    }
    private static void Tick()
    {
        try { if (routine.MoveNext()) return; }
        catch (Exception exception) { results.Add("FAIL " + exception.Message); Debug.LogException(exception); }
        EditorApplication.update -= Tick;
        foreach (GameObject fixture in fixtures) if (fixture != null) Object.Destroy(fixture);
        fixtures.Clear();
        UnitSelection.ClearSelection();
        File.WriteAllLines("MULTIPLAYER_VALIDATION.txt", results);
        Debug.Log("RTS offline validation:\n" + string.Join("\n", results));
        SessionState.SetBool(RunningKey, false);
        EditorApplication.ExitPlaymode();
    }
    private static GameObject Track(GameObject instance) { fixtures.Add(instance); return instance; }
    private static IEnumerator Run()
    {
        double ready = EditorApplication.timeSinceStartup + 1;
        while (EditorApplication.timeSinceStartup < ready) yield return null;
        Check(Object.FindFirstObjectByType<Fusion.NetworkRunner>()?.IsRunning != true, "No Photon session is started by offline checks");
        RTSPlayerHUD hud = Object.FindFirstObjectByType<RTSPlayerHUD>();
        Check(hud != null, "MainWorld contains the HUD component");
        Transform marker = GameObject.Find("Player1BaseSpawn").transform;
        Vector3 near = marker.position + new Vector3(0, 0, -12);
        near.y = Terrain.activeTerrain.SampleHeight(near) + Terrain.activeTerrain.transform.position.y;
        Check(NavMesh.SamplePosition(near, out NavMeshHit hit, 12f, NavMesh.AllAreas), "Base has baked NavMesh coverage for gathering checks");
        GameObject workerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/WorkerUnit.prefab");
        GameObject worker = Track(Object.Instantiate(workerPrefab, hit.position, Quaternion.identity));
        NavMeshAgent agent = worker.GetComponent<NavMeshAgent>();
        Check(agent.Warp(hit.position), "Offline Worker agent binds to baked NavMesh");
        UnitSelection selection = worker.GetComponent<UnitSelection>();
        selection.Select();
        Text[] labels = hud.GetComponentsInChildren<Text>(true);
        Check(labels.Any(text => text.text == "Worker" && text.gameObject.activeInHierarchy), "Selection HUD uses Worker UnitData display name");
        GameObject soldierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SoldierUnit.prefab");
        GameObject soldierA = Track(Object.Instantiate(soldierPrefab, hit.position + Vector3.forward * 3, Quaternion.identity));
        GameObject soldierB = Track(Object.Instantiate(soldierPrefab, hit.position + Vector3.back * 3, Quaternion.identity));
        if (soldierA.GetComponent<AutoAttack>() != null) soldierA.GetComponent<AutoAttack>().enabled = false;
        if (soldierB.GetComponent<AutoAttack>() != null) soldierB.GetComponent<AutoAttack>().enabled = false;
        soldierA.GetComponent<UnitSelection>().Select(true);
        soldierB.GetComponent<UnitSelection>().Select(true);
        Check(labels.Any(text => text.text == "3 UNITS SELECTED") && labels.Any(text => text.text.Contains("1 Worker") && text.text.Contains("2 Soldier")), "Mixed selection groups exactly 1 Worker and 2 Soldier");
        GameObject selectionPanel = labels.First(text => text.text == "3 UNITS SELECTED").transform.parent.gameObject;
        UnitSelection.ClearSelection();
        Check(!selectionPanel.activeInHierarchy, "Selection panel hides after deselection");
        UnitTeam teamA = soldierA.GetComponent<UnitTeam>();
        UnitTeam teamB = soldierB.GetComponent<UnitTeam>();
        SerializedObject teamFields = new SerializedObject(teamB);
        teamFields.FindProperty("teamId").intValue = teamA.TeamId;
        teamFields.ApplyModifiedPropertiesWithoutUndo();
        Check(!teamA.IsEnemy(teamB), "Offline friendly teams do not attack each other");
        teamFields.FindProperty("teamId").intValue = teamA.TeamId + 1;
        teamFields.ApplyModifiedPropertiesWithoutUndo();
        Check(teamA.IsEnemy(teamB) && teamB.IsEnemy(teamA), "Offline hostility is symmetric");
        UnitHealth health = soldierB.GetComponent<UnitHealth>();
        int healthBefore = health.CurrentHealth;
        bool healthEvent = false;
        health.OnHealthChanged += (_, __) => healthEvent = true;
        health.TakeDamage(15);
        health.TakeDamage(-15);
        Check(health.CurrentHealth == healthBefore - 15 && healthEvent, "Health notifies the health bar and rejects negative damage");

        soldierA.transform.position = hit.position;
        soldierB.transform.position = hit.position + Vector3.forward;
        UnitCombat melee = soldierA.GetComponent<UnitCombat>();
        int meleeDamage = new SerializedObject(melee).FindProperty("attackDamage").intValue;
        int beforeMelee = health.CurrentHealth;
        melee.Attack(health);
        melee.Attack(health);
        Check(health.CurrentHealth == beforeMelee - meleeDamage, "Melee applies one hit and respects cooldown");
        GameObject archer = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ArcherUnit.prefab"), hit.position + Vector3.right * 2, Quaternion.identity));
        if (archer.GetComponent<AutoAttack>() != null) archer.GetComponent<AutoAttack>().enabled = false;
        UnitTeam archerTeam = archer.GetComponent<UnitTeam>();
        SerializedObject archerFields = new SerializedObject(archerTeam);
        archerFields.FindProperty("teamId").intValue = teamA.TeamId;
        archerFields.ApplyModifiedPropertiesWithoutUndo();
        RangedCombat ranged = archer.GetComponent<RangedCombat>();
        int rangedDamage = new SerializedObject(ranged).FindProperty("attackDamage").intValue;
        int beforeArrow = health.CurrentHealth;
        ranged.Attack(health);
        double arrowDeadline = EditorApplication.timeSinceStartup + 4;
        while (health.CurrentHealth == beforeArrow && EditorApplication.timeSinceStartup < arrowDeadline) yield return null;
        Check(health.CurrentHealth == beforeArrow - rangedDamage, "Archer aims, spawns the existing projectile and damages on impact");

        GameObject cameraObject = Track(new GameObject("Validation Camera", typeof(Camera), typeof(RTSCameraController)));
        RTSCameraController controller = cameraObject.GetComponent<RTSCameraController>();
        controller.enabled = false;
        Vector3 own = new Vector3(70, 0, 70), opponent = new Vector3(130, 0, 130);
        cameraObject.transform.SetPositionAndRotation(new Vector3(50, 30, 50), Quaternion.Euler(55, 0, 0));
        controller.FocusBase(own, opponent);
        Vector3 hostForward = Vector3.ProjectOnPlane(cameraObject.transform.forward, Vector3.up).normalized;
        Vector3 viewport = cameraObject.GetComponent<Camera>().WorldToViewportPoint(own);
        Check(Vector3.Dot(hostForward, (opponent - own).normalized) > 0.999f && (new Vector2(viewport.x, viewport.y) - Vector2.one * 0.5f).magnitude < 0.01f, "Host camera faces opponent with own base centered");
        controller.FocusBase(opponent, own);
        Vector3 clientForward = Vector3.ProjectOnPlane(cameraObject.transform.forward, Vector3.up).normalized;
        Check(Vector3.Dot(hostForward, clientForward) < -0.999f, "Client camera faces the opposite direction");

        GameObject resourceObject = Track(new GameObject("Validation scaled resource"));
        resourceObject.transform.position = hit.position + Vector3.right * 6;
        resourceObject.transform.localScale = Vector3.one * 2;
        BoxCollider collider = resourceObject.AddComponent<BoxCollider>();
        collider.center = new Vector3(-0.25f, 1f, 0.25f);
        collider.size = new Vector3(2, 2, 2);
        ResourceNode resource = resourceObject.AddComponent<ResourceNode>();
        resource.resourceType = ResourceType.Wood; resource.amount = 10;
        Physics.SyncTransforms();
        ResourceGathering gathering = worker.GetComponent<ResourceGathering>();
        Check(resource.TryGetApproachPosition(agent, gathering.gatherDistance, out Vector3 edge), "Scaled resource with offset pivot has a complete NavMesh approach path");
        Check(resource.SurfaceDistance(edge) <= gathering.gatherDistance && resource.SurfaceDistance(edge) >= agent.radius, "Approach point stays outside collider and within real gathering distance");
        Check(resource.Gather(-10) == 0 && resource.amount == 10, "Negative harvest requests cannot create resources");
        gathering.gatherInterval = 0.1f;
        int woodBefore = ResourceManager.Instance.wood;
        gathering.GatherResource(resource);
        new MoveCommand(worker.GetComponent<UnitMovement>(), worker.transform.position).Execute();
        Check(!gathering.IsGathering, "A new move command cancels gathering");
        gathering.GatherResource(resource);
        double deadline = EditorApplication.timeSinceStartup + 12;
        while (ResourceManager.Instance.wood == woodBefore && EditorApplication.timeSinceStartup < deadline) yield return null;
        Check(ResourceManager.Instance.wood == woodBefore + 10, "Worker traverses to collider edge and credits one offline harvest");
        yield return null;
        Check(resource == null && !gathering.IsGathering, "Exhausted resource is removed and gathering stops");
        Check(labels.Any(text => text.text == ResourceManager.Instance.wood.ToString("N0")), "Resource HUD updates through the resource-change event");
        GameObject remainder = Track(new GameObject("Validation remainder"));
        remainder.AddComponent<BoxCollider>();
        ResourceNode remainderNode = remainder.AddComponent<ResourceNode>();
        remainderNode.amount = 15;
        int firstHarvest = remainderNode.Gather(10);
        int secondHarvest = remainderNode.Gather(10);
        int thirdHarvest = remainderNode.Gather(10);
        Check(firstHarvest == 10 && secondHarvest == 5 && thirdHarvest == 0 && remainderNode.amount == 0,
            "Sequential harvests share the final remainder without negative amount or duplicate yield");
        Check(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/NetworkArcherUnit.prefab").GetComponent<AttackTarget>() != null, "Network Archer has the shared attack pursuit component");
        foreach (string type in new[] { "Worker", "Builder", "Soldier", "Archer" })
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Network{type}Unit.prefab");
            Check(prefab.GetComponent<NetworkUnitState>() != null && prefab.GetComponent<UnitTeam>() != null && prefab.GetComponent<UnitSelection>().DisplayName == type, $"Network {type} prefab has state, ownership team and UnitData label");
        }
        results.Add("NOT RUN: two-player Host/Client RPC, health replication, resource depletion replication and combat visuals.");
    }
}
#endif
