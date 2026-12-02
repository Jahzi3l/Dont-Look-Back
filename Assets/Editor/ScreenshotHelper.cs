using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ScreenshotHelper
{
    struct Shot
    {
        public string Name;
        public Vector3 Pos;
        public float Yaw;
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        string dir = "C:/Users/36196/Desktop/Game/_shots";
        Directory.CreateDirectory(dir);

        Shot[] shots =
        {
            new Shot { Name = "breaker_corridor", Pos = new Vector3(41f, 1.55f, 34.5f), Yaw = 180f },
            new Shot { Name = "breaker_west", Pos = new Vector3(13f, 1.55f, 34.0f), Yaw = 180f },
            new Shot { Name = "ward_dirty", Pos = new Vector3(11f, 1.55f, 12f), Yaw = 90f },
            new Shot { Name = "corridor_north", Pos = new Vector3(27f, 1.55f, 33f), Yaw = 180f }
        };

        foreach (var s in shots)
        {
            var go = new GameObject("ShotCam");
            var cam = go.AddComponent<Camera>();
            cam.transform.position = s.Pos;
            cam.transform.rotation = Quaternion.Euler(2f, s.Yaw, 0f);
            cam.fieldOfView = 65f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;

            var lightGo = new GameObject("ShotLight");
            lightGo.transform.SetParent(cam.transform, false);
            lightGo.transform.localPosition = new Vector3(0.2f, -0.15f, 0.1f);
            lightGo.transform.localRotation = Quaternion.Euler(84f, 0f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 15f;
            light.spotAngle = 80f;
            light.intensity = 2.8f;
            light.color = new Color(1f, 0.93f, 0.82f);

            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, s.Name + ".png"), tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(tex);
            Debug.Log("[Shot] " + s.Name);
        }
        Debug.Log("[ScreenshotHelper] done");
    }
}
