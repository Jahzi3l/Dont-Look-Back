using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Batchmode 排查（第二轮）：进 Play 跑一次 StartNewGame，
// 1) 按「离玩家水平距离」排序列出所有细长竖直件（18m 内）；
// 2) 单独列出名字带 Pipe/Conduit/Pole/Post/Rod/Stem 的件（不管尺寸）。
// 只写日志，不改场景、不改工程。
[InitializeOnLoad]
public static class StrayProbe
{
    const string PhaseKey = "dsh.strayprobe.phase";
    const string LogFile = @"C:\Users\36196\Desktop\Game\_logs\stray_probe.log";

    static readonly StringBuilder log = new StringBuilder();
    static MazeGameManager gm;
    static double phaseAt;

    static StrayProbe()
    {
        if (EditorPrefs.GetString(PhaseKey, "") == "") return;
        Application.logMessageReceived += OnUnityLog;
        EditorApplication.update += Tick;
    }

    public static void Run()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(LogFile));
        EditorPrefs.SetString(PhaseKey, "enter");
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnUnityLog;
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        EditorApplication.isPlaying = true;
    }

    static void OnUnityLog(string condition, string stackTrace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception)
            log.AppendLine("ENGINE-ERROR: " + condition);
    }

    static void Tick()
    {
        string phase = EditorPrefs.GetString(PhaseKey, "");
        if (phase == "" || phase == "done") return;

        if (phase == "enter")
        {
            if (!EditorApplication.isPlaying) return;
            if (Time.realtimeSinceStartup < 1.5f) return;
            gm = UnityEngine.Object.FindObjectOfType<MazeGameManager>();
            if (gm == null) { Finish(1, "no MazeGameManager"); return; }
            MethodInfo reset = typeof(MazeGameManager).GetMethod("StartNewGame", BindingFlags.NonPublic | BindingFlags.Instance);
            if (reset != null) reset.Invoke(gm, null);
            log.AppendLine("StartNewGame invoked");
            EditorPrefs.SetString(PhaseKey, "wait");
            phaseAt = Time.realtimeSinceStartup;
            return;
        }

        if (phase == "wait")
        {
            if (Time.realtimeSinceStartup - phaseAt < 3.0) return;
            Scan();
            Finish(0, "ok");
        }
    }

    struct Row
    {
        public string name, chain;
        public Vector3 c;
        public Vector3 s;
        public float dist;
    }

    static void Scan()
    {
        Vector3 pp = Vector3.zero;
        float py = 0f;
        Transform player = null;
        GameObject pgo = GameObject.Find("Player");
        if (pgo == null)
        {
            SurvivorRig rig = UnityEngine.Object.FindObjectOfType<SurvivorRig>();
            if (rig != null) pgo = rig.gameObject;
        }
        if (pgo == null)
        {
            Camera c0 = Camera.main;
            if (c0 != null) pgo = c0.gameObject;
        }
        if (pgo != null)
        {
            player = pgo.transform;
            pp = player.position;
            py = pp.y;
        }
        Camera cam = Camera.main;
        log.AppendLine(string.Format("player=({0:F2},{1:F2},{2:F2}) exists={3}", pp.x, pp.y, pp.z, player != null));
        if (cam != null) log.AppendLine(string.Format("camera pos=({0:F2},{1:F2},{2:F2}) fwd=({3:F2},{4:F2},{5:F2})",
            cam.transform.position.x, cam.transform.position.y, cam.transform.position.z,
            cam.transform.forward.x, cam.transform.forward.y, cam.transform.forward.z));

        Renderer[] all = Resources.FindObjectsOfTypeAll<Renderer>();
        log.AppendLine("renderers=" + all.Length);

        var rows = new List<Row>();
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null) continue;
            if (!r.gameObject.activeInHierarchy) continue;
            Bounds b = r.bounds;
            Vector3 s = b.size;
            float hx = Mathf.Max(s.x, s.z);
            if (b.center.y > 3.0f) continue;
            if (hx > 0.50f) continue;
            if (s.y < 0.20f || s.y > 3.0f) continue;
            if (Mathf.Abs(b.center.y - py) > 1.6f) continue; // 同一层
            Vector3 d = b.center; d.y = pp.y;
            float dist = Vector3.Distance(d, pp);
            if (dist > 18f) continue;
            var row = new Row();
            row.name = r.name; row.chain = Chain(r.transform.parent);
            row.c = b.center; row.s = s; row.dist = dist;
            rows.Add(row);
        }
        rows.Sort((a, b2) => a.dist.CompareTo(b2.dist));
        log.AppendLine("nearThin=" + rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            Row q = rows[i];
            log.AppendLine(string.Format(
                "[NEAR {0,5:F1}m] {1} | chain={2} | pos=({3:F2},{4:F2},{5:F2}) | size=({6:F2},{7:F2},{8:F2})",
                q.dist, q.name, q.chain, q.c.x, q.c.y, q.c.z, q.s.x, q.s.y, q.s.z));
        }

        // 名字白名单：不管尺寸，全列
        log.AppendLine("---- name hits ----");
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null) continue;
            if (!r.gameObject.activeInHierarchy) continue;
            string n = r.name;
            if (n.IndexOf("Pipe", StringComparison.OrdinalIgnoreCase) < 0 &&
                n.IndexOf("Conduit", StringComparison.OrdinalIgnoreCase) < 0 &&
                n.IndexOf("Pole", StringComparison.OrdinalIgnoreCase) < 0 &&
                n.IndexOf("Post", StringComparison.OrdinalIgnoreCase) < 0 &&
                n.IndexOf("Rod", StringComparison.OrdinalIgnoreCase) < 0 &&
                n.IndexOf("Stem", StringComparison.OrdinalIgnoreCase) < 0) continue;
            Bounds b = r.bounds;
            if (Mathf.Abs(b.center.y - py) > 1.6f) continue;
            log.AppendLine(string.Format("[NAME] {0} | chain={1} | pos=({2:F2},{3:F2},{4:F2}) | size=({5:F2},{6:F2},{7:F2})",
                n, Chain(r.transform.parent), b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z));
        }
    }

    static string Chain(Transform t)
    {
        if (t == null) return "<none>";
        string p = t.name;
        int guard = 0;
        while (t.parent != null && guard++ < 10)
        {
            t = t.parent;
            p = t.name + "/" + p;
        }
        return p;
    }

    static void Finish(int code, string note)
    {
        log.AppendLine("=== " + note + " code=" + code);
        try
        {
            if (File.Exists(LogFile)) File.Delete(LogFile);
            File.WriteAllText(LogFile, log.ToString(), Encoding.UTF8);
        }
        catch { }
        EditorPrefs.SetString(PhaseKey, "done");
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(code);
    }
}
