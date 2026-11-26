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
    public float spawnMaxFrac = 0.85f;

    public int playerHearts = 3;
    public float chaserSpeed = 7.5f;
    public float chaserHitRadius = 1.15f;
    public float chaserStunSeconds = 1.5f;
    public float hurtInvuln = 0.8f;
    public float knockbackDistance = 2f;
    public float chaserSpawnMinPlayerDist = 24f;
    public float chaserSpawnMinChaserDist = 16f;
    [Header("传送门")]
    public float portalRadius = 1.15f;
    public float portalCooldown = 1.1f;
    public float portalMinTravel = 14f;
    public float portalSafeFromChaser = 10f;


    public float TimeLeft { get; private set; }
    public float Elapsed { get; private set; }
    public int CoinsCollected { get; private set; }
    public int Hearts { get; private set; }
    public bool IsPlaying { get; private set; }
    public bool HasLost { get; private set; }
    public bool HasWon { get; private set; }
    public LoseCause LoseReason { get; private set; }

    private Transform coinRoot;
    private Transform chaserRoot;
    private readonly List<Transform> coins = new List<Transform>();
    private readonly List<MazeChaser> chasers = new List<MazeChaser>();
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
    private bool uiReady;

    Transform portalRoot;
    readonly List<Vector3> portalPositions = new List<Vector3>();
    readonly List<Transform> portalSpinners = new List<Transform>();
    float portalCooldownTimer;
    float portalFlash;
    float portalFxTimer;


    void Awake()
    {
        white = new Texture2D(1, 1);
        white.SetPixel(0, 0, Color.white);
        white.Apply();
    }

    void Start()
    {
        if (exitMarker != null) exitPos = exitMarker.position;
        if (player != null) startPos = player.transform.position;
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

        if (player != null)
        {
            player.controllable = true;
            Vector3 spawn = PickRandomSpawn();
            Quaternion facing = Quaternion.Euler(0f, Random.Range(0, 4) * 90f, 0f);
            player.SetStart(spawn, facing);
            startPos = spawn;
        }

        SpawnChasers();
        if (player != null) MazeChaser.RebuildField(player.transform.position);

        RebuildCoins();
        if (portalRoot == null) BuildPortals();
        portalCooldownTimer = 0.6f;
        portalFlash = 0f;
        portalFxTimer = 0f;

        SetPlayerTint(0f);
    }

    // ===== 随机传送门 =====
    void BuildPortals()
    {
        if (portalRoot != null) Destroy(portalRoot.gameObject);
        portalPositions.Clear();
        portalSpinners.Clear();

        GameObject root = new GameObject("Portals");
        root.transform.SetParent(transform, false);
        portalRoot = root.transform;

        bool[,] open = MazeChaser.OpenGrid;
        int gw = open.GetLength(0);
        int gh = open.GetLength(1);
        Vector3 center = new Vector3(gw * cell * 0.5f, 0f, gh * cell * 0.5f);

        for (int x = 0; x < gw; x++)
        {
            for (int y = 0; y < gh; y++)
            {
                if (!open[x, y]) continue;
                bool edge = (x == 0 || y == 0 || x == gw - 1 || y == gh - 1);
                if (!edge) continue;

                Vector3 c = CellCenter(x, y);
                if (exitMarker != null && Vector3.Distance(c, exitPos) < 6f) continue;
                if (Vector3.Distance(c, center) < 4f) continue;

                Vector3 inward = new Vector3(center.x - c.x, 0f, center.z - c.z);
                if (inward.sqrMagnitude < 0.01f) inward = Vector3.forward;
                inward = inward.normalized;

                Vector3 pos = new Vector3(c.x + inward.x * 0.55f, 0.06f, c.z + inward.z * 0.55f);
                portalPositions.Add(pos);
                MakePortalVisual(root.transform, pos, inward, portalPositions.Count - 1);
            }
        }
    }

    void MakePortalVisual(Transform parent, Vector3 pos, Vector3 inward, int idx)
    {
        GameObject go = new GameObject("Portal_" + idx);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = "PortalDisc";
        disc.transform.SetParent(go.transform, false);
        disc.transform.localPosition = new Vector3(0f, 0.01f, 0f);
        disc.transform.localScale = new Vector3(1.9f, 0.025f, 1.9f);
        Collider dc = disc.GetComponent<Collider>();
        if (dc != null) Destroy(dc);
        Renderer dr = disc.GetComponent<Renderer>();
        if (dr != null) dr.sharedMaterial = MakeGlowMaterial(new Color(0.42f, 0.16f, 0.95f), new Color(0.55f, 0.22f, 1f) * 2.4f);

        GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beam.name = "PortalBeam";
        beam.transform.SetParent(go.transform, false);
        beam.transform.localPosition = new Vector3(0f, 0.95f, 0f);
        beam.transform.localScale = new Vector3(0.32f, 0.95f, 0.32f);
        Collider bc = beam.GetComponent<Collider>();
        if (bc != null) Destroy(bc);
        Renderer br = beam.GetComponent<Renderer>();
        if (br != null) br.sharedMaterial = MakeGlowMaterial(new Color(0.35f, 0.6f, 1f), new Color(0.3f, 0.75f, 1f) * 3f);

        GameObject ring = new GameObject("PortalRing");
        ring.transform.SetParent(go.transform, false);
        ring.transform.localPosition = new Vector3(0f, 1.05f, 0f);
        Vector3 flat = new Vector3(inward.x, 0f, inward.z);
        if (flat.sqrMagnitude < 0.001f) flat = Vector3.forward;
        ring.transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);

        LineRenderer lr = ring.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = 32;
        lr.startWidth = 0.08f;
        lr.endWidth = 0.08f;
        lr.numCapVertices = 2;
        lr.sharedMaterial = MakeGlowMaterial(new Color(0.72f, 0.4f, 1f), new Color(0.82f, 0.45f, 1f) * 3.2f);
        for (int i = 0; i < 32; i++)
        {
            float ang = (float)i / 32f * Mathf.PI * 2f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(ang) * 0.92f, Mathf.Sin(ang) * 0.92f, 0f));
        }
        portalSpinners.Add(ring.transform);
    }

    Material MakeGlowMaterial(Color baseColor, Color emission)
    {
        Shader sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Diffuse");
        Material m = new Material(sh);
        m.color = baseColor;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emission);
        return m;
    }

    void AnimatePortals()
    {
        if (portalSpinners.Count == 0) return;
        float t = Time.time;
        for (int i = 0; i < portalSpinners.Count; i++)
        {
            Transform sp = portalSpinners[i];
            if (sp == null) continue;
            sp.Rotate(0f, 0f, (i % 2 == 0 ? 95f : -75f) * Time.deltaTime, Space.Self);
            float pulse = 1f + Mathf.Sin(t * 3.6f + i * 1.7f) * 0.055f;
            sp.localScale = new Vector3(pulse, pulse, 1f);
        }
    }

    void CheckPortals()
    {
        if (!IsPlaying || player == null || portalPositions.Count == 0) return;
        if (portalCooldownTimer > 0f) return;

        Vector3 pp = player.transform.position;
        if (Mathf.Abs(pp.y - 0.1f) > 3.5f) return;

        for (int i = 0; i < portalPositions.Count; i++)
        {
            Vector3 pc = portalPositions[i];
            float dx = pc.x - pp.x;
            float dz = pc.z - pp.z;
            if (dx * dx + dz * dz > portalRadius * portalRadius) continue;
            TeleportPlayer(pp);
            return;
        }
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

        for (int c = 0; c < 2; c++)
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

    void ChaseCheck(Vector3 pp)
    {
        if (invulnTimer > 0f) return;
        for (int i = 0; i < chasers.Count; i++)
        {
            MazeChaser c = chasers[i];
            if (c == null || c.IsStunned) continue;
            Vector3 cp = c.transform.position;
            float dx = cp.x - pp.x;
            float dz = cp.z - pp.z;
            if (dx * dx + dz * dz > chaserHitRadius * chaserHitRadius) continue;
            HurtPlayer(c);
            return;
        }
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
        player.EmptyStamina();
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

    void SetPlayerTint(float k)
    {
        if (player == null) return;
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
        Color tint = Color.Lerp(Color.white, new Color(1f, 0.2f, 0.16f), Mathf.Clamp01(k));
        playerBlock.SetColor("_Color", tint);
        playerRenderer.SetPropertyBlock(playerBlock);
        playerTintOn = true;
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

        int ex = Mathf.Clamp(Mathf.RoundToInt(exitPos.x / cell), 0, gridW - 1);
        int ey = Mathf.Clamp(Mathf.RoundToInt(exitPos.z / cell), 0, gridH - 1);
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
        SetPlayerTint(hitFlash > 0f ? Mathf.Clamp01(hitFlash / 0.55f) : 0f);

        if (Input.GetKeyDown(KeyCode.R))
        {
            StartNewGame();
            return;
        }


        if (!IsPlaying) return;

        if (portalCooldownTimer > 0f) portalCooldownTimer -= Time.deltaTime;
        if (portalFlash > 0f) portalFlash -= Time.deltaTime;
        if (portalFxTimer > 0f) portalFxTimer -= Time.deltaTime;
        AnimatePortals();
        CheckPortals();

        if (player != null && player.transform.position.y < -3f)
        {
            TeleportPlayer(player.transform.position);
            return;
        }


        TimeLeft -= Time.deltaTime;
        Elapsed += Time.deltaTime;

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
                    pickupFlash = 0.8f;
                    respawnTimer = 1.2f;
                }
            }

            MazeChaser.RebuildFieldIfNeeded(pp);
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

        uiReady = true;
    }

    void OnGUI()
    {
        if (!uiReady) SetupUI();
        if (!uiReady) return;
        if (Event.current.type != EventType.Repaint && Event.current.type != EventType.Layout) return;

        float w = 300f;
        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(new Rect(16f, 16f, w, 196f), white);
        GUI.color = Color.white;

        Color timeColor = Color.white;
        if (TimeLeft <= 10f) timeColor = new Color(1f, 0.32f, 0.28f);
        else if (TimeLeft <= 30f) timeColor = new Color(1f, 0.82f, 0.3f);

        int secs = Mathf.CeilToInt(Mathf.Max(0f, TimeLeft));
        string clock = (secs / 60).ToString() + ":" + (secs % 60).ToString("00");

        bigStyle.normal.textColor = timeColor;
        GUI.Label(new Rect(30f, 22f, w - 20f, 46f), "剩余 " + clock, bigStyle);

        smallStyle.normal.textColor = new Color(1f, 0.86f, 0.4f);
        GUI.Label(new Rect(30f, 72f, w - 20f, 28f), "金币 " + CoinsCollected + "  ·  每枚 +" + coinBonus.ToString("0") + " 秒", smallStyle);

        float hx = 32f;
        if (heartShake > 0f) hx += Mathf.Sin(Time.time * 55f) * 7f * Mathf.Clamp01(heartShake / 0.9f);
        int totalHearts = Mathf.Max(1, playerHearts);
        for (int i = 0; i < totalHearts; i++)
        {
            if (i < Hearts) heartStyle.normal.textColor = new Color(1f, 0.33f, 0.38f);
            else heartStyle.normal.textColor = new Color(0.30f, 0.30f, 0.34f, 0.8f);
            GUI.Label(new Rect(hx + i * 30f, 96f, 30f, 32f), "♥", heartStyle);
        }
        smallStyle.normal.textColor = new Color(0.95f, 0.72f, 0.72f);
        GUI.Label(new Rect(hx + totalHearts * 30f + 6f, 100f, 120f, 26f), "生命 " + Hearts + "/" + totalHearts, smallStyle);

        float sRatio = 1f;
        string sState = "正常";
        Color sColor = new Color(0.35f, 0.95f, 0.6f);
        if (player != null && player.staminaMax > 0f)
        {
            sRatio = Mathf.Clamp01(player.CurrentStamina / player.staminaMax);
            if (player.IsFatigued) { sState = "疲劳"; sColor = new Color(1f, 0.38f, 0.32f); }
            else if (player.IsSprinting) { sState = "冲刺"; sColor = new Color(1f, 0.7f, 0.22f); }
        }
        GUI.color = new Color(1f, 1f, 1f, 0.22f);
        GUI.DrawTexture(new Rect(32f, 140f, 220f, 14f), white);
        GUI.color = sColor;
        GUI.DrawTexture(new Rect(32f, 140f, 220f * sRatio, 14f), white);
        GUI.color = Color.white;
        smallStyle.normal.textColor = new Color(0.78f, 0.88f, 1f);
        GUI.Label(new Rect(30f, 156f, w - 20f, 26f), "体力 " + Mathf.RoundToInt(sRatio * 100f) + "%  ·  " + sState, smallStyle);

        if (pickupFlash > 0f)
        {
            smallStyle.normal.textColor = new Color(0.4f, 1f, 0.5f, Mathf.Clamp01(pickupFlash / 0.8f));
            GUI.Label(new Rect(30f, 220f, 320f, 30f), "+" + coinBonus.ToString("0") + " 秒  ·  +" + coinStaminaRestore.ToString("0") + " 体力", smallStyle);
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
            GUI.Label(new Rect(0f, Screen.height * 0.7f, Screen.width, 34f), "随机传送门 · 已传送到迷宫深处", smallStyle);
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

