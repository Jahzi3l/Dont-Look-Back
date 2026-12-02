using System.Collections.Generic;
using UnityEngine;

public partial class MazeGameManager : MonoBehaviour
{
    public enum LoseCause { None, Timeout, Caught }

    public MazePlayerController player;
    public Transform exitMarker;
    public Material coinMaterial;
    static Material coinTipMaterial;

    public int coinCount = 18;
    public float coinPickupRadius = 0.9f;
    [Tooltip("电池之间按走路距离算的最小间距（米），越大铺得越散")]
    public float coinMinSpacing = 6f;

    [Header("垂直层")]
    [Tooltip("墙顶栈道上的电池数量，0 表示不生成垂直层奖励")]
    public int roofCoinCount = 3;
    public bool useLegacyRoofStairs = false;
    public bool useBraidMaze = false;
    [Tooltip("墙顶高度，必须与场景里墙的实际高度一致")]
    public float roofHeight = 2.5f;
    private const float RoofBatteryY = 4.52f; // 二层楼板顶面 4.2 + 电池半径 0.32

    public int gridW = 41;
    public int gridH = 41;
    public float cell = 2f;
    public float spawnMinFrac = 0.35f;
    
    [Header("出口")]
    public float exitPathMin = 55f;
    public float exitPathMax = 85f;
    public float exitRepeatMinDist = 14f;
public float spawnMaxFrac = 0.85f;

    [Header("地图结构")]
    public int loopDoorCount = 26;
    public float loopDoorMinSpacing = 4f;

    public int playerHearts = 2;
    [Tooltip("每局生成的追猎者数量")]
    public int chaserCount = 1;
    public float chaserSpeed = 7.4f;
    public float chaserHitRadius = 1.15f;

    [Tooltip("追猎者能够到的垂直高度差（米），超过就打不到墙顶上的玩家")]
    public float chaserVerticalReach = 1.2f;
    public float chaserStunSeconds = 1.0f;
    public float hurtInvuln = 1.1f;
    public float knockbackDistance = 1.6f;
    public float chaserSpawnMinPlayerDist = 24f;
    public float chaserSpawnMinChaserDist = 16f;

    [Header("追猎者 V2")]
    [Tooltip("开启后由 ChaserBrain 接管感知与决策；关闭则完全回到旧逻辑")]
    public bool chaserBrainV2 = true;

    [Header("陷阱")]
    [Tooltip("每局生成的陷阱数量")]
    public int trapCount = 4;
    [Tooltip("激活陷阱的响声半径：这个范围内的追猎者会循声过来查看")]
    public float trapArmNoiseRadius = 12f;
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
    public float trapMinSpacing = 14f;

    [Header("逃生者技能")]
    [Tooltip("吃满几枚金币填满能量槽")]
    public int abilityCharges = 3;
    [Tooltip("技能1：体力锁定在上限的秒数")]
    public float skillStaminaLockSeconds = 6f;
    [Tooltip("技能2：护盾持续秒数，挡下一次攻击后消失")]
    public float skillShieldSeconds = 12f;
    [Tooltip("技能2：挡刀后追猎者的短晕秒数")]
    public float shieldStunSeconds = 1f;
    [Tooltip("技能3：无声持续秒数（期间任何动作都不会发出声音）")]
    public float skillSilenceSeconds = 8f;


    private float graceTimer;
    public float Elapsed { get; private set; }
    public int CoinsCollected { get; private set; }
    public int Hearts { get; private set; }
    public bool IsPlaying { get; private set; }
    public bool HasLost { get; private set; }
    public bool HasWon { get; private set; }
    public LoseCause LoseReason { get; private set; }
    public float AbilityCharge01 { get { return abilityCharge01; } }
    public bool AbilityFull { get { return abilityCharge01 >= 0.999f; } }

    private Transform coinRoot;
    private Transform keyRoot;
    private Transform roofRoot;
    private Transform chaserRoot;
    private readonly List<Transform> coins = new List<Transform>();
    private readonly List<Transform> keys = new List<Transform>();
    // 锁在柜子里的钥匙：开度不足一半时不能拿，避免隔着柜门吸走。
    private readonly Dictionary<Transform, MazeCabinet> keyCabinet = new Dictionary<Transform, MazeCabinet>();
    private readonly List<MazeChaser> chasers = new List<MazeChaser>();

    // ===== 密钥：两把，锁住安全出口 =====
    const int KeysNeeded = 2;
    int keysCollected;
    bool keyWakeDone;
    float keyLockToastCd;
    Material keyMaterial;

    // ===== B1 备用发电机 / 供电 =====
    const int GenLayer = 2;
    const float PowerDuration = 70f;
    const float SightRangeDark = 8f;
    const float SightRangeLit = 14f;
    const float GeneratorInteractRadius = 2.8f;
    const float FuelPickupRadius = 2.3f;
    const float GeneratorHoldSeconds = 2.0f;

    MazePower power = new MazePower();
    Transform fuelRoot;
    Transform guardRailsRoot;
    Transform generatorRoot;
    Vector3 generatorPos;
    readonly List<MazeFuel> fuels = new List<MazeFuel>();
    int fuelCarried;
    int fuelUsed;
    bool nearGenerator;
    MazeFuel nearFuel;
    float generatorHold;
    float generatorProgress;
    bool powerOn;
    float powerTimer;
    Material lampHoodLitMat;
    Material lampStemMat;
    Material generatorBulbMat;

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
    private Vector3 exitDoorPos;
    private int exitWallX;
    private int exitWallY;
    private string exitGateLabel = "安全出口";
    private bool wasCrouching;
    private bool crouchHintShown;

    // ===== 出口：三扇实体安全出口，每局随机启用一扇 =====
    struct ExitGateDef
    {
        public string label;
        public float ax;
        public float az;
        public ExitGateDef(string label, float ax, float az)
        {
            this.label = label;
            this.ax = ax;
            this.az = az;
        }
    }

    static readonly ExitGateDef[] ExitGates = new ExitGateDef[]
    {
        new ExitGateDef("门诊大厅正门", 41f, 3f),
        new ExitGateDef("东南消防楼梯间", 79f, 79f),
        new ExitGateDef("太平间后勤门", 3f, 79f),
    };

    class FxRig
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

    FxRig exitFx;

    Transform trapRoot;
    readonly List<MazeTrap> traps = new List<MazeTrap>();
    readonly List<MazeHazard> hazards = new List<MazeHazard>();
    Transform hazardRoot;
    Transform propsRoot;
    // 静态陈设（HospitalProps 下的床、柜、桌、椅）的包围盒缓存，摆柜子时避让用
    readonly List<Bounds> staticPropBounds = new List<Bounds>();

    // ===== 剧情层：笔记 / 标语 / 可交互柜子 =====
    Transform loreRoot;
    Transform cabinetRoot;
    readonly List<MazeNotePickup> notes = new List<MazeNotePickup>();
    readonly List<MazeSignBoard> signs = new List<MazeSignBoard>();
    readonly List<Vector2Int> roomSpotBuffer = new List<Vector2Int>();
    MazeNotePickup noteNear;
    MazeSignBoard signNear;
    MazeCabinet cabinetNear;
    bool loreFocus;
    bool lorePanelOpen;
    string loreTitle = "";
    string loreBody = "";
    string loreFoot = "";
    MazeHazard hazardNear;
    float hazardHold;
    // 交互仲裁用：机关和 lore 各自到玩家的最近距离（平方），谁小谁拿 F 键
    float hazardBestSq = float.MaxValue;
    float loreBestSq = float.MaxValue;
    int itemsUsed;
    int hazardsUsed;
    Texture2D miniTex;
    int miniLayer = -1;
    Texture2D bigTex;
    int bigLayer = -1;
    bool showBigMap;

    // 配电箱：不再刷在房间角落，改挂到「门洞正对面的走廊墙」上。
    // 玩家在走廊里一眼能看到；拉闸后电弧横穿走廊、顺着门洞打进房间，追猎者进出房门都会踩。
    struct BreakerSpot
    {
        public readonly float X;
        public readonly float Z;
        public readonly float Yaw;
        public BreakerSpot(float x, float z, float yaw) { X = x; Z = z; Yaw = yaw; }
    }
    static readonly BreakerSpot[] BreakerSpots =
    {
        // 坐标都贴在走廊一侧的墙面上（离墙 0.3m），Yaw 让电弧 local +x 横穿走廊。
        new BreakerSpot(29.7f, 16f, 180f),   // NW 东门北侧，电弧朝 -X
        new BreakerSpot(13f, 29.7f, 90f),    // NW 南门西侧，电弧朝 -Z
        new BreakerSpot(41f, 29.7f, 90f),    // N 南门，电弧朝 -Z
        new BreakerSpot(52.3f, 16f, 0f),     // NE 西门北侧，电弧朝 +X
        new BreakerSpot(52.3f, 44f, 0f),     // E 西门，电弧朝 +X
        new BreakerSpot(52.3f, 65f, 0f),     // SE 西门，电弧朝 +X
        new BreakerSpot(69f, 29.7f, 90f),    // NE 南门，电弧朝 -Z
        new BreakerSpot(29.7f, 44f, 180f),   // W 东门，电弧朝 -X
        new BreakerSpot(29.7f, 72f, 180f),   // SW 东门，电弧朝 -X
        new BreakerSpot(13f, 52.3f, -90f),   // SW 北门，电弧朝 +Z
        new BreakerSpot(41f, 52.3f, -90f),   // S 北门，电弧朝 +Z
        new BreakerSpot(69f, 52.3f, -90f),   // SE 北门，电弧朝 +Z
    };
    readonly int[] breakerPick = new int[3];

    void PickBreakerSpots()
    {
        List<int> pool = new List<int>();
        for (int i = 0; i < BreakerSpots.Length; i++) pool.Add(i);
        for (int i = 0; i < breakerPick.Length; i++)
        {
            int k = Random.Range(i, pool.Count);
            int t = pool[i]; pool[i] = pool[k]; pool[k] = t;
            breakerPick[i] = pool[i];
        }
    }

    void BuildHazards()
    {
        if (hazardRoot != null) Destroy(hazardRoot.gameObject);
        hazards.Clear();
        hazardNear = null;
        hazardHold = 0f;
        PickBreakerSpots();
        var root = new GameObject("Hazards");
        hazardRoot = root.transform;
        int idx = 0;
        for (int layer = 0; layer < 3; layer++)
        {
            float ground = MazeChaser.FloorY(layer) - MazeChaser.GroundY;
            BreakerSpot spot = BreakerSpots[breakerPick[layer]];
            Vector3 pos = new Vector3(spot.X, ground, spot.Z);
            hazards.Add(MazeHazard.CreateAt(HazardKind.Breaker, layer, pos, spot.Yaw, idx++, hazardRoot));
            hazards.Add(MazeHazard.Create(HazardKind.Oxygen, layer, 20, 12, idx++, hazardRoot));
            hazards.Add(MazeHazard.Create(HazardKind.Ceiling, layer, 32, 20, idx++, hazardRoot));
            hazards.Add(MazeHazard.Create(HazardKind.Sprinkler, layer, 20, 28, idx++, hazardRoot));
        }
        Debug.Log("[Hazard] devices=" + hazards.Count + " breaker=" + breakerPick[0] + "/" + breakerPick[1] + "/" + breakerPick[2]);
    }

    void UpdateHazards()
    {
        hazardNear = null;
        hazardBestSq = float.MaxValue;
        if (!IsPlaying || player == null) { hazardHold = 0f; return; }
        Vector3 p = player.transform.position;
        // 机关大多装在高处（喷淋挂在门楣、吊顶钢架贴着天花板），水平距离天然偏大。
        // 原来 2.6m 会让玩家站在门洞外面差一点点够不着，放到 3.5m。
        float best = 12.25f;
        for (int i = 0; i < hazards.Count; i++)
        {
            var h = hazards[i];
            if (h == null || h.IsUsed) continue;
            // 三层机关的水平坐标是重合的（同一个格子），必须按高度分层，
            // 否则会选到楼下那台，激活了也看不见任何效果。
            if (Mathf.Abs(h.transform.position.y - p.y) > 2.2f) continue;
            Vector3 d = h.transform.position - p;
            d.y = 0f;
            float sq = d.sqrMagnitude;
            if (sq < best) { best = sq; hazardNear = h; }
        }
        if (hazardNear != null) hazardBestSq = best;
    }

    // F 键的唯一消费者：机关和 lore 谁近谁拿。
    // 以前 UpdateHazards 开头是 `if (loreFocus) return;` —— 机关旁边只要有便签/标语/柜子，
    // lore 就把 F 全吞了，机关永远按不动。
    void UpdateInteract()
    {
        if (!IsPlaying || flowPaused || lorePanelOpen) { hazardHold = 0f; return; }
        bool hazardWins = hazardNear != null && hazardBestSq <= loreBestSq;

        if (hazardWins)
        {
            if (Input.GetKey(KeyCode.F))
            {
                hazardHold += Time.deltaTime;
                if (hazardHold >= 0.8f)
                {
                    ShowSkillToast("已启动 · " + hazardNear.DisplayName, 1.6f);
                    hazardsUsed++;
                    hazardNear.Activate();
                    hazardHold = 0f;
                }
            }
            else hazardHold = 0f;
            return;
        }

        hazardHold = 0f;
        if (!loreFocus) return;
        if (!Input.GetKeyDown(KeyCode.F)) return;
        if (noteNear != null) PickUpNote(noteNear);
        else if (signNear != null) ReadSign(signNear);
        else if (cabinetNear != null) cabinetNear.Toggle();
    }

    void DrawHazardPrompt()
    {
        if (!IsPlaying || hazardNear == null) return;
        // 机关只有真的拿到焦点才画提示，否则会和 lore 的提示同时冒出来
        if (loreFocus && loreBestSq < hazardBestSq) return;
        var style = new GUIStyle(GUI.skin.box);
        style.alignment = TextAnchor.MiddleCenter;
        style.fontSize = 16;
        // 原来画在 Screen.height - 132，正好压在体力条和技能条那一排，看不见。
        // 提到画面下方三分之一处（约 70% 高度），避开所有底部 UI。
        GUI.Box(new Rect(Screen.width * 0.5f - 150f, Screen.height * 0.70f, 300f, 34f),
            hazardNear.PromptText + "  " + Mathf.RoundToInt(hazardHold / 0.8f * 100f) + "%", style);
    }


    readonly List<MazeItemPickup> items = new List<MazeItemPickup>();
    Transform itemRoot;
    int[] itemCounts = new int[3];
    MazeTrap trapNear;
    float trapHoldTimer;
    float trapTriggerFlash;

    MazeDoor doorNear;
    bool doorFocus;
    bool doorKeyActive;
    float doorKeyTimer;
    const float doorInteractRadius = 2.8f;
    const float doorTapSeconds = 0.28f;
    const float wedgeSeconds = 8f;

    private GUIStyle skillStyle;
    float abilityCharge01;
    bool shieldArmed;
    float shieldTimer;
    float shieldFlash;
    float skillFlash;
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
        MazeAtmosphere.Apply();

        if (player != null) startPos = player.transform.position;

        if (exitMarker != null)
        {
            Collider ec = exitMarker.GetComponent<Collider>();
            if (ec != null) ec.enabled = false;
        }

        if (useBraidMaze) BraidMaze();
        BuildGuardRails();
        MazeChaser.ResetGrid();
        StartNewGame();
    }

void StartNewGame()
    {
        HasLost = false;
        HasWon = false;
        IsPlaying = true;
        LoseReason = LoseCause.None;
        Elapsed = 0f;
        graceTimer = 10f;
        CoinsCollected = 0;
        power.Reset();
        powerOn = false;
        powerTimer = 0f;
        fuelCarried = 0;
        fuelUsed = 0;
        generatorHold = 0f;
        generatorProgress = 0f;
        nearGenerator = false;
        nearFuel = null;
        if (fuelRoot != null) { Destroy(fuelRoot.gameObject); fuelRoot = null; }
        if (generatorRoot != null) { Destroy(generatorRoot.gameObject); generatorRoot = null; }
        fuels.Clear();
        Hearts = playerHearts;
        pickupFlash = 0f;
        invulnTimer = 0f;
        hitFlash = 0f;
        heartShake = 0f;
        hurtFloat = 0f;
        abilityCharge01 = 0f;
        shieldArmed = false;
        shieldTimer = 0f;
        shieldFlash = 0f;
        itemCounts = new int[3];
        skillFlash = 0f;
        skillToast = 0f;
        skillToastText = "";
        itemsUsed = 0;
        hazardsUsed = 0;
        miniLayer = -1;
        bigLayer = -1;
        showBigMap = false;
        wasCrouching = false;
        crouchHintShown = false;

        ResetDoors();
        Vector3 spawn = startPos;
        if (player != null)
        {
            player.controllable = true;
            spawn = PickSpawnCell();
            Quaternion facing = Quaternion.Euler(0f, Random.Range(0, 4) * 90f, 0f);
            player.SetStart(spawn, facing);
            startPos = spawn;

            MazeFlashlight flash = player.GetComponent<MazeFlashlight>();
            if (flash == null) flash = player.gameObject.AddComponent<MazeFlashlight>();
            flash.ResetCharge();
        }

        PickExit(spawn);

        SpawnChasers();
        EnsureAudio();
        skillToast = 5f;
        skillToastText = "走路很轻；冲刺会把它引过来";
        if (chasers.Count > 0) MazeChaser.RebuildField(chasers[0].FieldTarget);
        else if (player != null) MazeChaser.RebuildField(player.transform.position);

        RebuildCoins(spawn);
        if (propsRoot == null) { var propsGo = new GameObject("Props"); propsRoot = propsGo.transform; }
        for (int pl = 0; pl < 3; pl++) MazeProps.Build(propsRoot, pl);
        BuildHazards();
        BuildItems();
        BuildLore();
        BuildCabinets();
        HideItemsInCabinets();
        // 钥匙要落在桌面上或柜子里，必须等道具和柜子都建好再摆。
        BuildKeys(spawn);
        if (useLegacyRoofStairs) BuildRoofLayer(spawn); else BuildUpperFloorCoins();

        SetPlayerTint(Color.white, 0f);
        BuildPowerSystem(spawn);
        FlowReset();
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
        // 出口距离场只按出口所在层（F1）的 x/z 建；站在正下方 B1 同格不能算“附近”。
        if (Mathf.Abs(p.y - exitPos.y) > 2.0f) return 999f;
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

        int ex = -1, ey = -1;
        string gateLabel = "安全出口";
        int first = Random.Range(0, ExitGates.Length);
        for (int attempt = 0; attempt < ExitGates.Length; attempt++)
        {
            ExitGateDef gate = ExitGates[(first + attempt) % ExitGates.Length];
            if (FindGateCell(gate, open, dist, out ex, out ey))
            {
                gateLabel = gate.label;
                break;
            }
            ex = -1;
        }
        if (ex < 0)
        {
            if (!PickRandomExitCell(open, dist, out ex, out ey)) return;
        }

        int wallX, wallY;
        FindWallDirection(ex, ey, open, out wallX, out wallY);

        exitPos = new Vector3(ex * cell + cell * 0.5f, 0.06f, ey * cell + cell * 0.5f);
        exitDoorPos = new Vector3(
            exitPos.x + wallX * (cell * 0.5f - 0.03f),
            1.15f,
            exitPos.z + wallY * (cell * 0.5f - 0.03f));
        exitWallX = wallX;
        exitWallY = wallY;
        exitGateLabel = gateLabel;
        lastExitPos = exitPos;
        exitDistField = BuildDistanceFrom(ex, ey);
        if (exitMarker != null) exitMarker.position = exitPos;
        BuildExitFx();
        Debug.Log(string.Format("[Maze] 出口：{0}，路径 {1:F1} 米，格 ({2},{3})，门朝 ({4},{5})",
            gateLabel, dist[ex, ey] * cell, ex, ey, wallX, wallY));
    }

    // ===== 实体安全出口：双开防火门 + 门楣灯箱 + 门缝冷光 =====
    void BuildExitGate()
    {
        Vector3 wallDir = new Vector3(exitWallX, 0f, exitWallY);
        if (wallDir.sqrMagnitude < 0.01f) wallDir = Vector3.back;

        GameObject root = new GameObject("ExitGate");
        root.transform.SetParent(transform, false);
        root.transform.position = new Vector3(exitDoorPos.x, 0f, exitDoorPos.z);
        root.transform.rotation = Quaternion.LookRotation(-wallDir);

        Material frameMat = MakeGateMaterial(new Color(0.05f, 0.085f, 0.07f), new Color(0.018f, 0.03f, 0.026f));
        Material leafMat  = MakeGateMaterial(new Color(0.10f, 0.19f, 0.135f), new Color(0.03f, 0.085f, 0.05f));
        Material glassMat = MakeGateMaterial(new Color(0.30f, 0.45f, 0.36f), new Color(0.06f, 0.16f, 0.09f));

        MakeGateBox(root.transform, "FrameL",    new Vector3(-1.10f, 1.09f, -0.02f), new Vector3(0.10f, 2.18f, 0.10f), frameMat);
        MakeGateBox(root.transform, "FrameR",    new Vector3( 1.10f, 1.09f, -0.02f), new Vector3(0.10f, 2.18f, 0.10f), frameMat);
        MakeGateBox(root.transform, "FrameTop",  new Vector3(0f, 2.18f, -0.02f), new Vector3(2.30f, 0.10f, 0.10f), frameMat);
        MakeGateBox(root.transform, "Threshold", new Vector3(0f, 0.025f, -0.02f), new Vector3(2.20f, 0.05f, 0.24f), frameMat);

        GameObject leafL = MakeGateBox(root.transform, "LeafL", new Vector3(-0.52f, 1.02f, -0.06f), new Vector3(1.02f, 2.02f, 0.05f), leafMat);
        GameObject leafR = MakeGateBox(root.transform, "LeafR", new Vector3( 0.52f, 1.02f, -0.06f), new Vector3(1.02f, 2.02f, 0.05f), leafMat);
        leafL.transform.localRotation = Quaternion.Euler(0f, -6f, 0f);
        leafR.transform.localRotation = Quaternion.Euler(0f,  6f, 0f);

        MakeGateBox(leafL.transform, "GlassL", new Vector3(0f, 0.30f, 0.02f), new Vector3(0.60f, 0.55f, 0.012f), glassMat);
        MakeGateBox(leafR.transform, "GlassR", new Vector3(0f, 0.30f, 0.02f), new Vector3(0.60f, 0.55f, 0.012f), glassMat);
        MakeGateBox(leafL.transform, "BarL", new Vector3(0.12f, -0.08f, 0.035f), new Vector3(0.62f, 0.05f, 0.04f), frameMat);
        MakeGateBox(leafR.transform, "BarR", new Vector3(-0.12f, -0.08f, 0.035f), new Vector3(0.62f, 0.05f, 0.04f), frameMat);

        // 门楣灯箱：背板 + 自发光牌面（纯图形 + EXIT）
        MakeGateBox(root.transform, "BoardBack", new Vector3(0f, 2.56f, -0.02f), new Vector3(0.78f, 0.44f, 0.05f), frameMat);
        Material signMat = new Material(Shader.Find("Unlit/Texture"));
        signMat.mainTexture = GetExitSignTexture();
        signMat.mainTextureScale = new Vector2(-1f, 1f);
        signMat.mainTextureOffset = new Vector2(1f, 0f);
        GameObject board = GameObject.CreatePrimitive(PrimitiveType.Quad);
        board.name = "ExitBoard";
        board.transform.SetParent(root.transform, false);
        board.transform.localPosition = new Vector3(0f, 2.56f, 0.02f);
        board.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        board.transform.localScale = new Vector3(0.72f, 0.40f, 1f);
        board.GetComponent<MeshRenderer>().sharedMaterial = signMat;
        StripCollider(board);

        // 门楣灯：只照门脸一小片，暗处能看见、离远看不见
        GameObject lampObj = new GameObject("GateLamp");
        lampObj.transform.SetParent(root.transform, false);
        lampObj.transform.localPosition = new Vector3(0f, 2.35f, 0.35f);
        Light lamp = lampObj.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = new Color(0.35f, 0.95f, 0.55f);
        lamp.range = 4.2f;
        lamp.intensity = 0.6f;
        lamp.shadows = LightShadows.None;
        power.AddSignLight(lamp);

        // 门缝往房间里漏出的一道冷光，贴地
        Material spillMat = MakeAdditiveMaterial(GetRadialGlowTexture(), new Color(0.35f, 1f, 0.55f, 0.55f));
        spillMat.renderQueue = 3100;
        GameObject spill = GameObject.CreatePrimitive(PrimitiveType.Quad);
        spill.name = "DoorSpill";
        spill.transform.SetParent(root.transform, false);
        spill.transform.localPosition = new Vector3(0f, 0.035f, 0.55f);
        spill.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        spill.transform.localScale = new Vector3(2.30f, 1.15f, 1f);
        spill.GetComponent<MeshRenderer>().sharedMaterial = spillMat;
        StripCollider(spill);

        Debug.Log("[Maze] 安全出口门已就位：" + exitGateLabel);
    }

    Material MakeGateMaterial(Color baseColor, Color emission)
    {
        Shader sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
        Material m = new Material(sh);
        m.name = "ExitGateMat";
        m.color = baseColor;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emission);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        return m;
    }

    bool FindGateCell(ExitGateDef gate, bool[,] open, int[,] dist, out int gx, out int gy)
    {
        gx = -1;
        gy = -1;
        int cx = Mathf.Clamp(Mathf.FloorToInt(gate.ax / cell), 0, gridW - 1);
        int cy = Mathf.Clamp(Mathf.FloorToInt(gate.az / cell), 0, gridH - 1);
        for (int r = 0; r <= 8 && gx < 0; r++)
        {
            for (int dx = -r; dx <= r && gx < 0; dx++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                    int x = cx + dx, y = cy + dy;
                    if (x < 1 || y < 1 || x >= gridW - 1 || y >= gridH - 1) continue;
                    if (!open[x, y] || dist[x, y] < 0) continue;
                    if (dist[x, y] * cell < 40f) continue;
                    if (!HasBlockedNeighbor(x, y, open)) continue;
                    gx = x;
                    gy = y;
                    break;
                }
            }
        }
        return gx >= 0;
    }

    bool HasBlockedNeighbor(int x, int y, bool[,] open)
    {
        int[] dxs = { 0, 0, -1, 1 };
        int[] dys = { -1, 1, 0, 0 };
        for (int i = 0; i < 4; i++)
        {
            int nx = x + dxs[i], ny = y + dys[i];
            if (nx < 0 || ny < 0 || nx >= gridW || ny >= gridH || !open[nx, ny]) return true;
        }
        return false;
    }

    void FindWallDirection(int x, int y, bool[,] open, out int wx, out int wy)
    {
        int[] dxs = { 0, 0, -1, 1 };
        int[] dys = { -1, 1, 0, 0 };
        int best = int.MaxValue;
        wx = 0;
        wy = 0;
        for (int i = 0; i < 4; i++)
        {
            int nx = x + dxs[i], ny = y + dys[i];
            bool blocked = nx < 0 || ny < 0 || nx >= gridW || ny >= gridH || !open[nx, ny];
            if (!blocked) continue;
            int edge;
            if (dxs[i] < 0) edge = x;
            else if (dxs[i] > 0) edge = gridW - 1 - x;
            else if (dys[i] < 0) edge = y;
            else edge = gridH - 1 - y;
            if (edge < best) { best = edge; wx = dxs[i]; wy = dys[i]; }
        }
    }

    bool PickRandomExitCell(bool[,] open, int[,] dist, out int ex, out int ey)
    {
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
            if (bx < 0) { ex = -1; ey = -1; return false; }
            pool.Add(bx * gridH + by);
        }

        int pick = pool[Random.Range(0, pool.Count)];
        ex = pick / gridH;
        ey = pick % gridH;
        return true;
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


    // ===== 出口光效：贴地一圈淡绿光晕，不挡视野、不立柱子 =====
    void BuildExitFx()
    {
        // 运行时兜底：出口标记对象可能没生成，直接按 exitPos 建效果，
        // 不然这一行会把整段出口光效和标识一起挡掉。
        if (exitMarker == null)
        {
            GameObject marker = new GameObject("ExitMarker");
            marker.transform.SetParent(transform, false);
            marker.transform.position = exitPos;
            exitMarker = marker.transform;
        }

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

        // 出口门口的地面光斑、粒子环和绿色点光已按需求去掉，只留门上方的安全出口灯箱。
        BuildExitGate();
        BuildExitGuide(root.transform);
    }


    // ===== 安全出口标识：绿色灯箱 + 最后一段地面导向箭头 =====
    static Texture2D exitSignTex;
    static Texture2D exitArrowTex;

    static void ExitTexSet(Color[] px, int w, int h, int x, int y, Color c)
    {
        if (x < 0 || y < 0 || x >= w || y >= h) return;
        px[y * w + x] = c;
    }

    static void ExitTexRect(Color[] px, int w, int h, float x0, float y0, float x1, float y1, Color c)
    {
        int a = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(x0, x1) * w), 0, w - 1);
        int b = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(x0, x1) * w), 0, w - 1);
        int p = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(y0, y1) * h), 0, h - 1);
        int q = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(y0, y1) * h), 0, h - 1);
        for (int y = p; y <= q; y++)
            for (int x = a; x <= b; x++)
                ExitTexSet(px, w, h, x, y, c);
    }

    static void ExitTexFrame(Color[] px, int w, int h, float x0, float y0, float x1, float y1, float t, Color c)
    {
        ExitTexRect(px, w, h, x0, y0, x1, y0 + t, c);
        ExitTexRect(px, w, h, x0, y1 - t, x1, y1, c);
        ExitTexRect(px, w, h, x0, y0, x0 + t, y1, c);
        ExitTexRect(px, w, h, x1 - t, y0, x1, y1, c);
    }

    static void ExitTexDisc(Color[] px, int w, int h, float cx, float cy, float r, Color c)
    {
        int x0 = Mathf.Clamp(Mathf.FloorToInt((cx - r) * w), 0, w - 1);
        int x1 = Mathf.Clamp(Mathf.CeilToInt((cx + r) * w), 0, w - 1);
        int y0 = Mathf.Clamp(Mathf.FloorToInt((cy - r) * h), 0, h - 1);
        int y1 = Mathf.Clamp(Mathf.CeilToInt((cy + r) * h), 0, h - 1);
        float pcx = cx * w, pcy = cy * h, rx = r * w, ry = r * h;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = (x + 0.5f - pcx) / rx;
                float dy = (y + 0.5f - pcy) / ry;
                if (dx * dx + dy * dy <= 1f) ExitTexSet(px, w, h, x, y, c);
            }
    }

    static void ExitTexLine(Color[] px, int w, int h, float ax, float ay, float bx, float by, float thick, Color c)
    {
        int x0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(ax, bx) - thick) * w), 0, w - 1);
        int x1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(ax, bx) + thick) * w), 0, w - 1);
        int y0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(ay, by) - thick) * h), 0, h - 1);
        int y1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(ay, by) + thick) * h), 0, h - 1);
        float axp = ax * w, ayp = ay * h, bxp = bx * w, byp = by * h;
        float th = thick * h;
        float vx = bxp - axp, vy = byp - ayp;
        float len2 = vx * vx + vy * vy;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float px2 = x + 0.5f - axp, py2 = y + 0.5f - ayp;
                float tt = len2 > 0.0001f ? Mathf.Clamp01((px2 * vx + py2 * vy) / len2) : 0f;
                float qx = px2 - vx * tt, qy = py2 - vy * tt;
                if (qx * qx + qy * qy <= th * th) ExitTexSet(px, w, h, x, y, c);
            }
    }

    // 绿底 + 白色奔跑小人 + 右侧门框：一眼能认出是安全出口
    static Texture2D GetExitSignTexture()
    {
        Texture2D bakedDoor = Resources.Load<Texture2D>("ExitBoard/BoardDoor");
        if (bakedDoor != null) return bakedDoor;
        if (exitSignTex != null) return exitSignTex;
        const int w = 512, h = 256;
        exitSignTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        exitSignTex.name = "ExitSignTex";
        exitSignTex.wrapMode = TextureWrapMode.Clamp;
        exitSignTex.filterMode = FilterMode.Bilinear;

        Color bg = new Color(0.02f, 0.42f, 0.21f, 1f);
        Color edge = new Color(0.12f, 1f, 0.58f, 1f);
        Color inner = new Color(0.006f, 0.18f, 0.095f, 1f);
        Color white = new Color(1f, 1f, 1f, 1f);

        Color[] px = new Color[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = bg;

        // 外圈亮绿描边 + 内侧压暗
        ExitTexFrame(px, w, h, 0.012f, 0.024f, 0.988f, 0.976f, 0.028f, edge);
        ExitTexFrame(px, w, h, 0.048f, 0.096f, 0.952f, 0.904f, 0.008f, inner);

        // 小人：头 / 躯干 / 双臂 / 双腿，朝右侧门跑
        ExitTexDisc(px, w, h, 0.405f, 0.710f, 0.055f, white);
        ExitTexLine(px, w, h, 0.408f, 0.650f, 0.432f, 0.435f, 0.034f, white);
        ExitTexLine(px, w, h, 0.420f, 0.590f, 0.520f, 0.505f, 0.030f, white);
        ExitTexLine(px, w, h, 0.420f, 0.590f, 0.315f, 0.525f, 0.030f, white);
        ExitTexLine(px, w, h, 0.432f, 0.435f, 0.548f, 0.180f, 0.034f, white);
        ExitTexLine(px, w, h, 0.432f, 0.435f, 0.312f, 0.160f, 0.034f, white);

        // 门框 + 把手
        ExitTexFrame(px, w, h, 0.660f, 0.140f, 0.900f, 0.860f, 0.020f, white);
        ExitTexRect(px, w, h, 0.666f, 0.146f, 0.894f, 0.854f, bg);
        ExitTexDisc(px, w, h, 0.858f, 0.500f, 0.011f, white);

        exitSignTex.SetPixels(px);
        exitSignTex.Apply();
        return exitSignTex;
    }

    // 朝上的实心箭头，贴在最后一段路上
    static Texture2D GetExitArrowTexture()
    {
        if (exitArrowTex != null) return exitArrowTex;
        const int n = 128;
        exitArrowTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        exitArrowTex.name = "ExitArrowTex";
        exitArrowTex.wrapMode = TextureWrapMode.Clamp;
        exitArrowTex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[n * n];
        for (int i = 0; i < px.Length; i++) px[i] = new Color(1f, 1f, 1f, 0f);
        for (int y = 0; y < n; y++)
        {
            float v = (y + 0.5f) / n;
            float half;
            if (v >= 0.94f) continue;
            else if (v >= 0.44f) half = 0.30f * (0.94f - v) / 0.50f;
            else if (v >= 0.06f) half = 0.105f;
            else continue;
            int x0 = Mathf.Clamp(Mathf.RoundToInt((0.5f - half) * n), 0, n - 1);
            int x1 = Mathf.Clamp(Mathf.RoundToInt((0.5f + half) * n), 0, n - 1);
            for (int x = x0; x <= x1; x++) px[y * n + x] = new Color(1f, 1f, 1f, 1f);
        }
        exitArrowTex.SetPixels(px);
        exitArrowTex.Apply();
        return exitArrowTex;
    }

    // 墙面疏散牌：绿底 + 白色奔跑小人 + 方向箭头（0 右 / 1 左 / 2 直行）
    static Texture2D[] exitBoardTexs;

    static Texture2D GetExitBoardTexture(int dir)
    {
        string resName = dir == 1 ? "ExitBoard/BoardLeft" : (dir == 2 ? "ExitBoard/BoardDown" : "ExitBoard/BoardRight");
        Texture2D baked = Resources.Load<Texture2D>(resName);
        if (baked != null) return baked;
        if (exitBoardTexs == null) exitBoardTexs = new Texture2D[3];
        if (exitBoardTexs[dir] != null) return exitBoardTexs[dir];
        const int w = 512, h = 256;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.name = "ExitBoardTex" + dir;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color bg = new Color(0.015f, 0.30f, 0.145f, 1f);
        Color edge = new Color(0.55f, 1f, 0.66f, 1f);
        Color white = new Color(0.95f, 1f, 0.96f, 1f);

        Color[] px = new Color[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = bg;
        ExitTexFrame(px, w, h, 0.010f, 0.018f, 0.990f, 0.982f, 0.024f, edge);
        ExitTexFrame(px, w, h, 0.040f, 0.070f, 0.960f, 0.930f, 0.006f, new Color(0.006f, 0.13f, 0.07f, 1f));

        ExitTexDisc(px, w, h, 0.190f, 0.735f, 0.048f, white);
        ExitTexLine(px, w, h, 0.192f, 0.678f, 0.208f, 0.455f, 0.032f, white);
        ExitTexLine(px, w, h, 0.200f, 0.620f, 0.272f, 0.560f, 0.028f, white);
        ExitTexLine(px, w, h, 0.200f, 0.606f, 0.132f, 0.552f, 0.028f, white);
        ExitTexLine(px, w, h, 0.208f, 0.455f, 0.282f, 0.198f, 0.032f, white);
        ExitTexLine(px, w, h, 0.208f, 0.455f, 0.128f, 0.188f, 0.032f, white);

        if (dir == 2)
        {
            ExitTexLine(px, w, h, 0.690f, 0.520f, 0.690f, 0.235f, 0.052f, white);
            ExitTexLine(px, w, h, 0.690f, 0.235f, 0.598f, 0.345f, 0.052f, white);
            ExitTexLine(px, w, h, 0.690f, 0.235f, 0.782f, 0.345f, 0.052f, white);
        }
        else
        {
            ExitTexLine(px, w, h, 0.560f, 0.500f, 0.860f, 0.500f, 0.052f, white);
            if (dir == 0)
            {
                ExitTexLine(px, w, h, 0.860f, 0.500f, 0.748f, 0.392f, 0.052f, white);
                ExitTexLine(px, w, h, 0.860f, 0.500f, 0.748f, 0.608f, 0.052f, white);
            }
            else
            {
                ExitTexLine(px, w, h, 0.560f, 0.500f, 0.442f, 0.392f, 0.052f, white);
                ExitTexLine(px, w, h, 0.560f, 0.500f, 0.442f, 0.608f, 0.052f, white);
            }
        }

        tex.SetPixels(px);
        tex.Apply(false, false);
        exitBoardTexs[dir] = tex;
        return tex;
    }

    Material MakeExitBoardMaterial(Texture2D tex)
    {
        // 灯箱牌：走不受光照的 Unlit，暗走廊里也保持可读；绿底本身自带存在感。
        Shader sh = Shader.Find("Unlit/Texture");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Unlit/Texture");
        if (sh == null) sh = Shader.Find("Standard");
        Material m = new Material(sh);
        m.name = "ExitBoardMat";
        m.mainTexture = tex;
        // 牌面 Quad 绕 Y 转了 180° 才能看见，纹理会左右镜像；负 Tiling 抵回来。
        m.mainTextureScale = new Vector2(-1f, 1f);
        m.mainTextureOffset = new Vector2(1f, 0f);
        m.color = new Color(0.82f, 1f, 0.86f, 1f);
        return m;
    }

    GameObject MakeGateBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        return go;
    }


    void BuildExitSign(Transform parent)
    {
        int ex = Mathf.Clamp(Mathf.RoundToInt((exitPos.x - cell * 0.5f) / cell), 1, gridW - 2);
        int ey = Mathf.Clamp(Mathf.RoundToInt((exitPos.z - cell * 0.5f) / cell), 1, gridH - 2);

        // 来路 = 出口格四邻里离出口最远的开放格；牌面朝这个方向
        Vector3 come = Vector3.forward;
        int bestD = -1;
        int[] dxs = { 1, -1, 0, 0 };
        int[] dys = { 0, 0, 1, -1 };
        if (exitDistField != null)
        {
            for (int i = 0; i < 4; i++)
            {
                int nx = ex + dxs[i], ny = ey + dys[i];
                if (nx < 1 || ny < 1 || nx >= gridW - 1 || ny >= gridH - 1) continue;
                int d = exitDistField[nx, ny];
                if (d > bestD)
                {
                    bestD = d;
                    come = new Vector3(dxs[i], 0f, dys[i]);
                }
            }
        }
        come = come.sqrMagnitude > 0.01f ? come.normalized : Vector3.forward;

        Vector3 signPos = exitPos + come * 0.52f;
        signPos.y = 2.32f; // 地面 0 起算，牌心约 2.3m

        GameObject mount = new GameObject("ExitSign");
        mount.transform.SetParent(parent, true);
        mount.transform.position = signPos;
        mount.transform.rotation = Quaternion.LookRotation(-come, Vector3.up);

        // 背板（让侧面 / 背面看也是一块实体牌子）
        GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plate.name = "SignPlate";
        plate.transform.SetParent(mount.transform, false);
        plate.transform.localPosition = new Vector3(0f, 0f, 0.022f);
        plate.transform.localScale = new Vector3(1.50f, 0.72f, 0.05f);
        StripCollider(plate);
        Renderer pr = plate.GetComponent<Renderer>();
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        pr.sharedMaterial = MakeGlowMaterial(new Color(0.012f, 0.075f, 0.045f), new Color(0.01f, 0.10f, 0.05f));

        // 正反两面贴图
        Shader faceShader = Shader.Find("Unlit/Texture");
        if (faceShader == null) faceShader = Shader.Find("Sprites/Default");
        Material faceMat = new Material(faceShader);
        faceMat.mainTexture = GetExitSignTexture();
        if (faceMat.HasProperty("_Color")) faceMat.color = Color.white;

        // 背面 Quad 绕 Y 转了 180°，用独立镜像材质；正面保持正常。
        Material backMat = new Material(faceShader);
        backMat.mainTexture = GetExitSignTexture();
        backMat.mainTextureScale = new Vector2(-1f, 1f);
        backMat.mainTextureOffset = new Vector2(1f, 0f);
        if (backMat.HasProperty("_Color")) backMat.color = Color.white;

        GameObject front = GameObject.CreatePrimitive(PrimitiveType.Quad);
        front.name = "SignFace";
        front.transform.SetParent(mount.transform, false);
        front.transform.localPosition = new Vector3(0f, 0f, -0.028f);
        front.transform.localScale = new Vector3(1.42f, 0.64f, 1f);
        // 绿色光晕与牌下补光已按需求去掉，只留灯箱本身。
        StripCollider(front);
        Renderer fr = front.GetComponent<Renderer>();
        fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        fr.receiveShadows = false;
        fr.sharedMaterial = faceMat;
        power.AddBoard(fr);

        GameObject back = GameObject.CreatePrimitive(PrimitiveType.Quad);
        back.name = "SignFaceBack";
        back.transform.SetParent(mount.transform, false);
        back.transform.localPosition = new Vector3(0f, 0f, 0.072f);
        back.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        back.transform.localScale = new Vector3(1.42f, 0.64f, 1f);
        StripCollider(back);
        Renderer br = back.GetComponent<Renderer>();
        br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        br.receiveShadows = false;
        br.sharedMaterial = backMat;
        power.AddBoard(br);
    }

    void BuildExitGuide(Transform parent)
    {
        if (exitDistField == null) return;

        // 地面箭头已按需求去掉，只保留墙面疏散牌。
        BuildExitWallBoards(parent);
    }

    // ===== 墙面疏散引导牌：九片区 + 四条走廊每段至少一块 =====
    void BuildExitWallBoards(Transform parent)
    {
        if (exitDistField == null) return;
        bool[,] open = MazeChaser.OpenGrid;
        if (open == null) return;

        Material matR = MakeExitBoardMaterial(GetExitBoardTexture(0));
        Material matL = MakeExitBoardMaterial(GetExitBoardTexture(1));
        Material matD = MakeExitBoardMaterial(GetExitBoardTexture(2));
        Material backMat = MakeGlowMaterial(new Color(0.045f, 0.10f, 0.06f), new Color(0.012f, 0.040f, 0.022f));

        GameObject root = new GameObject("ExitWallBoards");
        root.transform.SetParent(parent, true);
        root.transform.position = Vector3.zero;
        root.transform.rotation = Quaternion.identity;

        List<RectInt> zones = new List<RectInt>();
        zones.Add(new RectInt(1, 1, 11, 11));
        zones.Add(new RectInt(15, 1, 11, 11));
        zones.Add(new RectInt(29, 1, 11, 11));
        zones.Add(new RectInt(1, 15, 11, 11));
        zones.Add(new RectInt(15, 15, 11, 11));
        zones.Add(new RectInt(29, 15, 11, 11));
        zones.Add(new RectInt(1, 29, 11, 11));
        zones.Add(new RectInt(15, 29, 11, 11));
        zones.Add(new RectInt(29, 29, 11, 11));
        zones.Add(new RectInt(12, 1, 3, 11));
        zones.Add(new RectInt(12, 15, 3, 11));
        zones.Add(new RectInt(12, 29, 3, 11));
        zones.Add(new RectInt(26, 1, 3, 11));
        zones.Add(new RectInt(26, 15, 3, 11));
        zones.Add(new RectInt(26, 29, 3, 11));
        zones.Add(new RectInt(1, 12, 11, 3));
        zones.Add(new RectInt(15, 12, 11, 3));
        zones.Add(new RectInt(29, 12, 11, 3));
        zones.Add(new RectInt(1, 26, 11, 3));
        zones.Add(new RectInt(15, 26, 11, 3));
        zones.Add(new RectInt(29, 26, 11, 3));

        List<Vector3> placed = new List<Vector3>();
        int count = 0;
        for (int z = 0; z < zones.Count; z++)
        {
            RectInt zone = zones[z];
            List<int> cells = new List<int>();
            int xMin = Mathf.Max(1, zone.xMin);
            int xMax = Mathf.Min(gridW - 2, zone.xMax);
            int yMin = Mathf.Max(1, zone.yMin);
            int yMax = Mathf.Min(gridH - 2, zone.yMax);
            for (int x = xMin; x <= xMax; x++)
            {
                for (int y = yMin; y <= yMax; y++)
                {
                    int d = exitDistField[x, y];
                    if (d < 2 || !open[x, y]) continue;
                    if (Vector3.Distance(CellCenter(x, y), exitPos) < 4.5f) continue;
                    if (!HasBlockedNeighbor(x, y, open)) continue;
                    cells.Add(x * gridH + y);
                }
            }
            if (cells.Count == 0) continue;
            cells.Sort((a, b) =>
            {
                int da = exitDistField[a / gridH, a % gridH];
                int db = exitDistField[b / gridH, b % gridH];
                return da.CompareTo(db);
            });

            int lastBucket = -999;
            int placedInZone = 0;
            for (int i = 0; i < cells.Count && placedInZone < 1; i++)
            {
                int id = cells[i];
                int x = id / gridH;
                int y = id % gridH;
                int d = exitDistField[x, y];
                int bucket = d / 6;
                if (bucket == lastBucket) continue;
                Vector3 c = CellCenter(x, y);
                bool tooNear = false;
                for (int k = 0; k < placed.Count; k++)
                {
                    if (Vector3.Distance(c, placed[k]) < 4.2f) { tooNear = true; break; }
                }
                if (tooNear) continue;
                if (BuildOneWallBoard(root.transform, x, y, matR, matL, matD, backMat))
                {
                    placed.Add(c);
                    lastBucket = bucket;
                    placedInZone++;
                    count++;
                }
            }
        }
        Debug.Log("[Maze] 墙面疏散牌 " + count + " 块");
    }

    bool BuildOneWallBoard(Transform parent, int x, int y, Material matR, Material matL, Material matD, Material backMat)
    {
        bool[,] open = MazeChaser.OpenGrid;
        if (open == null || exitDistField == null) return false;
        int[] dxs = { 1, -1, 0, 0 };
        int[] dys = { 0, 0, 1, -1 };
        int bx = -1, by = -1, best = exitDistField[x, y];
        for (int i = 0; i < 4; i++)
        {
            int nx = x + dxs[i], ny = y + dys[i];
            if (nx < 1 || ny < 1 || nx >= gridW - 1 || ny >= gridH - 1) continue;
            int nd = exitDistField[nx, ny];
            if (nd >= 0 && nd < best) { best = nd; bx = nx; by = ny; }
        }
        if (bx < 0) return false;
        Vector3 nextDir = new Vector3(bx - x, 0f, by - y);

        int wx = 0, wy = 0;
        float bestScore = -999f;
        for (int i = 0; i < 4; i++)
        {
            int nx = x + dxs[i], ny = y + dys[i];
            bool blocked = nx < 0 || ny < 0 || nx >= gridW || ny >= gridH || !open[nx, ny];
            if (!blocked) continue;
            // along 越小，这面墙越像侧墙（墙的走向与前进方向平行），牌面才能表达左右。
            float along = Mathf.Abs(dxs[i] * nextDir.x + dys[i] * nextDir.z);
            float score = (1f - along) * 10f;
            if (score > bestScore) { bestScore = score; wx = dxs[i]; wy = dys[i]; }
        }
        if (wx == 0 && wy == 0) return false;

        Vector3 wallDir = new Vector3(wx, 0f, wy);
        Vector3 normal = -wallDir;
        Vector3 right = Vector3.Cross(normal, Vector3.up);
        float dot = Vector3.Dot(nextDir, right);
        // 前进方向几乎正对/背对墙面时，牌面画不出有意义的方向，换一格再试。
        if (Mathf.Abs(dot) < 0.45f) return false;

        Vector3 p = CellCenter(x, y) + wallDir * (cell * 0.5f - 0.035f);
        p.y = 0.58f;

        GameObject mount = new GameObject("WallBoard");
        mount.transform.SetParent(parent, true);
        mount.transform.position = p;
        mount.transform.rotation = Quaternion.LookRotation(normal, Vector3.up);

        MakeGateBox(mount.transform, "BoardBack", new Vector3(0f, 0f, -0.012f), new Vector3(0.96f, 0.51f, 0.03f), backMat);

        GameObject face = GameObject.CreatePrimitive(PrimitiveType.Quad);
        face.name = "BoardFace";
        face.transform.SetParent(mount.transform, false);
        face.transform.localPosition = new Vector3(0f, 0f, 0.008f);
        face.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        face.transform.localScale = new Vector3(0.90f, 0.45f, 1f);
        StripCollider(face);
        Renderer fr = face.GetComponent<Renderer>();
        fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        fr.receiveShadows = false;

        // 面朝房间时的玩家右手 = -mount.right，箭头左右按它判（dot 已在挂载前算过）
        fr.sharedMaterial = dot > 0f ? matR : matL;
        power.AddBoard(fr);
        return true;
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

    void AnimateRig(FxRig fx, float t, float glowD, float orbR, float pulsePeriod, float pulseAlpha)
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

    // ===================== 门 =====================
    void ResetDoors()
    {
        MazeDoor.RefreshRegistry();
        for (int i = 0; i < MazeDoor.All.Count; i++)
        {
            if (MazeDoor.All[i] != null) MazeDoor.All[i].ResetState();
        }
    }

    // 玩家轻按 F 开关最近的门；陷阱长按 E（远离门时 F 也可以）。
    // 门附近 F 始终留给门，避免门口陷阱把门键抢走。
    void UpdateDoors()
    {
        doorNear = null;
        doorFocus = false;
        if (player == null) return;
        if (loreFocus) return;
        if (MazeDoor.All.Count == 0) MazeDoor.RefreshRegistry();
        Vector3 pp = player.transform.position;

        // 追猎者撞门：门只是玩家的障碍，不该把它困在房间里。
        for (int i = 0; i < MazeDoor.All.Count; i++)
        {
            MazeDoor d = MazeDoor.All[i];
            if (d == null) continue;
            for (int c = 0; c < chasers.Count; c++)
            {
                MazeChaser ch = chasers[c];
                if (ch == null) continue;
                if (Mathf.Abs(ch.transform.position.y - d.transform.position.y) > 2.2f) continue;
                float dx = ch.transform.position.x - d.transform.position.x;
                float dz = ch.transform.position.z - d.transform.position.z;
                if (dx * dx + dz * dz > 2.2f * 2.2f) continue;
                if (d.OpenForChaser(ch.transform.position)) ch.DoorBash(0.32f);
                else if (d.IsJammed && d.TryBlockedFeedback())
                {
                    ch.DoorBash(0.2f);
                    if (mazeAudio != null) mazeAudio.PlayDoorThump(0.55f);
                    ShowSkillToast("门楔顶住了它", 1.1f);
                    if (player != null && (player.transform.position - d.transform.position).sqrMagnitude < 144f)
                        player.TriggerShake(0.16f, 0.10f);
                }
            }
        }

        // 一层、二层都有门：下面按门与玩家的垂直距离筛选，隔层不会抢 F。

        float best = doorInteractRadius * doorInteractRadius;
        for (int i = 0; i < MazeDoor.All.Count; i++)
        {
            MazeDoor d = MazeDoor.All[i];
            if (d == null) continue;
            Vector3 fp = d.FocusPoint;
            if (Mathf.Abs(fp.y - pp.y) > 2.2f) continue;
            float dx = fp.x - pp.x;
            float dz = fp.z - pp.z;
            float d2 = dx * dx + dz * dz;
            if (d2 <= best) { best = d2; doorNear = d; }
        }
        if (doorNear == null)
        {
            doorKeyActive = false;
            doorKeyTimer = 0f;
            return;
        }

        float doorDist = Mathf.Sqrt(best);
        // 门优先：F 轻按开关门；陷阱改用 E 上膛，避免门口抢键。
        doorFocus = true;

        if (Input.GetKeyDown(KeyCode.F))
        {
            doorKeyActive = true;
            doorKeyTimer = 0f;
        }
        if (doorKeyActive && Input.GetKey(KeyCode.F))
            doorKeyTimer += Time.unscaledDeltaTime;

        if (doorKeyActive && Input.GetKeyUp(KeyCode.F))
        {
            doorKeyActive = false;
            if (doorKeyTimer <= doorTapSeconds)
            {
                if (doorNear.IsOpenTarget && doorDist < 1.0f)
                {
                    ShowSkillToast("门边太窄，退后一步再关", 1.4f);
                }
                else
                {
                    doorNear.Toggle(pp);
                    ShowSkillToast(doorNear.IsOpenTarget ? "门已打开" : "门已关上", 1.0f);
                }
            }
            doorKeyTimer = 0f;
        }
    }

    // ===================== 陷阱 =====================
    // 每局重新铺一遍：沿出生点→出口的主路线等距埋点，不堆在没人走的角落。
    // 陷阱是“提前埋、引它踩”的伏笔，不该堆在没人走的角落。
    // ---------------- 第 7 步：消耗道具 ----------------
    // ===================== 剧情层：笔记 / 标语 / 柜子 =====================

    void BuildLore()
    {
        if (loreRoot != null) Destroy(loreRoot.gameObject);
        var rootGo = new GameObject("Lore");
        loreRoot = rootGo.transform;
        loreRoot.SetParent(transform, false);
        MazeLore.Build(loreRoot);

        notes.Clear();
        signs.Clear();
        MazeNotePickup[] ns = loreRoot.GetComponentsInChildren<MazeNotePickup>(true);
        for (int i = 0; i < ns.Length; i++) notes.Add(ns[i]);
        MazeSignBoard[] ss = loreRoot.GetComponentsInChildren<MazeSignBoard>(true);
        for (int i = 0; i < ss.Length; i++) signs.Add(ss[i]);
        Debug.Log("[Lore] notes=" + notes.Count + " signs=" + signs.Count);
    }

    void BuildCabinets()
    {
        if (cabinetRoot != null) Destroy(cabinetRoot.gameObject);
        MazeCabinet.All.Clear();
        var rootGo = new GameObject("Cabinets");
        cabinetRoot = rootGo.transform;
        cabinetRoot.SetParent(transform, false);
        Physics.SyncTransforms();
        CacheStaticPropBounds();

        string[] labels = { "储物柜", "病历柜", "药品柜", "器械柜", "被服柜", "资料柜", "储物柜", "更衣柜" };
        int idx = 0;
        // 贴墙三档内缩：原点是 0.25m，被楼梯/梯井占了就往房间里让一档。
        float[] insets = { 0.25f, 1.05f, 1.85f };
        for (int layer = 0; layer < 3; layer++)
        {
            float ground = MazeChaser.FloorY(layer) - MazeChaser.GroundY;
            for (int d = 0; d < GridSpec.Districts.Length; d++)
            {
                RectInt r = GridSpec.Districts[d];
                float x0 = r.xMin * 2f + 2f;
                float x1 = (r.xMax - 1) * 2f;
                float z0 = r.yMin * 2f + 2f;
                float z1 = (r.yMax - 1) * 2f;
                string label = labels[d % labels.Length];
                for (int side = 0; side < 2; side++)
                {
                    float yaw = side == 0 ? 0f : 180f;
                    for (int xi = 0; xi < 3; xi++)
                    {
                        float px = x0 + (x1 - x0) * (0.20f + xi * 0.30f);
                        for (int ii = 0; ii < insets.Length; ii++)
                        {
                            float pz = side == 0 ? z0 + insets[ii] : z1 - insets[ii];
                            if (TryCabinet(cabinetRoot, layer, ground, new Vector3(px, ground, pz), yaw, ref idx, label)) break;
                        }
                    }
                }
            }
        }
        Debug.Log("[Cabinet] built " + idx);
    }

    bool TryCabinet(Transform root, int layer, float ground, Vector3 pos, float yaw, ref int idx, string label)
    {
        // 楼梯、梯井、平台、桥面一律不许摆柜子；F1/F2 中庭挑空也没有地板。
        // 按柜子占地（中心 + 四角）判，不只看中心点：中心擦着边进来、柜身已经压住楼梯口。
        if (CabinetTouchesStair(pos, 0.9f)) return false;
        if (layer < 2 && CabinetTouchesAtriumVoid(pos, 0.9f)) return false;

        Vector3 center = pos + new Vector3(0f, 0.98f, 0f);
        Vector3 half = new Vector3(0.53f, 0.99f, 0.27f);

        // 门洞净空按包围盒判：柜子 1.06 宽，圆心离门 1.7m 时边缘已经压进门洞。
        // pad 0.55：贴着门框站也一样打不开门。
        if (MazeDoor.OverlapsOpening(center, half, 0.55f)) return false;
        if (Vector3.Distance(pos, startPos) < 2.6f) return false;
        // 机关（配电箱、氧气瓶等）和墙面标语/笔记也是「先刷的」，柜子必须绕开。
        if (RootOverlaps(hazardRoot, center, half, 0.35f)) return false;
        if (RootOverlaps(loreRoot, center, half, 0.25f)) return false;

        // 两扇门从铰链往柜前扫，开满 100° 时门板落在柜前约 0.47m。
        // 柜体没碰、门却刮到床，就是上次漏掉的那种穿模，所以门前再测一个扫掠盒。
        Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 doorCenter = center + fwd * 0.45f;

        // 运行时房间道具：床、柜台、输液架、窗帘……
        if (propsRoot != null)
        {
            Renderer[] rs = propsRoot.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < rs.Length; i++)
            {
                Renderer r = rs[i];
                if (r == null || !r.enabled) continue;
                Bounds b = r.bounds;
                if (BoundsOverlap(b, center, half, 0.02f) ||
                    BoundsOverlap(b, doorCenter, half, 0.02f)) return false;
            }
        }
        // 场景里的静态陈设：HospitalProps 的病床、柜台、椅子……（贴片已缓存时排除）
        for (int i = 0; i < staticPropBounds.Count; i++)
        {
            if (BoundsOverlap(staticPropBounds[i], center, half, 0.02f) ||
                BoundsOverlap(staticPropBounds[i], doorCenter, half, 0.02f)) return false;
        }

        for (int i = 0; i < MazeCabinet.All.Count; i++)
        {
            MazeCabinet c = MazeCabinet.All[i];
            if (c == null || c.Layer != layer) continue;
            if (Vector3.Distance(c.transform.position, pos) < 1.25f) return false;
        }

        MazeCabinet.Create(root, layer, pos, yaw, idx++, label);
        return true;
    }

    // 柜子占地（中心 + 四角）碰没碰到楼梯带 / 中庭挑空。
    bool CabinetTouchesStair(Vector3 pos, float margin)
    {
        if (GridSpec.InStairZone(pos, margin)) return true;
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
                if (GridSpec.InStairZone(pos + new Vector3(sx * 0.53f, 0f, sz * 0.27f), margin)) return true;
        return false;
    }

    bool CabinetTouchesAtriumVoid(Vector3 pos, float margin)
    {
        if (GridSpec.InAtriumVoid(pos, margin)) return true;
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
                if (GridSpec.InAtriumVoid(pos + new Vector3(sx * 0.53f, 0f, sz * 0.27f), margin)) return true;
        return false;
    }

    // 柜子包围盒和某个 root 下任一 Renderer 的包围盒相交（带 pad）。
    bool RootOverlaps(Transform root, Vector3 center, Vector3 half, float pad)
    {
        if (root == null) return false;
        Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rs.Length; i++)
        {
            Renderer r = rs[i];
            if (r == null || !r.enabled) continue;
            if (BoundsOverlap(r.bounds, center, half, pad)) return true;
        }
        return false;
    }

    // 轴对齐包围盒 vs 以 center/half 描述的房间盒。
    static bool BoundsOverlap(Bounds b, Vector3 center, Vector3 half, float pad)
    {
        return Mathf.Abs(b.center.x - center.x) < b.extents.x + half.x + pad &&
               Mathf.Abs(b.center.y - center.y) < b.extents.y + half.y + pad &&
               Mathf.Abs(b.center.z - center.z) < b.extents.z + half.z + pad;
    }

    // HospitalProps 是编辑期摆好的静态陈设，运行时不会动；摆柜子前缓存一次包围盒，
    // 否则柜子只避让运行时道具，会直接刷到病床、柜台上。
    void CacheStaticPropBounds()
    {
        staticPropBounds.Clear();
        Transform hp = null;
        GameObject go = GameObject.Find("HospitalProps");
        if (go != null) hp = go.transform;
        else
        {
            Transform[] all = FindObjectsOfType<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == "HospitalProps") { hp = all[i]; break; }
            }
        }
        if (hp == null)
        {
            Debug.LogWarning("[Cabinet] HospitalProps not found, static props are not avoided");
            return;
        }
        Renderer[] rs = hp.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rs.Length; i++)
        {
            Renderer r = rs[i];
            if (r == null || !r.enabled) continue;
            if (IsGroundDecal(r.transform, hp)) continue;
            staticPropBounds.Add(r.bounds);
        }
        Debug.Log("[Cabinet] static prop bounds=" + staticPropBounds.Count);
    }

    // 地面/墙面贴片不参与避让：血迹、积垢、墙根霉、天花板水渍、散纸、碎玻璃。
    static bool IsGroundDecal(Transform t, Transform root)
    {
        while (t != null && t != root)
        {
            string n = t.name;
            if (n == "Blood" || n == "Grime" || n == "WallMold" ||
                n == "CeilDrip" || n == "Paper" || n == "Glass") return true;
            t = t.parent;
        }
        return false;
    }

    void UpdateLoreFocus()
    {
        noteNear = null;
        signNear = null;
        cabinetNear = null;
        loreFocus = false;
        loreBestSq = float.MaxValue;
        if (!IsPlaying || player == null || flowPaused || lorePanelOpen) return;

        Vector3 pp = player.transform.position;
        // 三类可交互物共用同一个焦点：谁离得最近谁赢。
        // 以前是 note→sign→cabinet 固定优先级，柜子边上贴着标语时会提示成「标语」，串台。
        // 便签和标语补高度过滤：三层是叠在一起的，楼下的同类物件不该隔着地板抢焦点。
        float bestSq = float.MaxValue;

        MazeNotePickup bn = null;
        for (int i = 0; i < notes.Count; i++)
        {
            MazeNotePickup n = notes[i];
            if (n == null) continue;
            if (Mathf.Abs(n.transform.position.y - pp.y) > 2.5f) continue;
            Vector3 d = n.transform.position - pp;
            d.y = 0f;
            float sq = d.sqrMagnitude;
            if (sq < bestSq && sq < 2.2f * 2.2f) { bestSq = sq; bn = n; }
        }

        MazeSignBoard bs = null;
        for (int i = 0; i < signs.Count; i++)
        {
            MazeSignBoard sb = signs[i];
            if (sb == null) continue;
            if (Mathf.Abs(sb.transform.position.y - pp.y) > 2.5f) continue;
            Vector3 d = sb.transform.position - pp;
            d.y = 0f;
            float sq = d.sqrMagnitude;
            if (sq < bestSq && sq < 2.7f * 2.7f) { bestSq = sq; bs = sb; }
        }

        MazeCabinet bc = null;
        for (int i = 0; i < MazeCabinet.All.Count; i++)
        {
            MazeCabinet c = MazeCabinet.All[i];
            if (c == null) continue;
            if (Mathf.Abs(c.transform.position.y - pp.y) > 2.2f) continue;
            Vector3 d = c.transform.position - pp;
            d.y = 0f;
            float sq = d.sqrMagnitude;
            if (sq < bestSq && sq < 2.6f * 2.6f) { bestSq = sq; bc = c; }
        }

        noteNear = bn;
        signNear = bs;
        cabinetNear = bc;

        if (noteNear == null && signNear == null && cabinetNear == null) return;
        loreFocus = true;
        loreBestSq = bestSq;
        // F 键不再在这里消费：交给 UpdateInteract 统一仲裁，
        // 机关离得更近时该归机关，不然机关旁边一贴标语就永远按不动。
    }

    void PickUpNote(MazeNotePickup n)
    {
        MazeLore.NoteDef def = default(MazeLore.NoteDef);
        bool found = false;
        for (int i = 0; i < MazeLore.Notes.Length; i++)
        {
            if (MazeLore.Notes[i].id == n.NoteId) { def = MazeLore.Notes[i]; found = true; break; }
        }
        if (!found) return;
        bool wasRead = MazeLore.HasRead(def.id);
        MazeLore.MarkRead(def.id);
        MazeAudio.Ui(MazeAudio.Sfx.Pickup, 0.55f);
        string foot = wasRead
            ? "已读 · " + MazeLore.ReadNoteCount() + " / " + MazeLore.Notes.Length
            : "新发现 · " + MazeLore.ReadNoteCount() + " / " + MazeLore.Notes.Length;
        OpenLorePanel("笔记 · " + def.title, def.body, foot);
        notes.Remove(n);
        if (n != null) Destroy(n.gameObject);
        noteNear = null;
    }

    void ReadSign(MazeSignBoard sb)
    {
        MazeLore.SignDef def = default(MazeLore.SignDef);
        bool found = false;
        for (int i = 0; i < MazeLore.Signs.Length; i++)
        {
            if (MazeLore.Signs[i].id == sb.SignId) { def = MazeLore.Signs[i]; found = true; break; }
        }
        if (!found) return;
        if (!MazeLore.HasRead(def.id)) MazeLore.MarkRead(def.id);
        MazeAudio.Ui(MazeAudio.Sfx.Pickup, 0.45f);
        OpenLorePanel("标语 · " + def.line1 + " " + def.line2, def.body,
            "已读 " + MazeLore.ReadSignCount() + " / " + MazeLore.Signs.Length);
        signNear = null;
    }

    void OpenLorePanel(string title, string body, string foot)
    {
        loreTitle = title;
        loreBody = body;
        loreFoot = foot;
        lorePanelOpen = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        if (player != null) player.SetPaused(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void CloseLorePanel()
    {
        lorePanelOpen = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (player != null) player.SetPaused(false);
        if (IsPlaying)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void DrawLorePrompt()
    {
        if (!IsPlaying || lorePanelOpen || flowPaused) return;
        string hint = null;
        if (noteNear != null) hint = "按 F 拾起笔记";
        else if (signNear != null) hint = "按 F 细看标语";
        else if (cabinetNear != null) hint = cabinetNear.PromptText;
        if (hint == null) return;
        // 机关更近时 F 归机关，这里再写「按 F 拾起笔记」就是骗人
        if (hazardNear != null && hazardBestSq < loreBestSq) return;

        float sc = hudScale > 0f ? hudScale : 1f;
        float w = 250f * sc;
        float h = 34f * sc;
        Rect box = new Rect((Screen.width - w) * 0.5f, Screen.height - 176f * sc, w, h);
        HudBox(box, 8f * sc, new Color(0.03f, 0.05f, 0.055f, 0.82f),
            new Color(0.46f, 0.86f, 0.72f, 0.40f), Mathf.Max(1f, 1.2f * sc), true);
        HudText(box, hint, HudStyle(Mathf.RoundToInt(17f * sc), FontStyle.Bold, TextAnchor.MiddleCenter),
            new Color(0.86f, 0.98f, 0.92f));
    }

    void DrawLorePanel()
    {
        if (!lorePanelOpen || white == null) return;
        float sc = FlowScale();
        GUI.color = new Color(0f, 0f, 0f, 0.80f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
        GUI.color = Color.white;

        float w = Mathf.Min(Screen.width - 90f * sc, 780f * sc);
        float h = Mathf.Min(Screen.height - 110f * sc, 640f * sc);
        Rect panel = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
        HudBox(panel, 14f * sc, new Color(0.07f, 0.065f, 0.055f, 0.98f),
            new Color(0.74f, 0.68f, 0.50f, 0.60f), Mathf.Max(1.5f, 1.5f * sc), true);

        Rect paper = new Rect(panel.x + 16f * sc, panel.y + 16f * sc, panel.width - 32f * sc, panel.height - 32f * sc);
        GUI.color = new Color(0.94f, 0.92f, 0.85f, 0.98f);
        GUI.DrawTexture(paper, white);
        GUI.color = Color.white;

        GUIStyle title = HudStyle(Mathf.RoundToInt(28f * sc), FontStyle.Bold, TextAnchor.MiddleLeft);
        title.normal.textColor = new Color(0.15f, 0.12f, 0.09f);
        GUI.Label(new Rect(paper.x + 34f * sc, paper.y + 22f * sc, paper.width - 68f * sc, 36f * sc), loreTitle, title);

        GUI.color = new Color(0.32f, 0.27f, 0.20f, 0.45f);
        GUI.DrawTexture(new Rect(paper.x + 34f * sc, paper.y + 64f * sc, paper.width - 68f * sc, Mathf.Max(1f, 1.5f * sc)), white);
        GUI.color = Color.white;

        GUIStyle bodyStyle = HudStyle(Mathf.RoundToInt(20f * sc), FontStyle.Normal, TextAnchor.UpperLeft);
        bodyStyle.wordWrap = true;
        bodyStyle.clipping = TextClipping.Clip;
        bodyStyle.normal.textColor = new Color(0.20f, 0.16f, 0.12f);
        GUI.Label(new Rect(paper.x + 34f * sc, paper.y + 82f * sc,
            paper.width - 68f * sc, paper.height - 150f * sc), loreBody, bodyStyle);

        GUIStyle foot = HudStyle(Mathf.RoundToInt(15f * sc), FontStyle.Normal, TextAnchor.MiddleLeft);
        foot.normal.textColor = new Color(0.40f, 0.35f, 0.28f);
        GUI.Label(new Rect(paper.x + 34f * sc, paper.yMax - 50f * sc, paper.width - 220f * sc, 22f * sc), loreFoot, foot);

        GUIStyle close = HudStyle(Mathf.RoundToInt(15f * sc), FontStyle.Bold, TextAnchor.MiddleRight);
        close.normal.textColor = new Color(0.30f, 0.25f, 0.19f);
        GUI.Label(new Rect(paper.x + 200f * sc, paper.yMax - 50f * sc, paper.width - 234f * sc, 22f * sc),
            "F / Esc 合上", close);
    }

    List<Vector2Int> PickRoomSpots(int layer, int count)
    {
        Physics.SyncTransforms();
        roomSpotBuffer.Clear();
        float ground = MazeChaser.FloorY(layer) - MazeChaser.GroundY;

        for (int d = 0; d < GridSpec.Districts.Length; d++)
        {
            RectInt r = GridSpec.Districts[d];
            var bucket = new List<Vector2Int>();
            for (int x = r.xMin + 2; x <= r.xMax - 3; x++)
            {
                for (int y = r.yMin + 2; y <= r.yMax - 3; y++)
                {
                    if (GridSpec.IsCorridorCell(x, y)) continue;
                    Vector3 w = MazeChaser.CellCenter(layer, x, y);
                    w.y = ground;
                    if (Vector3.Distance(w, startPos) < 8f) continue;
                    if (NearDoor(w, 2.8f)) continue;
                    if (GridSpec.InStairZone(w, 0.5f)) continue;
                    if (layer < 2 && GridSpec.InAtriumVoid(w, 0.5f)) continue;
                    if (!FloorIsClear(w, ground)) continue;
                    bucket.Add(new Vector2Int(x, y));
                }
            }
            if (bucket.Count > 0)
                roomSpotBuffer.Add(bucket[Random.Range(0, bucket.Count)]);
        }

        for (int i = 0; i < roomSpotBuffer.Count; i++)
        {
            int j = Random.Range(i, roomSpotBuffer.Count);
            Vector2Int t = roomSpotBuffer[i];
            roomSpotBuffer[i] = roomSpotBuffer[j];
            roomSpotBuffer[j] = t;
        }
        if (roomSpotBuffer.Count > count)
            roomSpotBuffer.RemoveRange(count, roomSpotBuffer.Count - count);
        return roomSpotBuffer;
    }

    bool FloorIsClear(Vector3 world, float ground)
    {
        RaycastHit hit;
        if (!Physics.Raycast(new Vector3(world.x, ground + 2.0f, world.z), Vector3.down,
                out hit, 2.4f, ~0, QueryTriggerInteraction.Ignore)) return false;
        if (hit.point.y < ground - 0.05f) return false;
        if (hit.point.y > ground + 0.35f) return false;
        return true;
    }

    void BuildItems()
    {
        if (itemRoot != null) Destroy(itemRoot.gameObject);
        items.Clear();
        itemCounts = new int[3];
        itemsUsed = 0;
        var rootGo = new GameObject("Items");
        itemRoot = rootGo.transform;
        itemRoot.SetParent(transform, false);

        for (int layer = 0; layer < 3; layer++)
        {
            var spots = PickRoomSpots(layer, 6);
            for (int i = 0; i < spots.Count; i++)
            {
                MazeItemKind kind = (i % 2 == 0) ? MazeItemKind.Wedge : MazeItemKind.Decoy;
                items.Add(MazeItemPickup.Create(itemRoot, kind, layer, spots[i].x, spots[i].y, i));
            }
        }
        Debug.Log("[Items] built " + items.Count);
    }

    // 每层挑 4 个道具塞进随机柜子，柜门关着时捡不到；总 18 个里藏 12 个，留 6 个在地上。
    void HideItemsInCabinets()
    {
        if (items.Count == 0 || MazeCabinet.All.Count == 0) return;
        int hidden = 0;
        for (int layer = 0; layer < 3; layer++)
        {
            var pool = new List<MazeCabinet>();
            for (int i = 0; i < MazeCabinet.All.Count; i++)
            {
                MazeCabinet c = MazeCabinet.All[i];
                if (c != null && c.Layer == layer) pool.Add(c);
            }
            if (pool.Count == 0) continue;

            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                MazeCabinet tmp = pool[i]; pool[i] = pool[j]; pool[j] = tmp;
            }

            int want = 4;
            int picked = 0;
            for (int ci = 0; ci < pool.Count && picked < want; ci++)
            {
                MazeItemPickup it = null;
                for (int k = 0; k < items.Count; k++)
                {
                    MazeItemPickup cand = items[k];
                    if (cand != null && cand.Layer == layer && cand.Cabinet == null) { it = cand; break; }
                }
                if (it == null) break;

                it.transform.SetParent(pool[ci].transform, false);
                it.transform.localPosition = new Vector3(0f, 0.045f, -0.02f);
                it.transform.localRotation = Quaternion.identity;
                it.Cabinet = pool[ci];
                pool[ci].SetHasLoot(true);
                picked++;
                hidden++;
            }
        }
        Debug.Log("[Items] hidden in cabinets " + hidden);
    }

    void UpdateItems(float dt)
    {
        if (!IsPlaying || player == null) return;
        Vector3 pp = player.transform.position;
        for (int i = items.Count - 1; i >= 0; i--)
        {
            MazeItemPickup it = items[i];
            if (it == null) { items.RemoveAt(i); continue; }
            if (it.Cabinet != null && it.Cabinet.Open01 < 0.5f) continue;
            Vector3 d = it.transform.position - pp;
            if (d.sqrMagnitude > 6.76f) continue;
            if (Mathf.Abs(d.y) > 2.2f) continue;
            itemCounts[(int)it.Kind]++;
            MazeAudio.Ui(MazeAudio.Sfx.Pickup, 0.6f);
            ShowSkillToast("拾取 · " + MazeItemName(it.Kind), 1.2f);
            items.RemoveAt(i);
            Destroy(it.gameObject);
        }

        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) UseItem(MazeItemKind.Flash);
        if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) UseItem(MazeItemKind.Wedge);
        if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) UseItem(MazeItemKind.Decoy);
    }

    public static string MazeItemName(MazeItemKind k)
    {
        if (k == MazeItemKind.Flash) return "强光爆闪";
        if (k == MazeItemKind.Wedge) return "门楔";
        return "诱饵";
    }

    void UseItem(MazeItemKind kind)
    {
        if (!IsPlaying || player == null) return;

        // 强光爆闪：手电自带，不再消耗道具，改为扣电量。
        if (kind == MazeItemKind.Flash)
        {
            UseFlashBurst();
            return;
        }

        if (itemCounts[(int)kind] <= 0)
        {
            MazeAudio.Ui(MazeAudio.Sfx.Deny, 0.55f);
            ShowSkillToast("没有" + MazeItemName(kind), 1f);
            return;
        }

        if (kind == MazeItemKind.Wedge)
        {
            if (doorNear == null) { MazeAudio.Ui(MazeAudio.Sfx.Deny, 0.5f); ShowSkillToast("要站在门边才能用门楔", 1.2f); return; }
            if (doorNear.IsJammed) { MazeAudio.Ui(MazeAudio.Sfx.Deny, 0.5f); ShowSkillToast("这扇门已经被卡住了", 1.2f); return; }
        }

        itemCounts[(int)kind]--;
        itemsUsed++;

        if (kind == MazeItemKind.Wedge)
        {
            doorNear.Jam(wedgeSeconds);
            MazeAudio.At(MazeAudio.Sfx.TrapArm, doorNear.FocusPoint, 0.9f);
            ShowSkillToast("门楔 · 门被卡住 " + wedgeSeconds.ToString("0") + " 秒", 1.4f);
        }
        else
        {
            Vector3 fwd = player.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 noisePos = player.transform.position + fwd * 5f;
            noisePos.y = player.transform.position.y;
            int n = 0;
            for (int i = 0; i < chasers.Count; i++)
            {
                MazeChaser c = chasers[i];
                if (c == null) continue;
                if (Mathf.Abs(c.transform.position.y - noisePos.y) > 2.2f) continue;
                c.HearNoise(noisePos, 6f);
                n++;
            }
            MazeDecoy.Spawn(noisePos + Vector3.up * 0.9f);
            MazeAudio.At(MazeAudio.Sfx.ItemUse, noisePos + Vector3.up * 0.9f, 0.8f);
            skillFlash = 0.25f;
            ShowSkillToast("诱饵 · 响声引向 5 米外" + (n > 0 ? "（" + n + " 只听见）" : ""), 1.4f);
        }
    }

    void UseFlashBurst()
    {
        MazeFlashlight flash = player.GetComponent<MazeFlashlight>();
        if (flash == null)
        {
            MazeAudio.Ui(MazeAudio.Sfx.Deny, 0.5f);
            ShowSkillToast("手电不见了", 1f);
            return;
        }
        if (flash.FlashCooldown01 > 0f)
        {
            MazeAudio.Ui(MazeAudio.Sfx.Deny, 0.5f);
            ShowSkillToast("爆闪冷却中 " + (flash.FlashCooldown01 * flash.flashCooldown).ToString("0.0") + "s", 1f);
            return;
        }
        if (!flash.FlashReady)
        {
            MazeAudio.Ui(MazeAudio.Sfx.Deny, 0.5f);
            ShowSkillToast("电量不足，爆闪要 " + Mathf.RoundToInt(flash.flashCost) + "%", 1.3f);
            return;
        }

        flash.TrySpendFlash();
        int n = 0;
        for (int i = 0; i < chasers.Count; i++)
        {
            MazeChaser c = chasers[i];
            if (c == null) continue;
            if (Mathf.Abs(c.transform.position.y - player.transform.position.y) > 2.2f) continue;
            if (Vector3.Distance(c.transform.position, player.transform.position) > flash.flashRadius) continue;
            c.Snare(flash.flashStunSeconds);
            n++;
        }
        skillFlash = 0.35f;
        ShowSkillToast("强光爆闪 · 定住 " + n + " 只追猎者（-" + Mathf.RoundToInt(flash.flashCost) + "% 电）", 1.4f);
    }

    // ===== B1 备用发电机 / 供电 =====
    void BuildPowerSystem(Vector3 spawn)
    {
        BuildPowerLamps();
        BuildGenerator();
        BuildFuels(spawn);
        ApplyPowerState(false, false);
        Debug.Log("[Power] 备用发电机就位 · 燃料 " + fuels.Count + " 桶 · 断电视野 " + SightRangeDark + " 米");
    }

    void BuildPowerLamps()
    {
        lampHoodLitMat = MakeGateMaterial(new Color(0.55f, 0.52f, 0.42f), new Color(0.95f, 0.82f, 0.52f));
        lampStemMat = MakeGateMaterial(new Color(0.22f, 0.22f, 0.20f), Color.black);
        const int lampsPerLayer = 22;
        for (int layer = 0; layer < 3; layer++)
        {
            // 该层的静态可走格；灯只落在「至少两条边可走」的走廊 / 交叉口。
            bool[,] open = MazeChaser.OpenGridAt(layer);
            List<Vector2Int> cand = new List<Vector2Int>();
            for (int x = 3; x < gridW - 3; x++)
            {
                for (int y = 3; y < gridH - 3; y++)
                {
                    if (!open[x, y]) continue;
                    int openN = 0;
                    if (open[x + 1, y]) openN++;
                    if (open[x - 1, y]) openN++;
                    if (open[x, y + 1]) openN++;
                    if (open[x, y - 1]) openN++;
                    if (openN < 2) continue;
                    cand.Add(new Vector2Int(x, y));
                }
            }

            // 四象限先各取一盏（离象限中心最近的候选格），再按「离已选灯最远」补满：
            // 灯铺满整层，而不是像旧逻辑那样全挤在西侧三列。
            List<Vector2Int> picked = new List<Vector2Int>();
            for (int q = 0; q < 4; q++)
            {
                int qx = (q % 2 == 0) ? (gridW / 4) : (gridW * 3 / 4);
                int qy = (q / 2 == 0) ? (gridH / 4) : (gridH * 3 / 4);
                Vector2Int best = new Vector2Int(-1, -1);
                float bestD = float.MaxValue;
                for (int i = 0; i < cand.Count; i++)
                {
                    Vector2Int c = cand[i];
                    if ((c.x < gridW / 2) != (qx < gridW / 2)) continue;
                    if ((c.y < gridH / 2) != (qy < gridH / 2)) continue;
                    float d = (c.x - qx) * (c.x - qx) + (c.y - qy) * (c.y - qy);
                    if (d < bestD) { bestD = d; best = c; }
                }
                if (best.x >= 0 && !picked.Contains(best)) picked.Add(best);
            }
            while (picked.Count < lampsPerLayer && picked.Count < cand.Count)
            {
                Vector2Int best = new Vector2Int(-1, -1);
                float bestD = -1f;
                for (int i = 0; i < cand.Count; i++)
                {
                    Vector2Int c = cand[i];
                    if (picked.Contains(c)) continue;
                    float d = float.MaxValue;
                    for (int k = 0; k < picked.Count; k++)
                    {
                        float dx = c.x - picked[k].x;
                        float dy = c.y - picked[k].y;
                        d = Mathf.Min(d, dx * dx + dy * dy);
                    }
                    if (d > bestD) { bestD = d; best = c; }
                }
                if (best.x < 0) break;
                picked.Add(best);
            }

            for (int i = 0; i < picked.Count; i++)
            {
                int x = picked[i].x;
                int y = picked[i].y;
                Vector3 p = MazeChaser.CellCenter(layer, x, y);
                p.y = MazeChaser.FloorY(layer) + 2.2f;

                GameObject lampGo = new GameObject("PowerLamp_" + layer + "_" + i);
                lampGo.transform.SetParent(transform, false);
                lampGo.transform.position = p;
                Light lamp = lampGo.AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.color = new Color(1f, 0.93f, 0.78f);
                lamp.range = 10.5f;
                lamp.intensity = 1.15f;
                lamp.shadows = LightShadows.None;

                GameObject hood = GameObject.CreatePrimitive(PrimitiveType.Cube);
                hood.name = "Hood";
                hood.transform.SetParent(lampGo.transform, false);
                hood.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                hood.transform.localScale = new Vector3(0.40f, 0.10f, 0.40f);
                Destroy(hood.GetComponent<Collider>());
                Renderer hr = hood.GetComponent<Renderer>();
                hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                hr.receiveShadows = false;

                // 吊杆：灯罩顶到本层天花板，别再让灯罩凭空悬着。
                float stemTop = MazeChaser.FloorY(layer) + 3.90f;
                float stemBot = p.y + 0.17f;
                float stemH = Mathf.Max(0.05f, stemTop - stemBot);
                GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stem.name = "HoodStem";
                stem.transform.SetParent(lampGo.transform, false);
                stem.transform.localPosition = new Vector3(0f, (stemTop + stemBot) * 0.5f - p.y, 0f);
                stem.transform.localScale = new Vector3(0.055f, stemH, 0.055f);
                Destroy(stem.GetComponent<Collider>());
                Renderer sr = stem.GetComponent<Renderer>();
                sr.sharedMaterial = lampStemMat;
                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sr.receiveShadows = false;

                power.AddLamp(lamp, hr, lampHoodLitMat);
            }

        }
    }

    bool NearDoor(Vector3 p, float radius)
    {
        float r2 = radius * radius;
        for (int i = 0; i < MazeDoor.All.Count; i++)
        {
            MazeDoor d = MazeDoor.All[i];
            if (d == null) continue;
            Vector3 dp = d.transform.position;
            if (Mathf.Abs(dp.y - p.y) > 2.2f) continue;
            float dx = dp.x - p.x;
            float dz = dp.z - p.z;
            if (dx * dx + dz * dz < r2) return true;
        }
        return false;
    }

    void BuildGenerator()
    {
        if (generatorRoot != null) { Destroy(generatorRoot.gameObject); generatorRoot = null; }

        bool[,] open = MazeChaser.OpenGridAt(GenLayer);
        Vector3 spawnEye = player != null ? player.transform.position : new Vector3(gridW * cell * 0.5f, 0f, gridH * cell * 0.5f);
        int bestX = -1, bestY = -1;
        float bestScore = -999f;
        for (int i = 0; i < 320; i++)
        {
            int x = Random.Range(3, gridW - 3);
            int y = Random.Range(3, gridH - 3);
            if (!open[x, y]) continue;
            Vector3 p = MazeChaser.CellCenter(GenLayer, x, y);
            float fromSpawn = Vector3.Distance(p, spawnEye);
            if (fromSpawn < 34f) continue;
            if (exitMarker != null && Vector3.Distance(p, exitDoorPos) < 14f) continue;
            bool nearTrap = false;
            for (int k = 0; k < traps.Count; k++)
                if (traps[k] != null && Vector3.Distance(p, traps[k].Pos) < 8f) { nearTrap = true; break; }
            if (nearTrap) continue;
            if (NearDoor(p, 6f)) continue;

            int openN = 0;
            if (open[x + 1, y]) openN++;
            if (open[x - 1, y]) openN++;
            if (open[x, y + 1]) openN++;
            if (open[x, y - 1]) openN++;
            float score = (4 - openN) * 10f + fromSpawn * 0.05f + Random.value * 3f;
            if (score > bestScore) { bestScore = score; bestX = x; bestY = y; }
        }
        if (bestX < 0)
        {
            for (int i = 0; i < 300 && bestX < 0; i++)
            {
                int x = Random.Range(3, gridW - 3);
                int y = Random.Range(3, gridH - 3);
                if (!open[x, y]) continue;
                if (Vector3.Distance(MazeChaser.CellCenter(GenLayer, x, y), spawnEye) < 30f) continue;
                if (NearDoor(MazeChaser.CellCenter(GenLayer, x, y), 6f)) continue;
                bestX = x; bestY = y;
            }
        }
        if (bestX < 0) { bestX = gridW / 2; bestY = gridH / 2; }

        generatorPos = MazeChaser.CellCenter(GenLayer, bestX, bestY);
        GameObject rootGo = new GameObject("BackupGenerator");
        generatorRoot = rootGo.transform;
        generatorRoot.SetParent(transform, false);
        generatorRoot.position = generatorPos;
        generatorRoot.rotation = Quaternion.Euler(0f, Random.Range(0, 4) * 90f, 0f);
        BuildGeneratorModel();
    }

    GameObject GenPart(PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(generatorRoot, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        Destroy(go.GetComponent<Collider>());
        Renderer r = go.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sharedMaterial = mat;
        return go;
    }

    void BuildGeneratorModel()
    {
        Material body = MakeGateMaterial(new Color(0.20f, 0.22f, 0.24f), new Color(0.03f, 0.04f, 0.04f));
        Material metal = MakeGateMaterial(new Color(0.34f, 0.36f, 0.38f), new Color(0.02f, 0.02f, 0.02f));
        Material hazard = MakeGateMaterial(new Color(0.62f, 0.42f, 0.10f), new Color(0.20f, 0.11f, 0.02f));

        GenPart(PrimitiveType.Cube, "Skid", new Vector3(0f, 0.06f, 0f), new Vector3(1.55f, 0.12f, 1.15f), metal);
        GenPart(PrimitiveType.Cube, "Body", new Vector3(0f, 0.40f, 0f), new Vector3(1.35f, 0.68f, 0.95f), body);
        GenPart(PrimitiveType.Cube, "ServicePanel", new Vector3(0f, 0.46f, 0.49f), new Vector3(0.92f, 0.40f, 0.06f), hazard);
        GenPart(PrimitiveType.Cylinder, "Flywheel", new Vector3(0.52f, 0.40f, 0f), new Vector3(0.54f, 0.10f, 0.54f), metal)
            .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        GenPart(PrimitiveType.Cylinder, "Exhaust", new Vector3(-0.44f, 0.98f, -0.20f), new Vector3(0.16f, 0.38f, 0.16f), metal);

        generatorBulbMat = MakeGateMaterial(new Color(0.85f, 0.22f, 0.16f), new Color(0.70f, 0.12f, 0.08f));
        GameObject bulb = GenPart(PrimitiveType.Sphere, "StatusBulb", new Vector3(-0.42f, 0.62f, 0.50f), Vector3.one * 0.10f, generatorBulbMat);
        Destroy(bulb.GetComponent<Collider>());

        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
        ring.name = "GenRing";
        ring.transform.SetParent(generatorRoot, false);
        ring.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        ring.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        ring.transform.localScale = new Vector3(2.6f, 2.6f, 1f);
        Destroy(ring.GetComponent<Collider>());
        Renderer rr = ring.GetComponent<Renderer>();
        rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rr.receiveShadows = false;
        rr.sharedMaterial = MakeAdditiveMaterial(GetRadialGlowTexture(), new Color(1f, 0.55f, 0.20f, 0.30f));
    }

    // ===== 护栏：中庭挑空、边梯井能摔下去的楼板边沿 =====
    void BuildGuardRails()
    {
        if (guardRailsRoot != null) return;
        // 场景里原有的 Guard_F2_* 是几段短护栏，会和这套整边护栏叠在一起：先关掉。
        Transform[] sceneTs = GameObject.FindObjectsOfType<Transform>();
        for (int i = 0; i < sceneTs.Length; i++)
        {
            if (sceneTs[i] != null && sceneTs[i].name.StartsWith("Guard_F2_")) sceneTs[i].gameObject.SetActive(false);
        }
        GameObject root = new GameObject("GuardRails");
        root.transform.position = Vector3.zero;
        guardRailsRoot = root.transform;

        Material metal = MakeGateMaterial(new Color(0.16f, 0.17f, 0.19f), new Color(0.02f, 0.02f, 0.02f));

        // F1 中庭洞口（楼面 0）：西/南/北两翼封死；东侧 z39..43 是通往主梯平台的桥口，留空。
        RailSeg(root.transform, metal, "F1_Atrium_W", 32f, 32f, 32f, 50f, 0f);
        RailSeg(root.transform, metal, "F1_Atrium_S", 32f, 50f, 32f, 32f, 0f);
        RailSeg(root.transform, metal, "F1_Atrium_N1", 32f, 39f, 50f, 50f, 0f);
        RailSeg(root.transform, metal, "F1_Atrium_N2", 43f, 50f, 50f, 50f, 0f);
        RailSeg(root.transform, metal, "F1_Atrium_E1", 50f, 50f, 32f, 39f, 0f);
        RailSeg(root.transform, metal, "F1_Atrium_E2", 50f, 50f, 43f, 50f, 0f);
        // 岛板（主梯平台 + 桥）两侧也是挑空：南北沿留主梯上下口，西端全封。
        RailSeg(root.transform, metal, "F1_Landing_S_W", 38f, 39f, 39f, 39f, 0f);
        RailSeg(root.transform, metal, "F1_Landing_S_E", 43f, 50f, 39f, 39f, 0f);
        RailSeg(root.transform, metal, "F1_Landing_N_W", 38f, 39f, 43f, 43f, 0f);
        RailSeg(root.transform, metal, "F1_Landing_N_E", 43f, 50f, 43f, 43f, 0f);
        RailSeg(root.transform, metal, "F1_Landing_W", 38f, 38f, 39f, 43f, 0f);


        // F2 中庭洞口（楼面 4.2）：四边封死，主梯穿出处 x39..43 留开口。
        RailSeg(root.transform, metal, "F2_Atrium_W", 32f, 32f, 32f, 50f, 4.2f);
        RailSeg(root.transform, metal, "F2_Atrium_S", 32f, 50f, 32f, 32f, 4.2f);
        RailSeg(root.transform, metal, "F2_Atrium_N1", 32f, 39f, 50f, 50f, 4.2f);
        RailSeg(root.transform, metal, "F2_Atrium_N2", 43f, 50f, 50f, 50f, 4.2f);
        RailSeg(root.transform, metal, "F2_Atrium_E", 50f, 50f, 32f, 50f, 4.2f);

        // F2 两个边梯井：封三边，楼梯进出的那一边留空。
        // 边梯井护栏：NW 井在 x4..6/z10..16（北侧 z10 是梯口，留空）、SE 井在 x76..78/z70..76（北侧 z70 是梯口，留空）
        // 双跑井口：NW 洞 x4..8 / z10..14，F2 出口在南侧 z14；SE 洞 x73..77 / z70..74，F2 出口在北侧 z70。
        RailSeg(root.transform, metal, "F2_WellNW_N", 4f, 8f, 9.4f, 9.4f, 4.2f);
        RailSeg(root.transform, metal, "F2_WellNW_E", 8f, 8f, 9.4f, 14.6f, 4.2f);
        RailSeg(root.transform, metal, "F2_WellSE_S", 73f, 77f, 74.8f, 74.8f, 4.2f);
        RailSeg(root.transform, metal, "F2_WellSE_E", 77f, 77f, 69.4f, 74.8f, 4.2f);
        RailSeg(root.transform, metal, "F2_WellSE_W", 73f, 73f, 69.4f, 74.8f, 4.2f);

        Debug.Log("[Rails] 护栏就位 · 中庭挑空 2 层 + 边梯井 2 处");
    }

    /// <summary>沿 x 或 z 轴的一段直护栏：顶部扶手 + 中横杆 + 每 2m 一根立柱。y0 是楼面高度。</summary>
    void RailSeg(Transform root, Material mat, string name, float x0, float x1, float z0, float z1, float y0)
    {
        bool alongZ = Mathf.Abs(x1 - x0) < 0.01f;
        float len = alongZ ? Mathf.Abs(z1 - z0) : Mathf.Abs(x1 - x0);
        if (len < 0.2f) return;
        float cx = (x0 + x1) * 0.5f;
        float cz = (z0 + z1) * 0.5f;

        Vector3 topSize = alongZ ? new Vector3(0.07f, 0.07f, len + 0.07f) : new Vector3(len + 0.07f, 0.07f, 0.07f);
        Vector3 midSize = alongZ ? new Vector3(0.05f, 0.05f, len) : new Vector3(len, 0.05f, 0.05f);
        RailBox(root, mat, name + "_Top", new Vector3(cx, y0 + 1.08f, cz), topSize);
        RailBox(root, mat, name + "_Mid", new Vector3(cx, y0 + 0.55f, cz), midSize);

        int n = Mathf.Max(2, Mathf.CeilToInt(len / 2f) + 1);
        for (int i = 0; i < n; i++)
        {
            float t = n <= 1 ? 0f : i / (float)(n - 1);
            float px = Mathf.Lerp(x0, x1, t);
            float pz = Mathf.Lerp(z0, z1, t);
            RailBox(root, mat, name + "_P" + i, new Vector3(px, y0 + 0.54f, pz), new Vector3(0.07f, 1.08f, 0.07f));
        }
    }

    void RailBox(Transform root, Material mat, string name, Vector3 center, Vector3 size)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(root, false);
        go.transform.position = center;
        go.transform.localScale = size;
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    void BuildFuels(Vector3 spawn)
    {
        if (fuelRoot != null) { Destroy(fuelRoot.gameObject); fuelRoot = null; }
        GameObject rootGo = new GameObject("FuelCans");
        fuelRoot = rootGo.transform;
        fuelRoot.SetParent(transform, false);
        fuels.Clear();

        // 刷点前先以玩家出生点为源重建三层复合距离场，后面用它做「走不走得到」的保险。
        MazeChaser.RebuildField(spawn);

        for (int n = 0; n < 2; n++)
        {
            // 第一桶只在 F1/F2，第二桶才可能落 B1：保证玩家先拿到一桶能继续玩。
            int maxLayer = (n == 0) ? 2 : 3;
            int bestX = -1, bestY = -1, bestLayer = 0;
            float bestScore = -999f;
            for (int i = 0; i < 600; i++)
            {
                int layer = Random.Range(0, maxLayer);
                int x = Random.Range(3, gridW - 3);
                int y = Random.Range(3, gridH - 3);
                if (!MazeChaser.IsOpenCell(layer, x, y)) continue;
                if (MazeChaser.DistanceSteps(layer, x, y) < 0) continue;

                Vector3 p = MazeChaser.CellCenter(layer, x, y);
                if (Vector3.Distance(p, spawn) < 15f) continue;
                if (Vector3.Distance(p, exitPos) < 10f) continue;
                if (Vector3.Distance(p, generatorPos) < 10f) continue;
                if (NearDoor(p, 5f)) continue;
                if (GridSpec.IsCorridorCell(x, y)) continue;
                if (GridSpec.InStairZone(p, 1.2f)) continue;
                if (layer < 2 && GridSpec.InAtriumVoid(p, 1.0f)) continue;

                bool close = false;
                for (int k = 0; k < fuels.Count; k++)
                    if (fuels[k] != null && Vector3.Distance(p, fuels[k].transform.position) < 30f) { close = true; break; }
                if (close) continue;

                int openN = 0;
                if (MazeChaser.IsOpenCell(layer, x + 1, y)) openN++;
                if (MazeChaser.IsOpenCell(layer, x - 1, y)) openN++;
                if (MazeChaser.IsOpenCell(layer, x, y + 1)) openN++;
                if (MazeChaser.IsOpenCell(layer, x, y - 1)) openN++;
                float score = (4 - openN) * 8f + Random.value * 4f;
                if (score > bestScore) { bestScore = score; bestX = x; bestY = y; bestLayer = layer; }
            }

            if (bestX < 0)
            {
                // 兜底：宁可离得近，也绝不刷到走不到的地方。
                for (int i = 0; i < 1600 && bestX < 0; i++)
                {
                    int layer = Random.Range(0, maxLayer);
                    int x = Random.Range(3, gridW - 3);
                    int y = Random.Range(3, gridH - 3);
                    if (!MazeChaser.IsOpenCell(layer, x, y)) continue;
                    if (MazeChaser.DistanceSteps(layer, x, y) < 0) continue;
                    Vector3 fb = MazeChaser.CellCenter(layer, x, y);
                    if (NearDoor(fb, 5f)) continue;
                    if (GridSpec.IsCorridorCell(x, y)) continue;
                    if (GridSpec.InStairZone(fb, 1.2f)) continue;
                    if (layer < 2 && GridSpec.InAtriumVoid(fb, 1.0f)) continue;
                    bestX = x; bestY = y; bestLayer = layer;
                }
            }

            if (bestX >= 0)
                fuels.Add(MazeFuel.Create(fuelRoot, bestLayer, bestX, bestY, n));
            else
                Debug.LogWarning("[Power] 燃料刷点失败，第 " + (n + 1) + " 桶没有生成");
        }
    }

    void StartPower()
    {
        powerTimer = PowerDuration;
        ApplyPowerState(true, true);
        MazeAudio.At(MazeAudio.Sfx.Generator, generatorPos + Vector3.up * 0.8f, 1f);
        MazeAudio.Ui(MazeAudio.Sfx.PowerOn, 0.8f);
        Debug.Log("[Power] 发电机启动 · 已用 " + fuelUsed + "/2 桶");
    }

    void ApplyPowerState(bool on, bool announce)
    {
        powerOn = on;
        power.Apply(on);

        float sight = on ? SightRangeLit : SightRangeDark;
        for (int i = 0; i < chasers.Count; i++)
            if (chasers[i] != null) chasers[i].SetSightRange(sight);

        if (generatorBulbMat != null)
        {
            Color c = on ? new Color(0.30f, 1f, 0.45f) : new Color(0.85f, 0.22f, 0.16f);
            generatorBulbMat.color = c;
            if (generatorBulbMat.HasProperty("_Color")) generatorBulbMat.SetColor("_Color", c);
            if (generatorBulbMat.HasProperty("_EmissionColor"))
            {
                generatorBulbMat.EnableKeyword("_EMISSION");
                generatorBulbMat.SetColor("_EmissionColor", c * (on ? 1.7f : 0.7f));
            }
        }

        if (announce)
        {
            if (on)
            {
                ShowSkillToast("供电恢复 · " + Mathf.RoundToInt(PowerDuration) + " 秒 · 它也能看得更远了", 2.4f);
                WakeChasersFromGenerator();
            }
            else
            {
                ShowSkillToast("备用电源耗尽 · 灯又灭了", 2.0f);
            }
        }
    }

    void WakeChasersFromGenerator()
    {
        for (int i = 0; i < chasers.Count; i++)
        {
            MazeChaser c = chasers[i];
            if (c != null && Vector3.Distance(c.transform.position, generatorPos) < 16f)
                c.HearNoise(generatorPos, 3f);
        }
    }

    void UpdatePowerSystem(float dt)
    {
        if (!IsPlaying || player == null) return;

        Vector3 pp = player.transform.position;

        if (powerOn)
        {
            powerTimer -= dt;
            if (powerTimer <= 0f)
            {
                powerTimer = 0f;
                ApplyPowerState(false, true);
            }
        }

        generatorProgress = Mathf.Clamp01(generatorHold / GeneratorHoldSeconds);

        float gd = Vector3.Distance(pp, generatorPos);
        nearGenerator = gd < GeneratorInteractRadius && Mathf.Abs(pp.y - generatorPos.y) < 2.4f;

        // 燃料拾取
        nearFuel = null;
        float best = FuelPickupRadius * FuelPickupRadius;
        for (int i = 0; i < fuels.Count; i++)
        {
            MazeFuel f = fuels[i];
            if (f == null) continue;
            Vector3 fp = f.transform.position;
            float dx = fp.x - pp.x;
            float dz = fp.z - pp.z;
            float d2 = dx * dx + dz * dz;
            if (d2 < best && Mathf.Abs(fp.y - pp.y) < 1.9f) { best = d2; nearFuel = f; }
        }

        bool fFree = !doorFocus && trapNear == null && !loreFocus;

        if (nearFuel != null && fFree && Input.GetKeyDown(KeyCode.F))
        {
            if (fuelCarried > 0)
            {
                MazeAudio.Ui(MazeAudio.Sfx.Deny, 0.5f);
                ShowSkillToast("身上已经有一桶了", 1.3f);
            }
            else
            {
                fuelCarried = 1;
                MazeAudio.At(MazeAudio.Sfx.Fuel, nearFuel.transform.position + Vector3.up * 0.3f, 0.85f);
                ShowSkillToast("拾取 · 发电机燃料（一次只能带一桶）", 1.7f);
                fuels.Remove(nearFuel);
                Destroy(nearFuel.gameObject);
                nearFuel = null;
            }
        }

        // 发电机长按交互
        bool canStart = nearGenerator && !powerOn && fuelUsed < 2 && fuelCarried > 0 && fFree;
        if (canStart && Input.GetKey(KeyCode.F))
        {
            generatorHold = Mathf.Min(GeneratorHoldSeconds, generatorHold + Time.unscaledDeltaTime);
            if (generatorHold >= GeneratorHoldSeconds)
            {
                generatorHold = 0f;
                fuelCarried = 0;
                fuelUsed++;
                StartPower();
            }
        }
        else
        {
            generatorHold = Mathf.Max(0f, generatorHold - Time.unscaledDeltaTime * 5f);
        }

        if (nearGenerator && !powerOn && fuelUsed < 2 && fuelCarried == 0 && Input.GetKeyDown(KeyCode.F) && fFree)
        {
            MazeAudio.Ui(MazeAudio.Sfx.Deny, 0.5f);
            ShowSkillToast("需要一桶燃料才能启动", 1.5f);
        }
    }

    void DrawItemBar(float s)
    {
        if (!IsPlaying) return;
        float w = 140f * s, h = 28f * s, gap = 6f * s;
        float total = w * 3f + gap * 2f;
        float x = Screen.width - total - 20f * s;
        float y = Screen.height - h - 16f * s;
        MazeFlashlight flash = player != null ? player.GetComponent<MazeFlashlight>() : null;
        for (int i = 0; i < 3; i++)
        {
            Rect r = new Rect(x + i * (w + gap), y, w, h);

            bool has;
            string label;
            if (i == 0)
            {
                bool ready = flash != null && flash.FlashReady;
                has = ready;
                label = "[1] 爆闪 " + (flash == null ? "—"
                    : flash.FlashCooldown01 > 0f ? Mathf.CeilToInt(flash.FlashCooldown01 * flash.flashCooldown) + "s"
                    : (ready ? "就绪" : "电量不足"));
            }
            else
            {
                has = itemCounts[i] > 0;
                label = "[" + (i + 1) + "] " + MazeItemName((MazeItemKind)i) + " x" + itemCounts[i];
            }

            Color fill = has ? new Color(0.04f, 0.06f, 0.10f, 0.46f)
                             : new Color(0.04f, 0.06f, 0.10f, 0.24f);
            Color border = has ? new Color(1f, 0.83f, 0.37f, 0.45f)
                               : new Color(1f, 1f, 1f, 0.18f);
            HudBox(r, 8f * s, fill, border, Mathf.Max(1f, s), false);
            HudText(new Rect(r.x + 9f * s, r.y, r.width - 12f * s, r.height),
                label,
                hudSkillCardStyle, has ? HudCream : new Color(1f, 1f, 1f, 0.42f));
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
        int sx = Mathf.Clamp(Mathf.RoundToInt((spawnPos.x - cell * 0.5f) / cell), 0, gridW - 1);
        int sy = Mathf.Clamp(Mathf.RoundToInt((spawnPos.z - cell * 0.5f) / cell), 0, gridH - 1);
        int[,] fromSpawn = BuildDistanceFrom(sx, sy);
        int ex = Mathf.Clamp(Mathf.RoundToInt((exitPos.x - cell * 0.5f) / cell), 0, gridW - 1);
        int ey = Mathf.Clamp(Mathf.RoundToInt((exitPos.z - cell * 0.5f) / cell), 0, gridH - 1);
        int want = Mathf.Max(1, trapCount - 3);

        // 追猎者真正会走的路：以它出生点为源再做一张距离场。
        // 门是房间唯一的出入口，把陷阱铺在门外的走廊格上，它每进一次房间就得过一次。
        int[,] fromChaser = null;
        if (chasers.Count > 0 && chasers[0] != null)
        {
            Vector3 cp = chasers[0].transform.position;
            int cx = Mathf.Clamp(Mathf.RoundToInt((cp.x - cell * 0.5f) / cell), 0, gridW - 1);
            int cy = Mathf.Clamp(Mathf.RoundToInt((cp.z - cell * 0.5f) / cell), 0, gridH - 1);
            fromChaser = BuildDistanceFrom(cx, cy);
        }

        List<Vector2Int> doorCand = new List<Vector2Int>();
        List<Vector2Int> corridorCand = new List<Vector2Int>();
        List<Vector2Int> broadCand = new List<Vector2Int>();

        for (int i = 0; i < MazeDoor.All.Count; i++)
        {
            MazeDoor d = MazeDoor.All[i];
            if (d == null) continue;
            if (d.transform.position.y > 2f) continue; // 二层门不在一层铺陷阱
            int cx = d.corridorX, cy = d.corridorY;
            if (cx < 1 || cy < 1 || cx >= gridW - 1 || cy >= gridH - 1) continue;
            if (!open[cx, cy]) continue;
            if (fromSpawn[cx, cy] < 0) continue;
            if (Vector3.Distance(CellCenter(cx, cy), spawnPos) < 10f) continue;
            if (Vector3.Distance(CellCenter(cx, cy), exitPos) < 8f) continue;
            Vector2Int v = new Vector2Int(cx, cy);
            if (!doorCand.Contains(v)) doorCand.Add(v);
        }

        // 中央保留室的四个咽喉：地面陷阱优先铺在开口外侧。
        Vector2Int[] keepChokes = {
            new Vector2Int(16, 13), new Vector2Int(16, 19),
            new Vector2Int(13, 16), new Vector2Int(19, 16)
        };
        for (int i = 0; i < keepChokes.Length; i++)
        {
            Vector2Int v = keepChokes[i];
            if (!open[v.x, v.y] || fromSpawn[v.x, v.y] < 0) continue;
            if (Vector3.Distance(CellCenter(v.x, v.y), spawnPos) < 10f) continue;
            if (Vector3.Distance(CellCenter(v.x, v.y), exitPos) < 8f) continue;
            if (!doorCand.Contains(v)) doorCand.Add(v);
        }

        // 兜底 1：走廊格（x=10/22 或 y=10/22）。门不够时至少贴着都会走的通道。
        for (int x = 1; x < gridW - 1; x++)
        {
            for (int y = 1; y < gridH - 1; y++)
            {
                if (x != 10 && x != 22 && y != 10 && y != 22) continue;
                if (!open[x, y] || fromSpawn[x, y] < 0) continue;
                if (Vector3.Distance(CellCenter(x, y), spawnPos) < 10f) continue;
                if (Vector3.Distance(CellCenter(x, y), exitPos) < 8f) continue;
                corridorCand.Add(new Vector2Int(x, y));
            }
        }

        // 兜底 2：任何远离出生点、有两条以上通路的开格（只在门/走廊都不够时用）。
        for (int x = 1; x < gridW - 1; x++)
        {
            for (int y = 1; y < gridH - 1; y++)
            {
                if (!open[x, y] || fromSpawn[x, y] < 0) continue;
                if (Vector3.Distance(CellCenter(x, y), spawnPos) < 12f) continue;
                if (Vector3.Distance(CellCenter(x, y), exitPos) < 10f) continue;
                int nb = 0;
                if (open[x + 1, y]) nb++;
                if (open[x - 1, y]) nb++;
                if (open[x, y + 1]) nb++;
                if (open[x, y - 1]) nb++;
                if (nb >= 2) broadCand.Add(new Vector2Int(x, y));
            }
        }

        List<Vector2Int> picked = new List<Vector2Int>();
        float minGap = Mathf.Min(trapMinSpacing, 10f);
        int doorwayCount = 0;
        int pathCount = 0;

        bool IsOnChaserRoute(Vector2Int c)
        {
            if (fromChaser == null) return false;
            if (fromChaser[sx, sy] < 0) return false;
            if (fromChaser[c.x, c.y] < 0 || fromSpawn[c.x, c.y] < 0) return false;
            return fromChaser[c.x, c.y] + fromSpawn[c.x, c.y] == fromChaser[sx, sy];
        }

        void PickFrom(List<Vector2Int> cand, bool doorway)
        {
            while (picked.Count < want)
            {
                Vector2Int best = Vector2Int.zero;
                float bestScore = float.MinValue;
                bool found = false;

                for (int i = 0; i < cand.Count; i++)
                {
                    Vector2Int c = cand[i];
                    if (picked.Contains(c)) continue;

                    bool tooClose = false;
                    for (int k = 0; k < picked.Count; k++)
                    {
                        if (Vector3.Distance(CellCenter(c.x, c.y), CellCenter(picked[k].x, picked[k].y)) < minGap)
                        {
                            tooClose = true;
                            break;
                        }
                    }
                    if (tooClose) continue;

                    bool onRoute = IsOnChaserRoute(c);
                    float score = Vector3.Distance(CellCenter(c.x, c.y), spawnPos);
                    if (onRoute) score += 1000f;
                    score += Random.Range(0f, 6f);

                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = c;
                        found = true;
                    }
                }

                if (!found) break;
                picked.Add(best);
                traps.Add(MazeTrap.Create(root.transform, CellCenter(best.x, best.y), traps.Count));
                if (doorway) doorwayCount++;
                if (IsOnChaserRoute(best)) pathCount++;
            }
        }

        PickFrom(doorCand, true);
        if (picked.Count < want) PickFrom(corridorCand, false);
        if (picked.Count < want) PickFrom(broadCand, false);

        // 二层固定陷阱：两梯顶 + 平台南口，追猎者上下楼都得踩。
        Vector2Int[] upperSpots = {
            new Vector2Int(22, 8), new Vector2Int(14, 24), new Vector2Int(16, 15)
        };
        for (int i = 0; i < upperSpots.Length; i++)
        {
            Vector3 up = MazeChaser.CellCenter(1, upperSpots[i].x, upperSpots[i].y);
            traps.Add(MazeTrap.Create(root.transform, new Vector3(up.x, 0f, up.z), traps.Count, 4.2f));
        }

        float minPair = -1f;
        for (int i = 0; i < traps.Count; i++)
        {
            for (int j = i + 1; j < traps.Count; j++)
            {
                float d = Vector3.Distance(traps[i].Pos, traps[j].Pos);
                if (minPair < 0f || d < minPair) minPair = d;
            }
        }
        Debug.Log(string.Format("[Maze] 陷阱 {0} 座 · 门口咽喉 {1} 座 · 追猎路径 {2} 座 · 最近两座 {3:F1} 米",
            traps.Count, doorwayCount, pathCount, minPair));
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
            if (d2 <= best && Mathf.Abs(t.Pos.y - pp.y) <= 1.6f)
            {
                best = d2;
                trapNear = t;
            }
        }

        // 长按 F 上膛；E 已经是护盾技能，不再兼作陷阱键。门口优先把 F 留给门。
        bool canArm = trapNear != null && trapNear.State == MazeTrap.TrapState.Inactive;
        bool holdF = Input.GetKey(KeyCode.F) && !doorFocus && !loreFocus;
        bool holdTrap = holdF;
        if (canArm)
        {
            if (holdTrap)
            {
                trapHoldTimer = Mathf.Min(trapArmHoldSeconds, trapHoldTimer + Time.unscaledDeltaTime);
                if (trapHoldTimer >= trapArmHoldSeconds)
                {
                    trapNear.Arm();
                    MazeAudio.At(MazeAudio.Sfx.TrapArm, trapNear.Pos, 0.9f);
                    if (player != null) player.TrapArmSnap();
                    trapHoldTimer = 0f;
                    ArmTrapNoise(trapNear.Pos);
                    string armTail = (player != null && player.IsSilent) ? "；无声中，这次没有声响" : "；响声会引来附近的它";
                    ShowSkillToast("陷阱已激活 · 定身 " + trapRootSeconds.ToString("0.#") + " 秒" + armTail, 1.9f);
                    Debug.Log("[Trap] armed " + trapNear.name);
                }
            }
            else
            {
                // 松手后快速回退，但不清零；焦点抖动一下不至于把进度吞掉
                trapHoldTimer = Mathf.Max(0f, trapHoldTimer - Time.unscaledDeltaTime * 4f);
            }

            if (Input.GetKeyDown(KeyCode.F))
                Debug.Log("[Trap] key down near=" + trapNear.name + " dist=" + Mathf.Sqrt(best).ToString("0.00"));
        }
        else
        {
            trapHoldTimer = 0f;
            if (Input.GetKeyDown(KeyCode.F))
                Debug.Log("[Trap] F down but canArm=false near=" + (trapNear == null ? "null" : trapNear.State.ToString()));
        }

        // 按住 F 蹲下去操作机关；一激活就起身，靠 TrapArmSnap 补拍一下按下去。
        if (player != null) player.SetTrapInteracting(canArm && holdTrap);

        CheckTrapTriggers();
    }

    // 上膛的金属声会顺着墙传出去：附近的追猎者先过来查看，给“什么时候埋”加一层代价。
    void ArmTrapNoise(Vector3 pos)
    {
        if (chasers.Count == 0 || trapArmNoiseRadius <= 0f) return;
        if (player != null && player.IsSilent) return;   // 无声期间上膛也不出声
        float r2 = trapArmNoiseRadius * trapArmNoiseRadius;
        for (int i = 0; i < chasers.Count; i++)
        {
            MazeChaser ch = chasers[i];
            if (ch == null) continue;
            if (Mathf.Abs(ch.transform.position.y - pos.y) > 2.0f) continue;
            float dx = ch.transform.position.x - pos.x;
            float dz = ch.transform.position.z - pos.z;
            if (dx * dx + dz * dz <= r2) ch.HearNoise(pos, 1.8f);
        }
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

                if (Mathf.Abs(ch.transform.position.y - t.Pos.y) > 1.6f) continue;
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
                float bestScore = float.MinValue;
                Vector3 bestPick = pick;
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
                    float score = chosen.Count > 0 ? float.MaxValue : Random.Range(0f, 1f);
                    for (int k = 0; k < chosen.Count; k++)
                        score = Mathf.Min(score, Vector3.Distance(cand, chosen[k]));
                    score += Random.Range(0f, 3f);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestPick = cand;
                        found = true;
                    }
                }
                if (found) pick = bestPick;
            }
            chosen.Add(pick);
            MazeChaser ch = MazeChaser.Spawn(chaserRoot, pick, player.transform, this);
            ch.moveSpeed = chaserSpeed;
            if (chaserBrainV2)
            {
                ChaserBrain brain = ch.gameObject.AddComponent<ChaserBrain>();
                brain.Init(ch, this);
                ch.BindBrain(brain);
            }
            chasers.Add(ch);
        }
    }

    void EnsureAudio()
    {
        if (mazeAudio == null) mazeAudio = MazeAudio.Attach(this);
        mazeAudio.Bind(player != null ? player.transform : null, chasers.Count > 0 ? chasers[0] : null);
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
        for (int i = 0; i < chasers.Count; i++)
        {
            MazeChaser c = chasers[i];
            if (c == null || c.IsStunned || c.IsAttacking) continue;
            // V2：没进入追击/起手就不存在“贴身自动起刀”，背后接近不会触发攻击。
            // V2 的伤害结算改由 ChaserBrain 在招式落点自己做（统一走扇形+高差+视线），这里整只跳过。
            if (c.UseBrainV2 && c.Brain != null) continue;
            Vector3 cp = c.transform.position;
            float dx = cp.x - pp.x;
            float dz = cp.z - pp.z;
            if (Mathf.Abs(cp.y - pp.y) > chaserVerticalReach) continue;   // 打不到墙顶的玩家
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
        if (invulnTimer > 0f) return;

        Vector3 d = player.transform.position - chaser.transform.position;
        if (Mathf.Abs(d.y) > chaserVerticalReach) return;   // 墙顶/高台上够不着
        d.y = 0f;
        float reach = chaserHitRadius + 0.35f;
        if (d.sqrMagnitude > reach * reach) return;   // 起手期间跑掉了就落空

        if (shieldArmed)
        {
            TryShieldBlock(chaser);
            return;
        }

        HurtPlayer(chaser);
    }

    /// <summary>
    /// V2 招式命中：范围/扇形/高差/视线已由 ChaserBrain 结算过，这里只做伤害与护盾反馈。
    /// kind 目前只用于反馈文案，后续可接不同前摇命中音。
    /// </summary>
    public MazeAudio Audio { get { return mazeAudio; } }

    /// <summary>追猎者音效：出刀风、发现玩家的低吼、被打断的刮地。</summary>
    public void PlayChaserCue(Vector3 pos, MazeAudio.ChaserCue cue)
    {
        if (mazeAudio != null) mazeAudio.PlayChaserCue(pos, cue);
    }

    public void OnChaserAttackHit(MazeChaser chaser, ChaserAttackKind kind)
    {
        if (!IsPlaying || chaser == null || player == null) return;
        if (invulnTimer > 0f) return;
        if (shieldArmed)
        {
            TryShieldBlock(chaser);
            return;
        }
        HurtPlayer(chaser);
    }

    bool TryShieldBlock(MazeChaser chaser)
    {
        if (!shieldArmed) return false;
        shieldArmed = false;
        shieldTimer = 0f;
        shieldFlash = 0.55f;

        Vector3 push = player.transform.position - chaser.transform.position;
        push.y = 0f;
        if (push.sqrMagnitude < 0.0001f) push = -player.transform.forward;
        push.Normalize();
        player.Knockback(push, knockbackDistance * 0.8f);
        player.TriggerShake(0.35f, 0.2f);
        chaser.Stun(shieldStunSeconds, push);
        ShowSkillToast("护盾挡下了这一刀", 1.2f);
        return true;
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
        else if (shieldArmed)
        {
            k = 0.8f;
            tint = new Color(1f, 0.85f, 0.25f);
        }
        else if (player != null && player.IsSilent)
        {
            k = 0.55f;
            tint = new Color(0.62f, 0.78f, 0.86f);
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
            MazeAudio.Ui(MazeAudio.Sfx.Deny, 0.5f);
            ShowSkillToast("能量不足 · 还需 " + need + " 枚电池", 1.1f);
            return;
        }

        if (idx == 1)
        {
            if (player.IsStaminaLocked) { MazeAudio.Ui(MazeAudio.Sfx.Deny, 0.5f); ShowSkillToast("体力锁定中，不必重复", 1f); return; }
            player.ActivateStaminaLock(skillStaminaLockSeconds);
            ShowSkillToast("技能1 · 体力全满并锁定 " + skillStaminaLockSeconds.ToString("0") + " 秒", 1.8f);
        }
        else if (idx == 2)
        {
            if (shieldArmed) { MazeAudio.Ui(MazeAudio.Sfx.Deny, 0.5f); ShowSkillToast("护盾已在身上", 1f); return; }
            shieldArmed = true;
            shieldTimer = skillShieldSeconds;
            ShowSkillToast("技能2 · 护盾 " + skillShieldSeconds.ToString("0") + " 秒，挡下一次攻击", 1.8f);
        }
        else if (idx == 3)
        {
            if (player.IsSilent) { MazeAudio.Ui(MazeAudio.Sfx.Deny, 0.5f); ShowSkillToast("无声中，不必重复", 1f); return; }
            player.ActivateSilence(skillSilenceSeconds);
            skillFlash = 0.35f;
            ShowSkillToast("技能3 · 无声 " + skillSilenceSeconds.ToString("0") + " 秒，所有动作都不会出声", 2f);
        }
        else return;

        MazeAudio.Ui(MazeAudio.Sfx.Skill, 0.8f);
        abilityCharge01 = 0f;
    }

    void ShowSkillToast(string msg, float seconds)
    {
        skillToastText = msg;
        skillToast = seconds;
    }

    void UpdateSkillTimers()
    {
        if (shieldTimer > 0f)
        {
            shieldTimer -= Time.deltaTime;
            if (shieldTimer <= 0f) { shieldTimer = 0f; shieldArmed = false; }
        }
        if (shieldFlash > 0f) shieldFlash -= Time.deltaTime;
        if (skillFlash > 0f) skillFlash -= Time.deltaTime;
        if (skillToast > 0f) skillToast -= Time.deltaTime;
    }

    // ===== 密钥 =====
    // 钥匙只落房间里：桌面（这些道具的顶层渲染器名）或柜子里。
    static readonly string[] KeyTableNames =
    {
        "DeskTop", "CounterTop", "NurseTop", "ORTable", "MorgueTable", "Gurney", "ICUMat", "ExamBedTop", "LabBench"
    };

    void BuildKeys(Vector3 spawnPos)
    {
        if (keyRoot != null) Destroy(keyRoot.gameObject);
        keyRoot = null;
        keys.Clear();
        keyCabinet.Clear();
        keysCollected = 0;
        keyWakeDone = false;
        keyLockToastCd = 0f;

        List<Vector2Int> route = BuildMainRoute(spawnPos);
        if (route.Count < 4)
        {
            Debug.LogWarning("[Keys] 主路线太短/不连通，密钥没有生成");
            return;
        }

        GameObject root = new GameObject("Keys");
        root.transform.SetParent(transform, false);
        keyRoot = root.transform;

        if (keyMaterial == null)
        {
            Shader sh = Shader.Find("Standard");
            keyMaterial = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
            keyMaterial.color = new Color(0.16f, 0.92f, 1f);
            if (sh != null)
            {
                keyMaterial.EnableKeyword("_EMISSION");
                keyMaterial.SetColor("_EmissionColor", new Color(0.10f, 0.60f, 0.68f));
            }
        }

        int i30 = Mathf.Clamp(Mathf.RoundToInt(route.Count * 0.30f), 1, route.Count - 2);
        int i70 = Mathf.Clamp(Mathf.RoundToInt(route.Count * 0.70f), 1, route.Count - 2);
        if (i70 - i30 < 2)
        {
            i70 = Mathf.Min(route.Count - 2, i30 + Mathf.Max(2, route.Count / 5));
            i30 = Mathf.Max(1, Mathf.Min(i30, i70 - 2));
        }

        Vector2Int a = route[i30];
        Vector2Int b = route[i70];

        // 第一把放主路线 30% 附近的房间桌面；第二把放 70% 附近的柜子里，找不到柜子才退回桌面。
        Vector3 spot;
        bool aOnTable = TryTableSpot(a, spawnPos, 12f, 0f, out spot);
        if (aOnTable) SpawnKeyAtWorld(spot, "Key_A");
        else SpawnKeyAt(a.x, a.y, "Key_A");

        MazeCabinet cab = FindKeyCabinet(b, spawnPos, 12f, 12f);
        if (cab != null)
        {
            cab.SetHasLoot(true);
            Transform kb = SpawnKeyAtWorld(cab.transform.TransformPoint(new Vector3(0f, 0.10f, 0.02f)), "Key_B");
            if (kb != null) keyCabinet[kb] = cab;
        }
        else
        {
            bool bOnTable = TryTableSpot(b, spawnPos, 12f, 3f, out spot);
            if (bOnTable) SpawnKeyAtWorld(spot, "Key_B");
            else SpawnKeyAt(b.x, b.y, "Key_B");
        }

        Debug.Log("[Keys] 生成 " + keys.Count + " 把 · 主路线 " + route.Count + " 格 · A("
            + a.x + "," + a.y + ")" + (aOnTable ? " 桌面" : " 地面")
            + " · B(" + b.x + "," + b.y + ")" + (cab != null ? " 柜内" : " 桌面/地面"));
    }

    // 在路线点附近找一张 F1 桌面，把钥匙摆在台面中心上方一点。
    bool TryTableSpot(Vector2Int nearCell, Vector3 spawnPos, float minSpawnDist, float minKeyDist, out Vector3 spot)
    {
        spot = Vector3.zero;
        if (propsRoot == null) return false;

        Vector3 target = CellCenter(nearCell.x, nearCell.y);
        float ground = MazeChaser.FloorY(0) - MazeChaser.GroundY;
        Renderer[] rs = propsRoot.GetComponentsInChildren<Renderer>(true);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < rs.Length; i++)
        {
            Renderer r = rs[i];
            if (r == null || !IsKeyTableName(r.name)) continue;
            Bounds bd = r.bounds;
            if (bd.size.x < 0.4f || bd.size.z < 0.3f) continue;
            if (Mathf.Abs(bd.center.y - ground) > 2.6f) continue;   // 只取 F1 的桌面
            Vector3 p = new Vector3(bd.center.x, bd.max.y + 0.07f, bd.center.z);
            if (Vector3.Distance(p, spawnPos) < minSpawnDist) continue;
            if (GridSpec.InStairZone(p, 1.0f)) continue;

            bool tooClose = false;
            if (minKeyDist > 0f)
            {
                for (int k = 0; k < keys.Count; k++)
                {
                    if (keys[k] == null) continue;
                    Vector3 dk = keys[k].position - p;
                    if (dk.x * dk.x + dk.z * dk.z < minKeyDist * minKeyDist) { tooClose = true; break; }
                }
            }
            if (tooClose) continue;

            float dx = p.x - target.x;
            float dz = p.z - target.z;
            float d = dx * dx + dz * dz;
            if (d < best) { best = d; spot = p; found = true; }
        }
        return found;
    }

    bool IsKeyTableName(string n)
    {
        for (int i = 0; i < KeyTableNames.Length; i++)
            if (n == KeyTableNames[i]) return true;
        return false;
    }

    // 在路线点附近挑一个 F1 柜子；离出生点太近的不要，免得开局就翻到。
    MazeCabinet FindKeyCabinet(Vector2Int nearCell, Vector3 spawnPos, float minSpawnDist, float maxDist)
    {
        Vector3 target = CellCenter(nearCell.x, nearCell.y);
        MazeCabinet best = null;
        float bestSq = maxDist * maxDist;
        for (int i = 0; i < MazeCabinet.All.Count; i++)
        {
            MazeCabinet c = MazeCabinet.All[i];
            if (c == null || c.Layer != 0) continue;
            if (Vector3.Distance(c.transform.position, spawnPos) < minSpawnDist) continue;
            float dx = c.transform.position.x - target.x;
            float dz = c.transform.position.z - target.z;
            float sq = dx * dx + dz * dz;
            if (sq < bestSq) { bestSq = sq; best = c; }
        }
        return best;
    }

    List<Vector2Int> BuildMainRoute(Vector3 spawnPos)
    {
        List<Vector2Int> route = new List<Vector2Int>();
        int sx, sy, ex, ey;
        if (!MazeChaser.WorldToCell(spawnPos, out sx, out sy)) return route;
        if (!MazeChaser.WorldToCell(exitPos, out ex, out ey)) return route;
        if (!MazeChaser.OpenGrid[sx, sy] || !MazeChaser.OpenGrid[ex, ey]) return route;

        int[,] dist = BuildDistanceFrom(ex, ey);
        if (dist[sx, sy] < 0) return route;

        int cx = sx, cy = sy;
        route.Add(new Vector2Int(cx, cy));
        int guard = gridW * gridH;
        while ((cx != ex || cy != ey) && guard-- > 0)
        {
            int cd = dist[cx, cy];
            bool stepped = false;
            for (int k = 0; k < 4; k++)
            {
                int nx = cx + (k == 0 ? 1 : k == 1 ? -1 : 0);
                int ny = cy + (k == 2 ? 1 : k == 3 ? -1 : 0);
                if (nx < 0 || ny < 0 || nx >= gridW || ny >= gridH) continue;
                if (!MazeChaser.OpenGrid[nx, ny] || dist[nx, ny] != cd - 1) continue;
                cx = nx; cy = ny; stepped = true; break;
            }
            if (!stepped) break;
            route.Add(new Vector2Int(cx, cy));
        }
        return route;
    }

    void SpawnKeyAt(int x, int y, string keyName)
    {
        Vector3 p = CellCenter(x, y);
        p.y = 0.14f;
        SpawnKeyAtWorld(p, keyName);
    }

    Transform SpawnKeyAtWorld(Vector3 p, string keyName)
    {
        GameObject key = new GameObject(keyName);
        key.transform.SetParent(keyRoot, false);
        key.transform.position = p;
        key.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
        shaft.name = "Shaft";
        shaft.transform.SetParent(key.transform, false);
        shaft.transform.localScale = new Vector3(0.34f, 0.06f, 0.06f);
        Collider sc = shaft.GetComponent<Collider>();
        if (sc != null) Destroy(sc);
        shaft.GetComponent<Renderer>().sharedMaterial = keyMaterial;

        GameObject bow = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bow.name = "Bow";
        bow.transform.SetParent(key.transform, false);
        bow.transform.localPosition = new Vector3(-0.20f, 0f, 0f);
        bow.transform.localScale = new Vector3(0.16f, 0.16f, 0.05f);
        Collider bc = bow.GetComponent<Collider>();
        if (bc != null) Destroy(bc);
        bow.GetComponent<Renderer>().sharedMaterial = keyMaterial;

        GameObject tooth = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tooth.name = "Tooth";
        tooth.transform.SetParent(key.transform, false);
        tooth.transform.localPosition = new Vector3(0.13f, -0.07f, 0f);
        tooth.transform.localScale = new Vector3(0.06f, 0.12f, 0.05f);
        Collider tc = tooth.GetComponent<Collider>();
        if (tc != null) Destroy(tc);
        tooth.GetComponent<Renderer>().sharedMaterial = keyMaterial;

        keys.Add(key.transform);
        return key.transform;
    }

    void WakeChasersFromKey(Vector3 pos)
    {
        for (int i = 0; i < chasers.Count; i++)
        {
            MazeChaser c = chasers[i];
            if (c != null && Vector3.Distance(c.transform.position, pos) < 16f)
                c.HearNoise(pos, 4f);
        }
    }

    void RebuildCoins(Vector3 spawnPos)
    {
        if (coinRoot != null) Destroy(coinRoot.gameObject);
        coins.Clear();

        GameObject root = new GameObject("Coins");
        root.transform.SetParent(transform, false);
        coinRoot = root.transform;

        if (coinCount <= 0) return;

        bool[,] open = MazeChaser.OpenGrid;
        int w = gridW;
        int h = gridH;

        int spawnX = 0, spawnY = 0;
        MazeChaser.WorldToCell(spawnPos, out spawnX, out spawnY);

        int exitX = 0, exitY = 0;
        MazeChaser.WorldToCell(exitPos, out exitX, out exitY);

        // 候选格：可走、别贴着出口、别踩在出生点上；楼梯/梯井/门口/中庭挑空一律不刷，
        // 否则电池会卡进台阶、悬在挑空里或堵在门洞中间。
        List<int> candidates = new List<int>();
        for (int x = 1; x < w - 1; x++)
        {
            for (int y = 1; y < h - 1; y++)
            {
                if (!open[x, y]) continue;
                if (Mathf.Abs(x - exitX) + Mathf.Abs(y - exitY) < 4) continue;
                if (Mathf.Abs(x - spawnX) + Mathf.Abs(y - spawnY) <= 1) continue;
                Vector3 cp = CellCenter(x, y);
                if (GridSpec.InStairZone(cp, 1.2f)) continue;
                if (GridSpec.InAtriumVoid(cp, 0.8f)) continue;
                if (NearDoor(cp, 2.4f)) continue;
                candidates.Add(x * h + y);
            }
        }
        if (candidates.Count == 0) return;

        List<int> chosen = new List<int>();

        // 开局只保底 1 枚在 4~10 米内：给个方向，不再在出生点旁边堆一簇
        List<int> sources = new List<int>();
        if (open[spawnX, spawnY]) sources.Add(spawnX * h + spawnY);
        int[] fromSpawn = CoinBfs(open, w, h, sources);
        List<int> opening = new List<int>();
        for (int i = 0; i < candidates.Count; i++)
        {
            int d = fromSpawn[candidates[i]];
            if (d >= 2 && d <= 5) opening.Add(candidates[i]);
        }
        if (opening.Count > 0) chosen.Add(opening[Random.Range(0, opening.Count)]);
        else chosen.Add(candidates[Random.Range(0, candidates.Count)]);

        // 其余按“走路距离”做最远点采样：每轮挑离已放电池最远的那格，
        // 电池会自然铺满整张迷宫，而不是全挤在一个角。
        while (chosen.Count < coinCount)
        {
            int[] toChosen = CoinBfs(open, w, h, chosen);
            int best = -1;
            int bestD = -1;
            int ties = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                int c = candidates[i];
                if (chosen.Contains(c)) continue;
                int d = toChosen[c];
                if (d < 0) continue;
                if (d > bestD) { bestD = d; best = c; ties = 1; }
                else if (d == bestD) { ties++; if (Random.Range(0, ties) == 0) best = c; }
            }
            if (best < 0) break;
            if (bestD * cell < coinMinSpacing) break;
            chosen.Add(best);
        }

        // 可走区被墙体隔成几块时可能铺不满，随机补齐
        if (chosen.Count < coinCount)
        {
            Shuffle(candidates);
            for (int i = 0; i < candidates.Count && chosen.Count < coinCount; i++)
                if (!chosen.Contains(candidates[i])) chosen.Add(candidates[i]);
        }

        for (int i = 0; i < chosen.Count; i++)
        {
            int id = chosen[i];
            Vector3 p = CellCenter(id / h, id % h);
            p.y = 0.32f;
            SpawnCoinAt(p);
        }
    }

    // 多源 BFS：每个格子到 sources 的最少步数，走不到记 -1
    int[] CoinBfs(bool[,] map, int w, int h, List<int> sources)
    {
        int[] d = new int[w * h];
        for (int i = 0; i < d.Length; i++) d[i] = -1;
        if (sources == null || sources.Count == 0) return d;

        Queue<int> q = new Queue<int>();
        for (int i = 0; i < sources.Count; i++)
        {
            int s = sources[i];
            if (s < 0 || s >= d.Length || d[s] >= 0) continue;
            d[s] = 0;
            q.Enqueue(s);
        }

        while (q.Count > 0)
        {
            int id = q.Dequeue();
            int cx = id / h;
            int cy = id % h;
            int nd = d[id] + 1;
            for (int k = 0; k < 4; k++)
            {
                int nx = cx + (k == 0 ? 1 : k == 1 ? -1 : 0);
                int ny = cy + (k == 2 ? 1 : k == 3 ? -1 : 0);
                if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                if (!map[nx, ny]) continue;
                int nid = nx * h + ny;
                if (d[nid] >= 0) continue;
                d[nid] = nd;
                q.Enqueue(nid);
            }
        }
        return d;
    }

    void SpawnCoinAt(Vector3 pos)
    {
        GameObject coin = new GameObject("Battery");
        coin.transform.SetParent(coinRoot, false);
        coin.transform.position = pos;
        coin.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 14f);

        // 主体：短圆柱，像一节电池
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        body.name = "Body";
        body.transform.SetParent(coin.transform, false);
        body.transform.localScale = new Vector3(0.34f, 0.28f, 0.34f);
        Collider bodyCol = body.GetComponent<Collider>();
        if (bodyCol != null) Destroy(bodyCol);
        Renderer bodyRend = body.GetComponent<Renderer>();
        if (coinMaterial != null) bodyRend.sharedMaterial = coinMaterial;

        // 正极帽：小而亮，一眼分清头和尾
        GameObject tip = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        tip.name = "Tip";
        tip.transform.SetParent(coin.transform, false);
        tip.transform.localPosition = new Vector3(0f, 0.34f, 0f);
        tip.transform.localScale = new Vector3(0.14f, 0.06f, 0.14f);
        Collider tipCol = tip.GetComponent<Collider>();
        if (tipCol != null) Destroy(tipCol);
        Renderer tipRend = tip.GetComponent<Renderer>();
        if (coinTipMaterial != null) tipRend.sharedMaterial = coinTipMaterial;
        else if (coinMaterial != null) tipRend.sharedMaterial = coinMaterial;

        coins.Add(coin.transform);
    }

    void BuildUpperFloorCoins()
    {
        int n = Mathf.Max(0, roofCoinCount);
        if (n == 0) return;
        Vector3[] spots = new Vector3[]
        {
            new Vector3(33f, 0f, 33f),
            new Vector3(33f, 0f, 3f),
            new Vector3(33f, 0f, 63f),
            new Vector3(3f, 0f, 33f),
            new Vector3(63f, 0f, 33f),
            new Vector3(3f, 0f, 3f),
            new Vector3(63f, 0f, 63f),
        };
        for (int i = 0; i < n && i < spots.Length; i++)
        {
            Vector3 p = spots[i];
            p.y = RoofBatteryY;
            SpawnCoinAt(p);
            if (coins.Count > 0) coins[coins.Count - 1].name = "Battery_Roof";
        }
    }
    void BuildRoofLayer(Vector3 spawnPos)
    {
        if (roofRoot != null) Destroy(roofRoot.gameObject);
        GameObject root = new GameObject("RoofLayer");
        root.transform.SetParent(transform, false);
        roofRoot = root.transform;

        GameObject wallGo = GameObject.Find("MazeRoot/Walls");
        if (wallGo == null) return;

        bool[,] solid = new bool[gridW, gridH];
        List<Vector2Int> cells = new List<Vector2Int>();
        Material wallMat = null;
        foreach (Transform t in wallGo.transform)
        {
            if (!t.gameObject.activeInHierarchy) continue;
            int gx = Mathf.RoundToInt(t.position.x / cell - 0.5f);
            int gy = Mathf.RoundToInt(t.position.z / cell - 0.5f);
            if (gx < 0 || gy < 0 || gx >= gridW || gy >= gridH) continue;
            solid[gx, gy] = true;
            cells.Add(new Vector2Int(gx, gy));
            if (wallMat == null)
            {
                Renderer wr = t.GetComponent<Renderer>();
                if (wr != null) wallMat = wr.sharedMaterial;
            }
        }
        if (cells.Count == 0) return;

        int sx, sy;
        MazeChaser.WorldToCell(spawnPos, out sx, out sy);

        Vector2Int[] dirs = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        Vector2Int bestWall = new Vector2Int(-1, -1);
        Vector2Int bestDir = Vector2Int.zero;
        int bestScore = int.MaxValue;
        for (int i = 0; i < cells.Count; i++)
        {
            Vector2Int w = cells[i];
            int md = Mathf.Abs(w.x - sx) + Mathf.Abs(w.y - sy);
            if (md < 4 || md > 14) continue;
            for (int k = 0; k < 4; k++)
            {
                Vector2Int d = dirs[k];
                Vector2Int c1 = w + d;
                Vector2Int c2 = w + d + d;
                if (c1.x < 1 || c1.y < 1 || c2.x < 1 || c2.y < 1) continue;
                if (c1.x >= gridW - 1 || c1.y >= gridH - 1) continue;
                if (c2.x >= gridW - 1 || c2.y >= gridH - 1) continue;
                if (solid[c1.x, c1.y] || solid[c2.x, c2.y]) continue;
                int score = Mathf.Abs(md - 8);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestWall = w;
                    bestDir = d;
                }
            }
        }
        if (bestWall.x < 0) return;

        const int steps = 8;
        float stepH = roofHeight / steps;
        const float stepD = 0.5f;
        Vector3 wallCenter = new Vector3(bestWall.x * cell + cell * 0.5f, 0f, bestWall.y * cell + cell * 0.5f);
        Vector3 dirV = new Vector3(bestDir.x, 0f, bestDir.y);
        Quaternion face = Quaternion.LookRotation(dirV, Vector3.up);

        Material stairMat = wallMat;
        if (wallMat != null)
        {
            stairMat = new Material(wallMat);
            stairMat.color = new Color(0.92f, 0.52f, 0.16f, 1f);
        }

        GameObject stairRoot = new GameObject("RoofStairs");
        stairRoot.transform.SetParent(root.transform, false);
        stairRoot.transform.position = wallCenter;
        stairRoot.transform.rotation = face;

        for (int k = 1; k <= steps; k++)
        {
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cube);
            s.name = "Step" + k;
            s.transform.SetParent(stairRoot.transform, false);
            float h = k * stepH;
            float along = 1f + (steps - k) * stepD + stepD * 0.5f;
            s.transform.localPosition = new Vector3(0f, h * 0.5f, along);
            s.transform.localScale = new Vector3(1.8f, h, stepD);
            Renderer sr = s.GetComponent<Renderer>();
            if (sr != null && stairMat != null) sr.sharedMaterial = stairMat;
        }

        int[,] comp = new int[gridW, gridH];
        for (int x = 0; x < gridW; x++)
            for (int y = 0; y < gridH; y++)
                comp[x, y] = -1;
        int compId = 0;
        for (int i = 0; i < cells.Count; i++)
        {
            Vector2Int s0 = cells[i];
            if (comp[s0.x, s0.y] >= 0) continue;
            Queue<Vector2Int> q = new Queue<Vector2Int>();
            q.Enqueue(s0);
            comp[s0.x, s0.y] = compId;
            while (q.Count > 0)
            {
                Vector2Int c = q.Dequeue();
                for (int k = 0; k < 4; k++)
                {
                    Vector2Int n = c + dirs[k];
                    if (n.x < 0 || n.y < 0 || n.x >= gridW || n.y >= gridH) continue;
                    if (!solid[n.x, n.y] || comp[n.x, n.y] >= 0) continue;
                    comp[n.x, n.y] = compId;
                    q.Enqueue(n);
                }
            }
            compId++;
        }

        int stairComp = comp[bestWall.x, bestWall.y];
        List<Vector2Int> roofSpots = new List<Vector2Int>();
        for (int i = 0; i < cells.Count; i++)
        {
            Vector2Int c = cells[i];
            if (comp[c.x, c.y] != stairComp) continue;
            // 空中方块修复：楼顶电池不能落进中庭挑空区，否则悬在 F1 上方 4.5m 处
            if (GridSpec.InAtriumVoid(CellCenter(c.x, c.y), 0.5f)) continue;
            int d = Mathf.Abs(c.x - bestWall.x) + Mathf.Abs(c.y - bestWall.y);
            if (d >= 2) roofSpots.Add(c);
        }
        roofSpots.Sort((a, b) =>
        {
            int da = Mathf.Abs(a.x - bestWall.x) + Mathf.Abs(a.y - bestWall.y);
            int db = Mathf.Abs(b.x - bestWall.x) + Mathf.Abs(b.y - bestWall.y);
            return db.CompareTo(da);
        });

        if (roofCoinCount > 0) SpawnRoofBattery(bestWall);
        for (int i = 1; i < roofCoinCount && roofSpots.Count > 0; i++)
        {
            int pick = (roofSpots.Count - 1) * i / (roofCoinCount - 1);
            if (pick >= roofSpots.Count) pick = roofSpots.Count - 1;
            SpawnRoofBattery(roofSpots[pick]);
            roofSpots.RemoveAt(pick);
        }
    }

    void SpawnRoofBattery(Vector2Int c)
    {
        Vector3 p = new Vector3(c.x * cell + cell * 0.5f, RoofBatteryY, c.y * cell + cell * 0.5f);
        SpawnCoinAt(p);
        if (coins.Count > 0) coins[coins.Count - 1].name = "Battery_Roof";
    }

    Vector3 CellCenter(int x, int y)
    {
        return new Vector3(x * cell + cell * 0.5f, MazeChaser.GroundY, y * cell + cell * 0.5f);
    }

    // 坠落兜底：按玩家当前所在层找最近的静态可走格，修好 y 高度再放回去。
    void RecoverPlayerFromFall()
    {
        if (player == null) return;
        Vector3 p = player.transform.position;
        int layer = PlayerLayer();
        int cx = Mathf.Clamp(Mathf.RoundToInt((p.x - cell * 0.5f) / cell), 1, gridW - 2);
        int cy = Mathf.Clamp(Mathf.RoundToInt((p.z - cell * 0.5f) / cell), 1, gridH - 2);

        int bx = -1, by = -1, bl = layer;
        for (int r = 0; r <= 8 && bx < 0; r++)
        {
            for (int dx = -r; dx <= r && bx < 0; dx++)
            {
                for (int dy = -r; dy <= r && bx < 0; dy++)
                {
                    int nx = cx + dx;
                    int ny = cy + dy;
                    if (!MazeChaser.IsOpenCell(layer, nx, ny)) continue;
                    bx = nx; by = ny;
                }
            }
        }

        if (bx < 0)
        {
            // 当前层整个找不到落点（极少见）：按 F1 -> B1 -> F2 顺序换层。
            int[] order = { MazeChaser.LayerF1, MazeChaser.LayerB1, MazeChaser.LayerF2 };
            for (int t = 0; t < order.Length && bx < 0; t++)
            {
                int li = order[t];
                if (li == layer) continue;
                for (int x = 1; x < gridW - 1 && bx < 0; x++)
                    for (int y = 1; y < gridH - 1 && bx < 0; y++)
                        if (MazeChaser.IsOpenCell(li, x, y)) { bx = x; by = y; bl = li; }
            }
        }

        Vector3 dest;
        if (bx >= 0)
            dest = new Vector3(bx * cell + cell * 0.5f, MazeChaser.FloorY(bl), by * cell + cell * 0.5f);
        else
            dest = startPos;

        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.position = dest;
        if (cc != null) cc.enabled = true;
        invulnTimer = Mathf.Max(invulnTimer, 0.8f);
        player.TriggerShake(0.3f, 0.15f);
        MazeChaser.RebuildField(dest);
    }

    void Update()
    {
        if (HandleFlowInput()) return;

        if (pickupFlash > 0f) pickupFlash -= Time.deltaTime;
        if (hitFlash > 0f) hitFlash -= Time.deltaTime;
        if (heartShake > 0f) heartShake -= Time.deltaTime;
        if (hurtFloat > 0f) hurtFloat -= Time.deltaTime;
        if (invulnTimer > 0f) invulnTimer -= Time.deltaTime;
        if (trapTriggerFlash > 0f) trapTriggerFlash -= Time.deltaTime;
        if (keyLockToastCd > 0f) keyLockToastCd -= Time.deltaTime;
        UpdateSkillTimers();
        UpdatePlayerTint();
        AnimateExitFx();

        if (!IsPlaying)
        {
            if (player != null) player.SetTrapInteracting(false);
            return;
        }

        UpdateTutorial(Time.deltaTime);
        UpdateLoreFocus();
        if (lorePanelOpen) return;

        if (Input.GetKeyDown(KeyCode.M)) { showBigMap = !showBigMap; MazeAudio.Ui(MazeAudio.Sfx.ItemUse, 0.4f); }

        if (Input.GetKeyDown(KeyCode.Q)) TryUseSkill(1);
        if (Input.GetKeyDown(KeyCode.E)) TryUseSkill(2);
        if (Input.GetKeyDown(KeyCode.R)) TryUseSkill(3);

        UpdateDoors();
        if (player != null && player.IsCrouching != wasCrouching)
        {
            wasCrouching = player.IsCrouching;
            if (wasCrouching && !crouchHintShown)
            {
                crouchHintShown = true;
                ShowSkillToast("C 键蹲下 · 脚步更轻，移动更慢", 1.6f);
            }
        }
        UpdateTraps();
        UpdateHazards();
        UpdateInteract();
        UpdateItems(Time.deltaTime);
        UpdatePowerSystem(Time.deltaTime);

        // B1 站立高度本身就是 -3.3，旧阈值 -3 会把正常下楼的玩家当成坠落弹回 F1。
        if (player != null && player.transform.position.y < MazeChaser.LowerY - 2.5f)
        {
            RecoverPlayerFromFall();
            return;
        }


        Elapsed += Time.deltaTime;
        graceTimer -= Time.deltaTime;
        float chaseScale = graceTimer > 0f ? 0f : 1f;
        for (int i = 0; i < chasers.Count; i++)
        {
            if (chasers[i] != null) chasers[i].SpeedScale = chaseScale;
        }

        for (int i = coins.Count - 1; i >= 0; i--)
        {
            Transform c = coins[i];
            if (c == null) { coins.RemoveAt(i); continue; }
            c.Rotate(0f, 140f * Time.deltaTime, 0f, Space.World);
        }

        for (int i = keys.Count - 1; i >= 0; i--)
        {
            Transform k = keys[i];
            if (k == null) { keys.RemoveAt(i); continue; }
            k.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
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
                float dy = cp.y - pp.y;
                if (dx * dx + dz * dz < coinPickupRadius * coinPickupRadius && Mathf.Abs(dy) < 1.4f)
                {
                    string pickedName = c.name;
                    coins.RemoveAt(i);
                    Destroy(c.gameObject);
                    CoinsCollected++;
                    if (pickedName.StartsWith("Battery"))
                    {
                        MazeFlashlight flash = player.GetComponent<MazeFlashlight>();
                        if (flash != null) flash.AddCharge(35f);
                        batteryCollected++;
                    }
                    abilityCharge01 = Mathf.Min(1f, abilityCharge01 + 1f / Mathf.Max(1, abilityCharges));
                    MazeAudio.At(MazeAudio.Sfx.Battery, cp + Vector3.up * 0.2f, 0.8f);
                    pickupFlash = 0.8f;
                }
            }

            for (int i = keys.Count - 1; i >= 0; i--)
            {
                Transform k = keys[i];
                if (k == null) { keys.RemoveAt(i); continue; }
                MazeCabinet kc;
                if (keyCabinet.TryGetValue(k, out kc) && kc != null && kc.Open01 < 0.5f) continue;  // 柜子没开，摸不到
                Vector3 kp = k.position;
                float dx = kp.x - pp.x;
                float dz = kp.z - pp.z;
                float dy = kp.y - pp.y;
                if (dx * dx + dz * dz < 1.6f * 1.6f && Mathf.Abs(dy) < 1.6f)
                {
                    Vector3 keyPos = kp;
                    keys.RemoveAt(i);
                    keyCabinet.Remove(k);
                    Destroy(k.gameObject);
                    keysCollected++;
                    MazeAudio.At(MazeAudio.Sfx.Key, keyPos + Vector3.up * 0.2f, 0.9f);
                    pickupFlash = 0.8f;
                    if (keysCollected == 1 && !keyWakeDone)
                    {
                        keyWakeDone = true;
                        WakeChasersFromKey(keyPos);
                    }
                    if (keysCollected >= KeysNeeded)
                        ShowSkillToast("两把钥匙到手 · 出口已解锁", 2.4f);
                    else
                        ShowSkillToast("钥匙 " + keysCollected + " / " + KeysNeeded + " · 还差一把", 1.8f);
                }
            }

            Vector3 fieldGoal = pp;
            bool haveAlert = false;
            for (int i = 0; i < chasers.Count; i++)
            {
                MazeChaser mc = chasers[i];
                if (mc != null && mc.Alerted) { fieldGoal = mc.FieldTarget; haveAlert = true; break; }
            }
            if (!haveAlert && chasers.Count > 0) fieldGoal = chasers[0].FieldTarget;
            MazeChaser.RebuildFieldIfNeeded(fieldGoal);
            ChaseCheck(pp);

            if (IsPlaying && exitMarker != null && Vector3.Distance(pp, exitDoorPos) < 1.9f)
            {
                if (keysCollected < KeysNeeded)
                {
                    if (keyLockToastCd <= 0f)
                    {
                        keyLockToastCd = 3f;
                        MazeAudio.Ui(MazeAudio.Sfx.Locked, 0.65f);
                        ShowSkillToast("门锁着 · 还差 " + (KeysNeeded - keysCollected) + " 把", 1.8f);
                    }
                }
                else
                {
                    IsPlaying = false;
                    HasWon = true;
                    MazeAudio.Ui(MazeAudio.Sfx.Win, 1f);
                    player.controllable = false;
                    return;
                }
            }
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
    private GUIStyle hudMapLegendStyle;
    private GUIStyle hudBigTitleStyle;
    private GUIStyle hudBigLegendStyle;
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
        if (hudValueStyle != null && Mathf.Abs(hudScale - s) < 0.0005f && hudScreenW == Screen.width && hudScreenH == Screen.height) return;
        hudScale = s;
        hudScreenW = Screen.width;
        hudScreenH = Screen.height;
        foreach (Texture2D t in hudTexCache.Values) if (t != null) Object.Destroy(t);
        hudTexCache.Clear();
        if (hudHeartTex != null) { Object.Destroy(hudHeartTex); hudHeartTex = null; }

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
        hudMapLegendStyle = HudStyle(Mathf.RoundToInt(11f * s), FontStyle.Bold, TextAnchor.MiddleLeft);
        hudBigTitleStyle = HudStyle(Mathf.RoundToInt(26f * s), FontStyle.Bold, TextAnchor.MiddleCenter);
        hudBigLegendStyle = HudStyle(Mathf.RoundToInt(16f * s), FontStyle.Bold, TextAnchor.MiddleLeft);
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

    int PlayerLayer()
    {
        if (player == null) return MazeChaser.LayerF1;
        float y = player.transform.position.y;
        if (y < -1.8f) return MazeChaser.LayerB1;
        if (y > 3.0f) return MazeChaser.LayerF2;
        return MazeChaser.LayerF1;
    }

    string FloorLabel(int layer)
    {
        if (layer == MazeChaser.LayerB1) return "B1";
        if (layer == MazeChaser.LayerF2) return "F2";
        return "F1";
    }

    string RoomLabel(Vector3 p)
    {
        int x = Mathf.Clamp(Mathf.RoundToInt((p.x - cell * 0.5f) / cell), 0, gridW - 1);
        int y = Mathf.Clamp(Mathf.RoundToInt((p.z - cell * 0.5f) / cell), 0, gridH - 1);
        for (int i = 0; i < GridSpec.Districts.Length; i++)
            if (GridSpec.Districts[i].Contains(new Vector2Int(x, y)))
                return GridSpec.DistrictNames[i];
        return "走廊";
    }

    void EnsureMiniTex(int layer)
    {
        if (miniTex != null && miniLayer == layer) return;
        miniLayer = layer;
        if (miniTex != null) UnityEngine.Object.Destroy(miniTex);
        miniTex = new Texture2D(41, 41, TextureFormat.RGBA32, false);
        miniTex.filterMode = FilterMode.Point;
        miniTex.wrapMode = TextureWrapMode.Clamp;
        Color wall = new Color(0.06f, 0.08f, 0.09f, 0.92f);
        Color open = new Color(0.62f, 0.68f, 0.64f, 0.58f);
        Color[] px = new Color[41 * 41];
        for (int y = 0; y < 41; y++)
            for (int x = 0; x < 41; x++)
                px[(40 - y) * 41 + x] = MazeChaser.IsOpenCell(layer, x, y) ? open : wall;
        miniTex.SetPixels(px);
        miniTex.Apply();
    }

    void DrawMiniMap()
    {
        if (!IsPlaying || player == null) return;
        float s = hudScale;
        float size = 80f * s;
        Rect box = new Rect(Screen.width - 30f * s - size, 30f * s, size, size);
        HudBox(box, 8f * s, new Color(0.02f, 0.04f, 0.06f, 0.62f), new Color(1f, 1f, 1f, 0.14f), Mathf.Max(1f, 1f * s), true);

        int layer = PlayerLayer();
        EnsureMiniTex(layer);
        Rect inner = new Rect(box.x + 3f * s, box.y + 3f * s, size - 6f * s, size - 6f * s);
        // 裁掉最外圈墙体：只画 41×41 内部的 39×39
        GUI.DrawTextureWithTexCoords(inner, miniTex, new Rect(1f / 41f, 1f / 41f, 39f / 41f, 39f / 41f));
        DrawMiniStairs(inner, layer);

        int px, py;
        MazeChaser.WorldToCell(player.transform.position, out px, out py);
        float cw = inner.width / 39f;
        float dx = inner.x + (px - 1 + 0.5f) * cw;
        float dy = inner.y + (39 - py + 0.5f) * cw;
        GUI.color = new Color(1f, 0.42f, 0.36f, 0.95f);
        GUI.DrawTexture(new Rect(dx - cw * 0.8f, dy - cw * 0.8f, cw * 1.6f, cw * 1.6f), white);
        GUI.color = Color.white;
    }

    // 小地图楼梯标记：颜色区分主梯/边梯；箭头指向本层这一侧的梯口
    void DrawMiniStairs(Rect inner, int layer)
    {
        Color main = new Color(0.40f, 0.86f, 1f, 0.95f);
        Color edge = new Color(1f, 0.78f, 0.34f, 0.95f);
        bool f1 = layer == MazeChaser.LayerF1;
        bool f2 = layer == MazeChaser.LayerF2;
        bool b1 = layer == MazeChaser.LayerB1;
        // 中庭主梯：上行段 F1(低端 z43)↔F2(高端 z50)，下行段 F1(高端 z39)↔B1(低端 z32)
        if (f1 || f2) DrawMiniStair(inner, GridSpec.MainStairUp, main, true, 1f, f2, 2f, 78f, 1f);
        if (f1 || b1) DrawMiniStair(inner, GridSpec.MainStairDown, main, true, 1f, f1, 2f, 78f, 1f);
        // NW 边梯：双跑，低端在 z7、高端在 z14
        if (f1 || f2) DrawMiniStair(inner, GridSpec.StairFootNW, edge, true, 1f, f2, 2f, 78f, 1f);
        // SE 边梯：双跑，低端在 z77、高端在 z70
        if (f1 || f2) DrawMiniStair(inner, GridSpec.StairFootSE, edge, true, -1f, f2, 2f, 78f, 1f);
        // 下行梯：NW 由 x8(F1) 降到 x14(B1)，SE 由 x73(F1) 降到 x67(B1)
        if (f1 || b1) DrawMiniStair(inner, GridSpec.EdgeStairWellNWDown, edge, false, -1f, f1, 2f, 78f, 1f);
        if (f1 || b1) DrawMiniStair(inner, GridSpec.EdgeStairWellSEDown, edge, false, 1f, f1, 2f, 78f, 1f);
    }

    void DrawMiniStair(Rect inner, Rect world, Color color, bool vertical, float upperDir, bool onUpperLayer, float viewMin = 0f, float viewSize = 0f, float iconScale = 1f)
    {
        if (viewSize <= 0f) viewSize = GridSpec.Size;
        float line = Mathf.Max(1f, iconScale * 0.7f);
        float pm = inner.width / viewSize;
        float minW = (world.width >= 3f ? 4f : 3f) * iconScale;
        Rect r = new Rect(inner.x + (world.x - viewMin) * pm,
                          inner.y + (viewMin + viewSize - world.yMax) * pm,
                          Mathf.Max(minW, world.width * pm),
                          Mathf.Max(8f * iconScale, world.height * pm));

        GUI.color = new Color(0f, 0f, 0f, 0.72f);
        GUI.DrawTexture(new Rect(r.x - line, r.y - line, r.width + line * 2f, r.height + line * 2f), white);
        GUI.color = new Color(color.r, color.g, color.b, 0.95f);
        GUI.DrawTexture(r, white);
        GUI.color = new Color(0.03f, 0.05f, 0.06f, 0.92f);
        GUI.DrawTexture(new Rect(r.x + line, r.y + line, Mathf.Max(1f, r.width - line * 2f), Mathf.Max(1f, r.height - line * 2f)), white);

        GUI.color = new Color(color.r, color.g, color.b, 0.88f);
        if (vertical)
        {
            int steps = Mathf.Clamp(Mathf.RoundToInt(r.height / (3.2f * iconScale)), 2, 4);
            for (int i = 1; i <= steps; i++)
            {
                float yy = r.y + r.height * i / (steps + 1f);
                GUI.DrawTexture(new Rect(r.x + line, yy, Mathf.Max(1f, r.width - line * 2f), line), white);
            }
        }
        else
        {
            int steps = Mathf.Clamp(Mathf.RoundToInt(r.width / (3.2f * iconScale)), 2, 5);
            for (int i = 1; i <= steps; i++)
            {
                float xx = r.x + r.width * i / (steps + 1f);
                GUI.DrawTexture(new Rect(xx, r.y + line, line, Mathf.Max(1f, r.height - line * 2f)), white);
            }
        }

        // 箭头指向本层这一侧的梯口：竖梯 +z 朝屏幕上方，横梯 +x 朝屏幕右方
        float dirSign = onUpperLayer ? upperDir : -upperDir;
        float ad = Mathf.Max(7f, 9f * hudScale) * iconScale;
        float ax, ay, angle;
        if (vertical)
        {
            ax = r.center.x - ad * 0.5f;
            ay = dirSign > 0f ? r.y - ad * 0.55f : r.yMax - ad * 0.45f;
            angle = dirSign > 0f ? 0f : 180f;
        }
        else
        {
            ax = dirSign > 0f ? r.xMax - ad * 0.45f : r.x - ad * 0.55f;
            ay = r.center.y - ad * 0.5f;
            angle = dirSign > 0f ? 90f : -90f;
        }
        ax = Mathf.Clamp(ax, inner.x + 1f, Mathf.Max(inner.x + 1f, inner.xMax - ad - 1f));
        ay = Mathf.Clamp(ay, inner.y + 1f, Mathf.Max(inner.y + 1f, inner.yMax - ad - 1f));
        Rect ar = new Rect(ax, ay, ad, ad);
        Texture2D arrow = GetExitArrowTexture();
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(new Rect(ar.x + line, ar.y + line, ar.width, ar.height), arrow);
        GUI.color = color;
        if (Mathf.Approximately(angle, 0f))
        {
            GUI.DrawTexture(ar, arrow);
        }
        else
        {
            Matrix4x4 old = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, new Vector2(ar.center.x, ar.center.y));
            GUI.DrawTexture(ar, arrow);
            GUI.matrix = old;
        }
        GUI.color = Color.white;
    }

    void DrawMiniLegend(Rect mapBox)
    {
        if (hudMapLegendStyle == null || mapBox.width < 96f) return;
        float s = hudScale;
        float y = mapBox.yMax + 5f * s;
        Rect bar = new Rect(mapBox.x, y - 2f * s, 106f * s, 17f * s);
        HudBox(bar, 4f * s, new Color(0.02f, 0.04f, 0.06f, 0.52f), new Color(1f, 1f, 1f, 0.10f), Mathf.Max(1f, 0.8f * s), true);

        float x = bar.x + 6f * s;
        DrawMiniLegendSwatch(new Rect(x, y + 2f * s, 12f * s, 9f * s), new Color(0.40f, 0.86f, 1f, 0.95f), true);
        x += 16f * s;
        HudText(new Rect(x, y, 24f * s, 17f * s), "主梯", hudMapLegendStyle, new Color(0.86f, 0.94f, 1f, 0.95f));
        x += 28f * s;
        DrawMiniLegendSwatch(new Rect(x, y, 6f * s, 15f * s), new Color(1f, 0.78f, 0.34f, 0.95f), false);
        x += 10f * s;
        HudText(new Rect(x, y, 36f * s, 17f * s), "楼梯间", hudMapLegendStyle, new Color(1f, 0.92f, 0.78f, 0.95f));
    }

    void DrawMiniLegendSwatch(Rect r, Color color, bool mainStair)
    {
        GUI.color = new Color(0f, 0f, 0f, 0.72f);
        GUI.DrawTexture(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), white);
        GUI.color = color;
        GUI.DrawTexture(r, white);
        GUI.color = new Color(0.03f, 0.05f, 0.06f, 0.92f);
        GUI.DrawTexture(new Rect(r.x + 1f, r.y + 1f, Mathf.Max(1f, r.width - 2f), Mathf.Max(1f, r.height - 2f)), white);
        GUI.color = color;
        for (int i = 1; i <= 2; i++)
        {
            float yy = r.y + r.height * i / 3f;
            GUI.DrawTexture(new Rect(r.x + 1f, yy, Mathf.Max(1f, r.width - 2f), 1f), white);
        }
        GUI.color = Color.white;
    }

    void EnsureBigTex(int layer)
    {
        if (bigTex != null && bigLayer == layer) return;
        bigLayer = layer;
        if (bigTex != null) Destroy(bigTex);
        bigTex = new Texture2D(41, 41, TextureFormat.RGBA32, false);
        bigTex.filterMode = FilterMode.Point;
        bigTex.wrapMode = TextureWrapMode.Clamp;
        Color wall = new Color(0.62f, 0.68f, 0.66f, 1f);
        Color open = new Color(0.055f, 0.075f, 0.085f, 1f);
        Color[] px = new Color[41 * 41];
        for (int y = 0; y < 41; y++)
            for (int x = 0; x < 41; x++)
                px[(40 - y) * 41 + x] = MazeChaser.IsOpenCell(layer, x, y) ? open : wall;
        bigTex.SetPixels(px);
        bigTex.Apply();
    }

    void DrawBigMap()
    {
        if (!IsPlaying || player == null || !showBigMap) return;
        float s = hudScale;
        int layer = PlayerLayer();
        float sw = Screen.width;
        float sh = Screen.height;
        float mapSize = Mathf.Min(sw * 0.56f, sh * 0.76f);
        float pad = 22f * s;
        float titleH = 42f * s;
        float legendH = 34f * s;
        float panelW = mapSize + pad * 2f;
        float panelH = titleH + mapSize + legendH + pad * 2f;
        Rect panel = new Rect((sw - panelW) * 0.5f, (sh - panelH) * 0.5f, panelW, panelH);

        GUI.color = new Color(0f, 0f, 0f, 0.58f);
        GUI.DrawTexture(new Rect(0f, 0f, sw, sh), white);
        GUI.color = Color.white;

        HudBox(panel, 16f * s, new Color(0.015f, 0.025f, 0.035f, 0.96f), new Color(1f, 1f, 1f, 0.18f), Mathf.Max(1f, 1.4f * s), true);
        HudText(new Rect(panel.x, panel.y + 6f * s, panel.width, titleH - 8f * s),
            FloorLabel(layer) + " · 大地图", hudBigTitleStyle, new Color(0.92f, 0.97f, 1f, 0.98f));
        HudText(new Rect(panel.x + pad, panel.y + 8f * s, 120f * s, 24f * s),
            "M 关闭", hudBigLegendStyle, new Color(0.70f, 0.78f, 0.82f, 0.9f));

        Rect map = new Rect(panel.x + pad, panel.y + titleH + pad * 0.5f, mapSize, mapSize);
        // 外框留一点边，让最外圈墙也能看清
        HudBox(new Rect(map.x - 3f * s, map.y - 3f * s, map.width + 6f * s, map.height + 6f * s),
            6f * s, new Color(0.02f, 0.03f, 0.04f, 0.96f), new Color(1f, 1f, 1f, 0.16f), Mathf.Max(1f, s), true);
        EnsureBigTex(layer);
        GUI.DrawTexture(map, bigTex, ScaleMode.StretchToFill);
        DrawBigStairs(map, layer);

        float pm = map.width / GridSpec.Size;
        Vector3 pp = player.transform.position;
        float dx = map.x + pp.x * pm;
        float dy = map.y + (GridSpec.Size - pp.z) * pm;
        float dot = Mathf.Max(5f, 9f * s);
        GUI.color = new Color(1f, 0.36f, 0.30f, 1f);
        GUI.DrawTexture(new Rect(dx - dot * 0.5f, dy - dot * 0.5f, dot, dot), white);
        GUI.color = Color.white;

        DrawBigLegend(panel, map.yMax + 8f * s);
    }

    void DrawBigStairs(Rect map, int layer)
    {
        Color main = new Color(0.40f, 0.86f, 1f, 0.98f);
        Color edge = new Color(1f, 0.78f, 0.34f, 0.98f);
        bool f1 = layer == MazeChaser.LayerF1;
        bool f2 = layer == MazeChaser.LayerF2;
        bool b1 = layer == MazeChaser.LayerB1;
        if (f1 || f2) DrawMiniStair(map, GridSpec.MainStairUp, main, true, 1f, f2, 0f, GridSpec.Size, 2.2f);
        if (f1 || b1) DrawMiniStair(map, GridSpec.MainStairDown, main, true, 1f, f1, 0f, GridSpec.Size, 2.2f);
        if (f1 || f2) DrawMiniStair(map, GridSpec.StairFootNW, edge, true, 1f, f2, 0f, GridSpec.Size, 2.2f);
        if (f1 || f2) DrawMiniStair(map, GridSpec.StairFootSE, edge, true, -1f, f2, 0f, GridSpec.Size, 2.2f);
        if (f1 || b1) DrawMiniStair(map, GridSpec.EdgeStairWellNWDown, edge, false, -1f, f1, 0f, GridSpec.Size, 2.2f);
        if (f1 || b1) DrawMiniStair(map, GridSpec.EdgeStairWellSEDown, edge, false, 1f, f1, 0f, GridSpec.Size, 2.2f);
    }

    void DrawBigLegend(Rect panel, float y)
    {
        float s = hudScale;
        float totalW = 430f * s;
        float x = panel.center.x - totalW * 0.5f;
        DrawMiniLegendSwatch(new Rect(x, y + 3f * s, 22f * s, 12f * s), new Color(0.40f, 0.86f, 1f, 0.98f), true);
        x += 30f * s;
        HudText(new Rect(x, y, 54f * s, 22f * s), "主梯", hudBigLegendStyle, new Color(0.86f, 0.94f, 1f, 0.95f));
        x += 62f * s;
        DrawMiniLegendSwatch(new Rect(x, y + 1f * s, 10f * s, 20f * s), new Color(1f, 0.78f, 0.34f, 0.98f), false);
        x += 18f * s;
        HudText(new Rect(x, y, 82f * s, 22f * s), "楼梯间", hudBigLegendStyle, new Color(1f, 0.92f, 0.78f, 0.95f));
        x += 92f * s;
        GUI.color = new Color(1f, 0.36f, 0.30f, 1f);
        GUI.DrawTexture(new Rect(x, y + 5f * s, 12f * s, 12f * s), white);
        GUI.color = Color.white;
        x += 18f * s;
        HudText(new Rect(x, y, 30f * s, 22f * s), "你", hudBigLegendStyle, new Color(1f, 0.82f, 0.80f, 0.95f));
    }

    void DrawFloorBadge()
    {
        if (!IsPlaying || player == null) return;
        float s = hudScale;
        int layer = PlayerLayer();
        string line = FloorLabel(layer) + " · " + RoomLabel(player.transform.position);
        float w = 260f * s;
        Rect r = new Rect((Screen.width - w) * 0.5f, 108f * s, w, 44f * s);
        Color accent = layer == MazeChaser.LayerB1 ? new Color(1f, 0.62f, 0.34f)
                     : layer == MazeChaser.LayerF2 ? new Color(0.62f, 0.82f, 1f)
                                                   : new Color(0.55f, 0.95f, 0.72f);
        HudBox(r, 12f * s, new Color(0.02f, 0.04f, 0.06f, 0.55f), new Color(accent.r, accent.g, accent.b, 0.42f), Mathf.Max(1f, 1.2f * s), true);
        HudText(r, line, hudCenterStyle, accent);
    }

    void DrawHudV41()
    {
        float s = Mathf.Clamp(Mathf.Min(Screen.width / 1920f, Screen.height / 1080f), 0.5f, 2f);
        EnsureHudLayout(s);
        DrawFloorBadge();
        DrawMiniMap();

        float cx = Screen.width * 0.5f;
        float sw = Screen.width;
        float bh = Screen.height;

        // —— 顶部中央：钥匙进度（原时钟位） ——
        string keyText = "钥匙 " + keysCollected + " / " + KeysNeeded;
        Color keyProgressColor = keysCollected >= KeysNeeded
            ? new Color(0.35f, 1f, 0.85f)
            : new Color(0.55f, 0.88f, 1f);
        HudText(new Rect(cx - 160f * s, 14f * s, 320f * s, 44f * s),
            keyText, hudBigTitleStyle, keyProgressColor);



        if (powerOn || fuelCarried > 0)
        {
            string pwr = powerOn
                ? "供电 " + Mathf.CeilToInt(Mathf.Max(0f, powerTimer)) + "s"
                : "燃料 x" + fuelCarried;
            Color pc = powerOn ? new Color(1f, 0.88f, 0.48f) : new Color(1f, 0.64f, 0.38f);
            float pw = 220f * s;
            HudText(new Rect(cx - pw * 0.5f, 75f * s, pw, 26f * s),
                pwr, hudCenterStyle, pc);
        }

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

        // —— 右上：出口气息（只在接近时提示，不给精确距离） ——
        if (IsPlaying && player != null && PathDistanceToExit() <= 12f)
        {
            string exitText = "出口就在附近";
            float exitTextW = hudRightStyle.CalcSize(new GUIContent(exitText)).x;
            Rect exitRect = new Rect(cx - exitTextW * 0.5f, 160f * s, exitTextW, 32f * s);
            HudTextEx(exitRect, exitText, hudRightStyle, new Color(0.52f, 0.93f, 0.72f), true);
        }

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
            else if (player.IsCrouching) { sColor = new Color(0.62f, 0.88f, 1f); sState = "蹲行"; }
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
        HudTextEx(new Rect(bx, energyRowY, 64f * s, energyRowH), "技能能量", hudTinyStyle, energyLabelColor, true);

        float segStart = bx + 64f * s;
        float segGap = 5f * s;
        float segW = (bw - 64f * s - segGap * (chargeSlots - 1)) / chargeSlots;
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
        string[] skillNames = new string[] { "满体力", "护盾", "无声" };
        for (int i = 0; i < 3; i++)
        {
            bool on = false;
            if (player != null)
            {
                if (i == 0 && player.IsStaminaLocked) on = true;
                if (i == 1 && shieldArmed) on = true;
                if (i == 2 && player.IsSilent) on = true;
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
            HudText(new Rect(slot.x + 9f * s, slot.y, 14f * s, slotH), "QER"[i].ToString(), hudKeyStyle, keyColor);

            Color nameColor = on ? Color.white : ready ? HudCream : new Color(0.88f, 0.90f, 0.94f, 0.92f);
            HudText(new Rect(slot.x + 24f * s, slot.y, slotW - 30f * s, slotH), skillNames[i], hudSkillCardStyle, nameColor);
        }

        // —— 拾取提示 / buff ——
        if (pickupFlash > 0f)
        {
            float a = Mathf.Clamp01(pickupFlash / 0.8f);
            HudText(new Rect(0f, bh - 268f * s, sw, 30f * s),
                "能量 +" + Mathf.RoundToInt(100f / Mathf.Max(1, abilityCharges)) + "%",
                hudCenterStyle, new Color(0.5f, 0.9f, 0.63f, a));
        }
        if (player != null)
        {
            string buffLine = "";
            if (shieldArmed) buffLine += (buffLine.Length > 0 ? "   " : "") + "护盾 · 可挡一次（" + shieldTimer.ToString("0") + " 秒）";
            if (player.IsSilent) buffLine += (buffLine.Length > 0 ? "   " : "") + "无声 " + player.SilenceLeft.ToString("0.0") + " 秒";
            if (player.IsStaminaLocked) buffLine += (buffLine.Length > 0 ? "   " : "") + "体力锁定 " + player.StaminaLockLeft.ToString("0.0") + " 秒";
            if (buffLine.Length > 0)
                HudText(new Rect(0f, bh - 236f * s, sw, 26f * s), buffLine, hudCenterStyle, new Color(0.55f, 0.95f, 1f));
        }

        // —— 陷阱交互提示 / 状态 ——
        DrawItemBar(s);
        DrawHazardPrompt();

        if (IsPlaying && !doorFocus && trapNear != null)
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

        // —— 门交互提示 ——
        if (IsPlaying && doorFocus && doorNear != null)
        {
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 6.2f);
            string promptLeft = "轻按";
            string promptRight = doorNear.IsJammed ? ("已卡住 " + doorNear.JamLeft.ToString("0.0") + "s") : (doorNear.IsOpenTarget ? "关门" : "开门");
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
                new Color(0.02f, 0.09f, 0.11f, 0.66f), new Color(0.35f, 0.88f, 1f, 0.6f * pulse), Mathf.Max(1f, 1.3f * s), true);

            float tx = (sw - totalW) * 0.5f;
            float ty = plateY + 9f * s;
            HudTextEx(new Rect(tx, ty, lw, keyD), promptLeft, hudPromptStyle, new Color(1f, 0.97f, 1f), true);

            Rect keyRect = new Rect(tx + lw + gap, ty, keyD, keyD);
            HudBox(keyRect, 8f * s, new Color(0.05f, 0.5f, 0.58f, 0.94f), new Color(0.62f, 1f, 1f, 0.95f * pulse), Mathf.Max(1f, 1.6f * s), false);
            HudText(keyRect, "F", hudKeyCapStyle, Color.white);
            HudTextEx(new Rect(keyRect.xMax + gap, ty, rw, keyD), promptRight, hudPromptStyle, new Color(1f, 0.97f, 1f), true);

            if (!doorNear.IsOpenTarget && !doorNear.IsJammed && trapNear == null)
                HudTextEx(new Rect(0f, plateY + plateH + 4f * s, sw, 24f * s),
                    "它靠近时会撞开", hudCenterStyle, new Color(0.55f, 0.9f, 1f), true);
        }

        if (IsPlaying && nearGenerator && !doorFocus && trapNear == null)
            DrawGeneratorPrompt(s, bh);
    }

    void DrawGeneratorPrompt(float s, float bh)
    {
        float sw = Screen.width;
        float plateW = 560f * s;
        float plateH = 78f * s;
        float plateX = (sw - plateW) * 0.5f;
        float plateY = bh * 0.63f;

        Color accent = powerOn ? new Color(1f, 0.82f, 0.36f)
                      : fuelUsed >= 2 ? new Color(0.68f, 0.68f, 0.68f)
                      : fuelCarried > 0 ? new Color(0.45f, 1f, 0.6f)
                      : new Color(1f, 0.62f, 0.42f);
        Color border = accent; border.a = 0.62f;

        HudBox(new Rect(plateX, plateY, plateW, plateH), 13f * s,
            new Color(0.03f, 0.05f, 0.05f, 0.72f), border, Mathf.Max(1f, 1.3f * s), true);

        string line = powerOn ? "发电机运行中 · " + Mathf.CeilToInt(Mathf.Max(0f, powerTimer)) + " 秒后断电"
                    : fuelUsed >= 2 ? "燃料已用尽，它不会再启动了"
                    : fuelCarried > 0 ? "按住 F 启动备用发电机"
                    : "需要一桶燃料 · 去找红色的油桶";
        HudTextEx(new Rect(plateX, plateY + 9f * s, plateW, 30f * s), line, hudCenterStyle, accent, true);

        if (!powerOn && fuelUsed < 2 && fuelCarried > 0)
        {
            float bw = plateW - 44f * s;
            float bx = plateX + 22f * s;
            float by = plateY + plateH - 27f * s;
            HudBox(new Rect(bx, by, bw, 10f * s), 5f * s,
                new Color(0.06f, 0.07f, 0.07f, 0.85f), new Color(1f, 1f, 1f, 0.14f), Mathf.Max(1f, s), false);
            HudBox(new Rect(bx, by, bw * generatorProgress, 10f * s), 5f * s, accent, Color.clear, 0f, false);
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
            if (showBigMap && IsPlaying) DrawBigMap();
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

        if (shieldFlash > 0f)
        {
            GUI.color = new Color(0.35f, 0.85f, 1f, Mathf.Clamp01(shieldFlash / 0.55f) * 0.26f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
            GUI.color = Color.white;
        }

        if (trapTriggerFlash > 0f)
        {
            GUI.color = new Color(1f, 0.52f, 0.12f, Mathf.Clamp01(trapTriggerFlash / 0.55f) * 0.20f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
            GUI.color = Color.white;
        }

        if (skillFlash > 0f)
        {
            GUI.color = new Color(0.58f, 0.78f, 0.92f, Mathf.Clamp01(skillFlash / 0.45f) * 0.16f);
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

        DrawLorePrompt();
        DrawTutorialOverlay();
        if (flowPaused) DrawPausePanel();
        if (lorePanelOpen) DrawLorePanel();
        DrawFlowResultPanel();
    }
}
