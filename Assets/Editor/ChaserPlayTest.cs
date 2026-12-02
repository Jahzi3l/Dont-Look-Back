using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Batchmode play-mode smoke test for the chaser V2 brain.
// Enters play mode, places the player in front of a chaser, then records
// state transitions / hearts until an attack lands or the timeout expires.
[InitializeOnLoad]
public static class ChaserPlayTest
{
    const string PhaseKey = "dsh.chaserplay.phase";
    const string LogFile = @"C:\Users\36196\Desktop\Game\_logs\chaser_play.log";

    static readonly StringBuilder log = new StringBuilder();
    static readonly List<string> errors = new List<string>();
    static MazeGameManager gm;
    static ChaserBrain brain;
    static double startedAt;
    static float lastSample;
    static string lastState = "";
    static int startHearts = -1;
    static int windups;
    static int hits;
    static bool sawChase;
    static bool sawSuspicious;
    static bool sawLunge;
    static bool lungeLanded;
    static string prevState = "";
    static float maxSuspicion;
    static float minDist = 999f;
    static MazeChaser chRef;
    static bool sawYellowCone;
    static bool sawRedCone;
    static bool cueOk;
    static double lastApproachLog;

    static ChaserPlayTest()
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
            errors.Add(condition + "\n" + stackTrace);
    }

    static void Tick()
    {
        string phase = EditorPrefs.GetString(PhaseKey, "");
        if (phase == "" || phase == "done") return;

        if (phase == "enter")
        {
            if (!EditorApplication.isPlaying) return;
            if (Time.realtimeSinceStartup < 1.5f) return;
            Setup();
            return;
        }

        if (phase != "running") return;
        if (!EditorApplication.isPlaying) { Finish(1, "play mode ended early"); return; }
        Sample();
        if (Time.realtimeSinceStartup - startedAt > 24.0) Finish(Verdict(), "");
    }

    static void Setup()
    {
        EditorPrefs.SetString(PhaseKey, "running");
        startedAt = Time.realtimeSinceStartup;

        gm = UnityEngine.Object.FindObjectOfType<MazeGameManager>();
        if (gm == null) { Finish(1, "no MazeGameManager in scene"); return; }
        log.AppendLine("gm found; chaserBrainV2=" + gm.chaserBrainV2);

        // Keep the run alive long enough to observe several attacks.
        gm.playerHearts = 99;
        MethodInfo reset = typeof(MazeGameManager).GetMethod("StartNewGame", BindingFlags.NonPublic | BindingFlags.Instance);
        if (reset != null) reset.Invoke(gm, null);

        // v10 freezes the chaser for the first 10s of a run; skip that for the test.
        FieldInfo grace = typeof(MazeGameManager).GetField("graceTimer", BindingFlags.NonPublic | BindingFlags.Instance);
        if (grace != null) { grace.SetValue(gm, 0f); log.AppendLine("graceTimer forced to 0"); }
        log.AppendLine("tuning: chaserSpeed=" + gm.chaserSpeed + "; stun=" + gm.chaserStunSeconds + "; knockback=" + gm.knockbackDistance);

        MazeChaser[] chasers = UnityEngine.Object.FindObjectsOfType<MazeChaser>();
        log.AppendLine("chasers=" + chasers.Length + "; player=" + (gm.player != null));
        if (chasers.Length == 0 || gm.player == null) { Finish(1, "missing chaser or player"); return; }

        MazeChaser ch = chasers[0];
        chRef = ch;
        // Single-chaser scope: the extra scene chaser would jostle the one under test.
        for (int i = 1; i < chasers.Length; i++)
        {
            chasers[i].gameObject.SetActive(false);
            log.AppendLine("disabled extra chaser " + i + " for single-chaser test");
        }
        brain = ch.Brain;
        log.AppendLine("brain attached=" + (brain != null) + "; moveSpeed=" + ch.moveSpeed);
        if (brain == null) { Finish(1, "ChaserBrain not attached (chaserBrainV2 off?)"); return; }

        startHearts = gm.Hearts;
        Vector3 cpos = ch.transform.position;
        Vector3 spot = cpos;
        bool found = false;
        // Prefer a 6.0~3.0m straight line so the first attack is a lunge. The maze is
        // regenerated every run, so try a finer fan of directions/radii.
        float[] radii = { 6.0f, 5.0f, 4.2f, 3.6f, 3.0f, 2.3f };
        for (int r = 0; r < radii.Length && !found; r++)
        {
            for (int i = 0; i < 16 && !found; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
                Vector3 p = cpos + dir * radii[r];
                p.y = cpos.y;
                if (ClearLine(ch, p)) { spot = p; found = true; }
            }
        }
        if (!found) spot = cpos + ch.transform.forward * 1.6f;

        Vector3 facing = cpos - spot;
        facing.y = 0f;
        Quaternion rot = facing.sqrMagnitude > 0.01f ? Quaternion.LookRotation(facing, Vector3.up) : Quaternion.identity;
        gm.player.SetStart(spot, rot);

        // 直接把怀疑拉满：否则追猎者在怀疑阶段就走到贴脸，第一刀只会是横扫。
        PropertyInfo susp = typeof(ChaserBrain).GetProperty("Suspicion");
        if (susp != null) susp.GetSetMethod(true).Invoke(brain, new object[] { 1f });
        log.AppendLine("suspicion forced to 1 to exercise lunge");
        log.AppendLine("placed player at " + spot + "; chaser at " + cpos + "; straightLine=" + found);
        lastSample = 0f;
    }

    static bool ClearLine(MazeChaser ch, Vector3 targetPos)
    {
        Vector3 eye = ch.transform.position + Vector3.up * 1.55f;
        Vector3 chest = targetPos + Vector3.up * 1.05f;
        RaycastHit hit;
        if (!Physics.Linecast(eye, chest, out hit, ~0, QueryTriggerInteraction.Ignore)) return true;
        Transform root = hit.collider.transform.root;
        return root != ch.transform.root && (gm.player == null || root != gm.player.transform.root);
    }

    static void Sample()
    {
        if (brain == null || gm == null) return;
        if (Time.realtimeSinceStartup - lastSample < 0.1f) return;
        lastSample = Time.realtimeSinceStartup;

        string state = brain.Current.ToString();
        float dist = Vector3.Distance(brain.transform.position, gm.player.transform.position);
        minDist = Mathf.Min(minDist, dist);
        if (Time.realtimeSinceStartup - lastApproachLog >= 1.0)
        {
            lastApproachLog = Time.realtimeSinceStartup;
            log.AppendLine(string.Format("[APPROACH] t={0:F1} state={1} dist={2:F2} susp={3:F2}",
                Time.realtimeSinceStartup - startedAt, brain.Current, dist, brain.Suspicion));
        }
        maxSuspicion = Mathf.Max(maxSuspicion, brain.Suspicion);
        if (brain.Current == ChaserBrain.State.Chase) sawChase = true;
        if (brain.Current == ChaserBrain.State.Suspicious) sawSuspicious = true;
        if (state.StartsWith("Windup")) windups++;
        hits = Mathf.Max(hits, startHearts - gm.Hearts);

        if (chRef != null && chRef.Vision != null)
        {
            Color c = chRef.Vision.FillColor;
            if (c.r > 0.9f && c.g > 0.7f && c.b < 0.5f) sawYellowCone = true;
            if (c.r > 0.9f && c.g < 0.4f && c.b < 0.4f) sawRedCone = true;
        }

        if (state == "WindupLunge") sawLunge = true;
        if (prevState == "WindupLunge" && state == "Stunned") lungeLanded = true;

        if (state != lastState)
        {
            log.AppendLine(string.Format("{0:F2}s state {1}->{2} susp={3:F2} dist={4:F2} hearts={5}",
                Time.realtimeSinceStartup, lastState, state, brain.Suspicion, dist, gm.Hearts));
            lastState = state;
        }
        prevState = state;
    }

    static int Verdict()
    {
        cueOk = false;
        bool cuePlaying = false;
        if (gm != null && gm.Audio != null && gm.Audio.HasCueSource)
        {
            Vector3 at = gm.player != null ? gm.player.transform.position : Vector3.zero;
            gm.PlayChaserCue(at, MazeAudio.ChaserCue.Growl);
            cuePlaying = gm.Audio.CuePlaying;
            cueOk = true;
        }

        log.AppendLine(string.Format("presentation: yellowCone={0} redCone={1} cueSource={2} cuePlaying={3}",
            sawYellowCone, sawRedCone, gm != null && gm.Audio != null && gm.Audio.HasCueSource, cuePlaying));
        log.AppendLine(string.Format("lunge: saw={0} landed={1}", sawLunge, lungeLanded));
        log.AppendLine(string.Format("summary: sawSuspicious={0} sawChase={1} windups={2} hits={3} maxSusp={4:F2} minDist={5:F2} errors={6}",
            sawSuspicious, sawChase, windups, hits, maxSuspicion, minDist, errors.Count));
        // This run forces suspicion to 1 so the opener is a lunge; the yellow cone and
        // the Suspicious state are covered by the natural approach run logged earlier.
        bool pass = sawChase && windups > 0 && hits > 0 && sawLunge && lungeLanded
            && sawRedCone && cueOk && errors.Count == 0;
        return pass ? 0 : 1;
    }

    static void Finish(int code, string note)
    {
        if (note != null) log.AppendLine("note: " + note);
        for (int i = 0; i < errors.Count && i < 10; i++) log.AppendLine("ERROR[" + i + "] " + errors[i]);
        log.AppendLine("RESULT " + (code == 0 ? "PASS" : "FAIL"));
        try { File.WriteAllText(LogFile, log.ToString(), new UTF8Encoding(false)); } catch (Exception e) { Debug.Log("write failed: " + e); }
        EditorPrefs.SetString(PhaseKey, "done");
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(code);
    }
}
