using UnityEditor;
using UnityEngine;

/// <summary>
/// 追猎者 V2 自测。用批处理执行：
/// Unity.exe -batchmode -nographics -quit -projectPath "..." -executeMethod ChaserBrainSelfTest.Run -logFile ...
/// 任一断言失败退出码为 1，日志里搜 [SELFTEST] 可看逐条结果。
/// </summary>
public static class ChaserBrainSelfTest
{
    static int total;
    static int failed;

    public static void Run()
    {
        total = 0;
        failed = 0;

        // ---------- 距离 / 角度 / 姿态 ----------
        Check("DistanceFactor@3m=1", Near(ChaserBrain.DistanceFactor(3f, 14f), 1f));
        Check("DistanceFactor@14m=0.45", Near(ChaserBrain.DistanceFactor(14f, 14f), 0.45f, 0.001f));
        Check("DistanceFactor 随距离递减",
            ChaserBrain.DistanceFactor(5f, 14f) > ChaserBrain.DistanceFactor(10f, 14f) &&
            ChaserBrain.DistanceFactor(10f, 14f) > ChaserBrain.DistanceFactor(13f, 14f));

        Check("AngleFactor@0=1", Near(ChaserBrain.AngleFactor(0f, 34f), 1f));
        Check("AngleFactor@17~0.936", Near(ChaserBrain.AngleFactor(17f, 34f), 0.936f, 0.01f));
        Check("AngleFactor@34=0.3", Near(ChaserBrain.AngleFactor(34f, 34f), 0.3f, 0.001f));
        Check("AngleFactor 视野外被压到 0.3", ChaserBrain.AngleFactor(90f, 34f) <= 0.3f + 0.001f);

        Check("PoseFactor 冲刺=1.3", Near(ChaserBrain.PoseFactor(true, false), 1.3f));
        Check("PoseFactor 蹲行=0.35", Near(ChaserBrain.PoseFactor(false, true), 0.35f));

        // ---------- 怀疑值：正面 5m 走路约 0.5s 确认 ----------
        float gainFront = ChaserBrain.SuspicionGain(5f, 0f, false, false, 14f, 34f, 2.2f, false);
        Check("正面5m走路增益~1.98/s", Near(gainFront, 1.98f, 0.03f));
        float detect = 1f / gainFront;
        Check("正面5m确认时间 0.45~0.60s", detect > 0.45f && detect < 0.60f);

        float gainCrouchFar = ChaserBrain.SuspicionGain(12f, 0f, false, true, 14f, 34f, 2.2f, false);
        Check("蹲行12m比走路5m慢很多", gainCrouchFar < gainFront * 0.35f);
        Check("蹲行12m确认时间>2s", 1f / gainCrouchFar > 2f);

        float gainSprintEdge = ChaserBrain.SuspicionGain(12f, 34f, true, false, 14f, 34f, 2.2f, false);
        Check("冲刺+视野边缘增益仍>0", gainSprintEdge > 0.1f);

        // ---------- 攻击判定（不涉及物理层） ----------
        Vector3 eye = new Vector3(0f, 1.55f, 0f);
        Vector3 fwd = new Vector3(0f, 0f, 1f);
        Check("Slash 正面1.0m 命中",
            ChaserCombat.Resolve(eye, fwd, new Vector3(0f, 1.05f, 1.0f), ChaserCombat.Slash, 0));
        Check("Slash 背后同距离不命中",
            !ChaserCombat.Resolve(eye, fwd, new Vector3(0f, 1.05f, -1.0f), ChaserCombat.Slash, 0));
        Check("Slash 高差1.45m 不命中",
            !ChaserCombat.Resolve(eye, fwd, new Vector3(0f, 3.0f, 1.0f), ChaserCombat.Slash, 0));
        Check("Slash 1.6m(超1.35) 不命中",
            !ChaserCombat.Resolve(eye, fwd, new Vector3(0f, 1.05f, 1.6f), ChaserCombat.Slash, 0));
        Check("Sweep 2.0m 命中",
            ChaserCombat.Resolve(eye, fwd, new Vector3(0f, 1.05f, 2.0f), ChaserCombat.Sweep, 0));
        Check("Sweep 2.0m 背后不命中",
            !ChaserCombat.Resolve(eye, fwd, new Vector3(0f, 1.05f, -2.0f), ChaserCombat.Sweep, 0));

        Check("InCone 55° 内", ChaserCombat.InCone(eye, fwd, new Vector3(0.6f, 1f, 1f), 55f));
        Check("InCone 55° 外", !ChaserCombat.InCone(eye, fwd, new Vector3(-1.5f, 1f, 1f), 55f));

        // ---------- 出招选择（P2） ----------
        Check("正面1.0m选挥砍", ChaserBrain.PickAttackIndex(1.0f, 0f, true, true, true, true) == 0);
        Check("正面2.0m选横扫", ChaserBrain.PickAttackIndex(2.0f, 0f, true, true, true, true) == 2);
        Check("贴身侧后80°选横扫", ChaserBrain.PickAttackIndex(1.0f, 80f, true, true, true, true) == 2);
        Check("完全背身180°不出招", ChaserBrain.PickAttackIndex(1.0f, 180f, true, true, true, true) == -1);
        Check("4m正面且可见选突进", ChaserBrain.PickAttackIndex(4.0f, 0f, true, true, true, true) == 1);
        Check("4m正面但看不见不突进", ChaserBrain.PickAttackIndex(4.0f, 0f, false, true, true, true) == -1);
        Check("冷却中不出同一招", ChaserBrain.PickAttackIndex(1.0f, 0f, true, false, true, true) == -1);

        // ---------- 数值表 ----------
        Check("Slash 距离<Lunge<Sweep",
            ChaserCombat.Slash.range < ChaserCombat.Lunge.range &&
            ChaserCombat.Lunge.range < ChaserCombat.Sweep.range);
        Check("三招高差都是1.2", ChaserCombat.Slash.verticalReach == 1.2f &&
            ChaserCombat.Lunge.verticalReach == 1.2f && ChaserCombat.Sweep.verticalReach == 1.2f);

        // ---------- 层判定 ----------
        Check("LayerAt 0.9=F1", ChaserBrain.LayerAt(0.9f) == MazeChaser.LayerF1);
        Check("LayerAt 5.1=F2", ChaserBrain.LayerAt(5.1f) == MazeChaser.LayerF2);
        Check("LayerAt -3.3=B1", ChaserBrain.LayerAt(-3.3f) == MazeChaser.LayerB1);

        Debug.Log(string.Format("[SELFTEST] {0}/{1} passed, {2} failed", total - failed, total, failed));
        if (failed > 0) Debug.LogError("[SELFTEST] FAILED");
        else Debug.Log("[SELFTEST] ALL PASS");

        EditorApplication.Exit(failed > 0 ? 1 : 0);
    }

    static void Check(string name, bool ok)
    {
        total++;
        if (ok)
        {
            Debug.Log("[SELFTEST] PASS " + name);
        }
        else
        {
            failed++;
            Debug.LogError("[SELFTEST] FAIL " + name);
        }
    }

    static bool Near(float a, float b, float eps = 0.001f)
    {
        return Mathf.Abs(a - b) <= eps;
    }
}
