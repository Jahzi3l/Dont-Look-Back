using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Batchmode 校验：进 Play 跑一次 StartNewGame，检查柜子 / 燃料 / 钥匙 / 道具的落点。
// 只写日志，不改场景。
[InitializeOnLoad]
public static class SpawnAudit
{
    const string PhaseKey = "dsh.spawnaudit.phase";
    const string LogFile = @"C:\Users\36196\Desktop\Game\_logs\spawn_audit.log";

    static readonly StringBuilder log = new StringBuilder();
    static MazeGameManager gm;
    static double phaseAt;

    static SpawnAudit()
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
            phase = "wait";
            EditorPrefs.SetString(PhaseKey, phase);
            phaseAt = Time.realtimeSinceStartup;
            return;
        }

        if (phase == "wait")
        {
            if (Time.realtimeSinceStartup - phaseAt < 3.0) return;
            Audit();
            return;
        }
    }

    static T Field<T>(string name)
    {
        FieldInfo f = typeof(MazeGameManager).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
        return f == null ? default(T) : (T)f.GetValue(gm);
    }

    static void Audit()
    {
        int fails = 0;
        Vector3 spawn = Field<Vector3>("startPos");

        List<MazeCabinet> cabs = MazeCabinet.All;
        int inStair = 0;
        for (int i = 0; i < cabs.Count; i++)
        {
            MazeCabinet c = cabs[i];
            if (c == null) continue;
            Vector3 p = c.transform.position;
            if (GridSpec.InStairZone(p, 0.2f)) { inStair++; log.AppendLine("[CAB-IN-STAIR] " + p); }
        }
        log.AppendLine("cabinets=" + cabs.Count + " inStair=" + inStair);
        if (inStair > 0) fails++;

        // 0) 门注册数 + 每扇门的位置/宽度：确认 MazeDoor.All 在生成阶段是不是空的。
        log.AppendLine("doorsRegistered=" + MazeDoor.All.Count);
        for (int i = 0; i < MazeDoor.All.Count; i++)
        {
            MazeDoor d = MazeDoor.All[i];
            if (d == null) continue;
            log.AppendLine(string.Format("[DOOR] {0} pos=({1:F2},{2:F2},{3:F2}) w={4:F2} dir=({5:F2},{6:F2})",
                d.name, d.transform.position.x, d.transform.position.y, d.transform.position.z,
                d.doorWidth, d.corridorDir.x, d.corridorDir.z));
        }
        // 0b) 离门最近的 12 个柜子：看看到底有没有柜子落在门洞净空里。
        for (int ci = 0; ci < 12; ci++)
        {
            MazeCabinet best = null; float bestD = 999f; MazeDoor bestDoor = null;
            for (int i = 0; i < cabs.Count; i++)
            {
                MazeCabinet c = cabs[i];
                if (c == null) continue;
                for (int k = 0; k < MazeDoor.All.Count; k++)
                {
                    if (MazeDoor.All[k] == null) continue;
                    Vector3 a = c.transform.position; Vector3 b = MazeDoor.All[k].transform.position;
                    a.y = 0; b.y = 0;
                    float d = Vector3.Distance(a, b);
                    if (d < bestD) { bestD = d; best = c; bestDoor = MazeDoor.All[k]; }
                }
            }
            if (best == null) break;
            Vector3 cp = best.transform.position;
            log.AppendLine(string.Format("[NEAR-DOOR] {0} pos=({1:F2},{2:F2},{3:F2}) door={4} d={5:F2} ov55={6}",
                best.name, cp.x, cp.y, cp.z, bestDoor == null ? "-" : bestDoor.name, bestD,
                MazeDoor.OverlapsOpening(cp + Vector3.up * 0.98f, new Vector3(0.53f, 0.99f, 0.27f), 0.55f)));
        }

        List<MazeFuel> fuels = Field<List<MazeFuel>>("fuels");
        int fuelInStair = 0;
        if (fuels != null)
        {
            for (int i = 0; i < fuels.Count; i++)
            {
                if (fuels[i] == null) continue;
                Vector3 p = fuels[i].transform.position;
                if (GridSpec.InStairZone(p, 0.5f)) { fuelInStair++; log.AppendLine("[FUEL-IN-STAIR] " + p); }
            }
        }
        log.AppendLine("fuels=" + (fuels == null ? -1 : fuels.Count) + " inStair=" + fuelInStair);
        if (fuelInStair > 0) fails++;

        List<Transform> keys = Field<List<Transform>>("keys");
        Dictionary<Transform, MazeCabinet> keyCab = Field<Dictionary<Transform, MazeCabinet>>("keyCabinet");
        int keyStair = 0;
        log.AppendLine("keys=" + (keys == null ? -1 : keys.Count));
        if (keys != null)
        {
            for (int i = 0; i < keys.Count; i++)
            {
                Transform k = keys[i];
                if (k == null) continue;
                Vector3 p = k.position;
                MazeCabinet c = null;
                if (keyCab != null) keyCab.TryGetValue(k, out c);
                bool stair = GridSpec.InStairZone(p, 0.3f);
                if (stair) { keyStair++; fails++; }
                log.AppendLine(string.Format("[KEY] {0} pos=({1:F2},{2:F2},{3:F2}) y={4:F2} spawnDist={5:F2} cabinet={6} stair={7}",
                    k.name, p.x, p.y, p.z, p.y, Vector3.Distance(p, spawn),
                    c == null ? "no" : "yes(" + c.Layer + ")", stair));
            }
        }
        log.AppendLine("keysInStair=" + keyStair);

        List<MazeItemPickup> items = Field<List<MazeItemPickup>>("items");
        int inCab = 0, inStairItem = 0;
        if (items != null)
        {
            for (int i = 0; i < items.Count; i++)
            {
                MazeItemPickup it = items[i];
                if (it == null) continue;
                if (it.Cabinet != null) inCab++;
                if (GridSpec.InStairZone(it.transform.position, 0.3f)) inStairItem++;
            }
        }
        log.AppendLine("items=" + (items == null ? -1 : items.Count) + " inCabinet=" + inCab + " inStair=" + inStairItem);

        // 4) 门洞净空：柜子 / 道具的包围盒都不该压进门洞
        int cabDoor = 0;
        for (int i = 0; i < cabs.Count; i++)
        {
            MazeCabinet c = cabs[i];
            if (c == null) continue;
            Vector3 p = c.transform.position + Vector3.up * 0.98f;
            if (MazeDoor.OverlapsOpening(p, new Vector3(0.53f, 0.99f, 0.27f), 0.02f))
            { cabDoor++; log.AppendLine("[CAB-IN-DOOR] " + c.name + " " + p); }
        }
        log.AppendLine("cabinetsInDoor=" + cabDoor);
        if (cabDoor > 0) fails++;

        // 4b) 柜子对楼梯口 / 机关 / 标语：贴边也要点名，光看「压没压」不够。
        int cabStairEdge = 0, cabStairNear = 0, cabHazard = 0, cabLore = 0;
        Transform hazardRoot = Field<Transform>("hazardRoot");
        Transform loreRoot = Field<Transform>("loreRoot");
        for (int i = 0; i < cabs.Count; i++)
        {
            MazeCabinet c = cabs[i];
            if (c == null) continue;
            Vector3 p = c.transform.position;
            if (GridSpec.InStairZone(p, 1.5f))
            {
                cabStairNear++;
                if (cabStairNear <= 30) log.AppendLine("[CAB-NEAR-STAIR] " + c.name + " " + p);
            }
            if (CabinetTouchesStair(p, 0.9f))
            {
                cabStairEdge++;
                if (cabStairEdge <= 30) log.AppendLine("[CAB-IN-STAIR-FOOTPRINT] " + c.name + " " + p);
            }
            Vector3 center = p + Vector3.up * 0.98f;
            Vector3 half = new Vector3(0.53f, 0.99f, 0.27f);
            if (RootOverlaps(hazardRoot, center, half, 0.35f))
            {
                cabHazard++;
                if (cabHazard <= 20) log.AppendLine("[CAB-IN-HAZARD] " + c.name + " " + p);
            }
            if (RootOverlaps(loreRoot, center, half, 0.25f))
            {
                cabLore++;
                if (cabLore <= 20) log.AppendLine("[CAB-IN-LORE] " + c.name + " " + p);
            }
        }
        log.AppendLine("cabinetsNearStair(1.5)=" + cabStairNear + " cabinetsInStairFootprint=" + cabStairEdge +
                       " cabinetsInHazard=" + cabHazard + " cabinetsInLore=" + cabLore);
        if (cabStairEdge > 0 || cabHazard > 0 || cabLore > 0) fails++;

        // 4c) 低矮大平板：掉在地上的板子/格栅，点名找「图三右下角那块」。
        int slabs = 0;
        Renderer[] allR = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
        for (int i = 0; i < allR.Length; i++)
        {
            Renderer r = allR[i];
            if (r == null || !r.enabled) continue;
            Bounds b = r.bounds;
            if (b.center.y > 0.9f) continue;
            if (b.size.y > 0.45f) continue;
            if (Mathf.Min(b.size.x, b.size.z) < 0.7f) continue;
            if (b.size.x > 8f || b.size.z > 8f) continue;
            if (r.name == "Floor" || r.name.StartsWith("Floor") || r.name.Contains("Ground")) continue;
            slabs++;
            if (slabs <= 40)
                log.AppendLine(string.Format("[SLAB] {0} < {1} c=({2:F2},{3:F2},{4:F2}) s=({5:F2},{6:F2},{7:F2})",
                    r.name, r.transform.parent == null ? "-" : r.transform.parent.name,
                    b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z));
        }
        log.AppendLine("lowSlabCandidates=" + slabs);

        int propDoor = 0;
        Transform propsRoot = Field<Transform>("propsRoot");
        if (propsRoot != null)
        {
            Renderer[] prs = propsRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < prs.Length; i++)
            {
                Renderer r = prs[i];
                if (r == null) continue;
                if (MazeDoor.OverlapsOpening(r.bounds.center, r.bounds.extents, 0.02f))
                { propDoor++; if (propDoor <= 20) log.AppendLine("[PROP-IN-DOOR] " + r.name + " " + r.bounds.center); }
            }
        }
        log.AppendLine("propsInDoor=" + propDoor);
        if (cabDoor > 0 || propDoor > 0) fails++;

        // 5) F1 中庭上空 1.5~4.5m：把所有悬空体点名（找「方块在空中」）
        int air = 0;
        Renderer[] all = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null || !r.enabled) continue;
            Bounds b = r.bounds;
            if (b.center.x < 32f || b.center.x > 50f || b.center.z < 32f || b.center.z > 50f) continue;
            if (b.center.y < 1.6f || b.center.y > 4.4f) continue;
            if (b.size.x * b.size.y * b.size.z < 0.05f) continue;
            air++;
            if (air <= 40)
                log.AppendLine(string.Format("[AIR] {0} c=({1:F2},{2:F2},{3:F2}) s=({4:F2},{5:F2},{6:F2})",
                    r.name, b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z));
        }
        log.AppendLine("atriumAirCandidates=" + air);

        PowerLampScan();

        log.AppendLine("AUDIT " + (fails == 0 && keyStair == 0 && fuelInStair == 0 && inStair == 0 ? "PASS" : "FAIL"));
        Finish(fails == 0 && keyStair == 0 && fuelInStair == 0 && inStair == 0 ? 0 : 1, "");
    }

    // 柜子占地（中心 + 四角）碰没碰到楼梯带。
    static bool CabinetTouchesStair(Vector3 pos, float margin)
    {
        if (GridSpec.InStairZone(pos, margin)) return true;
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
                if (GridSpec.InStairZone(pos + new Vector3(sx * 0.53f, 0f, sz * 0.27f), margin)) return true;
        return false;
    }

    static bool RootOverlaps(Transform root, Vector3 center, Vector3 half, float pad)
    {
        if (root == null) return false;
        Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rs.Length; i++)
        {
            Renderer r = rs[i];
            if (r == null || !r.enabled) continue;
            Bounds b = r.bounds;
            if (Mathf.Abs(b.center.x - center.x) < b.extents.x + half.x + pad &&
                Mathf.Abs(b.center.y - center.y) < b.extents.y + half.y + pad &&
                Mathf.Abs(b.center.z - center.z) < b.extents.z + half.z + pad) return true;
        }
        return false;
    }

    static void PowerLampScan()
    {
        int n = 0, inAtrium = 0;
        Renderer[] rs = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
        for (int i = 0; i < rs.Length; i++)
        {
            Renderer r = rs[i];
            if (r == null) continue;
            Transform t = r.transform;
            if (t.name != "Hood" || t.parent == null || !t.parent.name.StartsWith("PowerLamp_")) continue;
            n++;
            Vector3 p = t.position;
            if (p.x > 32f && p.x < 50f && p.z > 32f && p.z < 50f && p.y > 1.6f && p.y < 4.4f)
            {
                inAtrium++;
                if (inAtrium <= 10)
                    log.AppendLine(string.Format("[LAMP] {0} hood=({1:F2},{2:F2},{3:F2})", t.parent.name, p.x, p.y, p.z));
            }
        }
        log.AppendLine("powerLampHoods=" + n + " inAtriumBand=" + inAtrium);
    }

    static void Finish(int code, string note)
    {
        if (note != null) log.AppendLine("note: " + note);
        log.AppendLine("RESULT " + (code == 0 ? "PASS" : "FAIL"));
        try { File.WriteAllText(LogFile, log.ToString(), new UTF8Encoding(false)); } catch (Exception e) { Debug.Log("write failed: " + e); }
        EditorPrefs.SetString(PhaseKey, "done");
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(code);
    }
}
