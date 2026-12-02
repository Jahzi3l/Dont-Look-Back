using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Batchmode 取证：进 Play，拍中庭北侧与西南门洞，并列出中庭上空的渲染物。
// 只写 _logs，不改场景。
[InitializeOnLoad]
public static class AtriumShot
{
    const string PhaseKey = "dsh.atriumshot.phase";
    const string OutDir = @"C:\Users\36196\Desktop\Game\_logs\atrium";
    const string LogFile = @"C:\Users\36196\Desktop\Game\_logs\atriumshot.log";

    static double at;
    static readonly StringBuilder log = new StringBuilder();

    static AtriumShot()
    {
        if (EditorPrefs.GetString(PhaseKey, "") == "") return;
        EditorApplication.update += Tick;
    }

    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        EditorPrefs.SetString(PhaseKey, "enter");
        EditorApplication.update += Tick;
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        EditorApplication.isPlaying = true;
    }

    static void Tick()
    {
        string phase = EditorPrefs.GetString(PhaseKey, "");
        if (phase == "enter")
        {
            if (!EditorApplication.isPlaying) return;
            if (Time.realtimeSinceStartup < 2.0f) return;
            EditorPrefs.SetString(PhaseKey, "wait");
            at = Time.realtimeSinceStartup;
            return;
        }
        if (phase == "wait")
        {
            if (Time.realtimeSinceStartup - at < 3.0f) return;
            EditorPrefs.SetString(PhaseKey, "done");
            Shoot();
        }
    }

    static void Shoot()
    {
        try
        {
            int stems = 0;
            int lamps = 0;
            Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null || !t.gameObject.scene.IsValid()) continue;
                if (t.name.StartsWith("PowerLamp_")) lamps++;
                if (t.name == "HoodStem") stems++;
            }
            log.AppendLine("lamps=" + lamps + " stems=" + stems);

            Renderer[] allR = Resources.FindObjectsOfTypeAll<Renderer>();
            int hit = 0;
            for (int i = 0; i < allR.Length; i++)
            {
                Renderer rr = allR[i];
                if (rr == null || !rr.enabled || !rr.gameObject.scene.IsValid()) continue;
                Vector3 c = rr.bounds.center;
                Vector3 s = rr.bounds.size;
                bool inBox = c.x >= 36f && c.x <= 48f && c.z >= 26f && c.z <= 36f && c.y >= 0f && c.y <= 6f;
                bool nameHit = rr.name.IndexOf("Sign", StringComparison.OrdinalIgnoreCase) >= 0
                            || rr.name.IndexOf("Board", StringComparison.OrdinalIgnoreCase) >= 0
                            || rr.name.IndexOf("Plate", StringComparison.OrdinalIgnoreCase) >= 0
                            || rr.name.IndexOf("Lintel", StringComparison.OrdinalIgnoreCase) >= 0
                            || rr.name.IndexOf("Header", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!inBox && !nameHit) continue;
                log.AppendLine(string.Format("[ATR] {0} path={1} on={2} c=({3:F2},{4:F2},{5:F2}) s=({6:F2},{7:F2},{8:F2})",
                    rr.name, HPath(rr.transform), rr.enabled, c.x, c.y, c.z, s.x, s.y, s.z));
                if (++hit > 120) break;
            }
            log.AppendLine("atriumBoxCandidates=" + hit);

            Capture(new Vector3(41f, 1.65f, 48.2f), new Vector3(41f, 2.55f, 32f), "atrium_north.png", true);
            Capture(new Vector3(21.5f, 1.65f, 8.5f), new Vector3(21.5f, 1.2f, 14f), "door_nw.png", true);
            Capture(new Vector3(45f, 2.10f, 33.5f), new Vector3(45f, 3.22f, 29f), "lamp_close.png", false);
            Finish(0);
        }
        catch (Exception e)
        {
            log.AppendLine("EXCEPTION " + e);
            Finish(1);
        }
    }

    static string HPath(Transform t)
    {
        StringBuilder sb = new StringBuilder(t.name);
        Transform p = t.parent;
        int guard = 0;
        while (p != null && guard++ < 8) { sb.Insert(0, p.name + "/"); p = p.parent; }
        return sb.ToString();
    }

    static void Capture(Vector3 pos, Vector3 look, string file, bool addLight)
    {
        GameObject camGo = new GameObject("TmpShotCam");
        Camera cam = camGo.AddComponent<Camera>();
        cam.transform.position = pos;
        cam.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
        cam.fieldOfView = 60f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 70f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;

        GameObject lampGo = null;
        if (addLight)
        {
            lampGo = new GameObject("TmpShotLamp");
            Light lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Directional;
            lamp.intensity = 0.75f;
            lamp.color = new Color(1f, 0.96f, 0.86f);
            lampGo.transform.rotation = cam.transform.rotation;
        }

        const int w = 1280, h = 720;
        RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;

        string path = Path.Combine(OutDir, file);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        log.AppendLine("shot " + file + " bytes=" + new FileInfo(path).Length);

        UnityEngine.Object.Destroy(tex);
        rt.Release();
        UnityEngine.Object.Destroy(rt);
        UnityEngine.Object.Destroy(camGo);
        UnityEngine.Object.Destroy(lampGo);
    }

    static void Finish(int code)
    {
        try { File.WriteAllText(LogFile, log.ToString(), new UTF8Encoding(false)); } catch (Exception e) { Debug.Log("write failed: " + e); }
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(code);
    }
}
