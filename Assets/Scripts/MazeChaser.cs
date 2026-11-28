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
    public float baseY = 0.9f;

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

    // ---------- 共享 BFS 场（两只追猎者目标都是同一个玩家，共用一张表） ----------
    public static int GridW = 33;
    public static int GridH = 33;
    public static float Cell = 2f;

    static bool[,] open;
    static int[,] dist;
    static float nextRebuild;
    static readonly int[] DX = { 1, -1, 0, 0 };
    static readonly int[] DY = { 0, 0, 1, -1 };

    // ---------- 视觉 ----------
    Transform body;
    Transform ringT;
    Material bodyMat;
    Material eyeMat;
    VisionCone vision;
    Vector3 stunAnchor;
    float bobPhase;

    // ---------- 扑击动画 ----------
    Vector3 lungeFrom;
    Vector3 lungeTo;
    float lungeTimer;
    float lungeDur;

    // =====================================================================
    // 网格工具
    // =====================================================================
    public static Vector3 CellCenter(int x, int y)
    {
        return new Vector3(x * Cell + Cell * 0.5f, 0.9f, y * Cell + Cell * 0.5f);
    }

    public static bool WorldToCell(Vector3 p, out int x, out int y)
    {
        EnsureGrid();
        x = Mathf.Clamp(Mathf.RoundToInt((p.x - Cell * 0.5f) / Cell), 0, GridW - 1);
        y = Mathf.Clamp(Mathf.RoundToInt((p.z - Cell * 0.5f) / Cell), 0, GridH - 1);
        return open[x, y];
    }

    static void EnsureGrid()
    {
        if (open != null) return;
        open = new bool[GridW, GridH];
        for (int x = 0; x < GridW; x++)
        {
            for (int y = 0; y < GridH; y++)
            {
                Vector3 p = CellCenter(x, y);
                open[x, y] = !BlockedAt(new Vector3(p.x, 1.15f, p.z), 0.45f);
            }
        }
        dist = new int[GridW, GridH];
    }
    /// <summary>只把静态障碍算作阻挡；玩家与追猎者的 Collider 不算墙。</summary>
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
            return true;
        }
        return false;
    }

    /// <summary>静态可走格表（33×33、cell=2），首次访问时扫描场景。</summary>
    public static bool[,] OpenGrid
    {
        get { EnsureGrid(); return open; }
    }


    /// <summary>地图被打环修改后调用：清掉静态网格缓存，下次访问重新扫描。</summary>
    public static void ResetGrid()
    {
        open = null;
        dist = null;
        nextRebuild = 0f;
    }

    /// <summary>GameManager 每帧调一次即可；内部 0.3s 节流，两只追猎者共用。</summary>
    public static void RebuildFieldIfNeeded(Vector3 targetPos)
    {
        if (Time.time < nextRebuild) return;
        nextRebuild = Time.time + 0.3f;
        RebuildField(targetPos);
    }

    public static void RebuildField(Vector3 targetPos)
    {
        EnsureGrid();

        int tx, ty;
        bool ok = WorldToCell(targetPos, out tx, out ty);
        if (!ok)
        {
            // 目标格被墙占了（理论上不该发生），找最近的开格
            int best = int.MaxValue;
            int bx = tx, by = ty;
            for (int r = 1; r <= 4; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dy = -r; dy <= r; dy++)
                    {
                        int nx = tx + dx;
                        int ny = ty + dy;
                        if (nx < 0 || ny < 0 || nx >= GridW || ny >= GridH) continue;
                        if (!open[nx, ny]) continue;
                        int d2 = dx * dx + dy * dy;
                        if (d2 < best) { best = d2; bx = nx; by = ny; }
                    }
                }
                if (best != int.MaxValue) break;
            }
            tx = bx; ty = by;
        }

        for (int x = 0; x < GridW; x++)
            for (int y = 0; y < GridH; y++)
                dist[x, y] = -1;

        Queue<int> q = new Queue<int>();
        dist[tx, ty] = 0;
        q.Enqueue(tx * GridH + ty);
        while (q.Count > 0)
        {
            int id = q.Dequeue();
            int cx = id / GridH;
            int cy = id % GridH;
            for (int i = 0; i < 4; i++)
            {
                int nx = cx + DX[i];
                int ny = cy + DY[i];
                if (nx < 0 || ny < 0 || nx >= GridW || ny >= GridH) continue;
                if (!open[nx, ny]) continue;
                if (dist[nx, ny] >= 0) continue;
                dist[nx, ny] = dist[cx, cy] + 1;
                q.Enqueue(nx * GridH + ny);
            }
        }
    }

    // =====================================================================
    // 生成
    // =====================================================================
    public static MazeChaser Spawn(Transform parent, Vector3 pos, Transform target, MazeGameManager game)
    {
        GameObject go = new GameObject("Chaser");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, 0.9f, pos.z);
        MazeChaser c = go.AddComponent<MazeChaser>();
        c.target = target;
        c.game = game;
        c.BuildVisual();
        return c;
    }

    void BuildVisual()
    {
        bobPhase = Random.Range(0f, 10f);

        // 红色胶囊身体（胶囊自带 Collider，必须拆）
        GameObject bodyGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        bodyGo.name = "Body";
        Destroy(bodyGo.GetComponent<Collider>());
        bodyGo.transform.SetParent(transform, false);
        bodyGo.transform.localPosition = Vector3.zero;
        bodyGo.transform.localScale = new Vector3(1.05f, 1.15f, 1.05f);
        body = bodyGo.transform;
        bodyMat = new Material(UnlitShader());
        bodyMat.color = new Color(0.78f, 0.10f, 0.14f);
        bodyGo.GetComponent<Renderer>().sharedMaterial = bodyMat;

        // 两只发光眼
        eyeMat = new Material(UnlitShader());
        eyeMat.color = new Color(1f, 0.86f, 0.25f);
        for (int i = 0; i < 2; i++)
        {
            GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            eye.name = "Eye" + i;
            Destroy(eye.GetComponent<Collider>());
            eye.transform.SetParent(transform, false);
            eye.transform.localPosition = new Vector3(i == 0 ? -0.24f : 0.24f, 0.52f, 0.52f);
            eye.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
            eye.GetComponent<Renderer>().sharedMaterial = eyeMat;
        }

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
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.85f, 0f, Mathf.Sin(a) * 0.85f));
        }

        // 陷阱枷锁环：平时隐藏，被陷阱锁住时出现（锯齿环，和追猎者脚下的红环区分）
        GameObject snareGo = new GameObject("SnareRing");
        snareGo.transform.SetParent(transform, false);
        snareGo.transform.localPosition = new Vector3(0f, -0.58f, 0f);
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
            float r = (i % 2 == 0) ? 0.98f : 0.74f;
            sr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
        }
        snareGo.SetActive(false);

        // 锥形视野（纯视觉；追猎者实际仍靠流场寻路，不依赖这个锥）
        vision = VisionCone.Attach(gameObject, 30f, 11f, new Color(1f, 0.45f, 0.16f), 1.15f);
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
    void Update()
    {
        if (target == null) return;
        if (game != null && !game.IsPlaying) return;

        float dt = Time.deltaTime;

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
            if (bodyMat != null) bodyMat.color = new Color(0.55f, 0.07f, 0.10f);
            if (StunTimer <= 0f)
            {
                transform.position = stunAnchor;
                if (bodyMat != null) bodyMat.color = new Color(0.78f, 0.10f, 0.14f);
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
            if (bodyMat != null) bodyMat.color = new Color(0.72f, 0.30f, 0.06f);
            if (snareTimer <= 0f)
            {
                transform.position = snareAnchor;
                if (snareT != null) snareT.gameObject.SetActive(false);
                if (bodyMat != null) bodyMat.color = new Color(0.78f, 0.10f, 0.14f);
                if (vision != null) vision.SetDim(false);
            }
            return;
        }

        // ---- 瀵昏矾 ----
        int cx, cy;
        bool inOpen = WorldToCell(transform.position, out cx, out cy);

        Vector3 waypoint;
        int myDist;
        if (!inOpen || dist == null)
        {
            waypoint = target.position;          // 掉进墙里就直线硬追
        }
        else
        {
            myDist = dist[cx, cy];
            if (myDist <= 1)
            {
                waypoint = target.position;      // 同格/邻格：直接冲玩家
            }
            else
            {
                int bestD = myDist;
                int bx = cx, by = cy;
                for (int i = 0; i < 4; i++)
                {
                    int nx = cx + DX[i];
                    int ny = cy + DY[i];
                    if (nx < 0 || ny < 0 || nx >= GridW || ny >= GridH) continue;
                    if (!open[nx, ny]) continue;
                    int d = dist[nx, ny];
                    if (d >= 0 && d < bestD) { bestD = d; bx = nx; by = ny; }
                }
                waypoint = (bestD < myDist) ? CellCenter(bx, by) : CellCenter(cx, cy);
            }
        }

        Vector3 dir = waypoint - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.0001f)
        {
            dir.Normalize();
            Vector3 next = transform.position + dir * moveSpeed * dt;
            next.y = baseY + Mathf.Sin(Time.time * 6f + bobPhase) * 0.04f;
            transform.position = next;

            Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * dt);
        }

        // 环缓慢旋转，增加存在感
        if (ringT != null) ringT.Rotate(0f, 40f * dt, 0f, Space.Self);
    }

    /// <summary>踩中陷阱：原地锁住，期间不寻路、不扑击。</summary>
    public void Snare(float seconds)
    {
        if (seconds <= 0f) return;
        snareTimer = seconds;
        snareTotal = Mathf.Max(0.01f, seconds);
        snareAnchor = transform.position;
        if (snareT != null) snareT.gameObject.SetActive(true);
        if (vision != null) vision.SetDim(true);
    }

    /// <summary>命中玩家后调用：原地停顿 + 抖动 + 扑击动画。</summary>
    public void Stun(float seconds, Vector3 hitDir)
    {
        StunTimer = seconds;
        if (vision != null) vision.SetDim(true);
        stunTotal = Mathf.Max(0.01f, seconds);
        stunAnchor = transform.position;
        Vector3 d = new Vector3(hitDir.x, 0f, hitDir.z);
        if (d.sqrMagnitude < 0.0001f) d = transform.forward;
        d.Normalize();

        lungeFrom = transform.position;
        lungeTo = transform.position + d * 0.9f;
        lungeDur = 0.22f;
        lungeTimer = lungeDur;
    }

    /// <summary>每局开始时放到新位置，清掉暂停/动画状态。</summary>
    public void ResetTo(Vector3 pos)
    {
        StunTimer = 0f;
        lungeTimer = 0f;
        snareTimer = 0f;
        if (snareT != null) snareT.gameObject.SetActive(false);
        transform.position = new Vector3(pos.x, 0.9f, pos.z);
        transform.rotation = Quaternion.identity;
        if (bodyMat != null) bodyMat.color = new Color(0.78f, 0.10f, 0.14f);
        if (vision != null) vision.SetDim(false);
    }
}
