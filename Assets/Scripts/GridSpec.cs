using UnityEngine;

/// <summary>
/// 41×41 三层废弃医院的唯一几何源。
/// 只放常量、片区、门洞、楼梯和坐标换算，不引用任何场景对象。
/// </summary>
public static class GridSpec
{
    // ---- 网格 ----
    public const int N = 41;
    public const float Cell = 2f;
    public const float Size = N * Cell;              // 82m

    // ---- 竖向 ----
    public const float FloorH = 4.2f;                // 层高
    public const float NetH = 3.9f;                  // 净高
    public const float SlabThickness = 0.3f;         // 楼板厚
    public const float RailH = 1.1f;                 // 护栏高
    public const float DoorHeight = 2.4f;            // 门洞高
    public const float AtriumOpeningHeight = NetH;   // 中庭开口通高（主梯要从北开口穿到 F2）

    // ---- 层号：沿用方案（B1=2，F1=0，F2=1）----
    public const int LayerF1 = 0;
    public const int LayerF2 = 1;
    public const int LayerB1 = 2;
    public const int LayerCount = 3;

    public static readonly int[] AllLayers = { LayerB1, LayerF1, LayerF2 };

    public static float FloorY(int layer)
    {
        return layer == LayerB1 ? -FloorH : layer * FloorH;
    }

    public static float CeilingY(int layer)
    {
        return FloorY(layer) + NetH;
    }

    // ---- 九片区 ----
    public const int DistrictNW = 0;
    public const int DistrictN = 1;
    public const int DistrictNE = 2;
    public const int DistrictW = 3;
    public const int DistrictAtrium = 4;
    public const int DistrictE = 5;
    public const int DistrictSW = 6;
    public const int DistrictS = 7;
    public const int DistrictSE = 8;

    public static readonly string[] DistrictNames =
    {
        "NW", "N", "NE", "W", "Atrium", "E", "SW", "S", "SE"
    };

    public static readonly RectInt[] Districts =
    {
        new RectInt(1, 1, 11, 11),     // NW
        new RectInt(15, 1, 11, 11),    // N
        new RectInt(29, 1, 11, 11),    // NE
        new RectInt(1, 15, 11, 11),    // W
        new RectInt(15, 15, 11, 11),   // 中庭
        new RectInt(29, 15, 11, 11),   // E
        new RectInt(1, 29, 11, 11),    // SW
        new RectInt(15, 29, 11, 11),   // S
        new RectInt(29, 29, 11, 11),   // SE
    };

    // ---- 走廊：x 12..14 / 26..28，z 12..14 / 26..28 ----
    public static bool IsCorridorCell(int x, int z)
    {
        bool vertical = (x >= 12 && x <= 14) || (x >= 26 && x <= 28);
        bool horizontal = (z >= 12 && z <= 14) || (z >= 26 && z <= 28);
        return vertical || horizontal;
    }

    public static bool IsOuterWallCell(int x, int z)
    {
        return x == 0 || z == 0 || x == N - 1 || z == N - 1;
    }

    // ---- 门洞：每层 12 个，每个占环上一格 ----
    public struct DoorGap
    {
        public readonly int District;
        public readonly int X;
        public readonly int Z;

        public DoorGap(int district, int x, int z)
        {
            District = district;
            X = x;
            Z = z;
        }
    }

    public static readonly DoorGap[] DoorGaps =
    {
        new DoorGap(DistrictNW, 11, 6),    // 东 → 纵走廊
        new DoorGap(DistrictNW, 6, 11),    // 南 → 横走廊
        new DoorGap(DistrictN, 20, 11),    // 南
        new DoorGap(DistrictNE, 29, 6),    // 西
        new DoorGap(DistrictNE, 34, 11),   // 南
        new DoorGap(DistrictW, 11, 20),    // 东
        new DoorGap(DistrictE, 29, 20),    // 西
        new DoorGap(DistrictSW, 11, 34),   // 东
        new DoorGap(DistrictSW, 6, 29),    // 北
        new DoorGap(DistrictS, 20, 29),    // 北
        new DoorGap(DistrictSE, 29, 34),   // 西
        new DoorGap(DistrictSE, 34, 29),   // 北
    };

    public static bool IsDoorCell(int district, int x, int z)
    {
        for (int i = 0; i < DoorGaps.Length; i++)
        {
            DoorGap d = DoorGaps[i];
            if (d.District == district && d.X == x && d.Z == z) return true;
        }
        return false;
    }

    // ---- 中庭开口：四边各 3 格（6m）----
    public static readonly RectInt[] AtriumOpenings =
    {
        new RectInt(19, 15, 3, 1),   // 南
        new RectInt(19, 25, 3, 1),   // 北
        new RectInt(15, 19, 1, 3),   // 西
        new RectInt(25, 19, 1, 3),   // 东
    };

    public static bool IsAtriumOpeningCell(int x, int z)
    {
        for (int i = 0; i < AtriumOpenings.Length; i++)
        {
            RectInt r = AtriumOpenings[i];
            if (x >= r.xMin && x < r.xMax && z >= r.yMin && z < r.yMax) return true;
        }
        return false;
    }

    // ---- 楼梯（世界坐标，米）----
    public sealed class StairSpec
    {
        public readonly string Name;
        public readonly int FromLayer;
        public readonly int ToLayer;
        public readonly Rect Footprint;   // x/z 平面
        public readonly bool Up;

        public StairSpec(string name, int fromLayer, int toLayer, Rect footprint, bool up)
        {
            Name = name;
            FromLayer = fromLayer;
            ToLayer = toLayer;
            Footprint = footprint;
            Up = up;
        }
    }

    public static readonly StairSpec[] Stairs =
    {
        // 主梯上行：F1 平台 z43 → 北侧，F2 出口 z50
        new StairSpec("MainUp", LayerF1, LayerF2, new Rect(39f, 43f, 4f, 7f), true),
        // 主梯下行：F1 平台 z39 → 南侧，B1 出口 z32
        new StairSpec("MainDown", LayerF1, LayerB1, new Rect(39f, 32f, 4f, 7f), false),
        // 西北角楼梯间：F1 → F2
        new StairSpec("NW", LayerF1, LayerF2, new Rect(4f, 4f, 6f, 6f), true),
        // 东南角楼梯间：F1 → F2
        new StairSpec("SE", LayerF1, LayerF2, new Rect(72f, 72f, 6f, 6f), true),
        // 西北角楼梯间下行：F1 → B1（F1 房口在 z16，与上行段同一楼梯间）
        new StairSpec("NWDown", LayerF1, LayerB1, new Rect(6f, 10f, 2f, 6f), false),
        // 东南角楼梯间下行：F1 → B1（F1 房口在 x70）
        new StairSpec("SEDown", LayerF1, LayerB1, new Rect(70f, 76f, 6f, 2f), false),
    };

    // 主梯中央平台与停运电梯井（世界坐标）

    // 中庭挑空与主梯占位（世界坐标，米）
    public static readonly Rect AtriumVoid = new Rect(32f, 32f, 18f, 18f);
    public static readonly Rect MainStairUp = new Rect(39f, 43f, 4f, 7f);
    public static readonly Rect MainStairDown = new Rect(39f, 32f, 4f, 7f);
    public static readonly Rect MainBridge = new Rect(44f, 39f, 6f, 4f);
    public static readonly Rect MainNotch = new Rect(39f, 50f, 4f, 2f);
    public static readonly Rect EdgeStairWellNW = new Rect(4f, 9.4f, 4f, 5.2f);
    // SE 踏步从 z76 升到 z70，井洞必须跟到 z70，否则梯顶 2m 埋在 F2 楼板下
    public static readonly Rect EdgeStairWellSE = new Rect(73f, 69.4f, 4f, 5.4f);
    // 边梯下行井：NW 从 z16 往 z10 降（F1 房口在南端 z16），SE 从 x70 往 x76 降（F1 房口在西端 x70）
    public static readonly Rect EdgeStairWellNWDown = new Rect(8f, 14f, 6f, 2f);
    public static readonly Rect EdgeStairWellSEDown = new Rect(67f, 74f, 6f, 2f);
    // 双跑 A 跑上方净空：只挖 F1 吊顶和 F2 结构板，F2 地面保留（防止 F2 掉洞）。
    public static readonly Rect EdgeStairWellNWHead = new Rect(4f, 7f, 4f, 3f);
    public static readonly Rect EdgeStairWellSEHead = new Rect(73f, 74f, 4f, 3f);

    // 地图图标用：双跑梯从 F1 入口到 F2 出口的完整占地（含 A 跑、平台、B 跑）
    public static readonly Rect StairFootNW = new Rect(4f, 7f, 4f, 7f);
    public static readonly Rect StairFootSE = new Rect(73f, 70f, 4f, 7f);
    public const float EdgeStairWidth = 1.8f;
    public const int StairRisers = 21;
    public static readonly Rect MainLanding = new Rect(38f, 39f, 6f, 4f);
    public static readonly Rect MainElevator = new Rect(44f, 39f, 4f, 4f);
    public const int VirtualNodesPerLink = 3;

    // ---- 禁放区：所有楼梯、梯井、平台、桥面（世界坐标）----
    // 柜子/燃料/钥匙都不要落进这些地方，否则就是「立在大楼梯上」「刷在栏杆中间」。
    static readonly Rect[] StairZones =
    {
        MainStairUp, MainStairDown, MainLanding, MainBridge, MainNotch,
        new Rect(4f, 4f, 6f, 6f), new Rect(72f, 72f, 6f, 6f),
        new Rect(6f, 10f, 2f, 6f), new Rect(70f, 76f, 6f, 2f),
        EdgeStairWellNW, EdgeStairWellSE, EdgeStairWellNWDown, EdgeStairWellSEDown,
        EdgeStairWellNWHead, EdgeStairWellSEHead,
    };

    public static bool InStairZone(Vector3 world, float margin)
    {
        for (int i = 0; i < StairZones.Length; i++)
        {
            Rect r = StairZones[i];
            if (world.x > r.xMin - margin && world.x < r.xMax + margin &&
                world.z > r.yMin - margin && world.z < r.yMax + margin) return true;
        }
        return false;
    }

    // 中庭 32..50 在 F1/F2 是挑空（只有楼梯岛板和桥有地面），B1 才有整块地板。
    public static bool InAtriumVoid(Vector3 world, float margin)
    {
        Rect r = AtriumVoid;
        return world.x > r.xMin - margin && world.x < r.xMax + margin &&
               world.z > r.yMin - margin && world.z < r.yMax + margin;
    }

    // ---- 坐标换算 ----
    public static Vector3 CellCenter(int x, int z, float y = 0f)
    {
        return new Vector3((x + 0.5f) * Cell, y, (z + 0.5f) * Cell);
    }

    public static Rect CellsToWorld(RectInt cells)
    {
        return new Rect(cells.xMin * Cell, cells.yMin * Cell, cells.width * Cell, cells.height * Cell);
    }

    public static Vector3 RectCenter(Rect r, float y)
    {
        return new Vector3(r.x + r.width * 0.5f, y, r.y + r.height * 0.5f);
    }

    public static bool InRect(RectInt r, int x, int z)
    {
        return x >= r.xMin && x < r.xMax && z >= r.yMin && z < r.yMax;
    }
}
