using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Batchmode 穿模审计：进 Play 跑一次 StartNewGame，然后
//   A) 每个柜子的柜体盒 + 门前 0.45m 开门扫掠盒，对 HospitalProps / propsRoot 下所有家具道具做 AABB 相交；
//   B) propsRoot 的家具与 HospitalProps 的静态陈设互查，找重复摆放/互相插进去的。
// 只写日志，不改场景。
[InitializeOnLoad]
public static class OverlapAudit
{
    const string PhaseKey = "dsh.overlapaudit.phase";
    const string LogFile = @"C:\Users\36196\Desktop\Game\_logs\overlap_audit.log";

    static readonly StringBuilder log = new StringBuilder();
    static MazeGameManager gm;
    static double phaseAt;
    static bool ticking;

    static OverlapAudit()
    {
        if (EditorPrefs.GetString(PhaseKey, "") == "") return;
        Hook();
    }

    [MenuItem("Tools/别回头/穿模审计")]
    public static void BatchRun()
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LogFile));
        log.Length = 0;
        EditorPrefs.SetString(PhaseKey, "enter");
        Hook();
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        EditorApplication.isPlaying = true;
    }

    static void Hook()
    {
        if (ticking) return;
        ticking = true;
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnUnityLog;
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
            Audit();
        }
    }

    static T Field<T>(string name)
    {
        FieldInfo f = typeof(MazeGameManager).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
        return f == null ? default(T) : (T)f.GetValue(gm);
    }

    static bool BoxHits(Bounds b, Vector3 center, Vector3 half, float pad)
    {
        return Mathf.Abs(b.center.x - center.x) < b.extents.x + half.x + pad &&
               Mathf.Abs(b.center.y - center.y) < b.extents.y + half.y + pad &&
               Mathf.Abs(b.center.z - center.z) < b.extents.z + half.z + pad;
    }

    static bool IsDecalLike(Transform t)
    {
        while (t != null)
        {
            string n = t.name;
            if (n == "Blood" || n == "Grime" || n == "WallMold" || n == "CeilDrip" ||
                n == "Paper" || n == "Glass") return true;
            t = t.parent;
        }
        return false;
    }

    static string FullPath(Transform t)
    {
        string s = t.name;
        int depth = 0;
        while (t.parent != null && depth < 5)
        {
            t = t.parent;
            s = t.name + "/" + s;
            depth++;
        }
        return s;
    }

    static Transform FindByName(string name)
    {
        GameObject go = GameObject.Find(name);
        if (go != null) return go.transform;
        Transform[] all = UnityEngine.Object.FindObjectsOfType<Transform>(true);
        for (int i = 0; i < all.Length; i++)
            if (all[i].name == name) return all[i];
        return null;
    }

    static void Collect(Transform root, List<Renderer> outList)
    {
        if (root == null) return;
        Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rs.Length; i++)
        {
            Renderer r = rs[i];
            if (r == null || !r.enabled) continue;
            if (IsDecalLike(r.transform)) continue;
            outList.Add(r);
        }
    }

    static Bounds Combine(Transform t)
    {
        Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static void Audit()
    {
        List<MazeCabinet> cabs = MazeCabinet.All;
        Transform hp = FindByName("HospitalProps");
        Transform propsRoot = Field<Transform>("propsRoot");
        log.AppendLine("cabinets=" + cabs.Count + " hospitalProps=" + (hp != null) + " propsRoot=" + (propsRoot != null));

        List<Renderer> targets = new List<Renderer>();
        Collect(hp, targets);
        Collect(propsRoot, targets);
        log.AppendLine("furnitureRenderers=" + targets.Count);

        // A) 柜体 / 开门扫掠 vs 家具
        int bodyHits = 0, doorHits = 0;
        for (int i = 0; i < cabs.Count; i++)
        {
            MazeCabinet c = cabs[i];
            if (c == null) continue;
            Vector3 pos = c.transform.position;
            Vector3 center = pos + Vector3.up * 0.98f;
            Vector3 half = new Vector3(0.53f, 0.99f, 0.27f);
            Vector3 fwd = c.transform.rotation * Vector3.forward;
            Vector3 doorCenter = center + fwd * 0.45f;
            for (int k = 0; k < targets.Count; k++)
            {
                Renderer r = targets[k];
                if (r == null || r.transform.IsChildOf(c.transform)) continue;
                Bounds b = r.bounds;
                bool body = BoxHits(b, center, half, 0.01f);
                bool door = !body && BoxHits(b, doorCenter, half, 0.01f);
                if (!body && !door) continue;
                if (body) bodyHits++; else doorHits++;
                if (bodyHits + doorHits <= 80)
                    log.AppendLine(string.Format("[CAB-HIT] {0} layer={1} pos=({2:F2},{3:F2},{4:F2}) body={5} door={6} < {7} c=({8:F2},{9:F2},{10:F2}) s=({11:F2},{12:F2},{13:F2})",
                        c.name, c.Layer, pos.x, pos.y, pos.z, body, door, FullPath(r.transform),
                        b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z));
            }
        }
        log.AppendLine("cabinetBodyHits=" + bodyHits + " cabinetDoorHits=" + doorHits);

        // B) propsRoot 家具 vs HospitalProps 静态家具
        int propStatic = 0;
        if (hp != null && propsRoot != null)
        {
            List<Renderer> statR = new List<Renderer>();
            Collect(hp, statR);
            for (int gi = 0; gi < propsRoot.childCount; gi++)
            {
                Transform group = propsRoot.GetChild(gi);
                for (int ci = 0; ci < group.childCount; ci++)
                {
                    Transform piece = group.GetChild(ci);
                    if (!piece.gameObject.activeInHierarchy) continue;
                    Bounds pb = Combine(piece);
                    if (pb.size.sqrMagnitude < 0.01f) continue;
                    for (int si = 0; si < statR.Count; si++)
                    {
                        Renderer sr = statR[si];
                        if (sr == null || sr.transform.IsChildOf(piece)) continue;
                        Bounds sb = sr.bounds;
                        Vector3 ov = Vector3.Min(pb.max, sb.max) - Vector3.Max(pb.min, sb.min);
                        if (ov.x <= 0.02f || ov.y <= 0.05f || ov.z <= 0.02f) continue;
                        float vol = ov.x * ov.y * ov.z;
                        float small = Mathf.Min(pb.size.x * pb.size.y * pb.size.z, sb.size.x * sb.size.y * sb.size.z);
                        if (small <= 0.0001f || vol / small < 0.20f) continue;
                        propStatic++;
                        if (propStatic <= 60)
                            log.AppendLine(string.Format("[PROP-STATIC] {0} < {1} vol={2:F2} ratio={3:F2} p=({4:F2},{5:F2},{6:F2}) s=({7:F2},{8:F2},{9:F2})",
                                FullPath(piece), FullPath(sr.transform), vol, vol / small,
                                pb.center.x, pb.center.y, pb.center.z, pb.size.x, pb.size.y, pb.size.z));
                    }
                }
            }
        }
        log.AppendLine("propStaticOverlaps=" + propStatic);

        int fails = bodyHits + doorHits;
        log.AppendLine("AUDIT " + (fails == 0 ? "PASS" : "FAIL"));
        Finish(fails == 0 ? 0 : 1, "");
    }

    static void Finish(int code, string note)
    {
        if (note != null) log.AppendLine("note: " + note);
        log.AppendLine("RESULT " + (code == 0 ? "PASS" : "FAIL"));
        try { File.WriteAllText(LogFile, log.ToString(), new UTF8Encoding(false)); }
        catch (Exception e) { Debug.Log("write failed: " + e); }
        EditorPrefs.SetString(PhaseKey, "done");
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(code);
    }
}
