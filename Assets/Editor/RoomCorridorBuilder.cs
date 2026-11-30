using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

// 一层：回字形走廊 + 8 个房间 + 16 扇联动门；
// 二层：8 间房 + 4m 回廊 + 8 扇门 + 中央平台/三桥/双梯，整层封顶。
// 层高 H1=H2=4.2（两层净高都是 3.9）；南梯移到 x=45 的两房夹缝，完全避开南桥，北梯 x=29，两梯都 16 级。
public class RoomCorridorBuilder
{
    const int N = 33;
    const float CELL = 2f;
    const float H1 = 4.2f;
    const float SLAB = 0.3f;
    const float H2 = 4.2f;
    const float RAIL = 1.1f;

    const string MatDir = "Assets/Materials";
    static Material s_glowMat;

    class DoorSpec
    {
        public string name;
        public int cellX, cellY;
        public int corridorX, corridorY;
        public int roomX, roomY;
        public Vector3 dir; // 门洞格 -> 走廊
    }

    class UpperDoorSpec
    {
        public string name;
        public float x, z;
        public Vector3 dir; // 门洞 -> 回廊
        public int cellX, cellY;
        public int corridorX, corridorY;
        public int roomX, roomY;
    }

    [MenuItem("Tools/House/3 旧·生成 33×33 房间走廊 + 门")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[RoomCorridor] 请先退出 Play 模式再生成地图");
            return;
        }
        if (!EditorUtility.DisplayDialog("旧 33×33 地图", "这会清掉当前 41 米三层骨架并重建 33×33 旧地图，确定要重建吗？", "重建", "取消")) return;

        GameObject mazeRoot = GameObject.Find("MazeRoot");
        if (mazeRoot == null) { Debug.LogError("[RoomCorridor] 找不到 MazeRoot"); return; }

        Transform wallsT = mazeRoot.transform.Find("Walls");
        if (wallsT == null) { Debug.LogError("[RoomCorridor] 找不到 MazeRoot/Walls"); return; }

        Material wallMat = HospitalMaterials.Wall();
        Material floorMat = HospitalMaterials.Floor();
        Material ceilMat = HospitalMaterials.Ceil();
        Material trimMat = HospitalMaterials.Trim();
        Material glowMat = HospitalMaterials.LampGlow();
        Material exitMat = HospitalMaterials.ExitGlow();
        s_glowMat = glowMat;

        // 清掉旧墙、旧夹层、旧门
        for (int i = wallsT.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(wallsT.GetChild(i).gameObject);

        Transform oldUpper = mazeRoot.transform.Find("UpperFloor");
        if (oldUpper != null) Object.DestroyImmediate(oldUpper.gameObject);

        Transform oldDoors = mazeRoot.transform.Find("Doors");
        if (oldDoors != null) Object.DestroyImmediate(oldDoors.gameObject);

        bool[,] solid = BuildPlan();

        int wallCount = 0;
        for (int x = 0; x < N; x++)
        {
            for (int y = 0; y < N; y++)
            {
                if (!solid[x, y]) continue;
                bool border = (x == 0 || y == 0 || x == N - 1 || y == N - 1);
                float h = border ? (H1 + H2) : (IsKeepWall(x, y) ? 2.55f : H1);

                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "W_" + x + "_" + y;
                go.transform.SetParent(wallsT, false);
                go.transform.localPosition = new Vector3(x * CELL + CELL * 0.5f, h * 0.5f, y * CELL + CELL * 0.5f);
                go.transform.localScale = new Vector3(CELL, h, CELL);
                if (wallMat != null) go.GetComponent<MeshRenderer>().sharedMaterial = wallMat;
                wallCount++;
            }
        }
        Debug.Log("[RoomCorridor] 一层墙 " + wallCount + " 块");

        GameObject upper = new GameObject("UpperFloor");
        upper.transform.SetParent(mazeRoot.transform, false);
        BuildUpper(upper.transform, wallMat, floorMat, ceilMat, trimMat);

        BuildDoors(mazeRoot.transform, wallMat);
        BuildHospitalAtmosphere(mazeRoot.transform, glowMat, exitMat, floorMat, ceilMat);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log("[RoomCorridor] 生成完成：一层 8 房 + 16 门；二层 8 房 + 8 门 + 双梯 + 天花板");
    }

    static bool[,] BuildPlan()
    {
        bool[,] s = new bool[N, N];

        // 8 个房间块：2m 厚墙环，内部 7×7 格（14×14m）
        Block(s, 1, 1, 9, 9);       // NW
        Block(s, 23, 1, 31, 9);     // NE
        Block(s, 1, 23, 9, 31);     // SW
        Block(s, 23, 23, 31, 31);   // SE
        Block(s, 11, 1, 21, 9);     // N
        Block(s, 11, 23, 21, 31);   // S
        Block(s, 1, 11, 9, 21);     // W
        Block(s, 23, 11, 31, 21);   // E

        // 8 个门洞（2m 宽）
        Open(s, 9, 5);      // NW：东墙 -> 走廊 x=10
        Open(s, 23, 5);     // NE：西墙 -> 走廊 x=22
        Open(s, 9, 27);     // SW
        Open(s, 23, 27);    // SE
        Open(s, 12, 9);     // N：南墙 -> 走廊 y=10
        Open(s, 16, 23);    // S：北墙 -> 走廊 y=22
        Open(s, 9, 16);     // W：东墙 -> 走廊 x=10
        Open(s, 23, 16);    // E：西墙 -> 走廊 x=22

        // 8 扇房间联动门：相邻房间隔走廊对开，形成 4 组直通
        Open(s, 9, 8);      // NW 东墙 <-> N 西墙
        Open(s, 11, 8);
        Open(s, 26, 9);     // NE 南墙 <-> E 北墙
        Open(s, 26, 11);
        Open(s, 23, 26);    // SE 西墙 <-> S 东墙
        Open(s, 21, 26);
        Open(s, 6, 23);     // SW 北墙 <-> W 南墙
        Open(s, 6, 21);

        // 北梯：穿过 S 房中段北墙，留 2m（世界 x=28..30）
        Open(s, 14, 23);
        // 南梯不再穿墙：x=45 正好落在两间北房之间的 2m 夹缝（格 22），
        // 因此旧 x=30..34 的 4m 缺口和两侧 StairFill 墙都不再需要。

        // 中央保留室：一格厚墙环，四边中点留 2m 开口；墙高 2.55m，藏在二层平台下面。
        for (int x = 14; x <= 18; x++)
            for (int y = 14; y <= 18; y++)
                if (IsKeepWall(x, y)) s[x, y] = true;

        // 四段风车短墙，把回字走廊切成蛇形。
        for (int x = 10; x <= 13; x++) s[x, 12] = true;
        for (int y = 10; y <= 13; y++) s[20, y] = true;
        for (int x = 18; x <= 21; x++) s[x, 20] = true;
        for (int y = 18; y <= 21; y++) s[12, y] = true;

        // 外墙
        for (int i = 0; i < N; i++)
        {
            s[i, 0] = true; s[i, N - 1] = true;
            s[0, i] = true; s[N - 1, i] = true;
        }
        return s;
    }

    static void Block(bool[,] s, int x0, int y0, int x1, int y1)
    {
        for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
                s[x, y] = true;
        for (int x = x0 + 1; x < x1; x++)
            for (int y = y0 + 1; y < y1; y++)
                s[x, y] = false;
    }

    static void Open(bool[,] s, int x, int y)
    {
        s[x, y] = false;
    }

    // 中央保留室的外环：格 14..18 的一格厚墙，四边中点各留一个 2m 开口。
    static bool IsKeepWall(int x, int y)
    {
        bool onRing = (x >= 14 && x <= 18 && (y == 14 || y == 18))
                   || (y >= 14 && y <= 18 && (x == 14 || x == 18));
        if (!onRing) return false;
        if ((x == 16 && (y == 14 || y == 18)) || (y == 16 && (x == 14 || x == 18))) return false;
        return true;
    }

    static void BuildUpper(Transform parent, Material mat, Material floorMat, Material ceilMat, Material trimMat)
    {
        // 楼板
        MakeBox(parent, floorMat, "Slab_S", new Vector3(33f, H1 - SLAB * 0.5f, 9f), new Vector3(66f, SLAB, 18f));
        MakeBox(parent, floorMat, "Slab_N", new Vector3(33f, H1 - SLAB * 0.5f, 57f), new Vector3(66f, SLAB, 18f));
        MakeBox(parent, floorMat, "Slab_W", new Vector3(9f, H1 - SLAB * 0.5f, 33f), new Vector3(18f, SLAB, 30f));
        MakeBox(parent, floorMat, "Slab_E", new Vector3(57f, H1 - SLAB * 0.5f, 33f), new Vector3(18f, SLAB, 30f));

        // 中央平台（8×8）与三根桥
        MakeBox(parent, floorMat, "Platform", new Vector3(33f, H1 - SLAB * 0.5f, 33f), new Vector3(8f, SLAB, 8f));
        MakeBox(parent, floorMat, "Bridge_N", new Vector3(33f, H1 - SLAB * 0.5f, 42.5f), new Vector3(3f, SLAB, 11f));
        MakeBox(parent, floorMat, "Bridge_E", new Vector3(42.5f, H1 - SLAB * 0.5f, 33f), new Vector3(11f, SLAB, 3f));
        MakeBox(parent, floorMat, "Bridge_W", new Vector3(23.5f, H1 - SLAB * 0.5f, 33f), new Vector3(11f, SLAB, 3f));
        MakeBox(parent, floorMat, "Bridge_S", new Vector3(33f, H1 - SLAB * 0.5f, 23.5f), new Vector3(3f, SLAB, 11f));

        // 整层封顶：顶板厚 SLAB，底面在 8.1，二层净高 3.9（与一层一致）
        MakeBox(parent, ceilMat, "Ceiling", new Vector3(33f, H1 + H2 - SLAB * 0.5f, 33f), new Vector3(66f, SLAB, 66f));

        // 平台支柱：从地面直接顶到楼板底面
        float pillarH = H1 - SLAB;
        MakeBox(parent, trimMat, "Pillar_0", new Vector3(29.5f, pillarH * 0.5f, 29.5f), new Vector3(0.3f, pillarH, 0.3f));
        MakeBox(parent, trimMat, "Pillar_1", new Vector3(36.5f, pillarH * 0.5f, 29.5f), new Vector3(0.3f, pillarH, 0.3f));
        MakeBox(parent, trimMat, "Pillar_2", new Vector3(29.5f, pillarH * 0.5f, 36.5f), new Vector3(0.3f, pillarH, 0.3f));
        MakeBox(parent, trimMat, "Pillar_3", new Vector3(36.5f, pillarH * 0.5f, 36.5f), new Vector3(0.3f, pillarH, 0.3f));

        // 洞口护栏：南梯 x44..46、北梯 x28..30、三桥 x31.5..34.5 留口
        MakeBox(parent, trimMat, "Rail_S_W", new Vector3(24.75f, H1 + RAIL * 0.5f, 17.925f), new Vector3(13.5f, RAIL, 0.15f));
        MakeBox(parent, trimMat, "Rail_S_M", new Vector3(39.25f, H1 + RAIL * 0.5f, 17.925f), new Vector3(9.5f, RAIL, 0.15f));
        MakeBox(parent, trimMat, "Rail_S_E", new Vector3(47f, H1 + RAIL * 0.5f, 17.925f), new Vector3(2f, RAIL, 0.15f));

        MakeBox(parent, trimMat, "Rail_N_W", new Vector3(23f, H1 + RAIL * 0.5f, 48.075f), new Vector3(10f, RAIL, 0.15f));
        MakeBox(parent, trimMat, "Rail_N_M", new Vector3(30.75f, H1 + RAIL * 0.5f, 48.075f), new Vector3(1.5f, RAIL, 0.15f));
        MakeBox(parent, trimMat, "Rail_N_E", new Vector3(41.25f, H1 + RAIL * 0.5f, 48.075f), new Vector3(13.5f, RAIL, 0.15f));

        MakeBox(parent, trimMat, "Rail_W_S", new Vector3(17.925f, H1 + RAIL * 0.5f, 24.75f), new Vector3(0.15f, RAIL, 13.5f));
        MakeBox(parent, trimMat, "Rail_W_N", new Vector3(17.925f, H1 + RAIL * 0.5f, 41.25f), new Vector3(0.15f, RAIL, 13.5f));
        MakeBox(parent, trimMat, "Rail_E_S", new Vector3(48.075f, H1 + RAIL * 0.5f, 24.75f), new Vector3(0.15f, RAIL, 13.5f));
        MakeBox(parent, trimMat, "Rail_E_N", new Vector3(48.075f, H1 + RAIL * 0.5f, 41.25f), new Vector3(0.15f, RAIL, 13.5f));

        // 平台护栏（桥口留空）
        MakeBox(parent, trimMat, "PRail_N_W", new Vector3(30.25f, H1 + RAIL * 0.5f, 37f), new Vector3(2.5f, RAIL, 0.12f));
        MakeBox(parent, trimMat, "PRail_N_E", new Vector3(35.75f, H1 + RAIL * 0.5f, 37f), new Vector3(2.5f, RAIL, 0.12f));
        MakeBox(parent, trimMat, "PRail_S_W", new Vector3(30.25f, H1 + RAIL * 0.5f, 29f), new Vector3(2.5f, RAIL, 0.12f));
        MakeBox(parent, trimMat, "PRail_S_E", new Vector3(35.75f, H1 + RAIL * 0.5f, 29f), new Vector3(2.5f, RAIL, 0.12f));
        MakeBox(parent, trimMat, "PRail_E_S", new Vector3(37f, H1 + RAIL * 0.5f, 30.25f), new Vector3(0.12f, RAIL, 2.5f));
        MakeBox(parent, trimMat, "PRail_E_N", new Vector3(37f, H1 + RAIL * 0.5f, 35.75f), new Vector3(0.12f, RAIL, 2.5f));
        MakeBox(parent, trimMat, "PRail_W_S", new Vector3(29f, H1 + RAIL * 0.5f, 30.25f), new Vector3(0.12f, RAIL, 2.5f));
        MakeBox(parent, trimMat, "PRail_W_N", new Vector3(29f, H1 + RAIL * 0.5f, 35.75f), new Vector3(0.12f, RAIL, 2.5f));

        // 桥侧护栏
        MakeBox(parent, trimMat, "BRail_N_W", new Vector3(31.5f, H1 + RAIL * 0.5f, 42.5f), new Vector3(0.12f, RAIL, 11f));
        MakeBox(parent, trimMat, "BRail_N_E", new Vector3(34.5f, H1 + RAIL * 0.5f, 42.5f), new Vector3(0.12f, RAIL, 11f));
        MakeBox(parent, trimMat, "BRail_E_S", new Vector3(42.5f, H1 + RAIL * 0.5f, 31.5f), new Vector3(11f, RAIL, 0.12f));
        MakeBox(parent, trimMat, "BRail_E_N", new Vector3(42.5f, H1 + RAIL * 0.5f, 34.5f), new Vector3(11f, RAIL, 0.12f));
        MakeBox(parent, trimMat, "BRail_W_S", new Vector3(23.5f, H1 + RAIL * 0.5f, 31.5f), new Vector3(11f, RAIL, 0.12f));
        MakeBox(parent, trimMat, "BRail_W_N", new Vector3(23.5f, H1 + RAIL * 0.5f, 34.5f), new Vector3(11f, RAIL, 0.12f));
        MakeBox(parent, trimMat, "BRail_S_W", new Vector3(31.5f, H1 + RAIL * 0.5f, 23.5f), new Vector3(0.12f, RAIL, 11f));
        MakeBox(parent, trimMat, "BRail_S_E", new Vector3(34.5f, H1 + RAIL * 0.5f, 23.5f), new Vector3(0.12f, RAIL, 11f));

        BuildUpperRooms(parent, mat);

        // 南梯：x=45，两间北房之间的 2m 夹缝，梯顶正好接南回廊 z=18
        BuildStairs(parent, floorMat, trimMat, "Stairs_S", 45f, 23.6f, -1f);
        // 北梯：x=29，穿 S 房北墙，梯顶接北楼板 z=48
        BuildStairs(parent, floorMat, trimMat, "Stairs_N", 29f, 42.4f, 1f);

        // 二层补光：8 间房各一盏 + 平台一盏
        AddPointLight(parent, "Light_Upper_S1", new Vector3(17f, H1 + 3.0f, 8f));
        AddPointLight(parent, "Light_Upper_S2", new Vector3(48f, H1 + 3.0f, 8f));
        AddPointLight(parent, "Light_Upper_N1", new Vector3(17f, H1 + 3.0f, 58f));
        AddPointLight(parent, "Light_Upper_N2", new Vector3(48f, H1 + 3.0f, 58f));
        AddPointLight(parent, "Light_Upper_W1", new Vector3(8f, H1 + 3.0f, 24f));
        AddPointLight(parent, "Light_Upper_W2", new Vector3(8f, H1 + 3.0f, 43f));
        AddPointLight(parent, "Light_Upper_E1", new Vector3(58f, H1 + 3.0f, 24f));
        AddPointLight(parent, "Light_Upper_E2", new Vector3(58f, H1 + 3.0f, 43f));
        AddPointLight(parent, "Light_Upper_Center", new Vector3(33f, H1 + 3.2f, 33f));
    }

    // 二层 8 间房 + 4m 回廊：墙厚 0.3，墙高 H2=4.2，门洞 2m（中心落在奇数坐标，保证 BFS 格心能过）
    static void BuildUpperRooms(Transform parent, Material mat)
    {
        float wallH = H2;
        float y = H1 + wallH * 0.5f;
        const float t = 0.3f;

        // 南墙 z=14：门洞 x6..8 / 50..52
        MakeBox(parent, mat, "UWall_S_W", new Vector3(10f, y, 14f), new Vector3(16f, wallH, t));
        MakeBox(parent, mat, "UWall_S_M", new Vector3(35f, y, 14f), new Vector3(30f, wallH, t));
        MakeBox(parent, mat, "UWall_S_E", new Vector3(58f, y, 14f), new Vector3(12f, wallH, t));
        // 北墙 z=52
        MakeBox(parent, mat, "UWall_N_W", new Vector3(10f, y, 52f), new Vector3(16f, wallH, t));
        MakeBox(parent, mat, "UWall_N_M", new Vector3(35f, y, 52f), new Vector3(30f, wallH, t));
        MakeBox(parent, mat, "UWall_N_E", new Vector3(58f, y, 52f), new Vector3(12f, wallH, t));

        // 西墙 x=14：门洞 z24..26 / 42..44
        MakeBox(parent, mat, "UWall_W_S", new Vector3(14f, y, 19f), new Vector3(t, wallH, 10f));
        MakeBox(parent, mat, "UWall_W_M", new Vector3(14f, y, 34f), new Vector3(t, wallH, 16f));
        MakeBox(parent, mat, "UWall_W_N", new Vector3(14f, y, 48f), new Vector3(t, wallH, 8f));
        // 东墙 x=52
        MakeBox(parent, mat, "UWall_E_S", new Vector3(52f, y, 19f), new Vector3(t, wallH, 10f));
        MakeBox(parent, mat, "UWall_E_M", new Vector3(52f, y, 34f), new Vector3(t, wallH, 16f));
        MakeBox(parent, mat, "UWall_E_N", new Vector3(52f, y, 48f), new Vector3(t, wallH, 8f));

        // 房间隔断（无门：每个方向两间房，各自从回廊进）
        MakeBox(parent, mat, "UPart_S", new Vector3(32f, y, 8f), new Vector3(t, wallH, 12f));
        MakeBox(parent, mat, "UPart_N", new Vector3(32f, y, 58f), new Vector3(t, wallH, 12f));
        MakeBox(parent, mat, "UPart_W", new Vector3(8f, y, 34f), new Vector3(12f, wallH, t));
        MakeBox(parent, mat, "UPart_E", new Vector3(58f, y, 34f), new Vector3(12f, wallH, t));

        // 门楣：门框高 2.4，门楣补 2.3..4.2，使墙完整到 8.4
        float hy = H1 + 3.25f;
        MakeBox(parent, mat, "ULintel_S1", new Vector3(19f, hy, 14f), new Vector3(2f, H2 - 2.3f, t));
        MakeBox(parent, mat, "ULintel_S2", new Vector3(51f, hy, 14f), new Vector3(2f, H2 - 2.3f, t));
        MakeBox(parent, mat, "ULintel_N1", new Vector3(19f, hy, 52f), new Vector3(2f, H2 - 2.3f, t));
        MakeBox(parent, mat, "ULintel_N2", new Vector3(51f, hy, 52f), new Vector3(2f, H2 - 2.3f, t));
        MakeBox(parent, mat, "ULintel_W1", new Vector3(14f, hy, 25f), new Vector3(t, H2 - 2.3f, 2f));
        MakeBox(parent, mat, "ULintel_W2", new Vector3(14f, hy, 43f), new Vector3(t, H2 - 2.3f, 2f));
        MakeBox(parent, mat, "ULintel_E1", new Vector3(52f, hy, 25f), new Vector3(t, H2 - 2.3f, 2f));
        MakeBox(parent, mat, "ULintel_E2", new Vector3(52f, hy, 43f), new Vector3(t, H2 - 2.3f, 2f));
    }

    // 16 级楼梯：rise 0.2625 < 角色 stepOffset 0.35，总进深 5.6；dirZ = -1 向南、+1 向北
    static void BuildStairs(Transform parent, Material stepMat, Material railMat, string name, float x, float z0, float dirZ)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);

        const int steps = 16;
        float rise = H1 / steps;
        const float run = 0.35f;
        const float width = 1.7f;

        for (int i = 0; i < steps; i++)
        {
            float top = (i + 1) * rise;
            float zc = z0 + dirZ * (i + 0.5f) * run;
            MakeBox(root.transform, stepMat, "Step" + (i + 1),
                new Vector3(x, top * 0.5f, zc), new Vector3(width, top, run));
        }

        // 斜栏杆沿梯级鼻线；每侧 4 根立柱，不再悬空
        float zA = z0, yA = rise;
        float zB = z0 + dirZ * (steps - 1) * run, yB = H1;
        for (int s = -1; s <= 1; s += 2)
        {
            float rx = x + s * 0.82f;
            string side = s < 0 ? "L" : "R";
            MakeSlopeRail(root.transform, railMat, "Rail_" + side,
                new Vector3(rx, yA + 0.95f, zA),
                new Vector3(rx, yB + 0.95f, zB));

            for (int k = 0; k < 4; k++)
            {
                int i = k * 5;
                float zc = z0 + dirZ * i * run;
                float top = (i + 1) * rise;
                MakeBox(root.transform, railMat, "Post_" + side + k,
                    new Vector3(rx, top + 0.475f, zc), new Vector3(0.06f, 0.95f, 0.06f));
            }
        }
    }

    static void MakeSlopeRail(Transform parent, Material mat, string name, Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = (a + b) * 0.5f;
        go.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        go.transform.localScale = new Vector3(0.08f, 0.08f, d.magnitude);
        if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // 医院氛围：压暗环境光、淡雾、走廊吊灯、安全出口牌、场景地板材质
    static void BuildHospitalAtmosphere(Transform mazeRoot, Material glowMat, Material exitMat, Material floorMat, Material ceilMat)
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.205f, 0.222f, 0.215f);
        RenderSettings.ambientIntensity = 1f;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.0042f;
        RenderSettings.fogColor = new Color(0.075f, 0.085f, 0.080f);

        // 走廊吊灯：回字形走廊四条边（x/z = 20/32/44，去掉正中），共 8 盏
        float[] cor = { 20f, 32f, 44f };
        for (int i = 0; i < cor.Length; i++)
        {
            for (int j = 0; j < cor.Length; j++)
            {
                bool onX = Mathf.Approximately(cor[j], 20f) || Mathf.Approximately(cor[j], 44f);
                bool onZ = Mathf.Approximately(cor[i], 20f) || Mathf.Approximately(cor[i], 44f);
                if (!onX && !onZ) continue;

                Vector3 p = new Vector3(cor[i], 2.56f, cor[j]);
                MakeBox(mazeRoot, glowMat, "HallLamp_" + i + "_" + j, p, new Vector3(0.52f, 0.08f, 0.52f));
                PointLightAt(mazeRoot, "HallLight_" + i + "_" + j, p - new Vector3(0f, 0.14f, 0f), 10.5f, 0.80f, false);
            }
        }

        // 一层 8 个房间：吸顶灯盘 + 房间光（放在房间正中，中央保留室不放）
        float[] rooms = { 11f, 33f, 55f };
        for (int i = 0; i < rooms.Length; i++)
        {
            for (int j = 0; j < rooms.Length; j++)
            {
                if (i == 1 && j == 1) continue;
                Vector3 p = new Vector3(rooms[i], 3.62f, rooms[j]);
                MakeBox(mazeRoot, glowMat, "RoomLamp_" + i + "_" + j, p, new Vector3(1.05f, 0.07f, 1.05f));
                PointLightAt(mazeRoot, "RoomLight_" + i + "_" + j, p - new Vector3(0f, 0.20f, 0f), 13f, 1.05f, false);
            }
        }

        // 一层 8 扇门洞：走廊侧挂安全出口牌
        DoorSpec[] exits = new DoorSpec[]
        {
            Spec("Exit_NW", 9, 5, 10, 5, 8, 5, Vector3.right),
            Spec("Exit_NE", 23, 5, 22, 5, 24, 5, Vector3.left),
            Spec("Exit_SW", 9, 27, 10, 27, 8, 27, Vector3.right),
            Spec("Exit_SE", 23, 27, 22, 27, 24, 27, Vector3.left),
            Spec("Exit_N", 12, 9, 12, 10, 12, 8, Vector3.forward),
            Spec("Exit_S", 16, 23, 16, 22, 16, 24, Vector3.back),
            Spec("Exit_W", 9, 16, 10, 16, 8, 16, Vector3.right),
            Spec("Exit_E", 23, 16, 22, 16, 24, 16, Vector3.left),
        };
        for (int i = 0; i < exits.Length; i++)
        {
            DoorSpec sp = exits[i];
            Vector3 c = new Vector3(sp.cellX * CELL + CELL * 0.5f, 2.52f, sp.cellY * CELL + CELL * 0.5f);
            c += sp.dir * (CELL * 0.5f + 0.06f);

            GameObject sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign.name = "ExitSign_" + sp.name;
            sign.transform.SetParent(mazeRoot, false);
            sign.transform.position = c;
            sign.transform.rotation = Quaternion.LookRotation(sp.dir, Vector3.up);
            sign.transform.localScale = new Vector3(0.78f, 0.26f, 0.05f);
            Object.DestroyImmediate(sign.GetComponent<Collider>());
            sign.GetComponent<MeshRenderer>().sharedMaterial = exitMat;
        }

        // 场景里独立的地板/天花板对象（不在 Walls/UpperFloor 下）
        RewriteSceneBox("Floor", floorMat);
        RewriteSceneBox("Ceiling", ceilMat);
    }

    static void RewriteSceneBox(string name, Material mat)
    {
        GameObject go = GameObject.Find(name);
        if (go == null) return;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null) mr.sharedMaterial = mat;
    }

    static void PointLightAt(Transform parent, string name, Vector3 pos, float range, float intensity, bool castShadow)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = range;
        l.intensity = intensity;
        l.color = new Color(0.76f, 0.88f, 1.00f);
        l.shadows = castShadow ? LightShadows.Hard : LightShadows.None;
        if (castShadow)
        {
            l.shadowResolution = UnityEngine.Rendering.LightShadowResolution.Low;
            l.shadowBias = 0.05f;
        }
    }

    static void AddPointLight(Transform parent, string name, Vector3 pos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 15f;
        l.intensity = 1.35f;
        l.color = new Color(0.78f, 0.90f, 1.00f);
        // 在二层楼板之上，必须投影，否则会直接照到楼下。
        l.shadows = LightShadows.Hard;
        l.shadowResolution = UnityEngine.Rendering.LightShadowResolution.Low;
        l.shadowBias = 0.05f;

        // 荧光灯盘：长条发光体
        if (s_glowMat != null)
        {
            GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lamp.name = name + "_Panel";
            lamp.transform.SetParent(parent, false);
            lamp.transform.position = pos + new Vector3(0f, 0.02f, 0f);
            lamp.transform.localScale = new Vector3(0.62f, 0.07f, 1.25f);
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
            lamp.GetComponent<MeshRenderer>().sharedMaterial = s_glowMat;
        }
    }

    static void BuildDoors(Transform mazeRoot, Material wallMat)
    {
        Material wood = HospitalMaterials.Door();
        Material iron = HospitalMaterials.Steel();
        Material glow = HospitalMaterials.ExitGlow();

        GameObject doorsRoot = new GameObject("Doors");
        doorsRoot.transform.SetParent(mazeRoot, false);

        DoorSpec[] specs = new DoorSpec[]
        {
            Spec("Door_NW", 9, 5, 10, 5, 8, 5, Vector3.right),
            Spec("Door_NE", 23, 5, 22, 5, 24, 5, Vector3.left),
            Spec("Door_SW", 9, 27, 10, 27, 8, 27, Vector3.right),
            Spec("Door_SE", 23, 27, 22, 27, 24, 27, Vector3.left),
            Spec("Door_N", 12, 9, 12, 10, 12, 8, Vector3.forward),
            Spec("Door_S", 16, 23, 16, 22, 16, 24, Vector3.back),
            Spec("Door_W", 9, 16, 10, 16, 8, 16, Vector3.right),
            Spec("Door_E", 23, 16, 22, 16, 24, 16, Vector3.left),
            Spec("Door_NW_E", 9, 8, 10, 8, 8, 8, Vector3.right),
            Spec("Door_N_W", 11, 8, 10, 8, 12, 8, Vector3.left),
            Spec("Door_NE_S", 26, 9, 26, 10, 26, 8, Vector3.forward),
            Spec("Door_E_N", 26, 11, 26, 10, 26, 12, Vector3.back),
            Spec("Door_SE_W", 23, 26, 22, 26, 24, 26, Vector3.left),
            Spec("Door_S_E", 21, 26, 22, 26, 20, 26, Vector3.right),
            Spec("Door_SW_N", 6, 23, 6, 22, 6, 24, Vector3.back),
            Spec("Door_W_S", 6, 21, 6, 22, 6, 20, Vector3.forward),
        };

        for (int i = 0; i < specs.Length; i++)
        {
            DoorSpec sp = specs[i];
            Vector3 plane = new Vector3(sp.cellX * CELL + CELL * 0.5f, 0f, sp.cellY * CELL + CELL * 0.5f) + sp.dir * (CELL * 0.5f);

            GameObject go = new GameObject(sp.name);
            go.transform.SetParent(doorsRoot.transform, false);
            go.transform.position = plane;

            MazeDoor d = go.AddComponent<MazeDoor>();
            d.cellX = sp.cellX; d.cellY = sp.cellY;
            d.corridorX = sp.corridorX; d.corridorY = sp.corridorY;
            d.roomX = sp.roomX; d.roomY = sp.roomY;
            d.corridorDir = sp.dir;
            d.startOpen = true;
            d.BuildDoorGeometry(wood, iron, glow);
            Vector3 headerCenter = new Vector3(sp.cellX * CELL + CELL * 0.5f, (2.3f + H1) * 0.5f, sp.cellY * CELL + CELL * 0.5f);
            MakeBox(doorsRoot.transform, wallMat, "Header_" + sp.name, headerCenter, new Vector3(CELL, H1 - 2.3f, CELL));
            EditorUtility.SetDirty(d);
        }

        // 二层 8 扇门：门根坐在 H1 楼板上，门洞正对 4m 回廊
        UpperDoorSpec[] uppers = new UpperDoorSpec[]
        {
            USpec("Door_Up_S1", 19f, 14f, Vector3.forward, 9, 7, 9, 8, 9, 6),
            USpec("Door_Up_S2", 51f, 14f, Vector3.forward, 25, 7, 25, 8, 25, 6),
            USpec("Door_Up_N1", 19f, 52f, Vector3.back, 9, 26, 9, 25, 9, 26),
            USpec("Door_Up_N2", 51f, 52f, Vector3.back, 25, 26, 25, 25, 25, 26),
            USpec("Door_Up_W1", 14f, 25f, Vector3.right, 6, 12, 7, 12, 6, 12),
            USpec("Door_Up_W2", 14f, 43f, Vector3.right, 6, 21, 7, 21, 6, 21),
            USpec("Door_Up_E1", 52f, 25f, Vector3.left, 26, 12, 25, 12, 26, 12),
            USpec("Door_Up_E2", 52f, 43f, Vector3.left, 26, 21, 25, 21, 26, 21),
        };

        for (int i = 0; i < uppers.Length; i++)
        {
            UpperDoorSpec sp = uppers[i];
            GameObject go = new GameObject(sp.name);
            go.transform.SetParent(doorsRoot.transform, false);
            go.transform.position = new Vector3(sp.x, H1, sp.z);

            MazeDoor d = go.AddComponent<MazeDoor>();
            d.cellX = sp.cellX; d.cellY = sp.cellY;
            d.corridorX = sp.corridorX; d.corridorY = sp.corridorY;
            d.roomX = sp.roomX; d.roomY = sp.roomY;
            d.corridorDir = sp.dir;
            d.startOpen = true;
            d.BuildDoorGeometry(wood, iron, glow);

            Vector3 hs = Mathf.Abs(sp.dir.x) > 0.5f
                ? new Vector3(0.3f, H2 - 2.3f, 2f)
                : new Vector3(2f, H2 - 2.3f, 0.3f);
            MakeBox(doorsRoot.transform, wallMat, "Header_" + sp.name,
                new Vector3(sp.x, H1 + (2.3f + H2) * 0.5f, sp.z), hs);
            EditorUtility.SetDirty(d);
        }

        Debug.Log("[RoomCorridor] 门 " + (specs.Length + uppers.Length) + " 扇（一层 " + specs.Length + "，二层 " + uppers.Length + "）");
    }

    static DoorSpec Spec(string name, int cx, int cy, int corridorX, int corridorY, int roomX, int roomY, Vector3 dir)
    {
        return new DoorSpec
        {
            name = name,
            cellX = cx, cellY = cy,
            corridorX = corridorX, corridorY = corridorY,
            roomX = roomX, roomY = roomY,
            dir = dir
        };
    }

    static UpperDoorSpec USpec(string name, float x, float z, Vector3 dir,
        int cx, int cy, int corridorX, int corridorY, int roomX, int roomY)
    {
        return new UpperDoorSpec
        {
            name = name,
            x = x, z = z,
            dir = dir,
            cellX = cx, cellY = cy,
            corridorX = corridorX, corridorY = corridorY,
            roomX = roomX, roomY = roomY
        };
    }

    static Material EnsureMaterial(string path, Color color, float metallic, float smoothness, Color emission)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Standard");
            if (sh == null) sh = Shader.Find("Diffuse");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        m.color = color;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smoothness);
        if (emission.maxColorComponent > 0.01f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static void MakeBox(Transform parent, Material mat, string name, Vector3 pos, Vector3 scale)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }
}
