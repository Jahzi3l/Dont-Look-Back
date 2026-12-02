using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 41×41 三层废弃医院骨架生成器（第 4 步）。
/// 楼板、外墙、房间环墙、中庭挑空、3 座实体楼梯、36 扇门、房间内隔断。
/// 菜单 Tools/House/5 全量重建，幂等。
/// </summary>
public static class HospitalShellBuilder
{
    const string ShellName = "Shell41";
    const string MenuPath = "Tools/House/5 重建 41×41 三层骨架";
    const float FloorTilesPerMeter = 12f / 66f;
    const float CeilTilesPerMeter = 33f / 66f;
    const float SlabInset = 0.05f;
    const float MainTread = 0.45f;
    const float DownTread = 0.35f;
    const float EdgeTread = 0.3f;
    const float Riser = GridSpec.FloorH / GridSpec.StairRisers;

    static Material _wall, _floor, _ceil, _trim, _door, _concrete, _step, _nosing;

    [MenuItem(MenuPath, false, 0)]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("骨架生成", "请先退出播放模式。", "好");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
        {
            EditorUtility.DisplayDialog("骨架生成", "当前场景没有保存路径。", "好");
            return;
        }
        if (!scene.path.Replace('\\', '/').EndsWith("SampleScene.unity"))
        {
            if (!EditorUtility.DisplayDialog("骨架生成", "当前不是 SampleScene，仍要继续？", "继续", "取消")) return;
        }

        EnsureMaterials();
        int removed = CleanOld(scene);

        GameObject mazeRoot = GameObject.Find("MazeRoot");
        if (mazeRoot == null)
        {
            Debug.LogError("[Shell41] 场景里没有 MazeRoot。");
            return;
        }

        Transform walls = NewChild(mazeRoot.transform, "Walls").transform;
        Transform shell = NewChild(mazeRoot.transform, ShellName).transform;
        Transform slabs = NewChild(shell, "Slabs").transform;
        Transform lintels = NewChild(shell, "Lintels").transform;
        Transform stairs = NewChild(shell, "Stairs").transform;
        Transform doors = NewChild(shell, "Doors").transform;
        Transform parts = NewChild(shell, "Partitions").transform;

        int slabCount = BuildSlabs(slabs);
        int outerCount = BuildOuterWalls(walls);
        int ringCount = BuildDistrictRings(walls, lintels);
        int stairCount = BuildStairs(stairs);
        int partCount = BuildPartitions(parts);
        int frameCount = BuildDoorFrames(doors);
        int staticCount = MarkStatic(mazeRoot);
        int doorCount = BuildDoors(doors);
        int partDoorCount = BuildPartitionDoors(doors);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, scene.path);
        AssetDatabase.SaveAssets();
        Debug.Log(string.Format(
            "[Shell41] 重建完成：楼板 {0}、外墙 {1}、环墙 {2}、楼梯件 {3}、门框 {4}、隔断 {5}、走廊门 {6}、隔断门 {7}；清理 {8} 个旧对象；场景 {9}",
            slabCount, outerCount, ringCount, stairCount, frameCount, partCount, doorCount, partDoorCount, removed, scene.path));
        Debug.Log("[Shell41] 静态合批标记：" + staticCount + " 个 MeshRenderer");
    }

    static int MarkStatic(GameObject root)
    {
        int n = 0;
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
            n++;
        }
        return n;
    }

    // ---------- 材质 ----------

    static void EnsureMaterials()
    {
        _wall = HospitalMaterials.Wall();
        _floor = HospitalMaterials.Floor();
        _ceil = HospitalMaterials.Ceil();
        _trim = HospitalMaterials.Trim();
        // 双跑楼梯：踏面浅灰水磨石、防滑条深色钢。
        _step = HospitalMaterials.Floor();
        _nosing = HospitalMaterials.Steel();
        _door = HospitalMaterials.Door();
        _concrete = HospitalMaterials.Concrete();
    }

    // ---------- 楼板 ----------

    static int BuildSlabs(Transform p)
    {
        int n = 0;
        float a = SlabInset;
        float b = GridSpec.Size - SlabInset;
        Rect notch = GridSpec.MainNotch;

        n += SlabBox(p, "B1_Core", a, b, a, b, -4.5f, -4.25f, _concrete, 0f);
        n += SlabBox(p, "B1_Floor", a, b, a, b, -4.25f, -4.2f, _floor, FloorTilesPerMeter);

        // F1：中庭挑空 32..50，主梯平台与桥作为岛板保留；两个边梯的下行井也要挖开
        Rect[] f1Holes = { GridSpec.AtriumVoid, GridSpec.EdgeStairWellNWDown, GridSpec.EdgeStairWellSEDown };
        Rect[] islands = { GridSpec.MainLanding, GridSpec.MainBridge };
        n += SlabLayer(p, "F1_Core", -0.3f, -0.05f, _concrete, 0f, f1Holes, islands);
        n += SlabLayer(p, "F1_Floor", -0.05f, 0f, _floor, FloorTilesPerMeter, f1Holes, islands);

        // F1 吊顶 / F2 楼板：挑空 + 主梯穿出缺口 + 两个边梯井
        Rect[] upperHoles =
        {
            GridSpec.AtriumVoid, notch,
            GridSpec.EdgeStairWellNW, GridSpec.EdgeStairWellSE
        };
        // 双跑 A 跑顶上要给头留 2.0m 净空：F1 吊顶和 F2 结构板多挖两块，F2 地面保持原洞位。
        Rect[] headHoles =
        {
            GridSpec.AtriumVoid, notch,
            GridSpec.EdgeStairWellNW, GridSpec.EdgeStairWellSE,
            GridSpec.EdgeStairWellNWHead, GridSpec.EdgeStairWellSEHead
        };
        n += SlabLayer(p, "F1_Ceiling", 3.87f, 3.9f, _ceil, CeilTilesPerMeter, headHoles, null);
        n += SlabLayer(p, "F2_Core", 3.9f, 4.15f, _concrete, 0f, headHoles, null);
        n += SlabLayer(p, "F2_Floor", 4.15f, 4.2f, _floor, FloorTilesPerMeter, upperHoles, null);

        n += SlabBox(p, "F2_Ceiling", a, b, a, b, 8.07f, 8.1f, _ceil, CeilTilesPerMeter);
        n += SlabBox(p, "Roof_Core", a, b, a, b, 8.1f, 8.4f, _concrete, 0f);
        return n;
    }

    static int SlabLayer(Transform p, string name, float y0, float y1, Material mat, float tpm, Rect[] holes, Rect[] islands)
    {
        float a = SlabInset;
        float b = GridSpec.Size - SlabInset;
        var rects = new List<Rect>();
        rects.Add(new Rect(a, a, b - a, b - a));
        for (int i = 0; i < holes.Length; i++) Carve(rects, holes[i]);

        int n = 0;
        for (int i = 0; i < rects.Count; i++)
        {
            Rect r = rects[i];
            if (r.width < 0.02f || r.height < 0.02f) continue;
            n += SlabBox(p, name + "_" + i, r.xMin, r.xMax, r.yMin, r.yMax, y0, y1, mat, tpm);
        }
        if (islands != null)
        {
            for (int i = 0; i < islands.Length; i++)
            {
                Rect r = islands[i];
                n += SlabBox(p, name + "_Island" + i, r.xMin, r.xMax, r.yMin, r.yMax, y0, y1, mat, tpm);
            }
        }
        return n;
    }

    static void Carve(List<Rect> rects, Rect hole)
    {
        var next = new List<Rect>();
        for (int i = 0; i < rects.Count; i++)
        {
            Rect r = rects[i];
            if (hole.xMax <= r.xMin || hole.xMin >= r.xMax || hole.yMax <= r.yMin || hole.yMin >= r.yMax)
            {
                next.Add(r);
                continue;
            }
            float hx0 = Mathf.Max(r.xMin, hole.xMin);
            float hx1 = Mathf.Min(r.xMax, hole.xMax);
            float hz0 = Mathf.Max(r.yMin, hole.yMin);
            float hz1 = Mathf.Min(r.yMax, hole.yMax);

            if (hx0 > r.xMin) next.Add(new Rect(r.xMin, r.yMin, hx0 - r.xMin, r.height));
            if (hx1 < r.xMax) next.Add(new Rect(hx1, r.yMin, r.xMax - hx1, r.height));
            if (hz0 > r.yMin) next.Add(new Rect(hx0, r.yMin, hx1 - hx0, hz0 - r.yMin));
            if (hz1 < r.yMax) next.Add(new Rect(hx0, hz1, hx1 - hx0, r.yMax - hz1));
        }
        rects.Clear();
        rects.AddRange(next);
    }

    static int SlabBox(Transform p, string name, float x0, float x1, float z0, float z1, float y0, float y1, Material mat, float tpm)
    {
        GameObject go = MakeBox(p, name, x0, x1, z0, z1, y0, y1, mat);
        if (tpm > 0f)
        {
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            mr.GetPropertyBlock(mpb);
            mpb.SetVector("_MainTex_ST", new Vector4((x1 - x0) * tpm, (z1 - z0) * tpm, x0 * tpm, z0 * tpm));
            mr.SetPropertyBlock(mpb);
        }
        return 1;
    }

    // ---------- 外墙与环墙 ----------

    static int BuildOuterWalls(Transform parent)
    {
        int n = 0;
        for (int layer = 0; layer < GridSpec.LayerCount; layer++)
        {
            float y0 = GridSpec.FloorY(layer);
            for (int x = 0; x < GridSpec.N; x++)
            {
                for (int z = 0; z < GridSpec.N; z++)
                {
                    if (!GridSpec.IsOuterWallCell(x, z)) continue;
                    float cx = (x + 0.5f) * GridSpec.Cell;
                    float cz = (z + 0.5f) * GridSpec.Cell;
                    n += Box(parent, "Outer_" + layer + "_" + x + "_" + z,
                        cx - 1f, cx + 1f, cz - 1f, cz + 1f, y0, y0 + GridSpec.NetH, _wall);
                }
            }
        }
        return n;
    }

    static int BuildDistrictRings(Transform walls, Transform lintels)
    {
        int n = 0;
        for (int d = 0; d < GridSpec.Districts.Length; d++)
        {
            RectInt r = GridSpec.Districts[d];
            bool atrium = (d == GridSpec.DistrictAtrium);
            for (int layer = 0; layer < GridSpec.LayerCount; layer++)
            {
                float y0 = GridSpec.FloorY(layer);
                for (int x = r.xMin; x < r.xMax; x++)
                {
                    for (int z = r.yMin; z < r.yMax; z++)
                    {
                        if (x > r.xMin && x < r.xMax - 1 && z > r.yMin && z < r.yMax - 1) continue;
                        bool door = !atrium && GridSpec.IsDoorCell(d, x, z);
                        bool opening = atrium && GridSpec.IsAtriumOpeningCell(x, z);
                        if (opening) continue;

                        float cx = (x + 0.5f) * GridSpec.Cell;
                        float cz = (z + 0.5f) * GridSpec.Cell;
                        if (!door)
                        {
                            n += Box(walls, "Ring_" + GridSpec.DistrictNames[d] + "_" + layer + "_" + x + "_" + z,
                                cx - 1f, cx + 1f, cz - 1f, cz + 1f, y0, y0 + GridSpec.NetH, _wall);
                            continue;
                        }
                        float clear = GridSpec.DoorHeight;
                        float lintel = GridSpec.NetH - clear;
                        if (lintel > 0.02f)
                        {
                            n += Box(lintels, "Lintel_" + GridSpec.DistrictNames[d] + "_" + layer + "_" + x + "_" + z,
                                cx - 1f, cx + 1f, cz - 1f, cz + 1f, y0 + clear, y0 + GridSpec.NetH, _wall);
                        }
                    }
                }
            }
        }
        return n;
    }

    // ---------- 楼梯 ----------

    static int BuildStairs(Transform p)
    {
        int n = 0;
        n += BuildMainStair(p);

        // 双跑折返楼梯（现实楼梯间）：A 跑 → 休息平台 → B 跑，每跑 10 级。
        n += BuildDoubleRunNW(p);
        n += BuildDoubleRunSE(p);

        // 下行梯：与双跑并排，入口都在 F1 地面。
        // NW：x8(F1) → x14(B1)，z14..16；SE：x73(F1) → x67(B1)，z74..76。
        n += BuildEdgeDownStairX(p, "NWDown", 8f, 14f, 14f, 16f, 16f);
        n += BuildEdgeDownStairX(p, "SEDown", 73f, 67f, 74f, 76f, 76f);

        n += BuildStairSigns(p);
        return n;
    }

    // 梯口地面标识 + 门槛线（资源图 Assets/Resources/StairSign/StairSign.png）
    static int BuildStairSigns(Transform p)
    {
        int n = 0;
        Texture2D tex = Resources.Load<Texture2D>("StairSign/StairSign");
        Material mat = null;
        if (tex != null)
        {
            Shader sh = Shader.Find("Unlit/Texture");
            if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
            mat = new Material(sh);
            mat.mainTexture = tex;
        }
        n += StairSignQuad(p, "Sign_NW_F1", 6f, 6.25f, 0.012f, 0f, mat);
        n += StairSignQuad(p, "Sign_NW_F2", 4.9f, 15.60f, 4.212f, 0f, mat);
        n += StairSignQuad(p, "Sign_SE_F1", 76f, 77.40f, 0.012f, 0f, mat);
        n += StairSignQuad(p, "Sign_SE_F2", 76.1f, 68.40f, 4.212f, 180f, mat);
        n += StairSignQuad(p, "Sign_NW_B1", 15.7f, 15f, -4.188f, 90f, mat);
        n += StairSignQuad(p, "Sign_SE_B1", 66.3f, 75f, -4.188f, -90f, mat);
        n += Box(p, "Threshold_NW_F1", 4f, 8f, 6.78f, 6.92f, 0f, 0.012f, _nosing);
        n += Box(p, "Threshold_SE_F1", 73f, 77f, 77.28f, 77.42f, 0f, 0.012f, _nosing);
        return n;
    }

    static int StairSignQuad(Transform p, string name, float x, float z, float y, float yawDeg, Material mat)
    {
        // 自建平铺网格：UV 的 +U 对应局部右方向，+V 对应字头方向，与 yaw 一一对应，不依赖 Quad 默认朝向。
        float w = 1.6f, d = 0.8f;
        float rad = yawDeg * Mathf.Deg2Rad;
        float cx = Mathf.Cos(rad), sx = Mathf.Sin(rad);
        Vector3 u = new Vector3(cx, 0f, -sx) * (w * 0.5f);
        Vector3 v = new Vector3(sx, 0f, cx) * (d * 0.5f);
        Vector3 o = new Vector3(x, y, z);
        Mesh mesh = new Mesh();
        mesh.vertices = new Vector3[] { o - u - v, o + u - v, o + u + v, o - u + v };
        mesh.uv = new Vector2[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        mesh.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateNormals();
        GameObject q = new GameObject(name);
        q.transform.SetParent(p, false);
        MeshFilter mf = q.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = q.AddComponent<MeshRenderer>();
        if (mat != null) mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return 1;
    }

    static int BuildMainStair(Transform p)
    {
        int n = 0;
        n += Box(p, "Main_Landing", 38f, 44f, 39f, 43f, -0.3f, 0f, _concrete);
        n += Box(p, "Main_Bridge", 44f, 50f, 39f, 43f, -0.3f, 0f, _concrete);

        for (int i = 0; i < 20; i++)
        {
            float z0 = 43f + i * MainTread;
            n += Box(p, "Main_Up_" + i, 39f, 43f, z0, z0 + MainTread, 0f, (i + 1) * Riser, _concrete);
        }
        for (int i = 0; i < 20; i++)
        {
            float z1 = 39f - i * DownTread;
            n += Box(p, "Main_Down_" + i, 39f, 43f, z1 - DownTread, z1, -4.2f, -(i + 1) * Riser, _concrete);
        }

        n += SlopedRail(p, "Main_Rail_Up_W", 39f, 43f, 52f, 0f, 4.2f);
        n += SlopedRail(p, "Main_Rail_Up_E", 43f, 43f, 52f, 0f, 4.2f);
        n += SlopedRail(p, "Main_Rail_Down_W", 39f, 32f, 39f, -4.2f, 0f);
        n += SlopedRail(p, "Main_Rail_Down_E", 43f, 32f, 39f, -4.2f, 0f);

        n += Box(p, "Main_Rail_Landing_W", 37.96f, 38.04f, 39f, 43f, 1.0f, 1.1f, _trim);
        n += Box(p, "Main_Rail_Bridge_N", 44f, 50f, 42.96f, 43.04f, 1.0f, 1.1f, _trim);
        n += Box(p, "Main_Rail_Bridge_S", 44f, 50f, 38.96f, 39.04f, 1.0f, 1.1f, _trim);

        // F2 中庭四边护栏（北侧留出主梯口）
        n += Box(p, "Guard_F2_S", 38f, 44f, 31.96f, 32.04f, 4.2f, 5.3f, _trim);
        n += Box(p, "Guard_F2_W", 31.96f, 32.04f, 38f, 44f, 4.2f, 5.3f, _trim);
        n += Box(p, "Guard_F2_E", 49.96f, 50.04f, 38f, 44f, 4.2f, 5.3f, _trim);
        n += Box(p, "Guard_F2_N1", 38f, 39f, 49.96f, 50.04f, 4.2f, 5.3f, _trim);
        n += Box(p, "Guard_F2_N2", 43f, 44f, 49.96f, 50.04f, 4.2f, 5.3f, _trim);
        return n;
    }

    // ---------- 双跑折返楼梯 ----------
    // 每跑 10 级：rise 0.21、run 0.30；两跑 + 平台共升 4.2m（20 级）。
    // NW：A 跑 x4..5.9 从 z7 往南升到 z10（2.1m）；平台 x4..8 / z10..11.6（进深 1.6m）；B 跑 x6.1..8 从 z11.6 往南升到 z14.6（4.2m）。
    //     F1 入口在 z7 北侧，F2 出口在 z14.6 南侧；F2 楼板洞 x4..8 / z9.4..14.6。
    // SE：A 跑 x75.1..77 从 z77 往北升到 z74（2.1m）；平台 x73..77 / z72.4..74（进深 1.6m）；B 跑 x73..74.9 从 z72.4 往北升到 z69.4（4.2m）。
    //     F1 入口在 z77 南侧，F2 出口在 z69.4 北侧；F2 楼板洞 x73..77 / z69.4..74.8。
    static int BuildDoubleRunNW(Transform p)
    {
        int n = 0;
        const float x0 = 4f, x1 = 8f, xaL = 5.9f, xbR = 6.1f;
        const float zLow = 7f, zMid = 10f, zPlat = 11.6f, zHigh = 14.6f;
        const float rise = 0.21f, run = 0.30f;

        for (int i = 0; i < 10; i++)
        {
            float zA = zLow + i * run, zB = zA + run;
            float top = (i + 1) * rise;
            n += Box(p, "NW_A_Step_" + i, x0, xaL, zA, zB, 0f, top, _step);
            n += Box(p, "NW_A_Nose_" + i, x0, xaL, zB - 0.05f, zB, top, top + 0.004f, _nosing);
        }
        n += Box(p, "NW_Platform", x0, x1, zMid, zPlat, 0f, 2.1f, _step);
        n += Box(p, "NW_Platform_Nose", x0, x1, zMid - 0.05f, zMid, 2.1f, 2.1f + 0.004f, _nosing);

        for (int i = 0; i < 10; i++)
        {
            float zA = zPlat + i * run, zB = zA + run;
            float top = 2.1f + (i + 1) * rise;
            n += Box(p, "NW_B_Step_" + i, xbR, x1, zA, zB, 1.9f, top, _step);
            n += Box(p, "NW_B_Nose_" + i, xbR, x1, zB - 0.05f, zB, top, top + 0.004f, _nosing);
        }

        n += SlopedRail(p, "NW_A_Rail_E", xaL, zLow, zMid, 0f, 2.1f);
        n += SlopedRail(p, "NW_B_Rail_W", xbR, zPlat, zHigh, 2.1f, 4.2f);
        n += Box(p, "NW_Plat_Rail_W", x0 - 0.04f, x0 + 0.04f, zMid, zPlat, 2.1f, 3.2f, _trim);
        n += Box(p, "NW_Plat_Rail_E", x1 - 0.04f, x1 + 0.04f, zMid, zPlat, 2.1f, 3.2f, _trim);
        return n;
    }

    static int BuildDoubleRunSE(Transform p)
    {
        int n = 0;
        const float x0 = 73f, x1 = 77f, xaR = 75.1f, xbL = 74.9f;
        const float zLow = 77f, zMid = 74f, zPlat = 72.4f, zHigh = 69.4f;
        const float rise = 0.21f, run = 0.30f;

        // A 跑（东侧），从 z77 往北升到 z74。
        for (int i = 0; i < 10; i++)
        {
            float zA = zLow - i * run, zB = zA - run;
            float top = (i + 1) * rise;
            n += Box(p, "SE_A_Step_" + i, xaR, x1, zB, zA, 0f, top, _step);
            n += Box(p, "SE_A_Nose_" + i, xaR, x1, zB, zB + 0.05f, top, top + 0.004f, _nosing);
        }
        n += Box(p, "SE_Platform", x0, x1, zPlat, zMid, 0f, 2.1f, _step);
        n += Box(p, "SE_Platform_Nose", x0, x1, zPlat, zPlat + 0.05f, 2.1f, 2.1f + 0.004f, _nosing);

        // B 跑（西侧），从 z73（平台北缘）往北升到 z70。
        for (int i = 0; i < 10; i++)
        {
            float zA = zPlat - i * run, zB = zA - run;
            float top = 2.1f + (i + 1) * rise;
            n += Box(p, "SE_B_Step_" + i, x0, xbL, zB, zA, 1.9f, top, _step);
            n += Box(p, "SE_B_Nose_" + i, x0, xbL, zB, zB + 0.05f, top, top + 0.004f, _nosing);
        }

        n += SlopedRail(p, "SE_A_Rail_W", xaR, zLow, zMid, 0f, 2.1f);
        n += SlopedRail(p, "SE_B_Rail_E", xbL, zPlat, zHigh, 2.1f, 4.2f);
        n += Box(p, "SE_Plat_Rail_W", x0 - 0.04f, x0 + 0.04f, zPlat, zMid, 2.1f, 3.2f, _trim);
        n += Box(p, "SE_Plat_Rail_E", x1 - 0.04f, x1 + 0.04f, zPlat, zMid, 2.1f, 3.2f, _trim);
        return n;
    }

    static int BuildEdgeStair(Transform p, string name, float x0, float x1, float zBottom, float zTop, float railX, bool railGapAtTop)
    {
        int n = 0;
        float dir = Mathf.Sign(zTop - zBottom);
        for (int i = 0; i < 20; i++)
        {
            float zA = zBottom + dir * i * EdgeTread;
            float zB = zA + dir * EdgeTread;
            n += Box(p, name + "_Step_" + i, x0, x1,
                Mathf.Min(zA, zB), Mathf.Max(zA, zB), 0f, (i + 1) * Riser, _concrete);
        }

        // 内侧栏杆在出口/入口留 2m 缺口：NW 留顶部（zTop 端），SE 留底部（zBottom 端）。
        // 不留口的话，玩家爬到顶会被栏杆和环墙夹住，或者从房间进不了梯口。
        float railStart = zBottom;
        float railEnd = zTop;
        if (railGapAtTop) railEnd = zTop - dir * 2f;
        else railStart = zBottom + dir * 2f;
        float t0 = (railStart - zBottom) / (zTop - zBottom);
        float t1 = (railEnd - zBottom) / (zTop - zBottom);
        float y0 = Mathf.Lerp(0f, GridSpec.FloorH, t0);
        float y1 = Mathf.Lerp(0f, GridSpec.FloorH, t1);
        n += SlopedRail(p, name + "_Rail", railX, railStart, railEnd, y0, y1);
        return n;
    }

    /// <summary>边梯下行（沿 z 降）：zStart 端与 F1 地面平，zEnd 端接 B1。20 级，实心踏步堆在 B1 地面上。</summary>
    static int BuildEdgeDownStairZ(Transform p, string name, float x0, float x1, float zStart, float zEnd, float railX)
    {
        int n = 0;
        float dir = Mathf.Sign(zEnd - zStart);
        for (int i = 0; i < 20; i++)
        {
            float zA = zStart + dir * i * EdgeTread;
            float zB = zA + dir * EdgeTread;
            n += Box(p, name + "_Step_" + i, x0, x1,
                Mathf.Min(zA, zB), Mathf.Max(zA, zB), -GridSpec.FloorH, -(i + 1) * Riser, _concrete);
        }
        n += SlopedRail(p, name + "_Rail", railX, zStart, zEnd, 0f, -GridSpec.FloorH);
        return n;
    }

    /// <summary>边梯下行（沿 x 降）：xStart 端与 F1 地面平，xEnd 端接 B1。20 级。</summary>
    static int BuildEdgeDownStairX(Transform p, string name, float xStart, float xEnd, float z0, float z1, float railZ)
    {
        int n = 0;
        float dir = Mathf.Sign(xEnd - xStart);
        for (int i = 0; i < 20; i++)
        {
            float xA = xStart + dir * i * EdgeTread;
            float xB = xA + dir * EdgeTread;
            n += Box(p, name + "_Step_" + i,
                Mathf.Min(xA, xB), Mathf.Max(xA, xB), z0, z1, -GridSpec.FloorH, -(i + 1) * Riser, _concrete);
        }
        n += SlopedRailX(p, name + "_Rail", railZ, xStart, xEnd, 0f, -GridSpec.FloorH);
        return n;
    }

    /// <summary>沿 x 方向倾斜的栏杆（SlopedRail 的横向版，z 固定）。</summary>
    static int SlopedRailX(Transform p, string name, float z, float x0, float x1, float y0, float y1)
    {
        int n = 0;
        float dx = x1 - x0;
        float dy = y1 - y0;
        float len = Mathf.Sqrt(dx * dx + dy * dy);
        float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;

        GameObject rail = MakeBox(p, name, 0f, len, z - 0.04f, z + 0.04f, 0f, 0.08f, _trim);
        rail.transform.localPosition = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f + 1.05f, z);
        rail.transform.localScale = new Vector3(len, 0.08f, 0.08f);
        rail.transform.localRotation = Quaternion.Euler(0f, 0f, ang);
        n++;

        for (int i = 0; i <= 4; i++)
        {
            float t = i / 4f;
            float x = Mathf.Lerp(x0, x1, t);
            float y = Mathf.Lerp(y0, y1, t);
            n += Box(p, name + "_P" + i, x - 0.04f, x + 0.04f, z - 0.04f, z + 0.04f, y, y + 1.1f, _trim);
        }
        return n;
    }

    static int SlopedRail(Transform p, string name, float x, float z0, float z1, float y0, float y1)
    {
        int n = 0;
        float dz = z1 - z0;
        float dy = y1 - y0;
        float len = Mathf.Sqrt(dz * dz + dy * dy);
        float ang = -Mathf.Atan2(dy, dz) * Mathf.Rad2Deg;

        GameObject rail = MakeBox(p, name, x - 0.04f, x + 0.04f, 0f, len, 0f, 0.08f, _trim);
        rail.transform.localPosition = new Vector3(x, (y0 + y1) * 0.5f + 1.05f, (z0 + z1) * 0.5f);
        rail.transform.localScale = new Vector3(0.08f, 0.08f, len);
        rail.transform.localRotation = Quaternion.Euler(ang, 0f, 0f);
        n++;

        for (int i = 0; i <= 4; i++)
        {
            float t = i / 4f;
            float z = Mathf.Lerp(z0, z1, t);
            float y = Mathf.Lerp(y0, y1, t);
            n += Box(p, name + "_P" + i, x - 0.04f, x + 0.04f, z - 0.04f, z + 0.04f, y, y + 1.1f, _trim);
        }
        return n;
    }

    // ---------- 门 ----------

    /// <summary>门框（门柱、门头）先建，参与静态合批；门扇由 BuildDoors 单独挂 MazeDoor。</summary>
    static int BuildDoorFrames(Transform p)
    {
        int n = 0;
        for (int i = 0; i < GridSpec.DoorGaps.Length; i++)
        {
            GridSpec.DoorGap g = GridSpec.DoorGaps[i];
            RectInt r = GridSpec.Districts[g.District];
            bool alongX = (g.Z == r.yMin || g.Z == r.yMax - 1);
            float cx = (g.X + 0.5f) * GridSpec.Cell;
            float cz = (g.Z + 0.5f) * GridSpec.Cell;

            for (int layer = 0; layer < GridSpec.LayerCount; layer++)
            {
                float fy = GridSpec.FloorY(layer);
                string tag = "Door_" + GridSpec.DistrictNames[g.District] + "_" + g.X + "_" + g.Z + "_L" + layer;

                if (alongX)
                {
                    n += Box(p, tag + "_J1", cx - 1f, cx - 0.9f, cz - 1f, cz + 1f, fy, fy + 2.4f, _trim);
                    n += Box(p, tag + "_J2", cx + 0.9f, cx + 1f, cz - 1f, cz + 1f, fy, fy + 2.4f, _trim);
                    n += Box(p, tag + "_Head", cx - 0.95f, cx + 0.95f, cz - 1f, cz + 1f, fy + 2.35f, fy + 2.45f, _trim);
                }
                else
                {
                    n += Box(p, tag + "_J1", cx - 1f, cx + 1f, cz - 1f, cz - 0.9f, fy, fy + 2.4f, _trim);
                    n += Box(p, tag + "_J2", cx - 1f, cx + 1f, cz + 0.9f, cz + 1f, fy, fy + 2.4f, _trim);
                    n += Box(p, tag + "_Head", cx - 1f, cx + 1f, cz - 0.95f, cz + 0.95f, fy + 2.35f, fy + 2.45f, _trim);
                }
            }
        }
        return n;
    }

    static int BuildDoors(Transform p)
    {
        int n = 0;
        for (int i = 0; i < GridSpec.DoorGaps.Length; i++)
        {
            GridSpec.DoorGap g = GridSpec.DoorGaps[i];
            RectInt r = GridSpec.Districts[g.District];
            bool alongX = (g.Z == r.yMin || g.Z == r.yMax - 1);
            float cx = (g.X + 0.5f) * GridSpec.Cell;
            float cz = (g.Z + 0.5f) * GridSpec.Cell;
            float roomX = (r.x + r.width * 0.5f) * GridSpec.Cell;
            float roomZ = (r.y + r.height * 0.5f) * GridSpec.Cell;

            int corridorX = g.X;
            int corridorY = g.Z;
            if (alongX) corridorY += (g.Z == r.yMin) ? -1 : 1;
            else corridorX += (g.X == r.xMin) ? -1 : 1;

            int roomCellX = Mathf.RoundToInt(roomX / GridSpec.Cell - 0.5f);
            int roomCellY = Mathf.RoundToInt(roomZ / GridSpec.Cell - 0.5f);

            // corridorDir 指向走廊（房间的反方向），门板才会往房间一侧开。
            Vector3 dir = alongX
                ? (roomZ > cz ? Vector3.back : Vector3.forward)
                : (roomX > cx ? Vector3.left : Vector3.right);

            for (int layer = 0; layer < GridSpec.LayerCount; layer++)
            {
                float fy = GridSpec.FloorY(layer);
                string tag = "Door_" + GridSpec.DistrictNames[g.District] + "_" + g.X + "_" + g.Z + "_L" + layer;

                GameObject go = new GameObject(tag);
                go.transform.SetParent(p, false);
                go.transform.localPosition = new Vector3(cx, fy, cz);

                MazeDoor door = go.AddComponent<MazeDoor>();
                door.cellX = g.X;
                door.cellY = g.Z;
                door.corridorX = corridorX;
                door.corridorY = corridorY;
                door.roomX = roomCellX;
                door.roomY = roomCellY;
                door.corridorDir = dir;
                door.doorWidth = 1.88f;
                door.doorHeight = 2.35f;
                door.startOpen = false;
                door.BuildDoorGeometry(_door, _trim, null, false);
                EditorUtility.SetDirty(door);
                n++;
            }
        }
        return n;
    }

    /// <summary>房间之间的隔断门：8 个区域 × 3 层，开局全开，玩家可以关上做临时安全屋。</summary>
    static int BuildPartitionDoors(Transform p)
    {
        int n = 0;
        for (int d = 0; d < GridSpec.Districts.Length; d++)
        {
            if (d == GridSpec.DistrictAtrium) continue;
            RectInt r = GridSpec.Districts[d];
            float x0 = (r.xMin + 1) * GridSpec.Cell;
            float x1 = (r.xMax - 1) * GridSpec.Cell;
            float z0 = (r.yMin + 1) * GridSpec.Cell;
            float z1 = (r.yMax - 1) * GridSpec.Cell;
            float zc = z0 + (z1 - z0) * 0.6f;
            // NW 边梯下行井在 x6..8 / z10..16，隔断门跟着墙一起让到 z18，别把梯道横着切断
            if (d == GridSpec.DistrictNW) zc = 18f;
            float gx = x0 + (x1 - x0) * 0.3f;
            int roomCellX = Mathf.RoundToInt(((r.x + r.width * 0.5f) * GridSpec.Cell) / GridSpec.Cell - 0.5f);
            int roomCellY = Mathf.RoundToInt(((r.y + r.height * 0.5f) * GridSpec.Cell) / GridSpec.Cell - 0.5f);

            for (int layer = 0; layer < GridSpec.LayerCount; layer++)
            {
                float fy = GridSpec.FloorY(layer);
                string tag = "PartDoor_" + GridSpec.DistrictNames[d] + "_L" + layer;

                GameObject go = new GameObject(tag);
                go.transform.SetParent(p, false);
                go.transform.localPosition = new Vector3(gx, fy, zc);

                MazeDoor door = go.AddComponent<MazeDoor>();
                door.cellX = Mathf.RoundToInt(gx / GridSpec.Cell - 0.5f);
                door.cellY = Mathf.RoundToInt(zc / GridSpec.Cell - 0.5f);
                door.corridorX = 0;
                door.corridorY = 0;
                door.roomX = roomCellX;
                door.roomY = roomCellY;
                door.corridorDir = Vector3.forward;
                door.doorWidth = 1.88f;
                door.doorHeight = 2.35f;
                door.startOpen = true;
                door.BuildDoorGeometry(_door, _trim, null, false);
                EditorUtility.SetDirty(door);
                n++;
            }
        }
        return n;
    }

    // ---------- 房间内隔断 ----------

    static int BuildPartitions(Transform p)
    {
        int n = 0;
        for (int d = 0; d < GridSpec.Districts.Length; d++)
        {
            if (d == GridSpec.DistrictAtrium) continue;
            RectInt r = GridSpec.Districts[d];
            float x0 = (r.xMin + 1) * GridSpec.Cell;
            float x1 = (r.xMax - 1) * GridSpec.Cell;
            float z0 = (r.yMin + 1) * GridSpec.Cell;
            float z1 = (r.yMax - 1) * GridSpec.Cell;
            // NW 边梯下行井在 x6..8 / z10..16，横向隔断从 z14.8 让到 z18，别把梯道横着切断
            float zc = z0 + (z1 - z0) * 0.6f;
            if (d == GridSpec.DistrictNW) zc = 18f;
            float gx = x0 + (x1 - x0) * 0.3f;

            for (int layer = 0; layer < GridSpec.LayerCount; layer++)
            {
                float fy = GridSpec.FloorY(layer);
                string tag = "Part_" + GridSpec.DistrictNames[d] + "_L" + layer;
                n += Box(p, tag + "_A", x0, gx - 1f, zc - 0.1f, zc + 0.1f, fy, fy + GridSpec.NetH, _wall);
                // SE 双跑楼梯占到 x73..77，隔断三个楼层都收到 x73
                float bx1 = (d == GridSpec.DistrictSE) ? 73f : x1;
                if (bx1 > gx + 1.01f)
                    n += Box(p, tag + "_B", gx + 1f, bx1, zc - 0.1f, zc + 0.1f, fy, fy + GridSpec.NetH, _wall);
                n += Box(p, tag + "_Lintel", gx - 1f, gx + 1f, zc - 0.1f, zc + 0.1f, fy + 2.4f, fy + GridSpec.NetH, _wall);
            }
        }
        return n;
    }

    // ---------- 清理 ----------

    static int CleanOld(Scene scene)
    {
        int n = 0;
        GameObject mazeRoot = GameObject.Find("MazeRoot");
        if (mazeRoot != null)
        {
            n += KillChild(mazeRoot.transform, "Walls");
            n += KillChild(mazeRoot.transform, "UpperFloor");
            n += KillChild(mazeRoot.transform, "Doors");
            n += KillChild(mazeRoot.transform, "HospitalProps");
            n += KillChild(mazeRoot.transform, "InteriorLights");
            n += KillChild(mazeRoot.transform, ShellName);
            n += KillChild(mazeRoot.transform, "Floor");
            n += KillChild(mazeRoot.transform, "Ceiling");
            n += KillChild(mazeRoot.transform, "MazeGoal");
        }

        string[] prefixes = { "HallLamp_", "HallLight_", "RoomLamp_", "RoomLight_", "ExitSign_" };
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject root = roots[i];
            if (root == null) continue;
            if (root.name == "Floor" || root.name == "Ceiling" || root.name == "MazeGoal")
            {
                UnityEngine.Object.DestroyImmediate(root);
                n++;
                continue;
            }
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int j = 0; j < all.Length; j++)
            {
                Transform t = all[j];
                if (t == null || t == root.transform) continue;
                for (int k = 0; k < prefixes.Length; k++)
                {
                    if (t.name.StartsWith(prefixes[k]))
                    {
                        UnityEngine.Object.DestroyImmediate(t.gameObject);
                        n++;
                        break;
                    }
                }
            }
        }
        return n;
    }

    static int KillChild(Transform parent, string childName)
    {
        int n = 0;
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform c = parent.GetChild(i);
            if (c.name == childName)
            {
                UnityEngine.Object.DestroyImmediate(c.gameObject);
                n++;
            }
        }
        return n;
    }

    static GameObject NewChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go;
    }

    static int Box(Transform p, string name, float x0, float x1, float z0, float z1, float y0, float y1, Material mat)
    {
        MakeBox(p, name, x0, x1, z0, z1, y0, y1, mat);
        return 1;
    }

    static GameObject MakeBox(Transform p, string name, float x0, float x1, float z0, float z1, float y0, float y1, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(p, false);
        go.transform.localPosition = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
        go.transform.localScale = new Vector3(x1 - x0, y1 - y0, z1 - z0);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }
}
