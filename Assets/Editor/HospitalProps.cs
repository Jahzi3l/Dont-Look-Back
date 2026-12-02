using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// 废弃医院的室内陈设。全部是 Box/Cylinder 拼的，不带 Collider ——
/// 追猎者的 BFS 网格靠物理射线建，装饰带碰撞会把路堵死。
/// 菜单：Tools/House/4 生成医院装饰
/// </summary>
public static class HospitalProps
{
    const float H1 = 4.2f;   // 二层楼板顶面
    const float H2 = 4.2f;

    static Material sEnamel, sSheet, sSteel, sTrim, sRust, sStain, sGlow, sExit;

    [MenuItem("Tools/House/4 生成医院装饰")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[HospitalProps] 请先退出 Play 模式");
            return;
        }

        GameObject mazeRoot = GameObject.Find("MazeRoot");
        if (mazeRoot == null) { Debug.LogError("[HospitalProps] 找不到 MazeRoot"); return; }

        Transform old = mazeRoot.transform.Find("HospitalProps");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        GameObject root = new GameObject("HospitalProps");
        root.transform.SetParent(mazeRoot.transform, false);
        Transform R = root.transform;

        sEnamel = HospitalMaterials.Enamel();
        sSheet = HospitalMaterials.Sheet();
        sSteel = HospitalMaterials.Steel();
        sTrim = HospitalMaterials.Trim();
        sRust = HospitalMaterials.Rust();
        sStain = HospitalMaterials.Stain();
        sGlow = HospitalMaterials.LampGlow();
        sExit = HospitalMaterials.ExitGlow();

        BuildGround(R);
        BuildUpper(R);
        BuildNeglectGround(R);
        BuildNeglectUpper(R);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log("[HospitalProps] 医院装饰生成完成（一层 8 区 + 二层 8 间）");
    }

    // =====================================================================
    // 一层
    // =====================================================================
    static void BuildGround(Transform R)
    {
        // NW (11,11) 病房 A：3 床 + 输液架 + 隔帘
        Ward(R, new Vector3(7.2f, 0f, 7.0f), 0f);
        Ward(R, new Vector3(7.2f, 0f, 10.6f), 0f);
        Ward(R, new Vector3(7.2f, 0f, 14.2f), 0f);
        IvStand(R, new Vector3(9.0f, 0f, 8.8f));
        IvStand(R, new Vector3(9.0f, 0f, 12.4f));
        Curtain(R, new Vector3(9.6f, 0f, 8.8f), 0f);

        // N (33,11) 门诊大厅：导诊台 + 两排长椅 + 轮椅
        NurseCounter(R, new Vector3(33f, 0f, 7.0f), 0f, 4.6f);
        Bench(R, new Vector3(28.5f, 0f, 12.2f), 0f);
        Bench(R, new Vector3(32.5f, 0f, 12.2f), 0f);
        Bench(R, new Vector3(36.5f, 0f, 12.2f), 0f);
        Bench(R, new Vector3(30.5f, 0f, 15.0f), 180f);
        Bench(R, new Vector3(34.5f, 0f, 15.0f), 180f);
        Wheelchair(R, new Vector3(37.6f, 0f, 6.2f), 200f);

        // NE (55,11) 手术室：手术台 + 无影灯 + 器械台
        OperatingTable(R, new Vector3(55f, 0f, 11f), 0f);
        MakeBox(R, sSteel, "OpLampPole", new Vector3(55f, 2.9f, 11f), new Vector3(0.06f, 1.2f, 0.06f));
        MakeBox(R, sGlow, "OpLamp", new Vector3(55f, 3.62f, 11f), new Vector3(1.1f, 0.16f, 1.1f));
        InstrumentTray(R, new Vector3(58.0f, 0f, 13.4f));

        // W (11,33) 护士站：L 台 + 文件柜 + 转椅
        NurseCounter(R, new Vector3(10.5f, 0f, 30.0f), 0f, 5.2f);
        FileCabinet(R, new Vector3(6.4f, 0f, 27.0f), 90f);
        FileCabinet(R, new Vector3(6.4f, 0f, 28.4f), 90f);
        Stool(R, new Vector3(11.0f, 0f, 32.4f));
        Stool(R, new Vector3(12.6f, 0f, 32.4f));

        // E (55,33) 病房 B：2 床 + 轮椅 + 垃圾桶 + 输液架
        Ward(R, new Vector3(58.4f, 0f, 28.4f), 180f);
        Ward(R, new Vector3(58.4f, 0f, 32.0f), 180f);
        IvStand(R, new Vector3(56.6f, 0f, 30.2f));
        Wheelchair(R, new Vector3(52.2f, 0f, 36.2f), 60f);
        Bin(R, new Vector3(52.0f, 0f, 27.0f));

        // SW (11,55) 太平间：6 组停尸柜 + 担架 + 血迹
        for (int i = 0; i < 6; i++)
            MorgueDrawer(R, new Vector3(6.0f, 1.05f * (i % 2), 50.9f + (i / 2) * 1.55f), 90f);
        Stretcher(R, new Vector3(12.6f, 0f, 56.6f), 90f);
        BloodStain(R, new Vector3(10.2f, 0f, 53.0f), 35f, 1.5f);
        BloodStain(R, new Vector3(13.4f, 0f, 58.2f), 120f, 0.9f);

        // S (33,55) 候诊：两排长椅 + 挂钟 + 垃圾桶
        for (int i = 0; i < 4; i++)
            Bench(R, new Vector3(26.5f + i * 4.0f, 0f, 52.4f), 0f);
        for (int i = 0; i < 4; i++)
            Bench(R, new Vector3(26.5f + i * 4.0f, 0f, 58.2f), 180f);
        Clock(R, new Vector3(33f, 2.85f, 50.92f), 0f);
        Bin(R, new Vector3(40.0f, 0f, 50.8f));

        // SE (55,55) 药房：4 组药架 + 柜台
        for (int i = 0; i < 4; i++)
            ShelvingUnit(R, new Vector3(59.6f, 0f, 50.8f + i * 3.1f), 90f);
        MakeBox(R, sSteel, "PharmCounter", new Vector3(55.0f, 0.55f, 59.6f), new Vector3(6.0f, 1.1f, 1.0f));
        MakeBox(R, sEnamel, "PharmTop", new Vector3(55.0f, 1.13f, 59.6f), new Vector3(6.2f, 0.06f, 1.15f));

        // 走廊：灭火器、垃圾箱、血迹
        Extinguisher(R, new Vector3(16.4f, 0f, 10.6f));
        Extinguisher(R, new Vector3(49.6f, 0f, 10.6f));
        Bin(R, new Vector3(16.6f, 0f, 22.4f));
        Bin(R, new Vector3(49.4f, 0f, 43.6f));
        BloodStain(R, new Vector3(21.0f, 0f, 11.4f), 75f, 1.2f);
        BloodStain(R, new Vector3(45.0f, 0f, 55.0f), 15f, 1.8f);
        BloodStain(R, new Vector3(33.0f, 0f, 22.4f), 200f, 0.8f);
    }

    // =====================================================================
    // 二层
    // =====================================================================
    static void BuildUpper(Transform R)
    {
        float y = H1;

        // 南侧两间病房：(16,7) (50,7)
        WardLift(R, new Vector3(12.6f, y, 5.0f), 0f);
        WardLift(R, new Vector3(12.6f, y, 8.6f), 0f);
        WardLift(R, new Vector3(19.4f, y, 5.0f), 180f);
        WardLift(R, new Vector3(19.4f, y, 8.6f), 180f);
        IvStandLift(R, new Vector3(16.0f, y, 6.8f));
        BenchLift(R, new Vector3(16.0f, y, 12.4f), 0f);

        WardLift(R, new Vector3(46.6f, y, 5.0f), 0f);
        WardLift(R, new Vector3(46.6f, y, 8.6f), 0f);
        WardLift(R, new Vector3(53.4f, y, 5.0f), 180f);
        WardLift(R, new Vector3(53.4f, y, 8.6f), 180f);
        IvStandLift(R, new Vector3(50.0f, y, 6.8f));
        WheelchairLift(R, new Vector3(56.0f, y, 11.6f), 210f);

        // 北侧两间病房：(16,59) (50,59)
        WardLift(R, new Vector3(12.6f, y, 56.4f), 0f);
        WardLift(R, new Vector3(12.6f, y, 60.0f), 0f);
        WardLift(R, new Vector3(19.4f, y, 56.4f), 180f);
        WardLift(R, new Vector3(19.4f, y, 60.0f), 180f);
        BenchLift(R, new Vector3(16.0f, y, 53.4f), 180f);

        WardLift(R, new Vector3(46.6f, y, 56.4f), 0f);
        WardLift(R, new Vector3(46.6f, y, 60.0f), 0f);
        WardLift(R, new Vector3(53.4f, y, 56.4f), 180f);
        WardLift(R, new Vector3(53.4f, y, 60.0f), 180f);
        WheelchairLift(R, new Vector3(43.8f, y, 58.6f), 150f);

        // 西侧：(7,24) 护士站 / (7,44) 储藏
        NurseCounterLift(R, new Vector3(7.0f, y, 22.0f), 0f, 4.4f);
        StoolLift(R, new Vector3(7.6f, y, 24.2f));
        StoolLift(R, new Vector3(8.8f, y, 24.2f));
        FileCabinetLift(R, new Vector3(3.8f, y, 20.2f), 90f);
        FileCabinetLift(R, new Vector3(3.8f, y, 21.6f), 90f);

        ShelvingUnitLift(R, new Vector3(6.0f, y, 40.6f), 0f);
        ShelvingUnitLift(R, new Vector3(10.0f, y, 40.6f), 0f);
        BinLift(R, new Vector3(3.6f, y, 47.4f));

        // 东侧：(59,24) 病房 / (59,44) 储藏
        WardLift(R, new Vector3(59.0f, y, 19.6f), 90f);
        WardLift(R, new Vector3(59.0f, y, 23.2f), 90f);
        IvStandLift(R, new Vector3(56.4f, y, 21.4f));
        ClockLift(R, new Vector3(59.0f, y + 2.7f, 14.08f), 0f);

        ShelvingUnitLift(R, new Vector3(61.4f, y, 40.6f), 180f);
        ShelvingUnitLift(R, new Vector3(57.4f, y, 40.6f), 180f);
        BinLift(R, new Vector3(64.2f, y, 47.6f));

        // 二层回廊：安全出口牌 + 灭火器
        ExtinguisherLift(R, new Vector3(14.2f, y, 18.2f));
        ExtinguisherLift(R, new Vector3(52.0f, y, 50.0f));
        BloodStainLift(R, new Vector3(33f, y, 44f), 60f, 1.4f);
        BloodStainLift(R, new Vector3(24f, y, 33f), 130f, 1.0f);
    }

    // =====================================================================
    // 重度脏乱：积尘、霉斑、散落病历、碎玻璃、翻倒家具、破灯管、天花板渗水
    // =====================================================================
    static void BuildNeglectGround(Transform R)
    {
        // 地面积垢：大块暗污，房间和走廊都铺
        Grime(R, new Vector3(10.4f, 0f, 16.6f), 20f, 1.4f);
        Grime(R, new Vector3(4.6f, 0f, 9.2f), 100f, 1.1f);
        Grime(R, new Vector3(30.2f, 0f, 9.6f), 55f, 1.5f);
        Grime(R, new Vector3(37.4f, 0f, 14.4f), 160f, 1.2f);
        Grime(R, new Vector3(53.0f, 0f, 14.8f), 30f, 1.0f);
        Grime(R, new Vector3(8.6f, 0f, 33.8f), 75f, 1.3f);
        Grime(R, new Vector3(55.2f, 0f, 35.2f), 130f, 1.2f);
        Grime(R, new Vector3(51.8f, 0f, 57.4f), 205f, 1.4f);
        Grime(R, new Vector3(37.8f, 0f, 54.6f), 300f, 1.1f);
        Grime(R, new Vector3(8.4f, 0f, 58.6f), 40f, 1.5f);
        Grime(R, new Vector3(33.0f, 0f, 27.0f), 15f, 2.2f);
        Grime(R, new Vector3(8.0f, 0f, 27.0f), 90f, 2.0f);
        Grime(R, new Vector3(60.0f, 0f, 27.0f), 180f, 2.0f);
        Grime(R, new Vector3(33.0f, 0f, 55.0f), 270f, 2.2f);

        // 墙根返潮发霉
        WallGrime(R, new Vector3(2.04f, 0f, 16.0f), 90f, 3.4f);
        WallGrime(R, new Vector3(2.04f, 0f, 34.0f), 90f, 4.0f);
        WallGrime(R, new Vector3(2.04f, 0f, 61.0f), 90f, 3.2f);
        WallGrime(R, new Vector3(23.96f, 0f, 6.0f), 90f, 3.6f);
        WallGrime(R, new Vector3(23.96f, 0f, 34.0f), 90f, 3.0f);
        WallGrime(R, new Vector3(23.96f, 0f, 64.0f), 90f, 3.8f);
        WallGrime(R, new Vector3(8.0f, 0f, 2.04f), 0f, 2.8f);
        WallGrime(R, new Vector3(33.0f, 0f, 2.04f), 0f, 3.2f);
        WallGrime(R, new Vector3(62.0f, 0f, 2.04f), 0f, 2.6f);
        WallGrime(R, new Vector3(8.0f, 0f, 79.96f), 0f, 3.0f);
        WallGrime(R, new Vector3(33.0f, 0f, 79.96f), 0f, 3.2f);
        WallGrime(R, new Vector3(62.0f, 0f, 79.96f), 0f, 2.6f);

        // 天花板渗水
        CeilingDrip(R, new Vector3(8.0f, 0f, 16.0f), 3.90f, 30f);
        CeilingDrip(R, new Vector3(34.0f, 0f, 9.0f), 3.90f, 150f);
        CeilingDrip(R, new Vector3(8.4f, 0f, 51.0f), 3.90f, 210f);
        CeilingDrip(R, new Vector3(57.0f, 0f, 54.0f), 3.90f, 80f);
        CeilingDrip(R, new Vector3(38.0f, 0f, 56.0f), 3.90f, 300f);

        // 散落病历纸
        PaperDebris(R, new Vector3(9.6f, 0f, 15.4f), 25f);
        PaperDebris(R, new Vector3(5.4f, 0f, 12.2f), 110f);
        PaperDebris(R, new Vector3(31.0f, 0f, 10.2f), 200f);
        PaperDebris(R, new Vector3(7.2f, 0f, 31.8f), 65f);
        PaperDebris(R, new Vector3(57.0f, 0f, 30.2f), 140f);
        PaperDebris(R, new Vector3(53.4f, 0f, 58.2f), 320f);

        // 碎玻璃
        GlassDebris(R, new Vector3(57.2f, 0f, 13.0f), 40f);
        GlassDebris(R, new Vector3(58.6f, 0f, 58.0f), 170f);
        GlassDebris(R, new Vector3(38.4f, 0f, 7.4f), 280f);

        // 翻倒的椅子与垃圾桶
        ToppledStool(R, new Vector3(12.2f, 0f, 33.4f), 65f);
        ToppledStool(R, new Vector3(30.4f, 0f, 16.0f), 200f);
        ToppledBin(R, new Vector3(9.0f, 0f, 58.0f), 25f);
        ToppledBin(R, new Vector3(55.0f, 0f, 32.2f), 140f);

        // 破灯管、翻倒的柜子、杂物堆
        BrokenTube(R, new Vector3(33.6f, 0f, 27.6f), 12f);
        BrokenTube(R, new Vector3(8.0f, 0f, 44.0f), 88f);
        DebrisPile(R, new Vector3(4.6f, 0f, 44.6f), 30f);
        DebrisPile(R, new Vector3(52.4f, 0f, 9.0f), 75f);
        DebrisPile(R, new Vector3(22.4f, 0f, 46.4f), 190f);
    }

    static void BuildNeglectUpper(Transform R)
    {
        float y = H1;

        Grime(R, new Vector3(17.0f, y, 10.6f), 20f, 1.6f);
        Grime(R, new Vector3(17.0f, y, 53.0f), 140f, 1.4f);
        Grime(R, new Vector3(6.4f, y, 25.8f), 70f, 1.2f);
        Grime(R, new Vector3(60.4f, y, 25.2f), 210f, 1.3f);
        Grime(R, new Vector3(59.0f, y, 46.0f), 300f, 1.5f);
        Grime(R, new Vector3(30.0f, y, 33.0f), 15f, 2.4f);
        Grime(R, new Vector3(33.0f, y, 44.0f), 190f, 2.2f);

        CeilingDrip(R, new Vector3(19.0f, y, 7.0f), y + 3.90f, 60f);
        CeilingDrip(R, new Vector3(17.0f, y, 58.0f), y + 3.90f, 240f);
        CeilingDrip(R, new Vector3(60.0f, y, 21.0f), y + 3.90f, 120f);
        CeilingDrip(R, new Vector3(33.0f, y, 33.0f), y + 3.90f, 330f);

        PaperDebris(R, new Vector3(18.0f, y, 6.2f), 40f);
        PaperDebris(R, new Vector3(5.0f, y, 23.0f), 150f);
        PaperDebris(R, new Vector3(61.0f, y, 44.0f), 260f);
        GlassDebris(R, new Vector3(51.0f, y, 12.0f), 20f);
        GlassDebris(R, new Vector3(64.0f, y, 24.6f), 100f);
        ToppledStool(R, new Vector3(8.8f, y, 26.4f), 130f);
        ToppledBin(R, new Vector3(60.0f, y, 47.0f), 60f);
        BrokenTube(R, new Vector3(33.0f, y, 31.2f), 8f);
    }

    // 地面积垢：三块压扁的薄片叠成不规则污斑
    static void Grime(Transform R, Vector3 c, float rotY, float scale)
    {
        Transform p = Pivot(R, "Grime", new Vector3(c.x, c.y + 0.005f, c.z), rotY);
        LBox(p, sStain, "A", Vector3.zero, new Vector3(1.15f * scale, 0.004f, 0.80f * scale));
        LBox(p, sStain, "B", new Vector3(0.62f * scale, 0f, 0.28f * scale), new Vector3(0.50f * scale, 0.004f, 0.42f * scale));
        LBox(p, sTrim, "C", new Vector3(-0.52f * scale, 0f, -0.22f * scale), new Vector3(0.44f * scale, 0.004f, 0.36f * scale));
    }

    // 墙根霉斑带：贴墙的一层黑绿薄片 + 底边更脏
    static void WallGrime(Transform R, Vector3 c, float rotY, float width)
    {
        Transform p = Pivot(R, "WallMold", c, rotY);
        LBox(p, sTrim, "Band", new Vector3(0f, 0.26f, 0.006f), new Vector3(width, 0.52f, 0.016f));
        LBox(p, sTrim, "Foot", new Vector3(0f, 0.035f, 0.008f), new Vector3(width * 1.12f, 0.07f, 0.020f));
        LBox(p, sRust, "Top", new Vector3(width * 0.18f, 0.55f, 0.006f), new Vector3(width * 0.42f, 0.22f, 0.014f));
    }

    // 天花板水渍：顶部黄褐色斑 + 两条细流挂。ceilY 传天花板顶面，斑片压到底面以下
    static void CeilingDrip(Transform R, Vector3 c, float ceilY, float rotY)
    {
        Transform p = Pivot(R, "CeilDrip", c, rotY);
        LBox(p, sRust, "Patch", new Vector3(0f, ceilY - 0.055f, 0f), new Vector3(1.7f, 0.012f, 1.3f));
        LBox(p, sTrim, "Core", new Vector3(0.16f, ceilY - 0.060f, 0.08f), new Vector3(0.80f, 0.012f, 0.60f));
        LBox(p, sRust, "Run", new Vector3(0f, ceilY - 0.65f, 0.05f), new Vector3(0.06f, 1.20f, 0.020f));
        LBox(p, sRust, "Run2", new Vector3(0.30f, ceilY - 0.38f, 0.10f), new Vector3(0.04f, 0.62f, 0.020f));
    }

    // 散落的病历纸
    static void PaperDebris(Transform R, Vector3 c, float rotY)
    {
        Transform p = Pivot(R, "Paper", new Vector3(c.x, c.y + 0.004f, c.z), rotY);
        LBox(p, sSheet, "A", Vector3.zero, new Vector3(0.30f, 0.006f, 0.22f));
        LBox(p, sSheet, "B", new Vector3(0.26f, 0.001f, 0.18f), new Vector3(0.24f, 0.006f, 0.30f));
        LBox(p, sSheet, "C", new Vector3(-0.20f, 0.002f, 0.26f), new Vector3(0.20f, 0.006f, 0.18f));
    }

    // 碎玻璃片
    static void GlassDebris(Transform R, Vector3 c, float rotY)
    {
        Transform p = Pivot(R, "Glass", new Vector3(c.x, c.y + 0.008f, c.z), rotY);
        LBox(p, sSteel, "A", Vector3.zero, new Vector3(0.12f, 0.012f, 0.08f));
        LBox(p, sSteel, "B", new Vector3(0.22f, 0f, 0.14f), new Vector3(0.09f, 0.010f, 0.15f));
        LBox(p, sSteel, "C", new Vector3(-0.16f, 0f, 0.20f), new Vector3(0.14f, 0.010f, 0.07f));
        LBox(p, sSteel, "D", new Vector3(0.10f, 0f, -0.18f), new Vector3(0.07f, 0.009f, 0.11f));
        LBox(p, sSteel, "E", new Vector3(-0.20f, 0f, -0.12f), new Vector3(0.10f, 0.011f, 0.06f));
    }

    // 倒下的凳子：座面斜翻 78°，两条腿朝天
    static void ToppledStool(Transform R, Vector3 c, float rotY)
    {
        Transform p = Pivot(R, "StoolDown", c, rotY);
        Transform q = Pivot(p, "Tilt", new Vector3(0f, 0.16f, 0f), 0f);
        q.localRotation = Quaternion.Euler(78f, 0f, 0f);
        LBox(q, sEnamel, "Seat", new Vector3(0f, 0.38f, 0f), new Vector3(0.42f, 0.05f, 0.42f));
        LBox(q, sSteel, "LegA", new Vector3(0.15f, 0.18f, 0.15f), new Vector3(0.04f, 0.38f, 0.04f));
        LBox(q, sSteel, "LegB", new Vector3(-0.15f, 0.18f, 0.15f), new Vector3(0.04f, 0.38f, 0.04f));
        LBox(q, sSteel, "LegC", new Vector3(0.15f, 0.18f, -0.15f), new Vector3(0.04f, 0.38f, 0.04f));
        LBox(q, sSteel, "LegD", new Vector3(-0.15f, 0.18f, -0.15f), new Vector3(0.04f, 0.38f, 0.04f));
    }

    // 侧翻的垃圾桶，洒出一点杂物
    static void ToppledBin(Transform R, Vector3 c, float rotY)
    {
        Transform p = Pivot(R, "BinDown", c, rotY);
        LCyl(p, sRust, "Body", new Vector3(0f, 0.18f, 0f), 0.34f, 0.66f, new Vector3(0f, 0f, 90f));
        LCyl(p, sTrim, "Lid", new Vector3(0.34f, 0.18f, 0f), 0.36f, 0.06f, new Vector3(0f, 0f, 90f));
        LBox(p, sSheet, "Trash", new Vector3(0.55f, 0.020f, 0.10f), new Vector3(0.22f, 0.040f, 0.18f));
        LBox(p, sSheet, "Trash2", new Vector3(0.48f, 0.016f, -0.16f), new Vector3(0.16f, 0.030f, 0.14f));
    }

    // 掉在地上的破灯管
    static void BrokenTube(Transform R, Vector3 c, float rotY)
    {
        Transform p = Pivot(R, "BrokenTube", c, rotY);
        LBox(p, sSteel, "Tube", new Vector3(0f, 0.035f, 0f), new Vector3(1.25f, 0.045f, 0.045f));
        LBox(p, sSteel, "Tube2", new Vector3(0.52f, 0.030f, 0.18f), new Vector3(0.55f, 0.040f, 0.040f));
        LBox(p, sTrim, "Cap", new Vector3(-0.63f, 0.045f, 0f), new Vector3(0.08f, 0.060f, 0.060f));
        LBox(p, sSteel, "Shard", new Vector3(0.20f, 0.006f, 0.30f), new Vector3(0.10f, 0.008f, 0.06f));
    }

    // 杂物堆：侧翻铁皮柜 + 板条箱 + 散纸
    static void DebrisPile(Transform R, Vector3 c, float rotY)
    {
        Transform p = Pivot(R, "DebrisPile", c, rotY);
        Transform q = Pivot(p, "CabinetDown", new Vector3(0f, 0.24f, 0f), 0f);
        q.localRotation = Quaternion.Euler(0f, 0f, 90f);
        LBox(q, sRust, "Cabinet", Vector3.zero, new Vector3(1.05f, 1.55f, 0.46f));
        LBox(p, sRust, "Crate", new Vector3(1.10f, 0.24f, 0.30f), new Vector3(0.62f, 0.48f, 0.54f));
        LBox(p, sSheet, "Litter", new Vector3(0.20f, 0.020f, 0.80f), new Vector3(0.40f, 0.040f, 0.30f));
        LBox(p, sTrim, "Plank", new Vector3(-0.60f, 0.030f, 0.62f), new Vector3(1.10f, 0.050f, 0.18f));
    }

    // =====================================================================
    // 家具
    // =====================================================================

    // 病床：0.95m 宽 × 2.05m 长，床面带床垫枕头，四角万向轮
    static void Ward(Transform R, Vector3 c, float rotY)
    {
        Transform p = Pivot(R, "Bed", c, rotY);

        LBox(p, sSteel, "Frame", new Vector3(0f, 0.56f, 0f), new Vector3(0.95f, 0.10f, 2.05f));
        LBox(p, sSheet, "Mattress", new Vector3(0f, 0.69f, 0f), new Vector3(0.86f, 0.15f, 1.90f));
        LBox(p, sSheet, "Pillow", new Vector3(0f, 0.80f, 0.72f), new Vector3(0.54f, 0.11f, 0.34f));
        LBox(p, sEnamel, "Head", new Vector3(0f, 0.80f, -1.04f), new Vector3(0.95f, 0.58f, 0.05f));
        LBox(p, sEnamel, "Foot", new Vector3(0f, 0.78f, 1.04f), new Vector3(0.95f, 0.54f, 0.05f));

        for (int i = 0; i < 4; i++)
        {
            float sx = (i % 2 == 0) ? -0.42f : 0.42f;
            float sz = (i / 2 == 0) ? -0.86f : 0.86f;
            LBox(p, sSteel, "Leg" + i, new Vector3(sx, 0.27f, sz), new Vector3(0.055f, 0.54f, 0.055f));
            LCyl(p, sTrim, "Wheel" + i, new Vector3(sx, 0.075f, sz), 0.15f, 0.055f, new Vector3(0f, 0f, 90f));
        }
    }

    // 抬高到二层的病床：多一个 y 偏移
    static void WardLift(Transform R, Vector3 c, float rotY) { Ward(R, c, rotY); }
    static void IvStandLift(Transform R, Vector3 c) { IvStand(R, c); }
    static void BenchLift(Transform R, Vector3 c, float rotY) { Bench(R, c, rotY); }
    static void WheelchairLift(Transform R, Vector3 c, float rotY) { Wheelchair(R, c, rotY); }
    static void StoolLift(Transform R, Vector3 c) { Stool(R, c); }
    static void BinLift(Transform R, Vector3 c) { Bin(R, c); }
    static void FileCabinetLift(Transform R, Vector3 c, float rotY) { FileCabinet(R, c, rotY); }
    static void ShelvingUnitLift(Transform R, Vector3 c, float rotY) { ShelvingUnit(R, c, rotY); }
    static void ClockLift(Transform R, Vector3 c, float rotY) { Clock(R, c, rotY); }
    static void BloodStainLift(Transform R, Vector3 c, float rotY, float s) { BloodStain(R, c, rotY, s); }
    static void ExtinguisherLift(Transform R, Vector3 c) { Extinguisher(R, c); }

    // 输液架
    static void IvStand(Transform R, Vector3 c)
    {
        Transform p = Pivot(R, "IvStand", c, 0f);
        LCyl(p, sTrim, "Base", new Vector3(0f, 0.03f, 0f), 0.42f, 0.06f, Vector3.zero);
        LCyl(p, sSteel, "Pole", new Vector3(0f, 0.95f, 0f), 0.05f, 1.85f, Vector3.zero);
        LBox(p, sSteel, "Top", new Vector3(0f, 1.90f, 0f), new Vector3(0.46f, 0.035f, 0.035f));
        LBox(p, sSheet, "Bottle", new Vector3(0.17f, 1.72f, 0f), new Vector3(0.13f, 0.24f, 0.13f));
        LBox(p, sTrim, "Hook", new Vector3(0.17f, 1.87f, 0f), new Vector3(0.03f, 0.10f, 0.03f));
    }

    // 轮椅
    static void Wheelchair(Transform R, Vector3 c, float rotY)
    {
        Transform p = Pivot(R, "Wheelchair", c, rotY);
        LBox(p, sTrim, "Seat", new Vector3(0f, 0.47f, 0.02f), new Vector3(0.46f, 0.06f, 0.44f));
        LBox(p, sTrim, "Back", new Vector3(0f, 0.72f, -0.24f), new Vector3(0.46f, 0.50f, 0.05f));
        LBox(p, sSteel, "ArmL", new Vector3(-0.25f, 0.63f, 0.02f), new Vector3(0.04f, 0.05f, 0.40f));
        LBox(p, sSteel, "ArmR", new Vector3(0.25f, 0.63f, 0.02f), new Vector3(0.04f, 0.05f, 0.40f));
        LCyl(p, sTrim, "WheelL", new Vector3(-0.28f, 0.31f, -0.10f), 0.60f, 0.045f, new Vector3(0f, 0f, 90f));
        LCyl(p, sTrim, "WheelR", new Vector3(0.28f, 0.31f, -0.10f), 0.60f, 0.045f, new Vector3(0f, 0f, 90f));
        LCyl(p, sSteel, "CasterL", new Vector3(-0.20f, 0.09f, 0.22f), 0.16f, 0.04f, new Vector3(0f, 0f, 90f));
        LCyl(p, sSteel, "CasterR", new Vector3(0.20f, 0.09f, 0.22f), 0.16f, 0.04f, new Vector3(0f, 0f, 90f));
    }

    // 候诊长椅：1.7m
    static void Bench(Transform R, Vector3 c, float rotY)
    {
        Transform p = Pivot(R, "Bench", c, rotY);
        LBox(p, sTrim, "Seat", new Vector3(0f, 0.44f, 0f), new Vector3(1.70f, 0.07f, 0.46f));
        LBox(p, sTrim, "Back", new Vector3(0f, 0.72f, -0.22f), new Vector3(1.70f, 0.44f, 0.06f));
        LBox(p, sSteel, "LegL", new Vector3(-0.72f, 0.22f, 0f), new Vector3(0.06f, 0.44f, 0.42f));
        LBox(p, sSteel, "LegR", new Vector3(0.72f, 0.22f, 0f), new Vector3(0.06f, 0.44f, 0.42f));
    }

    // 护士站 L 形柜台（宽 3.6 / 2.2 深）
    static void NurseCounter(Transform R, Vector3 c, float rotY, float width)
    {
        Transform p = Pivot(R, "NurseCounter", c, rotY);
        LBox(p, sEnamel, "BodyA", new Vector3(0f, 0.52f, 0f), new Vector3(width, 1.04f, 0.72f));
        LBox(p, sSteel, "TopA", new Vector3(0f, 1.07f, 0f), new Vector3(width + 0.14f, 0.06f, 0.86f));
        LBox(p, sEnamel, "BodyB", new Vector3(-width * 0.5f + 0.36f, 0.52f, -1.15f), new Vector3(0.72f, 1.04f, 1.9f));
        LBox(p, sSteel, "TopB", new Vector3(-width * 0.5f + 0.36f, 1.07f, -1.15f), new Vector3(0.86f, 0.06f, 2.0f));
        // 显示器
        LBox(p, sTrim, "Monitor", new Vector3(0.9f, 1.33f, -0.05f), new Vector3(0.52f, 0.34f, 0.04f));
        LBox(p, sTrim, "MonitorBase", new Vector3(0.9f, 1.12f, -0.05f), new Vector3(0.16f, 0.06f, 0.14f));
    }

    static void NurseCounterLift(Transform R, Vector3 c, float rotY, float width)
    {
        NurseCounter(R, c, rotY, width);
    }

    // 转椅
    static void Stool(Transform R, Vector3 c)
    {
        Transform p = Pivot(R, "Stool", c, 0f);
        LCyl(p, sTrim, "Base", new Vector3(0f, 0.03f, 0f), 0.52f, 0.06f, Vector3.zero);
        LCyl(p, sSteel, "Pole", new Vector3(0f, 0.28f, 0f), 0.07f, 0.52f, Vector3.zero);
        LBox(p, sTrim, "Seat", new Vector3(0f, 0.55f, 0f), new Vector3(0.46f, 0.08f, 0.46f));
        LBox(p, sTrim, "Back", new Vector3(0f, 0.80f, -0.21f), new Vector3(0.42f, 0.40f, 0.05f));
    }

    // 文件柜：0.9 宽 × 0.45 深 × 1.9 高，三抽屉
    static void FileCabinet(Transform R, Vector3 c, float rotY)
    {
        Transform p = Pivot(R, "Cabinet", c, rotY);
        LBox(p, sRust, "Body", new Vector3(0f, 0.95f, 0f), new Vector3(0.90f, 1.90f, 0.46f));
        for (int i = 0; i < 3; i++)
        {
            float y = 0.38f + i * 0.58f;
            LBox(p, sTrim, "Drawer" + i, new Vector3(0f, y, 0.235f), new Vector3(0.82f, 0.50f, 0.02f));
            LBox(p, sSteel, "Handle" + i, new Vector3(0f, y, 0.255f), new Vector3(0.22f, 0.035f, 0.03f));
        }
    }

    // 药架：1.8 宽 × 0.45 深 × 2.0 高，四层
    static void ShelvingUnit(Transform R, Vector3 c, float rotY)
    {
        Transform p = Pivot(R, "Shelving", c, rotY);
        LBox(p, sSteel, "PostL", new Vector3(-0.86f, 1.0f, 0f), new Vector3(0.05f, 2.0f, 0.42f));
        LBox(p, sSteel, "PostR", new Vector3(0.86f, 1.0f, 0f), new Vector3(0.05f, 2.0f, 0.42f));
        for (int i = 0; i < 4; i++)
            LBox(p, sSteel, "Shelf" + i, new Vector3(0f, 0.32f + i * 0.55f, 0f), new Vector3(1.78f, 0.035f, 0.42f));
        // 零散药盒
        for (int i = 0; i < 8; i++)
        {
            float x = -0.62f + (i % 4) * 0.40f;
            float y = 0.45f + (i / 4) * 1.10f;
            LBox(p, sSheet, "Box" + i, new Vector3(x, y, 0f), new Vector3(0.26f, 0.20f, 0.26f));
        }
    }

    // 停尸柜抽屉：1.0 × 0.72 的面板
    static void MorgueDrawer(Transform R, Vector3 c, float rotY)
    {
        Transform p = Pivot(R, "Morgue", c, rotY);
        LBox(p, sRust, "Face", new Vector3(0f, 0f, 0f), new Vector3(1.02f, 0.70f, 0.05f));
        LBox(p, sSteel, "Label", new Vector3(0f, 0.14f, 0.035f), new Vector3(0.34f, 0.16f, 0.012f));
        LBox(p, sSteel, "Handle", new Vector3(0f, -0.12f, 0.04f), new Vector3(0.44f, 0.045f, 0.035f));
    }

    // 担架
    static void Stretcher(Transform R, Vector3 c, float rotY)
    {
        Transform p = Pivot(R, "Stretcher", c, rotY);
        LBox(p, sSteel, "Bed", new Vector3(0f, 0.50f, 0f), new Vector3(0.66f, 0.06f, 1.92f));
        LBox(p, sSheet, "Sheet", new Vector3(0f, 0.56f, 0f), new Vector3(0.62f, 0.06f, 1.84f));
        LBox(p, sSteel, "RailL", new Vector3(-0.34f, 0.62f, 0f), new Vector3(0.035f, 0.05f, 1.9f));
        LBox(p, sSteel, "RailR", new Vector3(0.34f, 0.62f, 0f), new Vector3(0.035f, 0.05f, 1.9f));
        for (int i = 0; i < 4; i++)
        {
            float sx = (i % 2 == 0) ? -0.28f : 0.28f;
            float sz = (i / 2 == 0) ? -0.78f : 0.78f;
            LBox(p, sSteel, "Leg" + i, new Vector3(sx, 0.25f, sz), new Vector3(0.05f, 0.50f, 0.05f));
            LCyl(p, sTrim, "Wheel" + i, new Vector3(sx, 0.06f, sz), 0.12f, 0.055f, new Vector3(0f, 0f, 90f));
        }
    }

    // 手术台
    static void OperatingTable(Transform R, Vector3 c, float rotY)
    {
        Transform p = Pivot(R, "OpTable", c, rotY);
        LBox(p, sSteel, "Base", new Vector3(0f, 0.30f, 0f), new Vector3(0.55f, 0.60f, 0.55f));
        LBox(p, sSteel, "Frame", new Vector3(0f, 0.62f, 0f), new Vector3(0.82f, 0.08f, 1.95f));
        LBox(p, sSheet, "Pad", new Vector3(0f, 0.70f, 0f), new Vector3(0.78f, 0.10f, 1.88f));
        LBox(p, sSteel, "ArmBoardL", new Vector3(-0.52f, 0.66f, 0.30f), new Vector3(0.32f, 0.04f, 0.36f));
        LBox(p, sSteel, "ArmBoardR", new Vector3(0.52f, 0.66f, 0.30f), new Vector3(0.32f, 0.04f, 0.36f));
    }

    // 器械台
    static void InstrumentTray(Transform R, Vector3 c)
    {
        Transform p = Pivot(R, "Tray", c, 0f);
        LBox(p, sSteel, "Table", new Vector3(0f, 0.92f, 0f), new Vector3(0.70f, 0.05f, 0.50f));
        for (int i = 0; i < 4; i++)
        {
            float sx = (i % 2 == 0) ? -0.29f : 0.29f;
            float sz = (i / 2 == 0) ? -0.20f : 0.20f;
            LBox(p, sSteel, "Leg" + i, new Vector3(sx, 0.45f, sz), new Vector3(0.04f, 0.90f, 0.04f));
        }
        LBox(p, sSheet, "Cloth", new Vector3(0f, 0.96f, 0f), new Vector3(0.56f, 0.03f, 0.36f));
    }

    // 挂钟：圆盘 + 指针
    static void Clock(Transform R, Vector3 c, float rotY)
    {
        Transform p = Pivot(R, "Clock", c, rotY);
        LCyl(p, sEnamel, "Face", new Vector3(0f, 0f, 0f), 0.54f, 0.05f, new Vector3(90f, 0f, 0f));
        LBox(p, sTrim, "Hour", new Vector3(0.055f, 0.02f, -0.035f), new Vector3(0.028f, 0.14f, 0.012f));
        LBox(p, sTrim, "Minute", new Vector3(-0.075f, 0.01f, -0.035f), new Vector3(0.022f, 0.20f, 0.012f));
    }

    // 灭火器
    static void Extinguisher(Transform R, Vector3 c)
    {
        Transform p = Pivot(R, "Extinguisher", c, 0f);
        LCyl(p, sStain, "Body", new Vector3(0f, 0.30f, 0f), 0.20f, 0.60f, Vector3.zero);
        LCyl(p, sTrim, "Top", new Vector3(0f, 0.63f, 0f), 0.08f, 0.10f, Vector3.zero);
        LBox(p, sTrim, "Nozzle", new Vector3(0.10f, 0.60f, 0f), new Vector3(0.14f, 0.03f, 0.03f));
    }

    // 垃圾桶 / 医疗废物桶
    static void Bin(Transform R, Vector3 c)
    {
        Transform p = Pivot(R, "Bin", c, 0f);
        LCyl(p, sRust, "Body", new Vector3(0f, 0.32f, 0f), 0.34f, 0.64f, Vector3.zero);
        LCyl(p, sTrim, "Lid", new Vector3(0f, 0.67f, 0f), 0.36f, 0.06f, Vector3.zero);
    }

    // 血迹：程序化血斑贴花。主斑 + 次斑 + 拖痕 + 飞溅点，全部带 alpha 贴地，不用方块拼。
    static void BloodStain(Transform R, Vector3 c, float rotY, float scale)
    {
        Transform p = Pivot(R, "Blood", new Vector3(c.x, c.y + 0.004f, c.z), rotY);
        Material a = HospitalMaterials.BloodDecalA();
        Material b = HospitalMaterials.BloodDecalB();
        if (a == null || b == null) return;

        // 主斑：中间最大的一块，边缘靠 alpha 渐隐
        BloodQuad(p, a, "Main", Vector2.zero, 1.55f * scale, 1.15f * scale, 0f, 0.002f);
        // 次斑：错开一点、转个角度，打散主斑过于规整的轮廓
        BloodQuad(p, b, "Second", new Vector2(0.30f * scale, -0.16f * scale),
            1.18f * scale, 0.92f * scale, 38f, 0.0026f);
        // 拖痕：从主斑向外拉出去的一道窄条
        BloodQuad(p, b, "Drag", new Vector2(-0.56f * scale, -0.08f * scale),
            1.05f * scale, 0.30f * scale, 112f, 0.0022f);

        // 飞溅点：小血点散在四周
        float[] px = { 0.74f, -0.80f, 0.56f, -0.42f, 0.88f, -0.16f, 0.24f, -0.66f };
        float[] pz = { 0.44f, 0.30f, -0.64f, -0.74f, -0.10f, 0.82f, 0.94f, -0.18f };
        float[] sz = { 0.13f, 0.09f, 0.11f, 0.07f, 0.08f, 0.06f, 0.10f, 0.05f };
        for (int i = 0; i < px.Length; i++)
        {
            BloodQuad(p, i % 2 == 0 ? a : b, "Splash" + i,
                new Vector2(px[i] * scale, pz[i] * scale),
                sz[i] * scale, sz[i] * 1.35f * scale, i * 41f, 0.0032f);
        }
    }

    // 贴地 Quad。Quad 正面法线朝 -Z，绕 X 转 90° 后朝上；localScale.y 对应世界 Z 长度。
    static void BloodQuad(Transform p, Material m, string n, Vector2 lp, float sx, float sz, float rotY, float lift)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = n;
        go.transform.SetParent(p, false);
        go.transform.localPosition = new Vector3(lp.x, lift, lp.y);
        go.transform.localRotation = Quaternion.Euler(90f, rotY, 0f);
        go.transform.localScale = new Vector3(sx, sz, 1f);
        StripCollider(go);

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = true;
    }

    // 病床隔帘
    static void Curtain(Transform R, Vector3 c, float rotY)
    {
        Transform p = Pivot(R, "Curtain", c, rotY);
        LBox(p, sTrim, "Rail", new Vector3(0f, 2.85f, 0f), new Vector3(2.2f, 0.05f, 0.05f));
        LBox(p, sSheet, "Cloth", new Vector3(0f, 1.95f, 0f), new Vector3(2.1f, 1.75f, 0.015f));
    }

    // =====================================================================
    // 基础
    // =====================================================================
    static Transform Pivot(Transform parent, string name, Vector3 pos, float rotY)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
        return go.transform;
    }

    static void LBox(Transform p, Material m, string n, Vector3 lp, Vector3 ls)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = n;
        go.transform.SetParent(p, false);
        go.transform.localPosition = lp;
        go.transform.localScale = ls;
        if (m != null) go.GetComponent<MeshRenderer>().sharedMaterial = m;
        StripCollider(go);
    }

    // dia 是直径，height 是高度；axisEuler 是额外的局部旋转
    static void LCyl(Transform p, Material m, string n, Vector3 lp, float dia, float height, Vector3 axisEuler)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = n;
        go.transform.SetParent(p, false);
        go.transform.localPosition = lp;
        go.transform.localRotation = Quaternion.Euler(axisEuler);
        // Cylinder 原生高 2、直径 1
        go.transform.localScale = new Vector3(dia, height * 0.5f, dia);
        if (m != null) go.GetComponent<MeshRenderer>().sharedMaterial = m;
        StripCollider(go);
    }

    static void MakeBox(Transform p, Material m, string n, Vector3 pos, Vector3 scale)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = n;
        go.transform.SetParent(p, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        if (m != null) go.GetComponent<MeshRenderer>().sharedMaterial = m;
        StripCollider(go);
    }

    static void StripCollider(GameObject go)
    {
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.DestroyImmediate(c);
    }
}
