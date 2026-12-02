// 机关交互诊断：进 Play → 开局 → 把玩家挪到消毒喷淋正下方 → 反射跑 UpdateHazards/UpdateLoreFocus
// → 打印 hazardNear / hazardBestSq / loreFocus / loreBestSq / flowPaused 的真实取值。
// 用法：Unity -batchmode -projectPath "..." -executeMethod HazardProbe.Run -logFile <日志>（不带 -quit）
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HazardProbe
{
    const string K = "HazardProbe.phase";
    const string TK = "HazardProbe.t";
    static readonly string LogPath = @"C:\Users\36196\Desktop\Game\_logs\hazard_probe.log";
    static readonly StringBuilder sb = new StringBuilder();

    [InitializeOnLoad]
    static class Bootstrap
    {
        static Bootstrap() { EditorApplication.update += Tick; }
    }

    public static void Run()
    {
        EditorPrefs.SetString(K, "enter");
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        string phase = EditorPrefs.GetString(K, "");
        if (string.IsNullOrEmpty(phase)) return;

        if (phase == "enter")
        {
            EditorPrefs.SetString(K, "wait");
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            EditorApplication.isPlaying = true;
            return;
        }

        if (phase == "wait")
        {
            if (!EditorApplication.isPlaying) return;
            if (Time.realtimeSinceStartup < 1.2f) return;
            var gm = UnityEngine.Object.FindObjectOfType<MazeGameManager>();
            if (gm == null) { Finish(1, "[ERR] MazeGameManager not found"); return; }
            var start = typeof(MazeGameManager).GetMethod("StartNewGame", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (start == null) { Finish(1, "[ERR] StartNewGame not found"); return; }
            start.Invoke(gm, null);
            EditorPrefs.SetString(K, "settle");
            EditorPrefs.SetFloat(TK, Time.realtimeSinceStartup);
            return;
        }

        if (phase == "settle")
        {
            if (!EditorApplication.isPlaying) { Finish(1, "[ERR] left play mode"); return; }
            if (Time.realtimeSinceStartup - EditorPrefs.GetFloat(TK, 0f) < 2.5f) return;
            Probe();
            Finish(0, null);
        }
    }

    static void Probe()
    {
        var gm = UnityEngine.Object.FindObjectOfType<MazeGameManager>();
        if (gm == null) { sb.AppendLine("[ERR] manager gone"); return; }
        Type t = typeof(MazeGameManager);
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        object Field(string name)
        {
            var f = t.GetField(name, F);
            if (f == null) { sb.AppendLine("[ERR] field " + name + " missing"); return null; }
            return f.GetValue(gm);
        }

        object player = Field("player");
        Component pc = player as Component;
        sb.AppendLine("[P] IsPlaying=" + Field("IsPlaying") + " flowPaused=" + Field("flowPaused") + " lorePanelOpen=" + Field("lorePanelOpen"));
        if (pc == null) { sb.AppendLine("[ERR] player null"); return; }
        sb.AppendLine("[P] player pos = " + pc.transform.position.ToString("F2"));

        var list = Field("hazards") as IList;
        if (list == null) { sb.AppendLine("[ERR] hazards null"); return; }
        sb.AppendLine("[P] hazards count = " + list.Count);

        MazeHazard target = null;
        for (int i = 0; i < list.Count; i++)
        {
            var h = list[i] as MazeHazard;
            if (h == null) continue;
            sb.AppendLine("[H] " + h.name + " kind=" + h.Kind + " layer=" + h.Layer
                + " used=" + h.IsUsed + " pos=" + h.transform.position.ToString("F2"));
            if (h.Kind == HazardKind.Sprinkler && h.Layer == 0 && target == null) target = h;
        }
        if (target == null) { sb.AppendLine("[ERR] no F1 sprinkler"); return; }

        // 把玩家挪到喷淋正下方（F1 站立高度 0.9），水平距离 0.8m
        Vector3 sp = target.transform.position;
        Vector3 stand = new Vector3(sp.x, MazeChaser.GroundY, sp.z - 0.8f);
        pc.transform.position = stand;
        sb.AppendLine("[P] teleported player to " + stand.ToString("F2") + " (sprinkler at " + sp.ToString("F2") + ")");

        // 反射跑一遍两个焦点扫描
        var mh = t.GetMethod("UpdateHazards", F);
        var ml = t.GetMethod("UpdateLoreFocus", F);
        if (mh != null) mh.Invoke(gm, null); else sb.AppendLine("[ERR] UpdateHazards missing");
        if (ml != null) ml.Invoke(gm, null); else sb.AppendLine("[ERR] UpdateLoreFocus missing");

        var hn = Field("hazardNear") as MazeHazard;
        var hb = Field("hazardBestSq");
        var lb = Field("loreBestSq");
        var lf = Field("loreFocus");
        sb.AppendLine("[R] hazardNear=" + (hn == null ? "null" : hn.name + " (" + hn.Kind + ")"));
        sb.AppendLine("[R] hazardBestSq=" + hb + "  -> dist=" + (hb == null ? "?" : Mathf.Sqrt(Convert.ToSingle(hb)).ToString("F2") + "m"));
        sb.AppendLine("[R] loreFocus=" + lf + " loreBestSq=" + lb + "  -> dist=" + (lb == null ? "?" : Mathf.Sqrt(Convert.ToSingle(lb)).ToString("F2") + "m"));
        sb.AppendLine("[R] hazardWins = " + (hn != null && Convert.ToSingle(hb) <= Convert.ToSingle(lb)));

        // 模拟按住 F：直接把 hazardHold 推到阈值以上，再跑一次 UpdateInteract
        var mi = t.GetMethod("UpdateInteract", F);
        if (mi != null)
        {
            var fh = t.GetField("hazardHold", F);
            if (fh != null) fh.SetValue(gm, 0.79f);
            sb.AppendLine("[T] hazardHold set to 0.79, note/ sign/ cabinet = " + (Field("noteNear") != null) + "/" + (Field("signNear") != null) + "/" + (Field("cabinetNear") != null));
            sb.AppendLine("[T] UpdateInteract 存在=" + (mi != null) + "（F 键无法在 batchmode 里真按，只能看焦点归属）");
        }
    }

    static void Finish(int code, string err)
    {
        EditorPrefs.SetString(K, "");
        if (err != null) sb.AppendLine(err);
        try
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LogPath));
            System.IO.File.WriteAllText(LogPath, sb.ToString(), new UTF8Encoding(false));
        }
        catch (Exception e) { Debug.LogError("[HazardProbe] write failed: " + e); }
        if (Application.isPlaying) EditorApplication.isPlaying = false;
        EditorApplication.Exit(code);
    }
}
