using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 编辑模式俯拍血迹贴花，用于肉眼确认形态（不进 Play，避开 MCP 桥卡死）。
/// 入口：Tools/别回头/血迹截图，batchmode 用 -executeMethod DecalShot.Run。
/// </summary>
public static class DecalShot
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string OutDir = @"C:\Users\36196\Desktop\Game\_logs";

    [MenuItem("Tools/别回头/血迹截图")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Directory.CreateDirectory(OutDir);
        Shoot(new Vector3(21.0f, 0.03f, 11.4f), "decal_corridor", 2.9f, 2.6f);
        Shoot(new Vector3(10.2f, 0.03f, 53.0f), "decal_morgue", 2.9f, 3.0f);
        Shoot(new Vector3(45.0f, 0.03f, 55.0f), "decal_corridor2", 2.9f, 3.0f);
        AssetDatabase.Refresh();
        EditorApplication.Exit(0);
    }

    static void Shoot(Vector3 center, string name, float height, float orthoSize)
    {
        GameObject go = new GameObject("DecalShotCam");
        Camera cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.02f, 0.02f, 0.03f);
        cam.orthographic = true;
        cam.orthographicSize = orthoSize;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = height + 2f;
        cam.transform.position = center + Vector3.up * height;
        cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        RenderTexture rt = new RenderTexture(900, 700, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(900, 700, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0f, 0f, 900f, 700f), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(go);
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Debug.Log("[DecalShot] " + name + " @ " + center);
    }
}
