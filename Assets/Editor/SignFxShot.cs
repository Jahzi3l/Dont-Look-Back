using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Batchmode 取证：进 Play，拍 s02 标牌的正面/背面，并列出出口特效节点是否还在。
// 只写 _logs，不改场景。
[InitializeOnLoad]
public static class SignFxShot
{
    const string PhaseKey = "dsh.signfx.phase";
    const string OutDir = @"C:\Users\36196\Desktop\Game\_logs\signfx";
    const string LogFile = @"C:\Users\36196\Desktop\Game\_logs\signfx.log";

    static double at;
    static readonly StringBuilder log = new StringBuilder();

    static SignFxShot()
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
            DumpNodes();
            GameObject sign = GameObject.Find("Sign_s02");
            if (sign == null) { log.AppendLine("NO Sign_s02"); Finish(1); return; }

            Vector3 p = sign.transform.position;
            Vector3 fwd = sign.transform.forward;
            log.AppendLine(string.Format("s02 pos=({0:F2},{1:F2},{2:F2}) fwd=({3:F2},{4:F2},{5:F2})", p.x, p.y, p.z, fwd.x, fwd.y, fwd.z));

            Capture(p + fwd * 2.4f, -fwd, "s02_front.png");
            Capture(p - fwd * 2.4f, fwd, "s02_back.png");
            Finish(0);
        }
        catch (Exception e)
        {
            log.AppendLine("EXCEPTION " + e);
            Finish(1);
        }
    }

    static void DumpNodes()
    {
        string[] names = { "ExitFx", "ExitGuideArrows", "SignHalo", "SignLight", "ExitLight", "ExitGlow", "ExitGuideRing", "ExitWallBoards" };
        Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
        for (int i = 0; i < names.Length; i++)
        {
            int hit = 0;
            for (int j = 0; j < all.Length; j++)
            {
                Transform t = all[j];
                if (t == null || t.name != names[i]) continue;
                if (!t.gameObject.scene.IsValid()) continue;
                hit++;
            }
            log.AppendLine("node " + names[i] + " count=" + hit);
        }
    }

    static void Capture(Vector3 pos, Vector3 look, string file)
    {
        GameObject camGo = new GameObject("TmpShotCam");
        Camera cam = camGo.AddComponent<Camera>();
        cam.transform.position = pos;
        cam.transform.rotation = Quaternion.LookRotation(look, Vector3.up);
        cam.fieldOfView = 55f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 60f;

        GameObject lampGo = new GameObject("TmpShotLamp");
        Light lamp = lampGo.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.range = 9f;
        lamp.intensity = 3.5f;
        lamp.color = Color.white;
        lampGo.transform.position = pos + Vector3.up * 0.4f;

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
        log.AppendLine("shot " + file + " exists=" + File.Exists(path) + " bytes=" + (File.Exists(path) ? new FileInfo(path).Length : 0));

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
