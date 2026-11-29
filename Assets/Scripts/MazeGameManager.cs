using System.Collections.Generic;
using UnityEngine;

public class MazeGameManager : MonoBehaviour
{
    public enum LoseCause { None, Timeout, Caught }

    public MazePlayerController player;
    public Transform exitMarker;
    public Material coinMaterial;

    public float startTime = 120f;
    public float coinBonus = 10f;
    public float coinStaminaRestore = 40f;
    public int coinCount = 30;
    public float coinPickupRadius = 0.9f;

    public int gridW = 33;
    public int gridH = 33;
    public float cell = 2f;
    public float spawnMinFrac = 0.35f;
    
    [Header("出口")]
    public float exitPathMin = 45f;
    public float exitPathMax = 70f;
    public float exitRepeatMinDist = 14f;
public float spawnMaxFrac = 0.85f;

    [Header("地图结构")]
    public int loopDoorCount = 40;
    public float loopDoorMinSpacing = 4f;

    public int playerHearts = 3;
    [Tooltip("每局生成的追猎者数量")]
    public int chaserCount = 1;
    public float chaserSpeed = 7.5f;
    public float chaserHitRadius = 1.15f;
    public float chaserStunSeconds = 2f;
    public float hurtInvuln = 0.8f;
    public float knockbackDistance = 2f;
    public float chaserSpawnMinPlayerDist = 24f;
    public float chaserSpawnMinChaserDist = 16f;
    [Header("传送门")]
    public float portalRadius = 1.6f;
    public float portalCooldown = 1.1f;
    public float portalMinTravel = 14f;
    public float portalSafeFromChaser = 10f;
    public int portalCount = 3;
    public float portalMinSpacing = 15f;

    [Header("陷阱")]
    [Tooltip("每局生成的陷阱数量")]
    public int trapCount = 5;
    [Tooltip("长按 F 激活所需的秒数")]
    public float trapArmHoldSeconds = 1.2f;
    [Tooltip("追猎者踩中后定身的秒数")]
    public float trapRootSeconds = 3f;
    [Tooltip("陷阱失效后恢复为未激活所需的秒数")]
    public float trapRecoverSeconds = 18f;
    [Tooltip("追猎者进入这个半径即触发")]
    public float trapTriggerRadius = 1.05f;
    [Tooltip("玩家可以交互的半径")]
    public float trapInteractRadius = 2.2f;
    [Tooltip("陷阱之间的最小间距")]
    public float trapMinSpacing = 6f;

    [Header("逃生者技能")]
    [Tooltip("吃满几枚金币填满能量槽")]
    public int abilityCharges = 3;
    [Tooltip("技能1：体力锁定在上限的秒数")]
    public float skillStaminaLockSeconds = 6f;
    [Tooltip("技能2：无敌秒数")]
    public float skillInvulnSeconds = 4f;
    [Tooltip("技能3：穿墙最长秒数（兜底防卡墙）")]
    public float skillPhaseMaxSeconds = 4f;
    [Tooltip("技能3：穿墙移动速度")]
    public float skillPhaseSpeed = 8f;


    public float TimeLeft { get; private set; }
    public float Elapsed { get; private set; }
    public int CoinsCollected { get; private set; }
    public int Hearts { get; private set; }
    public bool IsPlaying { get; private set; }
    public bool HasLost { get; private set; }
    public bool HasWon { get; private set; }
    public LoseCause LoseReason { get; private set; }
    public float AbilityCharge01 { get { return abilityCharge01; } }
    public bool AbilityFull { get { return abilityCharge01 >= 0.999f; } }
    public float SkillInvulnLeft { get { return Mathf.Max(0f, skillInvulnTimer); } }

    private Transform coinRoot;
    private Transform chaserRoot;
    private readonly List<Transform> coins = new List<Transform>();
    private readonly List<MazeChaser> chasers = new List<MazeChaser>();

    MazeAudio mazeAudio;
    Texture2D fearTex;
    private Vector3 exitPos;
    private Vector3 startPos;
    private Font uiFont;
    private GUIStyle bigStyle;
    private GUIStyle smallStyle;
    private GUIStyle centerStyle;
    private GUIStyle heartStyle;
    private Texture2D white;
    private float pickupFlash;
    private float respawnTimer;
    private float invulnTimer;
    private float hitFlash;
    private float heartShake;
    private float hurtFloat;
    private MaterialPropertyBlock playerBlock;
    private Renderer playerRenderer;
    private bool playerTintOn;
    private SurvivorRig survivorRig;
    private bool uiReady;
    private bool mazeBraided;
    private int braidedDoors;
    private int braidedDeadEnds;
    private Vector3 lastExitPos = new Vector3(-999f, 0f, -999f);

    class PortalFx
    {
        public Transform root;
        public Transform glow;
        public Transform ring;
        public Transform ring2;
        public LineRenderer pulse;
        public Transform[] orbs;
        public Transform[] motes;
        public Color color;
        public float phase;
    }

    Transform portalRoot;
    readonly List<Vector3> portalPositions = new List<Vector3>();
    readonly List<PortalFx> portalFx = new List<PortalFx>();
    PortalFx exitFx;
    float portalCooldownTimer;
    float portalFlash;
    float portalFxTimer;
    bool portalInRange;

    Transform trapRoot;
    readonly List<MazeTrap> traps = new List<MazeTrap>();
    MazeTrap trapNear;
    float trapHoldTimer;
    float trapTriggerFlash;

    private GUIStyle skillStyle;
    float abilityCharge01;
    float skillInvulnTimer;
    bool phaseSawWall;
    int phaseStartCx;
    int phaseStartCy;
    float phaseFlash;
    float skillToast;
    string skillToastText = "";


    void Awake()
    {
        white = new Texture2D(1, 1);
        white.SetPixel(0, 0, Color.white);
        white.Apply();
    }

    void Start()
    {
        if (player != null) startPos = player.transform.position;

        if (exitMarker != null)
        {
            Collider ec = exitMarker.GetComponent<Collider>();
            if (ec != null) ec.enabled = false;
        }

        BraidMaze();
        MazeChaser.ResetGrid();
        StartNewGame();
    }

void StartNewGame()
    {
        HasLost = false;
        HasWon = false;
        IsPlaying = true;
        LoseReason = LoseCause.None;
        TimeLeft = startTime;
        Elapsed = 0f;
        CoinsCollected = 0;
        Hearts = playerHearts;
        pickupFlash = 0f;
        respawnTimer = 0f;
        invulnTimer = 0f;
        hitFlash = 0f;
        heartShake = 0f;
        hurtFloat = 0f;
        abilityCharge01 = 0f;
        skillInvulnTimer = 0f;
        phaseSawWall = false;
        phaseFlash = 0f;
        skillToast = 0f;
        skillToastText = "";

        Vector3 spawn = startPos;
        if (player != null)
        {
            player.controllable = true;
            spawn = PickSpawnCell();
            Quaternion facing = Quaternion.Euler(0f, Random.Range(0, 4) * 90f, 0f);
            player.SetStart(spawn, facing);
            startPos = spawn;
        }

        PickExit(spawn);

        SpawnChasers();
        EnsureAudio();
        skillToast = 5f;
        skillToastText = "走路很轻；冲刺会把它引过来";
        if (chasers.Count > 0) MazeChaser.RebuildField(chasers[0].FieldTarget);
        else if (player != null) MazeChaser.RebuildField(player.transform.position);

        RebuildCoins();
        EnsurePortals();
        BuildTraps();
        portalCooldownTimer = 0.6f;
        portalFlash = 0f;
        portalFxTimer = 0f;
        portalInRange = false;

        SetPlayerTint(Color.white, 0f);
    }

    int[,] exitDistField;

    int[,] BuildDistanceFrom(int sx, int sy)
    {
        bool[,] open = MazeChaser.OpenGrid;
        int[,] d = new int[gridW, gridH];
        for (int x = 0; x < gridW; x++)
            for (int y = 0; y < gridH; y++)
                d[x, y] = -1;

        Queue<int> q = new Queue<int>();
        d[sx, sy] = 0;
        q.Enqueue(sx * gridH + sy);
        int[] dxs = new int[] { 1, -1, 0, 0 };
        int[] dys = new int[] { 0, 0, 1, -1 };
        while (q.Count > 0)
        {
            int id = q.Dequeue();
            int cx = id / gridH;
            int cy = id % gridH;
            for (int i = 0; i < 4; i++)
            {
                int nx = cx + dxs[i];
                int ny = cy + dys[i];
                if (nx < 0 || ny < 0 || nx >= gridW || ny >= gridH) continue;
                if (!open[nx, ny]) continue;
                if (d[nx, ny] >= 0) continue;
                d[nx, ny] = d[cx, cy] + 1;
                q.Enqueue(nx * gridH + ny);
            }
        }
        return d;
    }

    float PathDistanceToExit()
    {
        if (player == null) return 0f;
        if (exitDistField == null) return Vector3.Distance(player.transform.position, exitPos);
        Vector3 p = player.transform.position;
        int px = Mathf.Clamp(Mathf.RoundToInt((p.x - cell * 0.5f) / cell), 0, gridW - 1);
        int py = Mathf.Clamp(Mathf.RoundToInt((p.z - cell * 0.5f) / cell), 0, gridH - 1);
        int d = exitDistField[px, py];
        if (d < 0) return Vector3.Distance(p, exitPos);
        return d * cell;
    }

    // ===== 出口 =====
void PickExit(Vector3 spawnWorld)
    {
        bool[,] open = MazeChaser.OpenGrid;

        int sx = Mathf.Clamp(Mathf.RoundToInt((spawnWorld.x - cell * 0.5f) / cell), 0, gridW - 1);
        int sy = Mathf.Clamp(Mathf.RoundToInt((spawnWorld.z - cell * 0.5f) / cell), 0, gridH - 1);
        if (!open[sx, sy])
        {
            bool found = false;
            for (int r = 1; r <= 4 && !found; r++)
            {
                for (int dx = -r; dx <= r && !found; dx++)
                {
                    for (int dy = -r; dy <= r && !found; dy++)
                    {
                        int nx = sx + dx, ny = sy + dy;
                        if (nx < 0 || ny < 0 || nx >= gridW || ny >= gridH) continue;
                        if (open[nx, ny]) { sx = nx; sy = ny; found = true; }
                    }
                }
            }
            if (!found) return;
        }

        int[,] dist = new int[gridW, gridH];
        for (int x = 0; x < gridW; x++)
            for (int y = 0; y < gridH; y++)
                dist[x, y] = -1;

        Queue<int> q = new Queue<int>();
        dist[sx, sy] = 0;
        q.Enqueue(sx * gridH + sy);
        int[] dxs = new int[] { 1, -1, 0, 0 };
        int[] dys = new int[] { 0, 0, 1, -1 };
        while (q.Count > 0)
        {
            int id = q.Dequeue();
            int cx = id / gridH;
            int cy = id % gridH;
            for (int i = 0; i < 4; i++)
            {
                int nx = cx + dxs[i];
                int ny = cy + dys[i];
                if (nx < 0 || ny < 0 || nx >= gridW || ny >= gridH) continue;
                if (!open[nx, ny]) continue;
                if (dist[nx, ny] >= 0) continue;
                dist[nx, ny] = dist[cx, cy] + 1;
                q.Enqueue(nx * gridH + ny);
            }
        }

        float minPath = Mathf.Max(0f, exitPathMin);
        float maxPath = Mathf.Max(minPath + cell, exitPathMax);
        float repeatDist = Mathf.Max(0f, exitRepeatMinDist);

        List<int> pool = new List<int>();
        List<int> inBand = new List<int>();
        for (int x = 1; x < gridW - 1; x++)
        {
            for (int y = 1; y < gridH - 1; y++)
            {
                if (!open[x, y] || dist[x, y] < 0) continue;
                float path = dist[x, y] * cell;
                if (path < minPath || path > maxPath) continue;
                inBand.Add(x * gridH + y);
                Vector3 c = CellCenter(x, y);
                if (Vector3.Distance(c, lastExitPos) < repeatDist) continue;
                pool.Add(x * gridH + y);
            }
        }

        if (pool.Count == 0 && inBand.Count > 0) pool = inBand;
        if (pool.Count == 0)
        {
            float wideMax = maxPath * 1.5f;
            for (int x = 1; x < gridW - 1; x++)
            {
                for (int y = 1; y < gridH - 1; y++)
                {
                    if (!open[x, y] || dist[x, y] < 0) continue;
                    float path = dist[x, y] * cell;
                    if (path >= minPath * 0.6f && path <= wideMax) pool.Add(x * gridH + y);
                }
            }
        }
        if (pool.Count == 0)
        {
            int best = -1, bx = -1, by = -1;
            for (int x = 1; x < gridW - 1; x++)
            {
                for (int y = 1; y < gridH - 1; y++)
                {
                    if (dist[x, y] > best) { best = dist[x, y]; bx = x; by = y; }
                }
            }
            if (bx < 0) return;
            pool.Add(bx * gridH + by);
        }

        int pick = pool[Random.Range(0, pool.Count)];
        int ex = pick / gridH;
        int ey = pick % gridH;
        exitPos = new Vector3(ex * cell + cell * 0.5f, 0.06f, ey * cell + cell * 0.5f);
        lastExitPos = exitPos;
        exitDistField = BuildDistanceFrom(ex, ey);
        if (exitMarker != null) exitMarker.position = exitPos;
        BuildExitFx();
        Debug.Log(string.Format("[Maze] 出口：路径 {0:F1} 米，格 ({1},{2})", dist[ex, ey] * cell, ex, ey));
    }

Vector3 PickSpawnCell()
    {
        bool[,] open = MazeChaser.OpenGrid;
        List<int> pool = new List<int>();
        for (int x = 2; x < gridW - 2; x++)
            for (int y = 2; y < gridH - 2; y++)
                if (open[x, y]) pool.Add(x * gridH + y);

        if (pool.Count == 0)
        {
            for (int x = 1; x < gridW - 1; x++)
                for (int y = 1; y < gridH - 1; y++)
                    if (open[x, y]) pool.Add(x * gridH + y);
        }
        if (pool.Count == 0) return startPos;

        int pick = pool[Random.Range(0, pool.Count)];
        return CellCenter(pick / gridH, pick % gridH);
    }


    // ===== 出口光效：绿色高光柱，越出墙顶，远处即可看见 =====
    // ===== 出口光效：贴地一圈淡绿光晕，不挡视野、不立柱子 =====
    void BuildExitFx()
    {
        if (exitMarker == null) return;

        Transform fxParent = exitMarker.parent != null ? exitMarker.parent : exitMarker;
        Transform old = fxParent.Find("ExitFx");
        if (old != null)
        {
            old.name = "ExitFx_old";
            Destroy(old.gameObject);
        }
        Transform legacy = fxParent.Find("ExitBeam");
        if (legacy != null) Destroy(legacy.gameObject);

        GameObject root = new GameObject("ExitFx");
        root.transform.SetParent(fxParent, true);
        root.transform.position = exitMarker.position;
        root.transform.rotation = Quaternion.identity;

        Color green = new Color(0.6f, 1f, 0.66f);

        PortalFx fx = new PortalFx();
        fx.root = root.transform;
        fx.color = green;
        fx.phase = 0f;
        fx.glow = MakeGroundGlow("ExitGlow", root.transform, 4.2f, green, 0.5f).transform;
        fx.ring = MakeGuideRing(root.transform, new Vector3(0f, 0.2f, 0f), 1.55f, green, 0.09f, 64);
        fx.ring2 = MakeArcRing(root.transform, new Vector3(0f, 0.21f, 0f), 1.02f, green, 0.06f, 48);
        fx.pulse = MakePulseRing(root.transform, green, 0.5f).GetComponent<LineRenderer>();
        fx.orbs = new Transform[5];
        for (int i = 0; i < fx.orbs.Length; i++) fx.orbs[i] = MakeOrb(root.transform, green, 0.16f, "ExitOrb" + i);
        fx.motes = new Transform[4];
        for (int i = 0; i < fx.motes.Length; i++) fx.motes[i] = MakeOrb(root.transform, green, 0.11f, "ExitMote" + i);

        GameObject lampGo = new GameObject("ExitLight");
        lampGo.transform.SetParent(root.transform, false);
        lampGo.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        Light lamp = lampGo.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = green;
        lamp.range = 8f;
        lamp.intensity = 0.9f;
        lamp.shadows = LightShadows.None;

        exitFx = fx;
    }

    void AnimateExitFx()
    {
        if (exitFx == null || exitFx.root == null) return;
        AnimateRig(exitFx, Time.time, 4.2f, 1.42f, 2.8f, 0.55f);
    }

    Transform MakeGuideRing(Transform parent, Vector3 localPos, float radius, Color color, float width, int segs)
    {
        GameObject go = new GameObject("GuideRing");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = segs;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.numCapVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.sharedMaterial = MakeAdditiveMaterial(null, new Color(color.r, color.g, color.b, 0.65f));
        for (int i = 0; i < segs; i++)
        {
            float ang = (float)i / segs * Mathf.PI * 2f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(ang) * radius, Mathf.Sin(ang) * radius, 0f));
        }
        return go.transform;
    }

    Transform MakeArcRing(Transform parent, Vector3 localPos, float radius, Color color, float width, int segs)
    {
        GameObject go = new GameObject("ArcRing");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = false;
        lr.positionCount = segs + 1;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.numCapVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.sharedMaterial = MakeAdditiveMaterial(null, new Color(color.r, color.g, color.b, 0.8f));
        for (int i = 0; i <= segs; i++)
        {
            float ang = Mathf.PI * (float)i / segs;
            lr.SetPosition(i, new Vector3(Mathf.Cos(ang) * radius, Mathf.Sin(ang) * radius, 0f));
        }
        return go.transform;
    }

    Transform MakePulseRing(Transform parent, Color color, float width)
    {
        GameObject go = new GameObject("PulseRing");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0.19f, 0f);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = new Vector3(0.5f, 0.5f, 1f);

        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = 64;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.sharedMaterial = MakeAdditiveMaterial(null, color);
        for (int i = 0; i < 64; i++)
        {
            float ang = (float)i / 64f * Mathf.PI * 2f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f));
        }
        return go.transform;
    }

    Transform MakeOrb(Transform parent, Color color, float size, string name)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localScale = new Vector3(size, size, size);
        StripCollider(go);
        Renderer r = go.GetComponent<Renderer>();
        if (r != null)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = MakeAdditiveMaterial(null, new Color(color.r, color.g, color.b, 0.9f));
        }
        return go.transform;
    }

    void AnimateRig(PortalFx fx, float t, float glowD, float orbR, float pulsePeriod, float pulseAlpha)
    {
        Color color = fx.color;
        if (fx.glow != null)
        {
            float p = 1f + Mathf.Sin(t * 1.7f + fx.phase) * 0.07f;
            fx.glow.localScale = new Vector3(glowD * p, glowD * p, 1f);
        }
        if (fx.ring != null)
        {
            float rp = 1f + Mathf.Sin(t * 2.3f + fx.phase) * 0.04f;
            fx.ring.localScale = new Vector3(rp, rp, 1f);
        }
        if (fx.ring2 != null)
        {
            float spin = (t * 52f + fx.phase * 12f) % 360f;
            fx.ring2.localRotation = Quaternion.Euler(90f, 0f, spin);
        }
        if (fx.pulse != null)
        {
            float pt = Mathf.Repeat(t / pulsePeriod + fx.phase * 0.13f, 1f);
            float pr = Mathf.Lerp(0.55f, 2.75f, pt);
            fx.pulse.transform.localScale = new Vector3(pr, pr, 1f);
            Color c = color;
            c.a = (1f - pt) * pulseAlpha;
            fx.pulse.material.SetColor("_Color", c);
        }
        if (fx.orbs != null)
        {
            for (int i = 0; i < fx.orbs.Length; i++)
            {
                if (fx.orbs[i] == null) continue;
                float a = t * 1.25f + i * Mathf.PI * 2f / fx.orbs.Length + fx.phase;
                fx.orbs[i].localPosition = new Vector3(Mathf.Cos(a) * orbR, 0.24f, Mathf.Sin(a) * orbR);
            }
        }
        if (fx.motes != null)
        {
            for (int i = 0; i < fx.motes.Length; i++)
            {
                if (fx.motes[i] == null) continue;
                float q = Mathf.Repeat(t / 2.2f + i * 0.27f + fx.phase * 0.1f, 1f);
                float ang = i * 1.9f + t * 0.5f;
                fx.motes[i].localPosition = new Vector3(Mathf.Cos(ang) * 0.55f, 0.25f + q * 1.2f, Mathf.Sin(ang) * 0.55f);
                float ms = 0.11f * (1f - q);
                fx.motes[i].localScale = new Vector3(ms, ms, ms);
            }
        }
    }

    void StripCollider(GameObject go)
    {
        Collider c = go.GetComponent<Collider>();
        if (c != null) Destroy(c);
    }

    void SetGlow(GameObject go, Color baseColor, Color emission)
    {
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = MakeGlowMaterial(baseColor, emission);
    }

    static Texture2D radialGlowTex;

    static Texture2D GetRadialGlowTexture()
    {
        if (radialGlowTex != null) return radialGlowTex;
        const int n = 128;
        radialGlowTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        radialGlowTex.name = "RadialGlow";
        radialGlowTex.wrapMode = TextureWrapMode.Clamp;
        radialGlowTex.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                radialGlowTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        radialGlowTex.Apply();
        return radialGlowTex;
    }

    Material MakeAdditiveMaterial(Texture2D tex, Color color)
    {
        Shader sh = Shader.Find("Maze/GlowAdditive");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        Material m = new Material(sh);
        if (tex != null) m.mainTexture = tex;
        if (m.HasProperty("_Color")) m.color = color;
        return m;
    }

    GameObject MakeGroundGlow(string name, Transform parent, float diameter, Color color, float alpha)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0.18f, 0f);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = new Vector3(diameter, diameter, 1f);
        StripCollider(go);
        Renderer r = go.GetComponent<Renderer>();
        if (r != null)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = MakeAdditiveMaterial(GetRadialGlowTexture(), new Color(color.r, color.g, color.b, alpha));
        }
        return go;
    }


    // ===== 地图打环：把死路打通、在中段开捷径 =====
    void BraidMaze()
    {
        if (mazeBraided) return;
        mazeBraided = true;

        GameObject wallGo = GameObject.Find("MazeRoot/Walls");
        if (wallGo == null) return;
        Transform walls = wallGo.transform;

        bool[,] solid = new bool[gridW, gridH];
        GameObject[,] wallObjs = new GameObject[gridW, gridH];
        foreach (Transform t in walls)
        {
            int gx = Mathf.RoundToInt(t.position.x / cell - 0.5f);
            int gy = Mathf.RoundToInt(t.position.z / cell - 0.5f);
            if (gx < 0 || gy < 0 || gx >= gridW || gy >= gridH) continue;
            solid[gx, gy] = true;
            wallObjs[gx, gy] = t.gameObject;
        }

        FillBorderHole(31, 32, wallObjs, solid, walls);
        FillBorderHole(1, 0, wallObjs, solid, walls);

        bool[,] open = new bool[gridW, gridH];
        for (int x = 0; x < gridW; x++)
            for (int y = 0; y < gridH; y++)
                open[x, y] = !solid[x, y];

        int[] dx = { 1, -1, 0, 0 };
        int[] dy = { 0, 0, 1, -1 };

        List<int> cand = new List<int>();
        for (int x = 1; x < gridW - 1; x++)
        {
            for (int y = 1; y < gridH - 1; y++)
            {
                if (open[x, y]) continue;
                int n = 0;
                for (int i = 0; i < 4; i++)
                {
                    int nx = x + dx[i];
                    int ny = y + dy[i];
                    if (nx < 0 || ny < 0 || nx >= gridW || ny >= gridH) continue;
                    if (open[nx, ny]) n++;
                }
                if (n >= 2) cand.Add(x * gridH + y);
            }
        }
        Shuffle(cand);

        List<int> doors = new List<int>();
        for (int i = 0; i < cand.Count && doors.Count < loopDoorCount; i++)
        {
            int id = cand[i];
            int x = id / gridH;
            int y = id % gridH;
            bool spaced = true;
            for (int k = 0; k < doors.Count; k++)
            {
                int ox = doors[k] / gridH;
                int oy = doors[k] % gridH;
                if (Mathf.Abs(ox - x) < loopDoorMinSpacing && Mathf.Abs(oy - y) < loopDoorMinSpacing)
                {
                    spaced = false;
                    break;
                }
            }
            if (!spaced) continue;
            open[x, y] = true;
            doors.Add(id);
        }

        for (int pass = 0; pass < 2; pass++)
        {
            for (int x = 1; x < gridW - 1; x++)
            {
                for (int y = 1; y < gridH - 1; y++)
                {
                    if (!open[x, y]) continue;
                    int n = 0;
                    for (int i = 0; i < 4; i++)
                    {
                        int nx = x + dx[i];
                        int ny = y + dy[i];
                        if (nx < 0 || ny < 0 || nx >= gridW || ny >= gridH) continue;
                        if (open[nx, ny]) n++;
                    }
                    if (n != 1) continue;

                    int chosen = -1;
                    int bestLinks = 0;
                    for (int i = 0; i < 4; i++)
                    {
                        int nx = x + dx[i];
                        int ny = y + dy[i];
                        if (nx <= 0 || ny <= 0 || nx >= gridW - 1 || ny >= gridH - 1) continue;
                        if (open[nx, ny]) continue;
                        int links = 0;
                        for (int j = 0; j < 4; j++)
                        {
                            int ax = nx + dx[j];
                            int ay = ny + dy[j];
                            if (ax < 0 || ay < 0 || ax >= gridW || ay >= gridH) continue;
                            if (open[ax, ay]) links++;
                        }
                        if (links < 2) continue;
                        if (links > bestLinks || (links == bestLinks && Random.value < 0.5f))
                        {
                            bestLinks = links;
                            chosen = nx * gridH + ny;
                        }
                    }
                    if (chosen < 0) continue;
                    int cx2 = chosen / gridH;
                    int cy2 = chosen % gridH;
                    open[cx2, cy2] = true;
                    doors.Add(chosen);
                }
            }
        }

        for (int i = 0; i < doors.Count; i++)
        {
            int x = doors[i] / gridH;
            int y = doors[i] % gridH;
            GameObject go = wallObjs[x, y];
            if (go != null) DestroyImmediate(go);
        }

        int deadEnds = 0;
        for (int x = 0; x < gridW; x++)
        {
            for (int y = 0; y < gridH; y++)
            {
                if (!open[x, y]) continue;
                int n = 0;
                for (int i = 0; i < 4; i++)
                {
                    int nx = x + dx[i];
                    int ny = y + dy[i];
                    if (nx < 0 || ny < 0 || nx >= gridW || ny >= gridH) continue;
                    if (open[nx, ny]) n++;
                }
                if (n <= 1) deadEnds++;
            }
        }
        braidedDoors = doors.Count;
        braidedDeadEnds = deadEnds;
    }

    void FillBorderHole(int gx, int gy, GameObject[,] wallObjs, bool[,] solid, Transform walls)
    {
        if (gx < 0 || gy < 0 || gx >= gridW || gy >= gridH) return;
        if (solid[gx, gy]) return;

        Material mat = null;
        if (walls.childCount > 0)
        {
            Renderer sample = walls.GetChild(0).GetComponent<Renderer>();
            if (sample != null) mat = sample.sharedMaterial;
        }

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "W_fill_" + gx + "_" + gy;
        go.transform.SetParent(walls, false);
        go.transform.position = new Vector3(gx * cell + cell * 0.5f, 1.25f, gy * cell + cell * 0.5f);
        go.transform.localScale = new Vector3(cell, 2.5f, cell);
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        solid[gx, gy] = true;
        wallObjs[gx, gy] = go;
    }

    void Shuffle(List<int> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            int t = list[i];
            list[i] = list[j];
            list[j] = t;
        }
    }

    // ===== 随机传送门 =====
    void EnsurePortals()
    {
        if (portalRoot == null)
        {
            BuildPortals();
            return;
        }
        for (int i = 0; i < portalPositions.Count; i++)
        {
            if (Vector3.Distance(portalPositions[i], exitPos) < 8f)
            {
                BuildPortals();
                return;
            }
            if (player != null && Vector3.Distance(portalPositions[i], player.transform.position) < 7f)
            {
                BuildPortals();
                return;
            }
        }
    }

    void BuildPortals()
    {
        if (portalRoot != null) Destroy(portalRoot.gameObject);
        portalPositions.Clear();
        portalFx.Clear();

        GameObject root = new GameObject("Portals");
        root.transform.SetParent(transform, false);
        portalRoot = root.transform;

        bool[,] open = MazeChaser.OpenGrid;
        Vector3 spawnPos = player != null ? player.transform.position : startPos;

        List<int> pool = new List<int>();
        for (int x = 1; x < gridW - 1; x++)
        {
            for (int y = 1; y < gridH - 1; y++)
            {
                if (!open[x, y]) continue;
                Vector3 c = CellCenter(x, y);
                if (Vector3.Distance(c, exitPos) < 8f) continue;
                if (Vector3.Distance(c, spawnPos) < 10f) continue;
                pool.Add(x * gridH + y);
            }
        }
        Shuffle(pool);

        int want = Mathf.Max(1, portalCount);
        float[] relax = { 1f, 0.7f, 0.45f, 0.3f };
        for (int ri = 0; ri < relax.Length && portalPositions.Count < want; ri++)
        {
            float sep = portalMinSpacing * relax[ri];
            for (int i = 0; i < pool.Count && portalPositions.Count < want; i++)
            {
                int id = pool[i];
                int x = id / gridH;
                int y = id % gridH;
                Vector3 c = CellCenter(x, y);

                bool ok = true;
                for (int k = 0; k < portalPositions.Count; k++)
                {
                    if (Vector3.Distance(portalPositions[k], c) < sep) { ok = false; break; }
                }
                if (!ok) continue;

                Vector3 pos = new Vector3(c.x, 0.06f, c.z);
                Vector3 inward = new Vector3(gridW * cell * 0.5f - c.x, 0f, gridH * cell * 0.5f - c.z);
                if (inward.sqrMagnitude < 0.01f) inward = Vector3.forward;
                portalPositions.Add(pos);
                PortalFx fx = MakePortalVisual(root.transform, pos, inward.normalized, portalPositions.Count - 1);
                portalFx.Add(fx);
            }
        }
    }

    PortalFx MakePortalVisual(Transform parent, Vector3 pos, Vector3 inward, int idx)
    {
        PortalFx fx = new PortalFx();

        GameObject go = new GameObject("Portal_" + idx);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        fx.root = go.transform;

        // 蓝紫色域，和出口的淡绿明确分开
        float mix = portalPositions.Count <= 1 ? 0f : (float)idx / (portalPositions.Count - 1);
        Color main = Color.Lerp(new Color(0.6f, 0.44f, 1f), new Color(0.48f, 0.36f, 0.98f), mix * 0.5f);
        fx.phase = idx * 1.9f;

        fx.color = main;
        fx.glow = MakeGroundGlow("PortalGlow", go.transform, 3.4f, main, 0.45f).transform;
        fx.ring = MakeGuideRing(go.transform, new Vector3(0f, 0.2f, 0f), 1.2f, main, 0.1f, 56);
        fx.ring2 = MakeArcRing(go.transform, new Vector3(0f, 0.21f, 0f), 0.86f, main, 0.06f, 44);
        fx.pulse = MakePulseRing(go.transform, main, 0.45f).GetComponent<LineRenderer>();
        fx.orbs = new Transform[6];
        for (int i = 0; i < fx.orbs.Length; i++) fx.orbs[i] = MakeOrb(go.transform, main, 0.14f, "PortalOrb" + i);
        fx.motes = new Transform[5];
        for (int i = 0; i < fx.motes.Length; i++) fx.motes[i] = MakeOrb(go.transform, main, 0.1f, "PortalMote" + i);

        GameObject lampGo = new GameObject("PortalLight");
        lampGo.transform.SetParent(go.transform, false);
        lampGo.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        Light lamp = lampGo.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = main;
        lamp.range = 6f;
        lamp.intensity = 0.75f;
        lamp.shadows = LightShadows.None;

        return fx;
    }

    Material MakeGlowMaterial(Color baseColor, Color emission)
    {
        return MakeGlowMaterial(baseColor, emission, baseColor.a);
    }

    Material MakeGlowMaterial(Color baseColor, Color emission, float alpha)
    {
        Shader sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Diffuse");
        Material m = new Material(sh);
        m.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emission);
        if (alpha < 0.999f)
        {
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_Mode", 3f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
        }
        return m;
    }

    void AnimatePortals()
    {
        if (portalFx.Count == 0) return;
        float t = Time.time;
        for (int i = 0; i < portalFx.Count; i++)
        {
            PortalFx fx = portalFx[i];
            if (fx == null || fx.root == null) continue;
            AnimateRig(fx, t, 3.4f, 1.12f, 2.3f, 0.5f);
        }
    }

    void CheckPortals()
    {
        portalInRange = false;
        if (!IsPlaying || player == null || portalPositions.Count == 0) return;

        Vector3 pp = player.transform.position;
        if (Mathf.Abs(pp.y - 0.1f) > 3.5f) return;

        bool inRange = false;
        for (int i = 0; i < portalPositions.Count; i++)
        {
            Vector3 pc = portalPositions[i];
            float dx = pc.x - pp.x;
            float dz = pc.z - pp.z;
            if (dx * dx + dz * dz <= portalRadius * portalRadius) { inRange = true; break; }
        }
        portalInRange = inRange;

        if (!inRange) return;
        if (portalCooldownTimer > 0f) return;
        if (Input.GetKeyDown(KeyCode.F)) TeleportPlayer(pp);
    }

    void TeleportPlayer(Vector3 from)
    {
        if (player == null) return;

        Vector3 dest = PickPortalDestination(from);
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.position = dest;
        if (cc != null) cc.enabled = true;

        portalCooldownTimer = portalCooldown;
        portalFlash = 0.65f;
        portalFxTimer = 1.2f;
        invulnTimer = Mathf.Max(invulnTimer, 0.7f);
        player.TriggerShake(0.4f, 0.22f);
        MazeChaser.RebuildField(dest);
    }

    Vector3 PickPortalDestination(Vector3 from)
    {
        bool[,] open = MazeChaser.OpenGrid;
        int gw = open.GetLength(0);
        int gh = open.GetLength(1);
        List<Vector3> pool = new List<Vector3>();

        for (int x = 1; x < gw - 1; x++)
        {
            for (int y = 1; y < gh - 1; y++)
            {
                if (!open[x, y]) continue;
                Vector3 c = CellCenter(x, y);
                if (Vector3.Distance(c, from) < portalMinTravel) continue;
                if (exitMarker != null && Vector3.Distance(c, exitPos) < 5f) continue;

                bool nearChaser = false;
                for (int i = 0; i < chasers.Count; i++)
                {
                    MazeChaser mc = chasers[i];
                    if (mc == null) continue;
                    if (Vector3.Distance(mc.transform.position, c) < portalSafeFromChaser) { nearChaser = true; break; }
                }
                if (nearChaser) continue;

                pool.Add(c);
            }
        }

        if (pool.Count == 0) pool.Add(PickRandomSpawn());
        return pool[Random.Range(0, pool.Count)];
    }

    // ===================== 陷阱 =====================
    // 每局重新铺一遍：随机开格、避开出口/出生点/传送门，间距不够时逐级放宽。
    static void ShuffleIds(List<int> ids)
    {
        for (int i = ids.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            int tmp = ids[i];
            ids[i] = ids[j];
            ids[j] = tmp;
        }
    }

    void BuildTraps()
    {
        if (trapRoot != null) Destroy(trapRoot.gameObject);
        trapRoot = null;
        traps.Clear();
        trapNear = null;
        trapHoldTimer = 0f;
        trapTriggerFlash = 0f;

        GameObject root = new GameObject("Traps");
        root.transform.SetParent(transform, false);
        trapRoot = root.transform;

        bool[,] open = MazeChaser.OpenGrid;
        Vector3 spawnPos = player != null ? player.transform.position : startPos;
        // 陷阱优先铺在“走廊格”（恰好两个开口）：追猎者被墙夹着走，踩中的概率最高。
        List<int> pool = new List<int>();
        List<int> spill = new List<int>();
        for (int x = 1; x < gridW - 1; x++)
        {
            for (int y = 1; y < gridH - 1; y++)
            {
                if (!open[x, y]) continue;
                Vector3 c = CellCenter(x, y);
                if (Vector3.Distance(c, exitPos) < 7f) continue;
                if (Vector3.Distance(c, spawnPos) < 6f) continue;

                bool nearPortal = false;
                for (int p = 0; p < portalPositions.Count; p++)
                {
                    if (Vector3.Distance(c, portalPositions[p]) < 5f) { nearPortal = true; break; }
                }
                if (nearPortal) continue;

                int openNb = (open[x - 1, y] ? 1 : 0) + (open[x + 1, y] ? 1 : 0)
                           + (open[x, y - 1] ? 1 : 0) + (open[x, y + 1] ? 1 : 0);
                if (openNb == 2) pool.Add(x * gridH + y);
                else spill.Add(x * gridH + y);
            }
        }

        ShuffleIds(pool);
        ShuffleIds(spill);
        pool.AddRange(spill);

        int want = Mathf.Max(1, trapCount);
        float[] relax = new float[] { 1f, 0.75f, 0.55f, 0.35f };
        for (int pass = 0; pass < relax.Length && traps.Count < want; pass++)
        {
            float minSep = trapMinSpacing * relax[pass];
            for (int i = 0; i < pool.Count && traps.Count < want; i++)
            {
                int id = pool[i];
                Vector3 c = CellCenter(id / gridH, id % gridH);

                bool ok = true;
                for (int k = 0; k < traps.Count; k++)
                {
                    if (traps[k] == null) continue;
                    if (Vector3.Distance(traps[k].Pos, c) < minSep) { ok = false; break; }
                }
                if (!ok) continue;

                traps.Add(MazeTrap.Create(root.transform, c, traps.Count));
            }
        }
    }

    void UpdateTraps()
    {
        float dt = Time.deltaTime;
        for (int i = 0; i < traps.Count; i++)
        {
            if (traps[i] != null) traps[i].Tick(dt);
        }

        trapNear = null;
        if (player == null) return;

        // 找脚边最近的一座陷阱
        Vector3 pp = player.transform.position;
        float best = trapInteractRadius * trapInteractRadius;
        for (int i = 0; i < traps.Count; i++)
        {
            MazeTrap t = traps[i];
            if (t == null) continue;
            float dx = t.Pos.x - pp.x;
            float dz = t.Pos.z - pp.z;
            float d2 = dx * dx + dz * dz;
            if (d2 <= best)
            {
                best = d2;
                trapNear = t;
            }
        }

        // 长按 F 激活（站在传送门上时让传送门优先）
        bool canArm = trapNear != null && trapNear.State == MazeTrap.TrapState.Inactive && !portalInRange;
        bool holdF = Input.GetKey(KeyCode.F) || Input.GetKey(KeyCode.E);
        if (canArm)
        {
            if (holdF)
            {
                trapHoldTimer = Mathf.Min(trapArmHoldSeconds, trapHoldTimer + Time.unscaledDeltaTime);
                if (trapHoldTimer >= trapArmHoldSeconds)
                {
                    trapNear.Arm();
                    if (player != null) player.TrapArmSnap();
                    trapHoldTimer = 0f;
                    ShowSkillToast("陷阱已激活 · 追猎者踩中会定身 " + trapRootSeconds.ToString("0.#") + " 秒", 1.6f);
                    Debug.Log("[Trap] armed " + trapNear.name);
                }
            }
            else
            {
                // 松手后快速回退，但不清零；焦点抖动一下不至于把进度吞掉
                trapHoldTimer = Mathf.Max(0f, trapHoldTimer - Time.unscaledDeltaTime * 4f);
            }

            if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.E))
                Debug.Log("[Trap] key down near=" + trapNear.name + " dist=" + Mathf.Sqrt(best).ToString("0.00"));
        }
        else
        {
            trapHoldTimer = 0f;
            if (Input.GetKeyDown(KeyCode.F))
                Debug.Log("[Trap] F down but canArm=false near=" + (trapNear == null ? "null" : trapNear.State.ToString()) + " portalInRange=" + portalInRange);
        }

        // 按住 F 蹲下去操作机关；一激活就起身，靠 TrapArmSnap 补拍一下按下去。
        if (player != null) player.SetTrapInteracting(canArm && holdF);

        CheckTrapTriggers();
    }

    // 已激活的陷阱每座只锁一只追猎者、只触发一次，触发后进入复位倒计时。
    void CheckTrapTriggers()
    {
        if (chasers.Count == 0) return;
        float triggerR2 = trapTriggerRadius * trapTriggerRadius;

        for (int i = 0; i < traps.Count; i++)
        {
            MazeTrap t = traps[i];
            if (t == null || t.State != MazeTrap.TrapState.Armed) continue;

            for (int c = 0; c < chasers.Count; c++)
            {
                MazeChaser ch = chasers[c];
                if (ch == null) continue;
                // 已经被电晕、或正被别的陷阱锁住的追猎者不触发新陷阱，避免白白浪费一座。
                if (ch.IsStunned || ch.IsSnared) continue;

                float dx = ch.transform.position.x - t.Pos.x;
                float dz = ch.transform.position.z - t.Pos.z;
                if (dx * dx + dz * dz > triggerR2) continue;

                t.Trigger(trapRecoverSeconds);
                ch.Snare(trapRootSeconds);
                trapTriggerFlash = 0.55f;
                ShowSkillToast("陷阱触发 · 追猎者被锁住 " + trapRootSeconds.ToString("0.#") + " 秒", 1.8f);
                break;
            }
        }
    }
    void SpawnChasers()
    {
        chasers.Clear();
        if (chaserRoot != null) Destroy(chaserRoot.gameObject);
        chaserRoot = null;
        if (player == null) return;

        GameObject root = new GameObject("Chasers");
        root.transform.SetParent(transform, false);
        chaserRoot = root.transform;

        bool[,] open = MazeChaser.OpenGrid;
        List<Vector3> pool = new List<Vector3>();
        for (int x = 0; x < gridW; x++)
            for (int y = 0; y < gridH; y++)
                if (open[x, y]) pool.Add(CellCenter(x, y));
        if (pool.Count == 0) return;

        Vector3 pPos = player.transform.position;
        List<Vector3> chosen = new List<Vector3>();
        float[] relax = new float[] { 1f, 0.75f, 0.5f, 0.3f, 0.15f, 0f };

        for (int c = 0; c < chaserCount; c++)
        {
            Vector3 pick = pool[Random.Range(0, pool.Count)];
            bool found = false;
            for (int ri = 0; ri < relax.Length && !found; ri++)
            {
                float minPlayer = chaserSpawnMinPlayerDist * relax[ri];
                float minChaser = chaserSpawnMinChaserDist * relax[ri];
                int start = Random.Range(0, pool.Count);
                for (int i = 0; i < pool.Count; i++)
                {
                    Vector3 cand = pool[(start + i) % pool.Count];
                    if (Vector3.Distance(cand, pPos) < minPlayer) continue;
                    if (Vector3.Distance(cand, exitPos) < 10f) continue;
                    bool bad = false;
                    for (int k = 0; k < chosen.Count; k++)
                    {
                        if (Vector3.Distance(cand, chosen[k]) < minChaser) { bad = true; break; }
                    }
                    if (bad) continue;
                    pick = cand;
                    found = true;
                    break;
                }
            }
            chosen.Add(pick);
            MazeChaser ch = MazeChaser.Spawn(chaserRoot, pick, player.transform, this);
            ch.moveSpeed = chaserSpeed;
            chasers.Add(ch);
        }
    }

    void EnsureAudio()
    {
        if (mazeAudio == null) mazeAudio = MazeAudio.Attach(this);
        mazeAudio.Bind(player != null ? player.transform : null, chasers.Count > 0 ? chasers[0] : null);
    }

    /// <summary>时间加压：每 30 秒 +0.25 m/s，到 8.5 封顶，始终低于玩家冲刺。</summary>
    void UpdateChaserPressure()
    {
        float ramp = Mathf.Min(chaserSpeed + Mathf.Floor(Elapsed / 30f) * 0.25f, 8.5f);
        float scale = ramp / Mathf.Max(0.01f, chaserSpeed);
        for (int i = 0; i < chasers.Count; i++)
        {
            if (chasers[i] != null) chasers[i].SpeedScale = scale;
        }
    }

    /// <summary>恐惧红晕：越近越红，被看见时脉动加快。</summary>
    void DrawFearOverlay()
    {
        if (player == null || chasers.Count == 0) return;

        Vector3 pp = player.transform.position;
        float near = 0f;
        bool seen = false;
        for (int i = 0; i < chasers.Count; i++)
        {
            MazeChaser c = chasers[i];
            if (c == null) continue;
            Vector3 cp = c.transform.position;
            float d = Vector2.Distance(new Vector2(cp.x, cp.z), new Vector2(pp.x, pp.z));
            near = Mathf.Max(near, 1f - Mathf.Clamp01((d - 5f) / 15f));
            if (c.SeesPlayer) seen = true;
        }

        float fear = Mathf.Clamp01(near * 0.55f + (seen ? 0.45f : 0f));
        if (fear < 0.02f) return;

        if (fearTex == null)
        {
            fearTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            fearTex.SetPixel(0, 0, Color.white);
            fearTex.Apply();
        }

        float pulse = 1f + Mathf.Sin(Time.time * (seen ? 11f : 5f)) * (seen ? 0.16f : 0.08f);
        float a = (0.035f + 0.11f * fear) * pulse;
        GUI.color = new Color(0.72f, 0.03f, 0.05f, Mathf.Clamp01(a));
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), fearTex);
        GUI.color = Color.white;
    }

    void ChaseCheck(Vector3 pp)
    {
        if (invulnTimer > 0f) return;
        if (skillInvulnTimer > 0f) return;
        if (player != null && player.IsPhasing) return;
        for (int i = 0; i < chasers.Count; i++)
        {
            MazeChaser c = chasers[i];
            if (c == null || c.IsStunned || c.IsAttacking) continue;
            Vector3 cp = c.transform.position;
            float dx = cp.x - pp.x;
            float dz = cp.z - pp.z;
            if (dx * dx + dz * dz > chaserHitRadius * chaserHitRadius) continue;
            // 先起手挥刀，伤害等刀落下的那一拍再结算
            c.BeginStrike();
            return;
        }
    }

    /// <summary>刀落到最低点：逃生者还在命中范围里才算真的砍到。</summary>
    public void OnChaserStrike(MazeChaser chaser)
    {
        if (!IsPlaying || chaser == null || player == null) return;
        if (invulnTimer > 0f || skillInvulnTimer > 0f) return;
        if (player.IsPhasing) return;

        Vector3 d = player.transform.position - chaser.transform.position;
        d.y = 0f;
        float reach = chaserHitRadius + 0.35f;
        if (d.sqrMagnitude > reach * reach) return;   // 起手期间跑掉了就落空
        HurtPlayer(chaser);
    }

    void HurtPlayer(MazeChaser chaser)
    {
        Hearts--;
        invulnTimer = hurtInvuln;
        hitFlash = 0.55f;
        heartShake = 0.9f;
        hurtFloat = 1.1f;

        Vector3 push = player.transform.position - chaser.transform.position;
        push.y = 0f;
        if (push.sqrMagnitude < 0.0001f) push = -player.transform.forward;
        push.Normalize();
        player.Knockback(push, knockbackDistance);
        player.TriggerShake(0.5f, 0.3f);
        chaser.Stun(chaserStunSeconds, push);

        if (Hearts <= 0)
        {
            Hearts = 0;
            IsPlaying = false;
            HasLost = true;
            LoseReason = LoseCause.Caught;
            player.controllable = false;
        }
    }

    void SetPlayerTint(Color target, float k)
    {
        if (player == null) return;

        // 人形外观：按每个部件的基础色插值，衣服 / 皮肤 / 背包的层次不会被一抹色吃掉
        if (survivorRig == null) survivorRig = player.GetComponent<SurvivorRig>();
        if (survivorRig != null)
        {
            if (k <= 0f) survivorRig.ClearTint();
            else survivorRig.SetTint(target, k);
            return;
        }

        if (playerRenderer == null) playerRenderer = player.GetComponent<Renderer>();
        if (playerRenderer == null) return;

        if (k <= 0f)
        {
            if (playerTintOn)
            {
                playerRenderer.SetPropertyBlock(null);
                playerTintOn = false;
            }
            return;
        }

        if (playerBlock == null) playerBlock = new MaterialPropertyBlock();
        playerRenderer.GetPropertyBlock(playerBlock);
        playerBlock.SetColor("_Color", Color.Lerp(Color.white, target, Mathf.Clamp01(k)));
        playerRenderer.SetPropertyBlock(playerBlock);
        playerTintOn = true;
    }

    void UpdatePlayerTint()
    {
        Color tint = Color.white;
        float k = 0f;

        if (hitFlash > 0f)
        {
            k = Mathf.Clamp01(hitFlash / 0.55f);
            tint = new Color(1f, 0.2f, 0.16f);
        }
        else if (skillInvulnTimer > 0f)
        {
            k = 0.8f;
            tint = new Color(1f, 0.85f, 0.25f);
        }
        else if (player != null && player.IsPhasing)
        {
            k = 0.9f;
            tint = new Color(0.35f, 0.9f, 1f);
        }
        else if (player != null && player.IsStaminaLocked)
        {
            k = 0.65f;
            tint = new Color(0.45f, 1f, 0.65f);
        }

        SetPlayerTint(tint, k);
    }

    // ===== 逃生者技能 =====

    void TryUseSkill(int idx)
    {
        if (!IsPlaying || player == null) return;

        if (!AbilityFull)
        {
            int need = Mathf.Max(1, Mathf.CeilToInt((1f - abilityCharge01) * Mathf.Max(1, abilityCharges)));
            ShowSkillToast("能量不足 · 还需 " + need + " 枚金币", 1.1f);
            return;
        }

        if (idx == 1)
        {
            if (player.IsStaminaLocked) { ShowSkillToast("体力锁定中，不必重复", 1f); return; }
            player.ActivateStaminaLock(skillStaminaLockSeconds);
            ShowSkillToast("技能1 · 体力全满并锁定 " + skillStaminaLockSeconds.ToString("0") + " 秒", 1.8f);
        }
        else if (idx == 2)
        {
            if (skillInvulnTimer > 0f) { ShowSkillToast("无敌中，不必重复", 1f); return; }
            skillInvulnTimer = skillInvulnSeconds;
            ShowSkillToast("技能2 · 无敌 " + skillInvulnSeconds.ToString("0") + " 秒", 1.8f);
        }
        else if (idx == 3)
        {
            if (player.IsPhasing) { ShowSkillToast("正在穿墙中", 1f); return; }
            Vector3 pp = player.transform.position;
            int cx, cy;
            MazeChaser.WorldToCell(pp, out cx, out cy);
            phaseStartCx = cx;
            phaseStartCy = cy;
            player.BeginPhase(skillPhaseMaxSeconds, skillPhaseSpeed);
            phaseSawWall = false;
            phaseFlash = 0.35f;
            ShowSkillToast("技能3 · 穿墙启动，完整穿过一堵墙即结束", 1.8f);
        }
        else return;

        abilityCharge01 = 0f;
    }

    void ShowSkillToast(string msg, float seconds)
    {
        skillToastText = msg;
        skillToast = seconds;
    }

    void UpdatePhaseState()
    {
        if (skillInvulnTimer > 0f) skillInvulnTimer -= Time.deltaTime;
        if (phaseFlash > 0f) phaseFlash -= Time.deltaTime;
        if (skillToast > 0f) skillToast -= Time.deltaTime;

        if (player == null || !player.IsPhasing) return;

        Vector3 pp = player.transform.position;
        int gx, gy;
        bool open = MazeChaser.WorldToCell(pp, out gx, out gy);

        if (!open)
        {
            phaseSawWall = true;
        }
        else if (phaseSawWall && (gx != phaseStartCx || gy != phaseStartCy))
        {
            player.EndPhase();
            phaseFlash = 0.45f;
            ShowSkillToast("穿墙完成", 1.1f);
            return;
        }

        if (player.IsPhasing && player.PhaseLeft <= 0f)
        {
            Vector3 safe = FindNearestOpenCenter(player.transform.position);
            player.EndPhase();
            player.TeleportTo(safe);
            phaseFlash = 0.45f;
            ShowSkillToast("穿墙超时 · 已送回安全位置", 1.4f);
        }
    }

    Vector3 FindNearestOpenCenter(Vector3 world)
    {
        int cx, cy;
        MazeChaser.WorldToCell(world, out cx, out cy);
        bool[,] grid = MazeChaser.OpenGrid;
        for (int r = 0; r <= 24; r++)
        {
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                    int nx = cx + dx;
                    int ny = cy + dy;
                    if (nx < 0 || ny < 0 || nx >= gridW || ny >= gridH) continue;
                    if (!grid[nx, ny]) continue;
                    return MazeChaser.CellCenter(nx, ny);
                }
            }
        }
        return startPos;
    }

    void RebuildCoins()
    {
        if (coinRoot != null) Destroy(coinRoot.gameObject);
        coins.Clear();

        GameObject root = new GameObject("Coins");
        root.transform.SetParent(transform, false);
        coinRoot = root.transform;

        for (int i = 0; i < coinCount; i++) SpawnCoin();
    }

    void SpawnCoin()
    {
        if (coinRoot == null) return;

        for (int attempt = 0; attempt < 120; attempt++)
        {
            int gx = Random.Range(1, gridW - 1);
            int gy = Random.Range(1, gridH - 1);
            Vector3 pos = new Vector3(gx * cell + cell * 0.5f, 0.75f, gy * cell + cell * 0.5f);

            Vector3 probe = new Vector3(pos.x, 1.15f, pos.z);
            if (Physics.CheckSphere(probe, 0.5f)) continue;
            if (player != null && Vector3.Distance(probe, player.transform.position + Vector3.up * 1.15f) < 4f) continue;
            if (exitMarker != null && Vector3.Distance(pos, exitPos) < 6f) continue;

            bool tooClose = false;
            for (int i = 0; i < coins.Count; i++)
            {
                if (coins[i] == null) continue;
                if (Vector3.Distance(coins[i].position, pos) < 2.5f) { tooClose = true; break; }
            }
            if (tooClose) continue;

            GameObject coin = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            coin.name = "Coin";
            coin.transform.SetParent(coinRoot, false);
            coin.transform.position = pos;
            coin.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
            Collider col = coin.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var rend = coin.GetComponent<Renderer>();
            if (coinMaterial != null) rend.sharedMaterial = coinMaterial;
            coins.Add(coin.transform);
            return;
        }
    }

    Vector3 CellCenter(int x, int y)
    {
        return new Vector3(x * cell + cell * 0.5f, 0.9f, y * cell + cell * 0.5f);
    }

    Vector3 PickRandomSpawn()
    {
        bool[,] open = MazeChaser.OpenGrid;

        int ex = Mathf.Clamp(Mathf.RoundToInt((exitPos.x - cell * 0.5f) / cell), 0, gridW - 1);
        int ey = Mathf.Clamp(Mathf.RoundToInt((exitPos.z - cell * 0.5f) / cell), 0, gridH - 1);
        if (!open[ex, ey])
        {
            for (int r = 1; r < 5 && !open[ex, ey]; r++)
            {
                for (int dx = -r; dx <= r && !open[ex, ey]; dx++)
                {
                    for (int dy = -r; dy <= r && !open[ex, ey]; dy++)
                    {
                        int nx = ex + dx;
                        int ny = ey + dy;
                        if (nx < 0 || ny < 0 || nx >= gridW || ny >= gridH) continue;
                        if (open[nx, ny]) { ex = nx; ey = ny; }
                    }
                }
            }
        }

        int[,] dist = new int[gridW, gridH];
        for (int x = 0; x < gridW; x++)
            for (int y = 0; y < gridH; y++) dist[x, y] = -1;

        Queue<int> q = new Queue<int>();
        dist[ex, ey] = 0;
        q.Enqueue(ex * gridH + ey);
        int[] dxs = new int[] { 1, -1, 0, 0 };
        int[] dys = new int[] { 0, 0, 1, -1 };
        int maxDist = 0;
        while (q.Count > 0)
        {
            int id = q.Dequeue();
            int cx = id / gridH;
            int cy = id % gridH;
            for (int i = 0; i < 4; i++)
            {
                int nx = cx + dxs[i];
                int ny = cy + dys[i];
                if (nx < 0 || ny < 0 || nx >= gridW || ny >= gridH) continue;
                if (!open[nx, ny]) continue;
                if (dist[nx, ny] >= 0) continue;
                dist[nx, ny] = dist[cx, cy] + 1;
                if (dist[nx, ny] > maxDist) maxDist = dist[nx, ny];
                q.Enqueue(nx * gridH + ny);
            }
        }

        int lo = Mathf.FloorToInt(maxDist * spawnMinFrac);
        int hi = Mathf.CeilToInt(maxDist * spawnMaxFrac);
        List<int> pool = new List<int>();
        List<int> all = new List<int>();
        for (int x = 0; x < gridW; x++)
        {
            for (int y = 0; y < gridH; y++)
            {
                if (dist[x, y] < 0) continue;
                all.Add(x * gridH + y);
                if (dist[x, y] >= lo && dist[x, y] <= hi) pool.Add(x * gridH + y);
            }
        }
        if (pool.Count == 0) pool = all;
        if (pool.Count == 0) return startPos;

        int pick = pool[Random.Range(0, pool.Count)];
        return CellCenter(pick / gridH, pick % gridH);
    }

    void Update()
    {
        if (pickupFlash > 0f) pickupFlash -= Time.deltaTime;
        if (hitFlash > 0f) hitFlash -= Time.deltaTime;
        if (heartShake > 0f) heartShake -= Time.deltaTime;
        if (hurtFloat > 0f) hurtFloat -= Time.deltaTime;
        if (invulnTimer > 0f) invulnTimer -= Time.deltaTime;
        if (trapTriggerFlash > 0f) trapTriggerFlash -= Time.deltaTime;
        UpdatePhaseState();
        UpdatePlayerTint();
        AnimateExitFx();
        AnimatePortals();

        if (Input.GetKeyDown(KeyCode.R))
        {
            StartNewGame();
            return;
        }


        if (!IsPlaying)
        {
            if (player != null) player.SetTrapInteracting(false);
            return;
        }

        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) TryUseSkill(1);
        if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) TryUseSkill(2);
        if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) TryUseSkill(3);

        if (portalCooldownTimer > 0f) portalCooldownTimer -= Time.deltaTime;
        if (portalFlash > 0f) portalFlash -= Time.deltaTime;
        if (portalFxTimer > 0f) portalFxTimer -= Time.deltaTime;
        if (player == null || !player.IsPhasing) CheckPortals();
        else portalInRange = false;
        UpdateTraps();

        if (player != null && player.transform.position.y < -3f)
        {
            TeleportPlayer(player.transform.position);
            return;
        }


        TimeLeft -= Time.deltaTime;
        Elapsed += Time.deltaTime;
        UpdateChaserPressure();

        for (int i = coins.Count - 1; i >= 0; i--)
        {
            Transform c = coins[i];
            if (c == null) { coins.RemoveAt(i); continue; }
            c.Rotate(0f, 140f * Time.deltaTime, 0f, Space.World);
            float bob = 0.75f + Mathf.Sin(Time.time * 2.2f + i) * 0.12f;
            Vector3 p = c.position;
            c.position = new Vector3(p.x, bob, p.z);
        }

        if (player != null)
        {
            Vector3 pp = player.transform.position;
            for (int i = coins.Count - 1; i >= 0; i--)
            {
                Transform c = coins[i];
                if (c == null) { coins.RemoveAt(i); continue; }
                Vector3 cp = c.position;
                float dx = cp.x - pp.x;
                float dz = cp.z - pp.z;
                if (dx * dx + dz * dz < coinPickupRadius * coinPickupRadius)
                {
                    coins.RemoveAt(i);
                    Destroy(c.gameObject);
                    CoinsCollected++;
                    TimeLeft += coinBonus;
                    player.RestoreStamina(coinStaminaRestore);
                    abilityCharge01 = Mathf.Min(1f, abilityCharge01 + 1f / Mathf.Max(1, abilityCharges));
                    pickupFlash = 0.8f;
                    respawnTimer = 1.2f;
                }
            }

            MazeChaser.RebuildFieldIfNeeded(chasers.Count > 0 ? chasers[0].FieldTarget : pp);
            ChaseCheck(pp);

            if (IsPlaying && exitMarker != null && Vector3.Distance(pp, exitPos) < 1.4f)
            {
                IsPlaying = false;
                HasWon = true;
                player.controllable = false;
                return;
            }
        }

        if (respawnTimer > 0f)
        {
            respawnTimer -= Time.deltaTime;
            if (respawnTimer <= 0f && coins.Count < coinCount) SpawnCoin();
        }

        if (TimeLeft <= 0f)
        {
            TimeLeft = 0f;
            IsPlaying = false;
            HasLost = true;
            LoseReason = LoseCause.Timeout;
            if (player != null) player.controllable = false;
        }
    }

    void SetupUI()
    {
        uiFont = Font.CreateDynamicFontFromOSFont(new string[] { "Microsoft YaHei", "SimHei", "Arial" }, 24);
        if (uiFont == null)
        {
            try { uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { uiFont = null; }
        }

        bigStyle = new GUIStyle(GUI.skin.label);
        bigStyle.font = uiFont;
        bigStyle.fontSize = 34;
        bigStyle.fontStyle = FontStyle.Bold;
        bigStyle.alignment = TextAnchor.MiddleLeft;

        smallStyle = new GUIStyle(GUI.skin.label);
        smallStyle.font = uiFont;
        smallStyle.fontSize = 20;
        smallStyle.alignment = TextAnchor.MiddleLeft;

        centerStyle = new GUIStyle(GUI.skin.label);
        centerStyle.font = uiFont;
        centerStyle.fontSize = 44;
        centerStyle.fontStyle = FontStyle.Bold;
        centerStyle.alignment = TextAnchor.MiddleCenter;

        heartStyle = new GUIStyle(GUI.skin.label);
        heartStyle.font = uiFont;
        heartStyle.fontSize = 26;
        heartStyle.fontStyle = FontStyle.Bold;
        heartStyle.alignment = TextAnchor.MiddleLeft;

        skillStyle = new GUIStyle(GUI.skin.label);
        skillStyle.font = uiFont;
        skillStyle.fontSize = 14;
        skillStyle.alignment = TextAnchor.MiddleCenter;

        uiReady = true;
    }

    // ===================== v4.1 HUD =====================
    private GUIStyle hudClockSmStyle;
    private GUIStyle hudValueStyle;
    private GUIStyle hudLabelStyle;
    private GUIStyle hudSmallStyle;
    private GUIStyle hudTinyStyle;
    private GUIStyle hudKeyStyle;
    private GUIStyle hudSkillCardStyle;
    private GUIStyle hudBarStyle;
    private GUIStyle hudRightStyle;
    private GUIStyle hudCenterStyle;
    private GUIStyle hudPromptStyle;
    private GUIStyle hudKeyCapStyle;
    private Texture2D hudHeartTex;
    private readonly Dictionary<string, Texture2D> hudTexCache = new Dictionary<string, Texture2D>();
    private float hudScale = -1f;
    private int hudScreenW;
    private int hudScreenH;

    static readonly Color HudPanelColor = new Color32(8, 11, 17, 202);
    static readonly Color HudBorderColor = new Color32(255, 255, 255, 26);
    static readonly Color HudTeal = new Color32(94, 240, 192, 255);
    static readonly Color HudGold = new Color32(255, 212, 94, 255);
    static readonly Color HudRed = new Color32(255, 95, 102, 255);
    static readonly Color HudBlue = new Color32(89, 199, 255, 255);
    static readonly Color HudDim = new Color32(150, 160, 178, 255);
    static readonly Color HudCream = new Color32(255, 238, 190, 255);

    static string HudColorKey(Color c)
    {
        return Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f) + "," +
               Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f) + "," +
               Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f) + "," +
               Mathf.RoundToInt(Mathf.Clamp01(c.a) * 255f);
    }

    Texture2D HudRoundTex(int w, int h, int radius, Color fill, Color border, float borderPx)
    {
        w = Mathf.Max(2, w);
        h = Mathf.Max(2, h);
        radius = Mathf.Clamp(radius, 0, Mathf.Min(w, h) / 2);
        string key = w + "x" + h + "r" + radius + "|" + HudColorKey(fill) + "|" + HudColorKey(border) + "|" + borderPx.ToString("0.0");
        Texture2D cached;
        if (hudTexCache.TryGetValue(key, out cached) && cached != null) return cached;

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[w * h];
        float hw = w * 0.5f;
        float hh = h * 0.5f;
        float r = radius;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float qx = Mathf.Abs(x + 0.5f - hw) - (hw - r);
                float qy = Mathf.Abs(y + 0.5f - hh) - (hh - r);
                float ox = Mathf.Max(qx, 0f);
                float oy = Mathf.Max(qy, 0f);
                float d = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                float a = Mathf.Clamp01(0.5f - d);
                Color c = (borderPx > 0f && d > -borderPx) ? border : fill;
                c.a *= a;
                pixels[y * w + x] = c;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        hudTexCache[key] = tex;
        return tex;
    }

    static bool HudPointInTri(float px, float py, float ax, float ay, float bx, float by, float cx2, float cy2)
    {
        float d1 = (px - bx) * (ay - by) - (ax - bx) * (py - by);
        float d2 = (px - cx2) * (by - cy2) - (bx - cx2) * (py - cy2);
        float d3 = (px - ax) * (cy2 - ay) - (cx2 - ax) * (py - ay);
        bool neg = d1 < 0f || d2 < 0f || d3 < 0f;
        bool pos = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(neg && pos);
    }

    static bool HudInsideHeart(float u, float v)
    {
        float lx = 0.26f;
        float rx = 0.74f;
        float cy = 0.38f;
        float rr = 0.22f;
        float dx = u - lx;
        float dy = v - cy;
        if (dx * dx + dy * dy <= rr * rr) return true;
        dx = u - rx;
        if (dx * dx + dy * dy <= rr * rr) return true;
        return HudPointInTri(u, v, 0.06f, 0.40f, 0.94f, 0.40f, 0.50f, 0.92f);
    }

    Texture2D HudHeartTexture()
    {
        if (hudHeartTex != null) return hudHeartTex;
        const int S = 96;
        Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[S * S];
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                int hits = 0;
                for (int sy = 0; sy < 2; sy++)
                {
                    for (int sx = 0; sx < 2; sx++)
                    {
                        float u = (x + 0.25f + sx * 0.5f) / S;
                        float v = 1f - (y + 0.25f + sy * 0.5f) / S;
                        if (HudInsideHeart(u, v)) hits++;
                    }
                }
                pixels[y * S + x] = new Color(1f, 1f, 1f, hits * 0.25f);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        hudHeartTex = tex;
        return tex;
    }

    GUIStyle HudStyle(int size, FontStyle fontStyle, TextAnchor anchor)
    {
        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.font = uiFont;
        st.fontSize = Mathf.Max(8, size);
        st.fontStyle = fontStyle;
        st.alignment = anchor;
        st.clipping = TextClipping.Overflow;
        st.padding = new RectOffset(0, 0, 0, 0);
        st.margin = new RectOffset(0, 0, 0, 0);
        return st;
    }

    void EnsureHudLayout(float s)
    {
        if (hudClockSmStyle != null && Mathf.Abs(hudScale - s) < 0.0005f && hudScreenW == Screen.width && hudScreenH == Screen.height) return;
        hudScale = s;
        hudScreenW = Screen.width;
        hudScreenH = Screen.height;
        foreach (Texture2D t in hudTexCache.Values) if (t != null) Object.Destroy(t);
        hudTexCache.Clear();
        if (hudHeartTex != null) { Object.Destroy(hudHeartTex); hudHeartTex = null; }

        hudClockSmStyle = HudStyle(Mathf.RoundToInt(48f * s), FontStyle.Bold, TextAnchor.MiddleRight);
        hudValueStyle = HudStyle(Mathf.RoundToInt(33f * s), FontStyle.Bold, TextAnchor.MiddleLeft);
        hudLabelStyle = HudStyle(Mathf.RoundToInt(19f * s), FontStyle.Normal, TextAnchor.MiddleLeft);
        hudSmallStyle = HudStyle(Mathf.RoundToInt(22f * s), FontStyle.Bold, TextAnchor.MiddleLeft);
        hudTinyStyle = HudStyle(Mathf.RoundToInt(20f * s), FontStyle.Bold, TextAnchor.MiddleLeft);
        hudKeyStyle = HudStyle(Mathf.RoundToInt(14f * s), FontStyle.Bold, TextAnchor.MiddleCenter);
        hudSkillCardStyle = HudStyle(Mathf.RoundToInt(17f * s), FontStyle.Bold, TextAnchor.MiddleLeft);
        hudBarStyle = HudStyle(Mathf.RoundToInt(16f * s), FontStyle.Bold, TextAnchor.MiddleRight);
        hudRightStyle = HudStyle(Mathf.RoundToInt(24f * s), FontStyle.Bold, TextAnchor.MiddleRight);
        hudCenterStyle = HudStyle(Mathf.RoundToInt(19f * s), FontStyle.Bold, TextAnchor.MiddleCenter);
        hudPromptStyle = HudStyle(Mathf.RoundToInt(28f * s), FontStyle.Bold, TextAnchor.MiddleLeft);
        hudKeyCapStyle = HudStyle(Mathf.RoundToInt(26f * s), FontStyle.Bold, TextAnchor.MiddleCenter);
    }

    void HudText(Rect rect, string text, GUIStyle style, Color color)
    {
        HudTextEx(rect, text, style, color, true);
    }

    void HudTextEx(Rect rect, string text, GUIStyle style, Color color, bool shadow)
    {
        Color prev = style.normal.textColor;
        if (shadow)
        {
            float ox = Mathf.Max(1f, 1f * hudScale);
            float oy = Mathf.Max(1f, 2f * hudScale);
            style.normal.textColor = new Color(0f, 0f, 0f, color.a * 0.55f);
            GUI.Label(new Rect(rect.x + ox, rect.y + oy, rect.width, rect.height), text, style);
        }
        style.normal.textColor = color;
        GUI.Label(rect, text, style);
        style.normal.textColor = prev;
    }

    void HudBox(Rect rect, float radius, Color fill, Color border, float borderPx, bool shadow)
    {
        int w = Mathf.Max(2, Mathf.RoundToInt(rect.width));
        int h = Mathf.Max(2, Mathf.RoundToInt(rect.height));
        int x = Mathf.RoundToInt(rect.x);
        int y = Mathf.RoundToInt(rect.y);
        int r = Mathf.RoundToInt(radius);
        if (shadow)
        {
            Texture2D sh = HudRoundTex(w, h, r, new Color(0f, 0f, 0f, 0.30f), Color.clear, 0f);
            GUI.DrawTexture(new Rect(x, y + Mathf.Max(2f, 4f * hudScale + 1f), w, h), sh);
        }
        Texture2D tex = HudRoundTex(w, h, r, fill, border, borderPx);
        GUI.DrawTexture(new Rect(x, y, w, h), tex);
    }

    void HudBar(Rect rect, float ratio, Color fillColor)
    {
        int w = Mathf.Max(2, Mathf.RoundToInt(rect.width));
        int h = Mathf.Max(2, Mathf.RoundToInt(rect.height));
        int x = Mathf.RoundToInt(rect.x);
        int y = Mathf.RoundToInt(rect.y);
        int r = Mathf.RoundToInt(h * 0.5f);

        Texture2D sh = HudRoundTex(w, h, r, new Color(0f, 0f, 0f, 0.35f), Color.clear, 0f);
        GUI.DrawTexture(new Rect(x, y + Mathf.Max(2f, 3f * hudScale), w, h), sh);

        Texture2D track = HudRoundTex(w, h, r, new Color(1f, 1f, 1f, 0.11f), Color.clear, 0f);
        GUI.DrawTexture(new Rect(x, y, w, h), track);

        float fw = rect.width * Mathf.Clamp01(ratio);
        if (fw > 1f)
        {
            int fwI = Mathf.Max(2, Mathf.RoundToInt(fw));
            Texture2D fill = HudRoundTex(fwI, h, r, fillColor, Color.clear, 0f);
            GUI.DrawTexture(new Rect(x, y, fw, h), fill);
        }
    }

    void DrawClockIcon(Rect r, Color color)
    {
        int d = Mathf.Max(4, Mathf.RoundToInt(r.width));
        int x = Mathf.RoundToInt(r.x);
        int y = Mathf.RoundToInt(r.y);
        float sc = Mathf.Max(0.5f, hudScale);

        GUI.DrawTexture(new Rect(x, y, d, d),
            HudRoundTex(d, d, d / 2, new Color(color.r, color.g, color.b, 0.12f), Color.clear, 0f));
        GUI.DrawTexture(new Rect(x, y, d, d),
            HudRoundTex(d, d, d / 2, Color.clear, new Color(color.r, color.g, color.b, 0.95f), Mathf.Max(1.5f, 2.6f * sc)));

        float ccx = x + d * 0.5f;
        float ccy = y + d * 0.5f;
        float hand = Mathf.Max(1.5f, 2.6f * sc);
        GUI.color = new Color(color.r, color.g, color.b, 0.95f);
        GUI.DrawTexture(new Rect(ccx - hand * 0.5f, ccy - d * 0.26f, hand, d * 0.26f), white);
        GUI.DrawTexture(new Rect(ccx - hand * 0.5f, ccy - hand * 0.5f, d * 0.18f, hand), white);
        GUI.DrawTexture(new Rect(ccx - hand * 0.5f, ccy - hand * 0.5f, hand, hand), white);
        GUI.color = Color.white;
    }

    void DrawHudV41()
    {
        float s = Mathf.Clamp(Mathf.Min(Screen.width / 1920f, Screen.height / 1080f), 0.5f, 2f);
        EnsureHudLayout(s);

        float cx = Screen.width * 0.5f;
        float sw = Screen.width;
        float bh = Screen.height;



        int secs = Mathf.CeilToInt(Mathf.Max(0f, TimeLeft));
        string clock = (secs / 60).ToString() + ":" + (secs % 60).ToString("00");

        Color timeColor = Color.white;
        if (TimeLeft <= 10f) timeColor = new Color(1f, 0.32f, 0.28f);
        else if (TimeLeft <= 30f) timeColor = new Color(1f, 0.66f, 0.26f);

        // —— 右上：剩余时间（无底板，纯图标 + 阴影文字） ——
        bool timeDanger = TimeLeft <= 10f;
        bool timeWarn = !timeDanger && TimeLeft <= 30f;
        float timePulse = timeDanger ? 0.5f + 0.5f * Mathf.Sin(Time.time * 7.5f) : 0f;
        Color timeAccent = timeDanger ? new Color(1f, 0.36f, 0.32f)
                         : timeWarn ? new Color(1f, 0.72f, 0.3f)
                                    : timeColor;

        float tRight = sw - 40f * s;
        float digW = hudClockSmStyle.CalcSize(new GUIContent("0:00")).x;
        Rect digits = new Rect(tRight - digW, 14f * s, digW, 60f * s);
        float iconD = 28f * s;
        Rect clockIcon = new Rect(digits.x - 7f * s - iconD, digits.y + (digits.height - iconD) * 0.5f, iconD, iconD);
        if (timeDanger)
        {
            HudBox(new Rect(clockIcon.x - 8f * s, digits.y + 4f * s, tRight - clockIcon.x + 16f * s, digits.height - 8f * s),
                   16f * s, Color.clear, new Color(1f, 0.36f, 0.32f, 0.18f + 0.40f * timePulse), Mathf.Max(1f, 1.5f * s), false);
        }
        DrawClockIcon(clockIcon, timeAccent);
        HudText(digits, clock, hudClockSmStyle, timeAccent);

        // —— 左上：生命 ——
        float hx = 42f * s;
        if (heartShake > 0f) hx += Mathf.Sin(Time.time * 55f) * 10f * s * Mathf.Clamp01(heartShake / 0.9f);
        float hy = 34f * s;
        float hs = 39f * s;
        int totalHearts = Mathf.Max(1, playerHearts);
        Texture2D heart = HudHeartTexture();
        for (int i = 0; i < totalHearts; i++)
        {
            GUI.color = i < Hearts ? HudRed : new Color(0.36f, 0.38f, 0.44f, 0.9f);
            GUI.DrawTexture(new Rect(hx + i * 45f * s, hy, hs, hs), heart);
        }
        GUI.color = Color.white;
        HudText(new Rect(hx + totalHearts * 45f * s + 6f * s, hy + 3f * s, 150f * s, hs),
            Hearts + " / " + totalHearts, hudSmallStyle, new Color(1f, 0.69f, 0.71f));

        // —— 左上：金币（无底板） ——
        float coinD = 26f * s;
        Rect coinIcon = new Rect(40f * s, 96f * s, coinD, coinD);
        GUI.DrawTexture(coinIcon, HudRoundTex(Mathf.Max(2, Mathf.RoundToInt(coinD)), Mathf.Max(2, Mathf.RoundToInt(coinD)),
            Mathf.RoundToInt(coinD * 0.5f), HudGold, Color.clear, 0f));
        float spark = 9f * s;
        GUI.DrawTexture(new Rect(coinIcon.x + 7f * s, coinIcon.y + 6f * s, spark, spark),
            HudRoundTex(Mathf.Max(2, Mathf.RoundToInt(spark)), Mathf.Max(2, Mathf.RoundToInt(spark)),
            Mathf.RoundToInt(spark * 0.5f), new Color(1f, 0.96f, 0.78f, 0.75f), Color.clear, 0f));
        HudTextEx(new Rect(coinIcon.xMax + 9f * s, 91f * s, 60f * s, 36f * s), "金币", hudLabelStyle, new Color(0.90f, 0.93f, 0.96f, 0.88f), true);
        HudTextEx(new Rect(coinIcon.xMax + 56f * s, 86f * s, 110f * s, 44f * s), CoinsCollected.ToString(), hudValueStyle, new Color(1f, 0.94f, 0.82f), true);

        // —— 右上：出口距离（时间下方，无底板） ——
        string exitText = "出口 " + Mathf.RoundToInt(PathDistanceToExit()) + " 米";
        float exitTextW = hudRightStyle.CalcSize(new GUIContent(exitText)).x;
        Rect exitRect = new Rect(tRight - exitTextW, 88f * s, exitTextW, 32f * s);
        HudTextEx(exitRect, exitText, hudRightStyle, new Color(0.52f, 0.93f, 0.72f), true);

        // —— 底部中央：体力 / 能量 / 技能（统一列宽，贴底） ——
        float bw = 368f * s;
        float bx = cx - bw * 0.5f;
        float slotGap = 10f * s;
        float slotW = (bw - slotGap * 2f) / 3f;
        float slotH = 46f * s;
        float slotY = bh - 46f * s - slotH;

        float energyRowH = 18f * s;
        float energyRowY = slotY - 4f * s - energyRowH;
        float energyH = 8f * s;
        float stamH = 24f * s;
        Rect stamina = new Rect(bx, energyRowY - 8f * s - stamH, bw, stamH);

        float sRatio = 1f;
        string sState = "";
        Color sColor = HudTeal;
        if (player != null && player.staminaMax > 0f)
        {
            sRatio = Mathf.Clamp01(player.CurrentStamina / player.staminaMax);
            if (player.IsFatigued) { sColor = new Color(1f, 0.4f, 0.34f); sState = "疲劳"; }
            else if (player.IsSprinting) { sColor = new Color(1f, 0.7f, 0.24f); sState = "冲刺"; }
            if (!player.IsFatigued && sRatio < 0.3f) sColor = new Color(1f, 0.55f, 0.3f);
        }
        HudBar(stamina, sRatio, sColor);
        string staminaText = "体力 " + Mathf.RoundToInt(sRatio * 100f) + "%" + (sState.Length > 0 ? " · " + sState : "");
        Color barTextColor = sRatio > 0.45f ? new Color(0.04f, 0.09f, 0.11f, 0.92f) : new Color(1f, 1f, 1f, 0.95f);
        HudTextEx(new Rect(stamina.x, stamina.y, stamina.width - 14f * s, stamina.height), staminaText, hudBarStyle, barTextColor, sRatio <= 0.45f);

        // —— 能量：一行，左侧标签 + 右侧分段 ——
        float charge = Mathf.Clamp01(abilityCharge01);
        int chargeSlots = Mathf.Max(1, abilityCharges);
        bool full = AbilityFull;
        Color energyColor = full ? HudGold : HudBlue;
        Color energyLabelColor = full ? HudGold : new Color(0.92f, 0.95f, 0.98f, 0.85f);
        HudTextEx(new Rect(bx, energyRowY, 54f * s, energyRowH), "能量", hudTinyStyle, energyLabelColor, true);

        float segStart = bx + 54f * s;
        float segGap = 5f * s;
        float segW = (bw - 54f * s - segGap * (chargeSlots - 1)) / chargeSlots;
        for (int i = 0; i < chargeSlots; i++)
        {
            Rect seg = new Rect(segStart + i * (segW + segGap), energyRowY + (energyRowH - energyH) * 0.5f, segW, energyH);
            int iw = Mathf.Max(2, Mathf.RoundToInt(seg.width));
            int ih = Mathf.Max(2, Mathf.RoundToInt(seg.height));
            GUI.DrawTexture(seg, HudRoundTex(iw, ih, Mathf.RoundToInt(ih * 0.5f), new Color(0.02f, 0.04f, 0.07f, 0.34f), Color.clear, 0f));
            float segFill = Mathf.Clamp01(charge * chargeSlots - i);
            if (segFill > 0.01f)
            {
                int fwI = Mathf.Max(2, Mathf.RoundToInt(seg.width * segFill));
                Texture2D segTex = HudRoundTex(fwI, ih, Mathf.RoundToInt(ih * 0.5f), energyColor, Color.clear, 0f);
                GUI.DrawTexture(new Rect(seg.x, seg.y, fwI, seg.height), segTex);
            }
        }

        // —— 技能：三张等宽小卡，与体力条同列 ——
        string[] skillNames = new string[] { "满体力", "无敌", "穿墙" };
        for (int i = 0; i < 3; i++)
        {
            bool on = false;
            if (player != null)
            {
                if (i == 0 && player.IsStaminaLocked) on = true;
                if (i == 1 && skillInvulnTimer > 0f) on = true;
                if (i == 2 && player.IsPhasing) on = true;
            }
            bool ready = full || on;
            Rect slot = new Rect(bx + i * (slotW + slotGap), slotY, slotW, slotH);
            Color fill = on ? new Color(0.09f, 0.42f, 0.5f, 0.62f)
                            : new Color(0.04f, 0.06f, 0.10f, ready ? 0.34f : 0.24f);
            Color border = on ? new Color(0.4f, 0.95f, 1f, 0.9f)
                              : ready ? new Color(1f, 0.83f, 0.37f, 0.55f)
                                      : new Color(1f, 1f, 1f, 0.20f);
            HudBox(slot, 9f * s, fill, border, Mathf.Max(1f, 1f * s), false);

            Color keyColor = on ? new Color(1f, 1f, 1f, 0.62f)
                           : ready ? new Color(1f, 0.83f, 0.37f, 0.85f)
                                   : new Color(1f, 1f, 1f, 0.46f);
            HudText(new Rect(slot.x + 9f * s, slot.y, 14f * s, slotH), (i + 1).ToString(), hudKeyStyle, keyColor);

            Color nameColor = on ? Color.white : ready ? HudCream : new Color(0.88f, 0.90f, 0.94f, 0.92f);
            HudText(new Rect(slot.x + 24f * s, slot.y, slotW - 30f * s, slotH), skillNames[i], hudSkillCardStyle, nameColor);
        }

        // —— 拾取提示 / buff ——
        if (pickupFlash > 0f)
        {
            float a = Mathf.Clamp01(pickupFlash / 0.8f);
            HudText(new Rect(0f, bh - 268f * s, sw, 30f * s),
                "+" + coinBonus.ToString("0") + " 秒   ·   +" + coinStaminaRestore.ToString("0") + " 体力   ·   能量 +" + Mathf.RoundToInt(100f / Mathf.Max(1, abilityCharges)) + "%",
                hudCenterStyle, new Color(0.5f, 0.9f, 0.63f, a));
        }
        if (player != null)
        {
            string buffLine = "";
            if (skillInvulnTimer > 0f) buffLine = "无敌 " + skillInvulnTimer.ToString("0.0") + " 秒";
            else if (player.IsPhasing) buffLine = "穿墙 " + player.PhaseLeft.ToString("0.0") + " 秒";
            else if (player.IsStaminaLocked) buffLine = "体力锁定 " + player.StaminaLockLeft.ToString("0.0") + " 秒";
            if (buffLine.Length > 0)
                HudText(new Rect(0f, bh - 236f * s, sw, 26f * s), buffLine, hudCenterStyle, new Color(0.55f, 0.95f, 1f));
        }

        // —— 传送门交互提示：站在门上按 F 跳跃 ——
        if (IsPlaying && portalInRange && portalCooldownTimer <= 0f)
        {
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 6f);
            string promptLeft = "按";
            string promptRight = "跳跃";
            float keyD = 38f * s;
            float gap = 12f * s;
            float lw = hudPromptStyle.CalcSize(new GUIContent(promptLeft)).x;
            float rw = hudPromptStyle.CalcSize(new GUIContent(promptRight)).x;
            float totalW = lw + gap + keyD + gap + rw;
            float plateW = totalW + 36f * s;
            float plateH = keyD + 18f * s;
            float plateX = (sw - totalW) * 0.5f - 18f * s;
            float plateY = bh * 0.63f;
            HudBox(new Rect(plateX, plateY, plateW, plateH), 13f * s,
                new Color(0.05f, 0.03f, 0.10f, 0.6f), new Color(0.66f, 0.45f, 1f, 0.55f * pulse), Mathf.Max(1f, 1.3f * s), true);
            float tx = (sw - totalW) * 0.5f;
            float ty = plateY + 9f * s;
            HudTextEx(new Rect(tx, ty, lw, keyD), promptLeft, hudPromptStyle, new Color(1f, 0.97f, 1f), true);
            Rect keyRect = new Rect(tx + lw + gap, ty, keyD, keyD);
            HudBox(keyRect, 8f * s, new Color(0.36f, 0.16f, 0.78f, 0.92f), new Color(0.88f, 0.76f, 1f, 0.95f * pulse), Mathf.Max(1f, 1.6f * s), false);
            HudText(keyRect, "F", hudKeyCapStyle, Color.white);
            HudTextEx(new Rect(keyRect.xMax + gap, ty, rw, keyD), promptRight, hudPromptStyle, new Color(1f, 0.97f, 1f), true);
        }

        // —— 陷阱交互提示 / 状态 ——
        if (IsPlaying && trapNear != null && !portalInRange)
        {
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 6.2f);

            if (trapNear.State == MazeTrap.TrapState.Inactive)
            {
                string promptLeft = "按住";
                string promptRight = "激活陷阱";
                float keyD = 38f * s;
                float gap = 12f * s;
                float lw = hudPromptStyle.CalcSize(new GUIContent(promptLeft)).x;
                float rw = hudPromptStyle.CalcSize(new GUIContent(promptRight)).x;
                float totalW = lw + gap + keyD + gap + rw;
                float plateW = totalW + 36f * s;
                float plateH = keyD + 34f * s;
                float plateX = (sw - totalW) * 0.5f - 18f * s;
                float plateY = bh * 0.63f;

                HudBox(new Rect(plateX, plateY, plateW, plateH), 13f * s,
                    new Color(0.12f, 0.06f, 0.02f, 0.64f), new Color(1f, 0.58f, 0.16f, 0.6f * pulse), Mathf.Max(1f, 1.3f * s), true);

                float tx = (sw - totalW) * 0.5f;
                float ty = plateY + 9f * s;
                HudTextEx(new Rect(tx, ty, lw, keyD), promptLeft, hudPromptStyle, new Color(1f, 0.97f, 1f), true);

                Rect keyRect = new Rect(tx + lw + gap, ty, keyD, keyD);
                HudBox(keyRect, 8f * s, new Color(0.74f, 0.36f, 0.06f, 0.94f), new Color(1f, 0.86f, 0.55f, 0.95f * pulse), Mathf.Max(1f, 1.6f * s), false);
                HudText(keyRect, "F", hudKeyCapStyle, Color.white);
                HudTextEx(new Rect(keyRect.xMax + gap, ty, rw, keyD), promptRight, hudPromptStyle, new Color(1f, 0.97f, 1f), true);

                float holdK = Mathf.Clamp01(trapHoldTimer / Mathf.Max(0.01f, trapArmHoldSeconds));
                HudBar(new Rect(tx, plateY + plateH - 11f * s, totalW, 4f * s), holdK, new Color(1f, 0.58f, 0.14f, 1f));
            }
            else if (trapNear.State == MazeTrap.TrapState.Armed)
            {
                HudTextEx(new Rect(0f, bh * 0.63f, sw, 30f * s),
                    "陷阱已激活 · 追猎者踩中会定身 " + trapRootSeconds.ToString("0.#") + " 秒",
                    hudCenterStyle, new Color(1f, 0.68f, 0.28f), true);
            }
            else
            {
                HudTextEx(new Rect(0f, bh * 0.63f, sw, 30f * s),
                    "陷阱复位中 " + trapNear.RecoverLeft.ToString("0.0") + " 秒",
                    hudCenterStyle, new Color(0.88f, 0.5f, 0.42f), true);
            }
        }
    }

    void OnGUI()
    {
        if (!uiReady) SetupUI();
        if (!uiReady) return;
        if (Event.current.type != EventType.Repaint && Event.current.type != EventType.Layout) return;

        if (Event.current.type == EventType.Repaint)
        {
            DrawFearOverlay();
            DrawHudV41();
        }

        if (hurtFloat > 0f)
        {
            centerStyle.normal.textColor = new Color(1f, 0.32f, 0.3f, Mathf.Clamp01(hurtFloat / 1.1f));
            GUI.Label(new Rect(0f, Screen.height * 0.30f, Screen.width, 60f), "-1 ♥", centerStyle);
        }

        if (hitFlash > 0f)
        {
            GUI.color = new Color(1f, 0.07f, 0.05f, Mathf.Clamp01(hitFlash / 0.55f) * 0.34f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
            GUI.color = Color.white;
        }

        if (trapTriggerFlash > 0f)
        {
            GUI.color = new Color(1f, 0.52f, 0.12f, Mathf.Clamp01(trapTriggerFlash / 0.55f) * 0.20f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
            GUI.color = Color.white;
        }

        if (phaseFlash > 0f)
        {
            GUI.color = new Color(0.35f, 0.85f, 1f, Mathf.Clamp01(phaseFlash / 0.45f) * 0.22f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
            GUI.color = Color.white;
        }

        if (skillToast > 0f)
        {
            smallStyle.alignment = TextAnchor.MiddleCenter;
            smallStyle.normal.textColor = new Color(1f, 0.95f, 0.7f, Mathf.Clamp01(skillToast / 1.4f));
            GUI.Label(new Rect(0f, Screen.height * 0.68f, Screen.width, 30f), skillToastText, smallStyle);
            smallStyle.alignment = TextAnchor.MiddleLeft;
        }

        if (portalFlash > 0f)
        {
            GUI.color = new Color(0.42f, 0.15f, 1f, Mathf.Clamp01(portalFlash / 0.65f) * 0.3f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
            GUI.color = Color.white;
        }

        if (portalFxTimer > 0f)
        {
            smallStyle.alignment = TextAnchor.MiddleCenter;
            smallStyle.normal.textColor = new Color(0.75f, 0.6f, 1f, Mathf.Clamp01(portalFxTimer / 1.2f));
            GUI.Label(new Rect(0f, Screen.height * 0.62f, Screen.width, 34f), "随机传送门 · 已传送到迷宫深处", smallStyle);
            smallStyle.alignment = TextAnchor.MiddleLeft;
        }

        if (HasLost)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(0f, Screen.height * 0.5f - 90f, Screen.width, 180f), white);
            GUI.color = Color.white;
            centerStyle.normal.textColor = new Color(1f, 0.4f, 0.35f);
            string title = LoseReason == LoseCause.Caught ? "被追猎者抓住了" : "时间到，你被困在迷宫里了";
            GUI.Label(new Rect(0f, Screen.height * 0.5f - 70f, Screen.width, 60f), title, centerStyle);
            smallStyle.alignment = TextAnchor.MiddleCenter;
            smallStyle.normal.textColor = Color.white;
            string sub = LoseReason == LoseCause.Caught
                ? "生命耗尽　·　按 R 重新开始"
                : "按 R 重新开始";
            GUI.Label(new Rect(0f, Screen.height * 0.5f + 10f, Screen.width, 40f), sub, smallStyle);
            smallStyle.alignment = TextAnchor.MiddleLeft;
        }

        if (HasWon)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(0f, Screen.height * 0.5f - 90f, Screen.width, 180f), white);
            GUI.color = Color.white;
            centerStyle.normal.textColor = new Color(0.45f, 1f, 0.55f);
            GUI.Label(new Rect(0f, Screen.height * 0.5f - 70f, Screen.width, 60f), "逃出来了！", centerStyle);
            smallStyle.alignment = TextAnchor.MiddleCenter;
            smallStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(0f, Screen.height * 0.5f + 10f, Screen.width, 40f),
                "用时 " + Elapsed.ToString("0") + " 秒　·　金币 " + CoinsCollected + " 枚　·　生命 " + Hearts + "/" + Mathf.Max(1, playerHearts) + "　·　按 R 再来一局", smallStyle);
            smallStyle.alignment = TextAnchor.MiddleLeft;
        }
    }
}
