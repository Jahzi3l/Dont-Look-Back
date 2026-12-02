using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 迷宫追猎者：BFS 流场寻路，朝玩家实时位置移动。
/// 无碰撞体，靠网格路径避免穿墙；被 GameManager 判定命中后 Stun(2s)。
/// </summary>
[DisallowMultipleComponent]
public class MazeChaser : MonoBehaviour
{
    public Transform target;
    public MazeGameManager game;

    public float moveSpeed = 7.5f;
    public float repathInterval = 0.3f;
    public float turnSpeed = 900f;

    // ---------- 感知 / 记忆 ----------
    public float rememberSeconds = 4.5f;
    public float hearSprintRadius = 18f;
    public float hearWalkRadius = 8f;
    public float hearCrouchRadius = 3.5f;
    /// <summary>时间加压倍率，由 GameManager 每帧写入。</summary>
    public float SpeedScale = 1f;
    public bool SeesPlayer { get; private set; }
    /// <summary>看见玩家或还记得玩家位置（GameManager 用它决定共享流场追谁）。</summary>
    public bool Alerted { get { return SeesPlayer || memoryTimer > 0f; } }
    public Vector3 FieldTarget { get { return fieldTarget; } }

    Vector3 fieldTarget;
    Vector3 lastKnown;
    float memoryTimer;
    float lostTimer;
    float wanderClock;
    float seenBoost;
    const float SeenBoostTime = 1.5f;

    public float StunTimer { get; private set; }
    float stunTotal;
    public bool IsStunned { get { return StunTimer > 0f; } }

    // trap snare state
    float snareTimer;
    float snareTotal;
    Vector3 snareAnchor;
    Transform snareT;
    Material snareMat;
    public float SnareLeft { get { return snareTimer; } }
    public bool IsSnared { get { return snareTimer > 0f; } }
    // brief pause after bashing a door open
    float doorPause;

    // hazard slow (sprinkler steam)
    float slowTimer;
    float slowScale = 1f;
    public float SlowLeft { get { return slowTimer; } }

    public void Slow(float seconds, float scale)
    {
        slowTimer = Mathf.Max(slowTimer, seconds);
        slowScale = Mathf.Clamp(scale, 0.05f, 1f);
    }

    // ---------- 共享 BFS 场（三层网格 + 4 段楼梯链接，两只追猎者共用一张图） ----------
    public static int GridW = 41;
    public static int GridH = 41;
    public static float Cell = 2f;

    public const int LayerF1 = 0;
    public const int LayerF2 = 1;
    public const int LayerB1 = 2;
    public static readonly int[] AllLayers = { LayerF1, LayerF2, LayerB1 };

    public const float GroundY = 0.9f;      // F1 站立高度（地面 0 + 0.9）
    /// <summary>二层楼板顶面高度（H1）。</summary>
    public const float UpperFloorTop = 4.2f;
    public const float UpperY = 5.1f;       // F2 站立高度（4.2 + 0.9）
    public const float LowerY = -3.3f;      // B1 站立高度（-4.2 + 0.9）
    /// <summary>transform 高于这个高度就按 F2 算。</summary>
    public const float UpperThreshold = 3.0f;
    /// <summary>transform 低于这个高度就按 B1 算。</summary>
    public const float LowerThreshold = -1.8f;

    static bool[][,] openByLayer;   // [layer][x,y] 可走格
    static int[] distAll;           // 三层复合距离场（含楼梯虚节点）
    static float nextRebuild;
    static readonly int[] DX = { 1, -1, 0, 0 };
    static readonly int[] DY = { 0, 0, 1, -1 };

    static readonly int CellCount = GridW * GridH;
    static readonly int LinkNodeBase = CellCount * 3;

    /// <summary>
    /// 楼梯链接：A 端格（la 层）与 B 端格（lb 层）之间放 3 个虚节点，
    /// 让 BFS 知道上下楼不是一步。path 是从 A 到 B 的世界折线（y 用站立高度）。
    /// </summary>
    struct StairLink
    {
        public int la, lb;
        public int ax, ay, bx, by;
        public Vector3[] path;
    }

    static readonly StairLink[] Links =
    {
        // 中庭主梯上行：F1 平台 -> F2 北开口
        new StairLink { la = LayerF1, lb = LayerF2, ax = 20, ay = 20, bx = 20, by = 25,
            path = new[] { new Vector3(41f, GroundY, 41f), new Vector3(41f, UpperY, 51.2f) } },
        // 中庭主梯下行：F1 平台 -> B1 大厅
        new StairLink { la = LayerF1, lb = LayerB1, ax = 20, ay = 20, bx = 20, by = 16,
            path = new[] { new Vector3(41f, GroundY, 41f), new Vector3(41f, LowerY, 32.4f) } },
        // 西北双跑楼梯：F1 北口 z7 -> F2 南口 z14
        new StairLink { la = LayerF1, lb = LayerF2, ax = 2, ay = 3, bx = 2, by = 7,
            path = new[] { new Vector3(5f, GroundY, 6.6f), new Vector3(5f, UpperY, 14.6f) } },
        // 东南双跑楼梯：F1 南口 z77 -> F2 北口 z71
        new StairLink { la = LayerF1, lb = LayerF2, ax = 38, ay = 38, bx = 38, by = 35,
            path = new[] { new Vector3(77f, GroundY, 77.4f), new Vector3(77f, UpperY, 70.6f) } },
        // 西北下行梯：F1 x8 口 -> B1 x14 脚
        new StairLink { la = LayerF1, lb = LayerB1, ax = 4, ay = 7, bx = 7, by = 7,
            path = new[] { new Vector3(7.6f, GroundY, 15f), new Vector3(14.6f, LowerY, 15f) } },
        // 东南下行梯：F1 x73 口 -> B1 x67 脚
        new StairLink { la = LayerF1, lb = LayerB1, ax = 36, ay = 37, bx = 33, by = 37,
            path = new[] { new Vector3(73.4f, GroundY, 75f), new Vector3(66.6f, LowerY, 75f) } },
    };

    static int TotalNodes { get { return LinkNodeBase + Links.Length * 3; } }

    // ---------- 视觉 ----------
    Transform ringT;
    ChaserRig rig;
    VisionCone vision;
    Vector3 stunAnchor;
    float bobPhase;

    // ---------- 扑击动画 ----------
    Vector3 lungeFrom;
    Vector3 lungeTo;
    float lungeTimer;
    float lungeDur;

    // ---------- 攻击起手 ----------
    bool strikePending;
    float strikeTimer;
    public bool IsAttacking { get { return strikePending || (rig != null && rig.IsAttacking); } }

    // =====================================================================
    // 网格工具
    // =====================================================================
    public static Vector3 CellCenter(int x, int y)
    {
        return CellCenter(LayerF1, x, y);
    }

    public static Vector3 CellCenter(int layer, int x, int y)
    {
        return new Vector3(x * Cell + Cell * 0.5f, FloorY(layer), y * Cell + Cell * 0.5f);
    }

    public static float FloorY(int layer)
    {
        if (layer == LayerF2) return UpperY;
        if (layer == LayerB1) return LowerY;
        return GroundY;
    }

    public static int LayerOf(float y)
    {
        if (y > UpperThreshold) return LayerF2;
        if (y < LowerThreshold) return LayerB1;
        return LayerF1;
    }

    static int Node(int layer, int x, int y) { return layer * CellCount + x * GridH + y; }

    static bool[,] GridOf(int layer) { EnsureGrid(); return openByLayer[layer]; }

    public static bool WorldToCell(Vector3 p, out int x, out int y)
    {
        return WorldToCell(LayerOf(p.y), p, out x, out y);
    }

    public static bool WorldToCell(int layer, Vector3 p, out int x, out int y)
    {
        EnsureGrid();
        x = Mathf.Clamp(Mathf.RoundToInt((p.x - Cell * 0.5f) / Cell), 0, GridW - 1);
        y = Mathf.Clamp(Mathf.RoundToInt((p.z - Cell * 0.5f) / Cell), 0, GridH - 1);
        return openByLayer[layer][x, y];
    }

    static void EnsureGrid()
    {
        if (openByLayer != null) return;
        Physics.SyncTransforms();

        openByLayer = new bool[3][,];
        for (int i = 0; i < 3; i++) openByLayer[i] = new bool[GridW, GridH];

        for (int li = 0; li < AllLayers.Length; li++)
        {
            int layer = AllLayers[li];
            float standY = FloorY(layer);
            float probeY = standY + 0.25f;      // 胸口高度
            float floorTop = standY - GroundY;  // F1 0 / F2 4.2 / B1 -4.2
            bool[,] g = openByLayer[layer];

            for (int x = 0; x < GridW; x++)
            {
                for (int y = 0; y < GridH; y++)
                {
                    Vector3 p = new Vector3(x * Cell + Cell * 0.5f, probeY, y * Cell + Cell * 0.5f);
                    bool blocked = BlockedAt(p, layer == LayerF2 ? 0.42f : 0.45f);
                    bool support = false;
                    if (!blocked)
                    {
                        RaycastHit[] hits = Physics.RaycastAll(
                            new Vector3(p.x, probeY + 0.05f, p.z), Vector3.down, 1.7f,
                            ~0, QueryTriggerInteraction.Ignore);
                        for (int i = 0; i < hits.Length; i++)
                        {
                            if (Mathf.Abs(hits[i].point.y - floorTop) <= 0.25f) { support = true; break; }
                        }
                    }
                    g[x, y] = !blocked && support;
                }
            }
        }
        // 楼梯端点格可能被踏步/门框占住：吸附到最近的可走格，避免 BFS 连到墙里。
        for (int i = 0; i < Links.Length; i++)
        {
            int nx, ny;
            if (NearestOpen(Links[i].la, Links[i].ax, Links[i].ay, out nx, out ny)) { Links[i].ax = nx; Links[i].ay = ny; }
            if (NearestOpen(Links[i].lb, Links[i].bx, Links[i].by, out nx, out ny)) { Links[i].bx = nx; Links[i].by = ny; }
        }

        distAll = new int[TotalNodes];
    }

    /// <summary>只把静态障碍算作阻挡；玩家、追猎者、旧门脚本不算墙。</summary>
    public static bool BlockedAt(Vector3 pos, float radius)
    {
        Collider[] hits = Physics.OverlapSphere(pos, radius);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i];
            if (c == null) continue;
            if (c is CharacterController) continue;
            if (c.GetComponentInParent<MazePlayerController>() != null) continue;
            if (c.GetComponentInParent<MazeChaser>() != null) continue;
            if (c.GetComponentInParent<MazeDoor>() != null) continue;
            // 第 4 步新门扇只是装饰，不参与寻路
            if (c.name != null && c.name.IndexOf("_Leaf", System.StringComparison.Ordinal) >= 0) continue;
            return true;
        }
        return false;
    }

    // 三层共用的「能不能从 (x,y) 迈到 (nx,ny)」判断；墙都是整格，只看目标格。
    static bool CanStep(int layer, int x, int y, int nx, int ny)
    {
        if (nx < 0 || ny < 0 || nx >= GridW || ny >= GridH) return false;
        return openByLayer[layer][nx, ny];
    }

    /// <summary>静态可走格表（41×41、cell=2），首次访问时扫描场景。</summary>
    public static bool[,] OpenGrid
    {
        get { EnsureGrid(); return openByLayer[LayerF1]; }
    }

    /// <summary>指定层的静态可走格表（发电机等按层生成时用）。</summary>
    public static bool[,] OpenGridAt(int layer)
    {
        EnsureGrid();
        int L = Mathf.Clamp(layer, 0, openByLayer.Length - 1);
        return openByLayer[L];
    }

    /// <summary>某层 (x,y) 是否可走（带边界检查）。</summary>
    public static bool IsOpenCell(int layer, int x, int y)
    {
        EnsureGrid();
        if (layer < 0 || layer >= openByLayer.Length) return false;
        if (x < 0 || y < 0 || x >= GridW || y >= GridH) return false;
        return openByLayer[layer][x, y];
    }

    /// <summary>最近一次 RebuildField 之后，源点到 (layer,x,y) 的步数；-1 = 不可达。</summary>
    public static int DistanceSteps(int layer, int x, int y)
    {
        EnsureGrid();
        if (distAll == null) return -1;
        if (layer < 0 || layer >= openByLayer.Length) return -1;
        if (x < 0 || y < 0 || x >= GridW || y >= GridH) return -1;
        if (!openByLayer[layer][x, y]) return -1;
        return distAll[Node(layer, x, y)];
    }

    /// <summary>地图被打环修改后调用：清掉静态网格缓存，下次访问重新扫描。</summary>
    public static void ResetGrid()
    {
        openByLayer = null;
        distAll = null;
        nextRebuild = 0f;
    }

    /// <summary>GameManager 每帧调一次即可；内部 0.3s 节流，两只追猎者共用。</summary>
    public static void RebuildFieldIfNeeded(Vector3 targetPos)
    {
        if (Time.time < nextRebuild) return;
        nextRebuild = Time.time + 0.3f;
        RebuildField(targetPos);
    }

    static bool NearestOpen(int layer, int tx, int ty, out int bx, out int by)
    {
        bool[,] grid = openByLayer[layer];
        int best = int.MaxValue;
        bx = tx;
        by = ty;
        for (int r = 1; r <= 6; r++)
        {
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    int nx = tx + dx;
                    int ny = ty + dy;
                    if (nx < 0 || ny < 0 || nx >= GridW || ny >= GridH) continue;
                    if (!grid[nx, ny]) continue;
                    int d2 = dx * dx + dy * dy;
                    if (d2 < best) { best = d2; bx = nx; by = ny; }
                }
            }
            if (best != int.MaxValue) break;
        }
        return best != int.MaxValue;
    }

    /// <summary>
    /// 从目标所在层做 BFS，铺满三层复合图。每座楼梯用 3 个虚节点连接；
    /// 走到楼梯端点格且虚节点更近时，FollowPath 会切到 BeginClimb。
    /// </summary>
    public static void RebuildField(Vector3 targetPos)
    {
        EnsureGrid();
        int tl = LayerOf(targetPos.y);
        int tx, ty;
        bool ok = WorldToCell(tl, targetPos, out tx, out ty);
        if (!ok)
        {
            bool found = false;
            for (int li = 0; li < AllLayers.Length && !found; li++)
            {
                int layer = AllLayers[li];
                int cx, cy;
                if (WorldToCell(layer, targetPos, out cx, out cy) ||
                    NearestOpen(layer, cx, cy, out cx, out cy))
                {
                    tl = layer;
                    tx = cx;
                    ty = cy;
                    found = true;
                }
            }
            if (!found) return;
        }

        for (int i = 0; i < distAll.Length; i++) distAll[i] = -1;

        Queue<int> q = new Queue<int>();
        int start = Node(tl, tx, ty);
        distAll[start] = 0;
        q.Enqueue(start);

        while (q.Count > 0)
        {
            int id = q.Dequeue();
            int d = distAll[id];

            if (id < LinkNodeBase)
            {
                int layer = id / CellCount;
                int rem = id - layer * CellCount;
                int cx = rem / GridH;
                int cy = rem % GridH;
                for (int i = 0; i < 4; i++)
                {
                    int nx = cx + DX[i];
                    int ny = cy + DY[i];
                    if (!CanStep(layer, cx, cy, nx, ny)) continue;
                    int nid = Node(layer, nx, ny);
                    if (distAll[nid] >= 0) continue;
                    distAll[nid] = d + 1;
                    q.Enqueue(nid);
                }
                for (int i = 0; i < Links.Length; i++)
                {
                    int v = -1;
                    if (layer == Links[i].la && cx == Links[i].ax && cy == Links[i].ay) v = LinkNodeBase + i * 3;
                    else if (layer == Links[i].lb && cx == Links[i].bx && cy == Links[i].by) v = LinkNodeBase + i * 3 + 2;
                    if (v < 0 || distAll[v] >= 0) continue;
                    distAll[v] = d + 1;
                    q.Enqueue(v);
                }
            }
            else
            {
                int vi = id - LinkNodeBase;
                int li = vi / 3;
                int k = vi - li * 3;
                int a, b;
                if (k == 0)
                {
                    a = LinkNodeBase + li * 3 + 1;
                    b = Node(Links[li].la, Links[li].ax, Links[li].ay);
                }
                else if (k == 1)
                {
                    a = LinkNodeBase + li * 3;
                    b = LinkNodeBase + li * 3 + 2;
                }
                else
                {
                    a = LinkNodeBase + li * 3 + 1;
                    b = Node(Links[li].lb, Links[li].bx, Links[li].by);
                }
                if (distAll[a] < 0) { distAll[a] = d + 1; q.Enqueue(a); }
                if (distAll[b] < 0) { distAll[b] = d + 1; q.Enqueue(b); }
            }
        }
    }
    // =====================================================================
    // 生成
    // =====================================================================
    // 供电系统联动：断电压到 8 米，供电回到 14 米（视觉锥下一帧自动更新）
    public void SetSightRange(float range)
    {
        if (vision == null) return;
        vision.range = Mathf.Max(2f, range);
    }

    public static MazeChaser Spawn(Transform parent, Vector3 pos, Transform target, MazeGameManager game)
    {
        GameObject go = new GameObject("Chaser");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, GroundY, pos.z);
        MazeChaser c = go.AddComponent<MazeChaser>();
        c.target = target;
        c.game = game;
        c.fieldTarget = go.transform.position;
        c.lastKnown = go.transform.position;
        c.memoryTimer = 0f;
        c.BuildVisual();
        return c;
    }

    void BuildVisual()
    {
        bobPhase = Random.Range(0f, 10f);

        // 程序化僵尸马头人骨架（ChaserRig 自带材质、光效与步态）
        rig = ChaserRig.Attach(gameObject);

        // 脚下红环
        GameObject ringGo = new GameObject("Ring");
        ringGo.transform.SetParent(transform, false);
        ringGo.transform.localPosition = new Vector3(0f, -0.8f, 0f);
        ringT = ringGo.transform;
        LineRenderer lr = ringGo.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = 40;
        lr.widthMultiplier = 0.08f;
        Material rm = new Material(UnlitShader());
        rm.color = new Color(1f, 0.22f, 0.18f, 0.85f);
        lr.material = rm;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        for (int i = 0; i < 40; i++)
        {
            float a = i * Mathf.PI * 2f / 40f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 1.0f, 0f, Mathf.Sin(a) * 1.0f));
        }

        // 陷阱枷锁环：平时隐藏，被陷阱锁住时出现（锯齿环，和追猎者脚下的红环区分）
        GameObject snareGo = new GameObject("SnareRing");
        snareGo.transform.SetParent(transform, false);
        snareGo.transform.localPosition = new Vector3(0f, -0.72f, 0f);
        snareT = snareGo.transform;
        LineRenderer sr = snareGo.AddComponent<LineRenderer>();
        sr.useWorldSpace = false;
        sr.loop = true;
        sr.positionCount = 36;
        sr.widthMultiplier = 0.09f;
        snareMat = new Material(UnlitShader());
        snareMat.color = new Color(1f, 0.55f, 0.12f, 0.95f);
        sr.material = snareMat;
        sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sr.receiveShadows = false;
        for (int i = 0; i < 36; i++)
        {
            float a = i * Mathf.PI * 2f / 36f;
            float r = (i % 2 == 0) ? 1.15f : 0.88f;
            sr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
        }
        snareGo.SetActive(false);

        // 锥形视野（纯视觉；追猎者实际仍靠流场寻路，不依赖这个锥）
        vision = VisionCone.Attach(gameObject, 34f, 14f, new Color(1f, 0.45f, 0.16f), 1.9f);
    }

    static Shader UnlitShader()
    {
        Shader s = Shader.Find("Unlit/Color");
        if (s == null) s = Shader.Find("Sprites/Default");
        if (s == null) s = Shader.Find("Standard");
        return s;
    }

    // =====================================================================
    // 行为
    // =====================================================================

    // ---------- V2 大脑（P0 起接管调度；开关在 GameManager 上） ----------
    public ChaserBrain Brain { get; private set; }
    public bool UseBrainV2 { get { return Brain != null; } }
    public ChaserRig Rig { get { return rig; } }
    public VisionCone Vision { get { return vision; } }

    public void BindBrain(ChaserBrain brain)
    {
        Brain = brain;
    }

    public Transform Target { get { return target; } }

    float brainSpeed = 1f;
    float brainTurn = 900f;

    /// <summary>
    /// V2 大脑每帧写一次意图：想去哪、记多久、看没看见、速度倍率、转向上限。
    /// 感知（UpdateSense）在 Brain 接管后整段跳过，避免两套感知互相覆盖。
    /// </summary>
    public void BrainDrive(Vector3 targetPos, float memory, bool sees, float speedScale, float turnLimit)
    {
        fieldTarget = targetPos;
        memoryTimer = memory;
        SeesPlayer = sees;
        brainSpeed = speedScale;
        brainTurn = turnLimit;
        if (sees)
        {
            seenBoost = SeenBoostTime;
            lostTimer = 0f;
            wanderClock = 0f;
        }
        else if (seenBoost > 0f)
        {
            seenBoost = Mathf.Max(0f, seenBoost - Time.deltaTime);
        }
        if (rig != null) rig.SetSight(sees);
        if (vision != null) vision.SetDim(!sees && memory <= 0f);
    }

    void Update()
    {
        if (UseBrainV2)
        {
            Brain.Tick();
            return;
        }
        TickLegacy();
    }

    /// <summary>旧行为体：V2 大脑未接管前直接转调这里，保证开关打开也不改变手感。</summary>
    public void TickLegacy()
    {
        if (target == null) return;
        if (game != null && !game.IsPlaying) return;

        float dt = Time.deltaTime;
        if (slowTimer > 0f) slowTimer -= dt;

        // 视野差分：只有真的看见逃生者时，眼睛才冒红光
        UpdateSense(dt);

        // 上下楼：沿楼梯折线走，走完自动切到另一层
        if (climbLink >= 0)
        {
            UpdateClimb(dt);
            return;
        }

        // 攻击起手：不站定，继续向前压；降速 + 转向变钝，给逃生者横向闪避的空间
        if (strikePending)
        {
            strikeTimer -= dt;
            bool landed = strikeTimer <= 0f;
            if (landed) strikePending = false;

            FollowPath(dt, 0.85f, 90f);

            if (landed && game != null) game.OnChaserStrike(this);
            return;
        }

        // 扑击动画播完再恢复寻路
        if (lungeTimer > 0f)
        {
            if (StunTimer > 0f) StunTimer -= dt;
            lungeTimer -= dt;
            float k = 1f - Mathf.Clamp01(lungeTimer / Mathf.Max(lungeDur, 0.0001f));
            // 先冲出去，再回到原位
            if (k < 0.45f)
                transform.position = Vector3.Lerp(lungeFrom, lungeTo, k / 0.45f);
            else
                transform.position = Vector3.Lerp(lungeTo, lungeFrom, (k - 0.45f) / 0.55f);
            if (lungeTimer <= 0f) transform.position = lungeFrom;
            return;
        }

        // 被击中后原地停顿 + 抖动
        if (StunTimer > 0f)
        {
            StunTimer -= dt;
            float amp = Mathf.Clamp01(StunTimer / Mathf.Max(0.01f, stunTotal)) * 0.07f;
            transform.position = stunAnchor + new Vector3(
                Mathf.Sin(Time.time * 70f) * amp, 0f, Mathf.Cos(Time.time * 61f) * amp);
            if (StunTimer <= 0f)
            {
                transform.position = stunAnchor;
                if (rig != null) rig.ClearTint();
                if (vision != null) vision.SetDim(false);
            }
            return;
        }

        // 踩中陷阱：锁在原地抖动，枷锁环收紧
        if (snareTimer > 0f)
        {
            snareTimer -= dt;
            float amp = Mathf.Clamp01(snareTimer / Mathf.Max(0.01f, snareTotal)) * 0.05f;
            transform.position = snareAnchor + new Vector3(
                Mathf.Sin(Time.time * 52f) * amp, 0f, Mathf.Cos(Time.time * 47f) * amp);
            if (snareT != null)
            {
                snareT.Rotate(0f, 200f * dt, 0f, Space.Self);
                float k = Mathf.Clamp01(snareTimer / Mathf.Max(0.01f, snareTotal));
                snareT.localScale = Vector3.one * (0.88f + 0.12f * k);
            }
            if (snareTimer <= 0f)
            {
                transform.position = snareAnchor;
                if (snareT != null) snareT.gameObject.SetActive(false);
                if (rig != null) rig.ClearTint();
                if (vision != null) vision.SetDim(false);
            }
            return;
        }

        // 刚撞开门，短暂停顿，给逃生者反应时间
        if (doorPause > 0f)
        {
            doorPause -= dt;
            return;
        }

        FollowPath(dt, 1f, Brain != null ? brainTurn : turnSpeed);
    }


    // ---------- 上下楼 ----------
    int climbLink = -1;
    Vector3[] climbPath;
    float climbDist;
    float climbLen;
    const float ClimbSpeed = 5.0f;
    public bool IsClimbing { get { return climbLink >= 0; } }

    /// <summary>
    /// 沿流场朝玩家移动。speedScale 用来在挥砍时降速，turnLimit 是每秒最大转向角度。
    /// 两层共用一个复合距离场；走到楼梯端点且虚节点更近时，切到上下楼状态。
    /// </summary>
    void FollowPath(float dt, float speedScale, float turnLimit)
    {
        int layer = LayerOf(transform.position.y);
        int cx, cy;
        bool inOpen = WorldToCell(layer, transform.position, out cx, out cy);
        int myNode = Node(layer, cx, cy);
        int myDist = distAll != null ? distAll[myNode] : -1;

        int bestNode = myNode;
        int bestDist = myDist;
        int bx = cx, by = cy;

        if (inOpen && myDist > 0)
        {
            for (int i = 0; i < 4; i++)
            {
                int nx = cx + DX[i];
                int ny = cy + DY[i];
                if (!CanStep(layer, cx, cy, nx, ny)) continue;
                int nid = Node(layer, nx, ny);
                int d = distAll[nid];
                if (d >= 0 && d < bestDist) { bestDist = d; bestNode = nid; bx = nx; by = ny; }
            }
            for (int i = 0; i < Links.Length; i++)
            {
                int v = -1;
                if (layer == Links[i].la && cx == Links[i].ax && cy == Links[i].ay) v = LinkNodeBase + i * 3;
                else if (layer == Links[i].lb && cx == Links[i].bx && cy == Links[i].by) v = LinkNodeBase + i * 3 + 2;
                if (v < 0) continue;
                int d = distAll[v];
                if (d >= 0 && d < bestDist) { bestDist = d; bestNode = v; }
            }
        }

        if (bestNode >= LinkNodeBase)
        {
            int bestLink = (bestNode - LinkNodeBase) / 3;
            BeginClimb(bestLink, layer == Links[bestLink].la);
            return;
        }

        Vector3 waypoint;
        if (!inOpen || myDist < 0)
        {
            // 被挤进墙里/站在不可走格：先回最近的可走格，别对着正上方的玩家原地打转。
            int rx, ry;
            waypoint = NearestOpen(layer, cx, cy, out rx, out ry)
                ? CellCenter(layer, rx, ry)
                : fieldTarget;
        }
        else if (myDist == 0 || bestNode == myNode)
            waypoint = fieldTarget;
        else
            waypoint = CellCenter(layer, bx, by);

        Vector3 dir = waypoint - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.0001f)
        {
            dir.Normalize();
            // 追击时全速，丢失目标后放慢搜索；看见玩家后短暂 +15%
            float pursue = memoryTimer > 0f ? 1f : 0.72f;
            float boost = 1f + 0.15f * Mathf.Clamp01(seenBoost / SeenBoostTime);
            float spd = moveSpeed * SpeedScale * pursue * boost * brainSpeed * speedScale * (slowTimer > 0f ? slowScale : 1f);
            Vector3 next = transform.position + dir * spd * dt;
            next.y = FloorY(layer) + Mathf.Sin(Time.time * 6f + bobPhase) * 0.04f;
            transform.position = next;

            Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnLimit * dt);
        }

        if (ringT != null) ringT.Rotate(0f, 40f * dt, 0f, Space.Self);
    }

    void BeginClimb(int linkIndex, bool fromA)
    {
        StairLink L = Links[linkIndex];
        List<Vector3> pts = new List<Vector3>(L.path.Length + 2);
        pts.Add(transform.position);
        if (fromA)
        {
            for (int i = 0; i < L.path.Length; i++) pts.Add(L.path[i]);
            pts.Add(CellCenter(L.lb, L.bx, L.by));
        }
        else
        {
            for (int i = L.path.Length - 1; i >= 0; i--) pts.Add(L.path[i]);
            pts.Add(CellCenter(L.la, L.ax, L.ay));
        }
        climbPath = pts.ToArray();
        climbLen = 0f;
        for (int i = 1; i < climbPath.Length; i++)
            climbLen += Vector3.Distance(climbPath[i - 1], climbPath[i]);
        climbDist = 0f;
        climbLink = linkIndex;
    }

    void UpdateClimb(float dt)
    {
        climbDist += ClimbSpeed * dt;
        Vector3 pos = SampleClimb(climbDist);
        Vector3 dir = pos - transform.position;
        dir.y = 0f;
        transform.position = pos;
        if (dir.sqrMagnitude > 0.0001f)
        {
            Quaternion look = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 720f * dt);
        }
        if (climbDist >= climbLen)
        {
            transform.position = climbPath[climbPath.Length - 1];
            climbLink = -1;
            climbPath = null;
        }
        if (ringT != null) ringT.Rotate(0f, 120f * dt, 0f, Space.Self);
    }

    Vector3 SampleClimb(float d)
    {
        for (int i = 1; i < climbPath.Length; i++)
        {
            float seg = Vector3.Distance(climbPath[i - 1], climbPath[i]);
            if (d <= seg)
                return Vector3.Lerp(climbPath[i - 1], climbPath[i], seg < 0.0001f ? 1f : d / seg);
            d -= seg;
        }
        return climbPath[climbPath.Length - 1];
    }

    void CancelClimb()
    {
        if (climbLink < 0) return;
        transform.position = climbDist < climbLen * 0.5f
            ? climbPath[0]
            : climbPath[climbPath.Length - 1];
        climbLink = -1;
        climbPath = null;
    }

    /// <summary>起手：先挥刀，刀真正落下的那一拍才结算伤害。</summary>
    public bool BeginStrike()
    {
        if (rig == null || strikePending || IsStunned || IsSnared || IsClimbing) return false;
        if (rig.IsAttacking) return false;
        strikePending = true;
        strikeTimer = rig.AttackImpactDelay;
        rig.PlaySwing();
        return true;
    }

    /// <summary>撞开一扇门后的短暂停顿（由 GameManager 在门被撞开时调用）。</summary>
    public void DoorBash(float seconds)
    {
        if (seconds <= 0f) return;
        doorPause = Mathf.Max(doorPause, seconds);
    }

    /// <summary>踩中陷阱：原地锁住，期间不寻路、不扑击。</summary>
    public void Snare(float seconds)
    {
        if (seconds <= 0f) return;
        strikePending = false;
        strikeTimer = 0f;
        CancelClimb();
        snareTimer = seconds;
        snareTotal = Mathf.Max(0.01f, seconds);
        snareAnchor = transform.position;
        if (snareT != null) snareT.gameObject.SetActive(true);
        if (rig != null)
        {
            rig.SetTint(new Color(1f, 0.42f, 0.10f), 0.9f);
            rig.CancelActions();
        }
        if (vision != null) vision.SetDim(true);
    }

    /// <summary>命中玩家后调用：原地停顿 + 抖动 + 扑击动画。</summary>
    public void Stun(float seconds, Vector3 hitDir)
    {
        strikePending = false;
        strikeTimer = 0f;
        CancelClimb();
        float tail = 0f;
        if (rig != null)
        {
            rig.SetTint(new Color(0.55f, 0.07f, 0.10f), 1f);
            if (rig.IsAttacking)
            {
                // 刀已经挥出去了：只补完最后一点收刀，别把整段挥砍重播一遍
                tail = Mathf.Min(rig.RemainingSwing, 0.18f);
                rig.CutSwing(tail);
                rig.PlayRecover(seconds);
            }
            else
            {
                rig.PlayHit(seconds);
            }
        }
        if (vision != null) vision.SetDim(true);
        StunTimer = seconds + tail;
        stunTotal = Mathf.Max(0.01f, StunTimer);
        stunAnchor = transform.position;
        Vector3 d = new Vector3(hitDir.x, 0f, hitDir.z);
        if (d.sqrMagnitude < 0.0001f) d = transform.forward;
        d.Normalize();

        lungeFrom = transform.position;
        lungeTo = transform.position + d * 0.9f;
        lungeDur = 0.22f;
        lungeTimer = lungeDur;
    }

    /// <summary>视野判定：距离、正面夹角、再加一条射线确认中间没墙。</summary>
    bool CanSeeTarget()
    {
        if (target == null || vision == null) return false;

        Vector3 eye = transform.position + Vector3.up * 1.25f;
        Vector3 chest = target.position + Vector3.up * 1.0f;
        Vector3 to = chest - eye;
        float dist = to.magnitude;
        if (dist < 0.01f || dist > vision.range) return false;

        Vector3 flat = new Vector3(to.x, 0f, to.z);
        if (flat.sqrMagnitude > 0.0001f && Vector3.Angle(transform.forward, flat) > vision.halfAngle + 2f)
            return false;

        RaycastHit hit;
        if (Physics.Raycast(eye, to / dist, out hit, dist - 0.25f, ~0, QueryTriggerInteraction.Ignore))
        {
            Transform h = hit.collider.transform;
            // 忽略目标与自己的模型部件，免得射线撞到自身身体 -> 永远看不见
            if (h != target && !h.IsChildOf(target) && !h.IsChildOf(transform)) return false;
        }
        return true;
    }

        void UpdateSense(float dt)
    {
        // V2 大脑接管感知后，旧的距离+射线判定整段让位；硬直/陷阱状态由大脑自己处理。
        if (Brain != null) return;

        bool sees = !IsStunned && !IsSnared && CanSeeTarget();
        bool hears = !IsStunned && !IsSnared && CanHearTarget();
        SeesPlayer = sees;
        if (rig != null) rig.SetSight(sees);

        if (sees) seenBoost = SeenBoostTime;
        else if (seenBoost > 0f) seenBoost = Mathf.Max(0f, seenBoost - dt);

        if (sees || hears)
        {
            lastKnown = target.position;
            memoryTimer = rememberSeconds;
            lostTimer = 0f;
            wanderClock = 0f;
            fieldTarget = lastKnown;
            if (vision != null) vision.SetDim(false);
            return;
        }

        if (memoryTimer > 0f)
        {
            memoryTimer -= dt;
            fieldTarget = lastKnown;
            if (vision != null) vision.SetDim(false);
            return;
        }

        lostTimer += dt;
        wanderClock += dt;
        if (vision != null) vision.SetDim(true);

        // 先去最后看见/听见的位置；到了就在附近搜；很久没线索再扩大范围游荡
        if (lostTimer < 8f && FlatDist(transform.position, lastKnown) > 1.4f)
        {
            fieldTarget = lastKnown;
            return;
        }

        if (FlatDist(transform.position, fieldTarget) < 1.6f || wanderClock > 12f)
        {
            if (lostTimer < 22f) fieldTarget = PickWanderCell(lastKnown, 2, 7);
            else fieldTarget = PickWanderCell(transform.position, 8, 18);
            wanderClock = 0f;
        }
    }

    /// <summary>听到陷阱上膛之类的响声：把记忆点挪过去查一下。</summary>
    public void HearNoise(Vector3 pos, float memorySeconds)
    {
        if (IsStunned || IsSnared) return;
        if (memorySeconds <= 0f) return;
        if (Brain != null) { Brain.OnExternalNoise(pos, memorySeconds); return; }
        int layer = LayerOf(pos.y);
        lastKnown = new Vector3(pos.x, FloorY(layer), pos.z);
        fieldTarget = lastKnown;
        memoryTimer = Mathf.Max(memoryTimer, memorySeconds);
        lostTimer = 0f;
        wanderClock = 0f;
        if (vision != null) vision.SetDim(false);
    }

    bool CanHearTarget()
    {
        if (target == null) return false;
        MazePlayerController pc = target.GetComponent<MazePlayerController>();
        if (pc != null && pc.IsSilent) return false;
        bool sprint = pc != null && pc.IsSprinting;
        bool crouch = pc != null && pc.IsCrouching;
        float radius = sprint ? hearSprintRadius : (crouch ? hearCrouchRadius : hearWalkRadius);
        // 跨层不再一刀切静音：隔一层楼板/楼板洞仍听得到，但半径打七折。
        int myLayer = LayerOf(transform.position.y);
        int tgLayer = LayerOf(target.position.y);
        bool cross = myLayer != tgLayer;
        float r = cross ? radius * 0.7f : radius;
        if (cross && Mathf.Abs(target.position.y - transform.position.y) > 6.5f) return false;
        return FlatDist(transform.position, target.position) <= r;
    }

    static float FlatDist(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    public Vector3 PickWanderCell(Vector3 around, int minCells, int maxCells)
    {
        int layer = LayerOf(transform.position.y);
        bool[,] grid = openByLayer[layer];
        int ax, ay;
        WorldToCell(layer, around, out ax, out ay);
        for (int tries = 0; tries < 24; tries++)
        {
            int r = Random.Range(minCells, maxCells + 1);
            int cx = Mathf.Clamp(ax + Random.Range(-r, r + 1), 0, GridW - 1);
            int cy = Mathf.Clamp(ay + Random.Range(-r, r + 1), 0, GridH - 1);
            if (!grid[cx, cy]) continue;
            Vector3 p = CellCenter(layer, cx, cy);
            if (FlatDist(p, transform.position) < 2.5f) continue;
            return p;
        }
        return CellCenter(layer, ax, ay);
    }

    /// <summary>每局开始时放到新位置，清掉暂停/动画状态。</summary>
public void ResetTo(Vector3 pos)
    {
        StunTimer = 0f;
        lungeTimer = 0f;
        snareTimer = 0f;
        strikePending = false;
        strikeTimer = 0f;
        climbLink = -1;
        climbPath = null;
        if (snareT != null) snareT.gameObject.SetActive(false);
        transform.position = new Vector3(pos.x, GroundY, pos.z);
        transform.rotation = Quaternion.identity;
        if (rig != null)
        {
            rig.ClearTint();
            rig.CancelActions();
        }
        if (vision != null) vision.SetDim(false);

        memoryTimer = 0f;
        lostTimer = 0f;
        wanderClock = 0f;
        seenBoost = 0f;
        SeesPlayer = false;
        fieldTarget = transform.position;
        lastKnown = transform.position;
        if (Brain != null) Brain.ResetBrain();
    }
}
