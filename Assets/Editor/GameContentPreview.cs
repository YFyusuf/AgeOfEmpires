#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Renders the new content (Stable, Catapult Tower, Farm, Cavalry next to a Soldier and a House) to a PNG
// so it can be checked without opening the Editor.
// Batch: -executeMethod GameContentPreview.RunBatch -previewOut <file.png>
public static class GameContentPreview
{
    public static void RunBatch()
    {
        try
        {
            string output = Argument("-previewOut") ?? Path.GetFullPath("CONTENT_PREVIEW.png");
            Render(output);
            EditorApplication.Exit(0);
        }
        catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
    }

    [MenuItem("RTS/Development/Render Content Preview")]
    private static void RenderFromMenu() => Render(Path.GetFullPath("CONTENT_PREVIEW.png"));

    private static void Render(string output)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = Vector3.one * 8f;
        Material groundMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        groundMaterial.SetColor("_BaseColor", new Color(0.36f, 0.45f, 0.28f));
        ground.GetComponent<Renderer>().sharedMaterial = groundMaterial;
        Light sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.3f;
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);

        Place("Assets/Prefabs/MultiplayerBuildings/NetworkHouse.prefab", new Vector3(-16, 0, 6));
        Place("Assets/Prefabs/MultiplayerBuildings/NetworkStable.prefab", new Vector3(-5, 0, 6));
        Place("Assets/Prefabs/MultiplayerBuildings/NetworkCatapultTower.prefab", new Vector3(6, 0, 6));
        Place("Assets/Prefabs/MultiplayerBuildings/NetworkFarm.prefab", new Vector3(17, 0, 6));
        Place("Assets/Prefabs/NetworkSoldierUnit.prefab", new Vector3(-2, 0, -5));
        Place("Assets/Prefabs/NetworkCavalryUnit.prefab", new Vector3(1.5f, 0, -5), 30f);
        Place("Assets/Prefabs/NetworkCavalryUnit.prefab", new Vector3(5f, 0, -5), 90f);

        Camera camera = new GameObject("Camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 17, -27);
        camera.transform.LookAt(new Vector3(0, 1.5f, 1));
        camera.fieldOfView = 50f;
        camera.backgroundColor = new Color(0.55f, 0.70f, 0.85f);
        camera.clearFlags = CameraClearFlags.SolidColor;
        Shoot(camera, output);

        // Close-up of the cavalry.
        camera.transform.position = new Vector3(3, 3.2f, -10.5f);
        camera.transform.LookAt(new Vector3(3, 1.1f, -5));
        camera.fieldOfView = 40f;
        Shoot(camera, Path.Combine(Path.GetDirectoryName(output), Path.GetFileNameWithoutExtension(output) + "_cavalry.png"));
    }

    private static void Shoot(Camera camera, string output)
    {
        RenderTexture target = new RenderTexture(1600, 900, 24);
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        Texture2D image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
        image.Apply();
        File.WriteAllBytes(output, image.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
        Debug.Log("Content preview written to " + output);
    }

    private static void Place(string path, Vector3 position, float yaw = 0f)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("Missing " + path); return; }
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true)) renderer.enabled = true;
        foreach (Canvas canvas in instance.GetComponentsInChildren<Canvas>(true)) canvas.enabled = false;
    }

    private static string Argument(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
        return null;
    }
}
#endif
