using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// 主菜单场景生成器 + Windows 独立包构建入口。
/// 批处理：Unity.exe -batchmode -quit -projectPath ... -executeMethod MenuSceneBuilder.BuildAll
/// 菜单：Tools/别回头/重建主菜单场景、Tools/别回头/出 Windows 包
/// </summary>
public static class MenuSceneBuilder
{
    const string ScenesDir = "Assets/Scenes";
    const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    const string GameScenePath = "Assets/Scenes/SampleScene.unity";
    const string MaterialsDir = "Assets/Materials";
    const string BuildDir = "Build";
    const string ExeName = "DontLookBack.exe";

    [MenuItem("Tools/别回头/重建主菜单场景")]
    public static void BuildMenuSceneMenu()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildMenuScene();
    }

    [MenuItem("Tools/别回头/出 Windows 包")]
    public static void BuildAllMenu()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildMenuScene();
        BuildPlayer();
    }

    /// <summary>批处理总入口：建场景 → 写 Build Settings → 出包。</summary>
    public static void BuildAll()
    {
        try
        {
            BuildMenuScene();
            BuildPlayer();
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Builder] 失败: " + e);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    // ---------------- 场景 ----------------

    public static void BuildMenuScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        Material wall = Mat("HospWall");
        Material floor = Mat("HospFloor");
        Material ceil = Mat("HospCeil");
        Material steel = Mat("HospSteel");
        Material sheet = Mat("HospSheet");
        Material door = Mat("HospDoor");
        Material trim = Mat("HospTrim");
        Material rust = Mat("HospRust");
        Material stain = Mat("HospStain");
        Material lamp = Mat("HospLampGlow");
        Material exitGlow = Mat("HospExitGlow");

        GameObject set = new GameObject("MenuSet");
        Transform root = set.transform;

        // 走廊：4.4m 宽，z = -2 .. 25
        Box("Floor", new Vector3(0f, -0.05f, 11.5f), new Vector3(4.4f, 0.1f, 27f), floor, root);
        Box("Ceiling", new Vector3(0f, 3.15f, 11.5f), new Vector3(4.4f, 0.1f, 27f), ceil, root);
        Box("WallL", new Vector3(-2.2f, 1.55f, 11.5f), new Vector3(0.2f, 3.1f, 27f), wall, root);
        Box("WallR", new Vector3(2.2f, 1.55f, 11.5f), new Vector3(0.2f, 3.1f, 27f), wall, root);
        Box("WallEnd", new Vector3(0f, 1.55f, 25.05f), new Vector3(4.4f, 3.1f, 0.2f), wall, root);
        Box("WallBack", new Vector3(0f, 1.55f, -2.05f), new Vector3(4.4f, 3.1f, 0.2f), wall, root);

        // 踢脚线
        Box("TrimL", new Vector3(-2.08f, 0.10f, 11.5f), new Vector3(0.04f, 0.2f, 27f), trim, root);
        Box("TrimR", new Vector3(2.08f, 0.10f, 11.5f), new Vector3(0.04f, 0.2f, 27f), trim, root);

        // 尽头的双开门
        Box("DoorFrameL", new Vector3(-0.72f, 1.15f, 24.92f), new Vector3(0.16f, 2.3f, 0.10f), trim, root);
        Box("DoorFrameR", new Vector3(0.72f, 1.15f, 24.92f), new Vector3(0.16f, 2.3f, 0.10f), trim, root);
        Box("DoorFrameTop", new Vector3(0f, 2.34f, 24.92f), new Vector3(1.6f, 0.14f, 0.10f), trim, root);
        Box("DoorL", new Vector3(-0.36f, 1.08f, 24.94f), new Vector3(0.66f, 2.12f, 0.06f), door, root);
        Box("DoorR", new Vector3(0.36f, 1.08f, 24.94f), new Vector3(0.66f, 2.12f, 0.06f), door, root);
        Box("DoorGap", new Vector3(0f, 1.08f, 24.96f), new Vector3(0.03f, 2.12f, 0.02f), rust, root);

        // 安全出口牌
        Box("ExitBoard", new Vector3(0f, 2.62f, 24.86f), new Vector3(1.05f, 0.30f, 0.05f), exitGlow, root);

        // 顶灯 3 组
        for (int i = 0; i < 3; i++)
        {
            float z = 3.5f + i * 7.5f;
            Box("LampHousing" + i, new Vector3(0f, 3.06f, z), new Vector3(1.5f, 0.07f, 0.26f), steel, root);
            Box("LampTubeA" + i, new Vector3(-0.36f, 3.01f, z), new Vector3(0.62f, 0.04f, 0.10f), lamp, root);
            Box("LampTubeB" + i, new Vector3(0.36f, 3.01f, z), new Vector3(0.62f, 0.04f, 0.10f), lamp, root);
        }

        // 天花板管线
        Box("PipeA", new Vector3(-1.65f, 2.92f, 11.5f), new Vector3(0.09f, 0.09f, 27f), rust, root);
        Box("PipeB", new Vector3(1.62f, 2.86f, 11.5f), new Vector3(0.07f, 0.07f, 27f), rust, root);

        // 病床
        GameObject gurney = new GameObject("Gurney");
        gurney.transform.SetParent(root, false);
        gurney.transform.localPosition = new Vector3(1.25f, 0f, 8.6f);
        gurney.transform.localRotation = Quaternion.Euler(0f, 9f, 0f);
        Box("GurneyBed", new Vector3(0f, 0.72f, 0f), new Vector3(0.76f, 0.08f, 1.95f), sheet, gurney.transform);
        Box("GurneyMattress", new Vector3(0f, 0.80f, 0f), new Vector3(0.70f, 0.10f, 1.86f), sheet, gurney.transform);
        for (int i = 0; i < 4; i++)
        {
            float x = (i % 2 == 0) ? -0.33f : 0.33f;
            float z = (i < 2) ? -0.86f : 0.86f;
            Box("GurneyLeg", new Vector3(x, 0.36f, z), new Vector3(0.05f, 0.72f, 0.05f), steel, gurney.transform);
        }
        Box("GurneyRail", new Vector3(0f, 1.02f, 0f), new Vector3(0.84f, 0.04f, 0.04f), steel, gurney.transform);

        // 输液架
        GameObject iv = new GameObject("IVStand");
        iv.transform.SetParent(root, false);
        iv.transform.localPosition = new Vector3(-1.45f, 0f, 11.8f);
        Box("IVPole", new Vector3(0f, 0.9f, 0f), new Vector3(0.04f, 1.8f, 0.04f), steel, iv.transform);
        Box("IVBase", new Vector3(0f, 0.03f, 0f), new Vector3(0.42f, 0.05f, 0.42f), steel, iv.transform);
        Box("IVBag", new Vector3(0.10f, 1.58f, 0f), new Vector3(0.14f, 0.26f, 0.06f), sheet, iv.transform);

        // 墙面污渍
        Stains(root, stain);

        // 灯光
        GameObject lights = new GameObject("Lights");
        Light main = PointLight("CorridorLight", new Vector3(0f, 2.86f, 6.5f),
            new Color(0.68f, 0.80f, 0.92f), 2.1f, 15f, lights.transform);
        main.shadows = LightShadows.Soft;
        PointLight("CorridorLight2", new Vector3(0f, 2.86f, 15.5f),
            new Color(0.64f, 0.76f, 0.88f), 1.15f, 12f, lights.transform);
        PointLight("EntranceFill", new Vector3(0f, 2.7f, -0.5f),
            new Color(0.55f, 0.68f, 0.80f), 0.65f, 8f, lights.transform);
        PointLight("ExitGlowLight", new Vector3(0f, 2.55f, 24.3f),
            new Color(0.32f, 1f, 0.52f), 1.1f, 4.5f, lights.transform);

        // 环境与雾
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.034f;
        RenderSettings.fogColor = new Color(0.010f, 0.016f, 0.020f);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.035f, 0.042f, 0.050f);
        RenderSettings.skybox = null;
        RenderSettings.reflectionIntensity = 0.15f;

        // 相机
        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        Camera cam = camGo.AddComponent<Camera>();
        camGo.AddComponent<AudioListener>();
        camGo.transform.position = new Vector3(0f, 1.58f, -1.15f);
        camGo.transform.rotation = Quaternion.identity;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.008f, 0.013f, 0.017f);
        cam.fieldOfView = 58f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 70f;
        cam.allowHDR = true;

        // 菜单控制器
        GameObject controller = new GameObject("MenuController");
        controller.AddComponent<MainMenuController>();

        if (!AssetDatabase.IsValidFolder(ScenesDir)) AssetDatabase.CreateFolder("Assets", "Scenes");
        EditorSceneManager.SaveScene(scene, MenuScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        WriteBuildSettings();
        Debug.Log("[Builder] 主菜单场景已生成: " + MenuScenePath);
    }

    static void WriteBuildSettings()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();
        scenes.Add(new EditorBuildSettingsScene(MenuScenePath, true));
        scenes.Add(new EditorBuildSettingsScene(GameScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log("[Builder] Build Settings: MainMenu(0), SampleScene(1)");
    }

    static Material Mat(string name)
    {
        string path = MaterialsDir + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) Debug.LogWarning("[Builder] 找不到材质: " + path);
        return mat;
    }

    static GameObject Box(string name, Vector3 localPos, Vector3 localScale, Material mat, Transform parent)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        if (renderer != null && mat != null) renderer.sharedMaterial = mat;
        Collider collider = go.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
        return go;
    }

    static void Stains(Transform root, Material stain)
    {
        Box("StainWallL1", new Vector3(-2.085f, 1.6f, 5.4f), new Vector3(0.02f, 1.3f, 1.1f), stain, root);
        Box("StainWallL2", new Vector3(-2.085f, 2.1f, 14.2f), new Vector3(0.02f, 0.9f, 0.7f), stain, root);
        Box("StainWallR1", new Vector3(2.085f, 1.2f, 10.2f), new Vector3(0.02f, 1.6f, 0.9f), stain, root);
        Box("StainWallR2", new Vector3(2.085f, 1.9f, 20.0f), new Vector3(0.02f, 1.0f, 1.3f), stain, root);
        Box("StainFloor1", new Vector3(-0.8f, 0.005f, 7.2f), new Vector3(1.1f, 0.01f, 1.6f), stain, root);
        Box("StainFloor2", new Vector3(1.1f, 0.005f, 17.4f), new Vector3(0.9f, 0.01f, 1.2f), stain, root);
    }

    static Light PointLight(string name, Vector3 pos, Color color, float intensity, float range, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        return light;
    }

    // ---------------- 构建 ----------------

    public static void BuildPlayer()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string buildDir = Path.Combine(projectRoot, BuildDir);
        Directory.CreateDirectory(buildDir);
        string exePath = Path.Combine(buildDir, ExeName);

        BuildPlayerOptions options = new BuildPlayerOptions();
        options.scenes = new string[] { MenuScenePath, GameScenePath };
        options.locationPathName = exePath;
        options.target = BuildTarget.StandaloneWindows64;
        options.options = BuildOptions.None;

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;
        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log("[Builder] 出包成功: " + exePath + "  大小 " + (summary.totalSize / 1024 / 1024) + " MB");
        }
        else
        {
            Debug.LogError("[Builder] 出包失败: " + summary.result + "  错误 " + summary.totalErrors);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    /// <summary>开发构建：仅供验收结算页使用（F9 作弊键只在 DEVELOPMENT_BUILD 下存在）。</summary>
    public static void BuildDev()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string buildDir = Path.Combine(projectRoot, BuildDir);
        Directory.CreateDirectory(buildDir);
        string exePath = Path.Combine(buildDir, ExeName);

        BuildPlayerOptions options = new BuildPlayerOptions();
        options.scenes = new string[] { MenuScenePath, GameScenePath };
        options.locationPathName = exePath;
        options.target = BuildTarget.StandaloneWindows64;
        options.options = BuildOptions.Development;

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;
        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log("[Builder] 开发包出包成功: " + exePath);
        }
        else
        {
            Debug.LogError("[Builder] 开发包出包失败: " + summary.result + "  错误 " + summary.totalErrors);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
