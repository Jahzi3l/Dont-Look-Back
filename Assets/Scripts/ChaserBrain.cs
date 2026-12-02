using UnityEngine;

/// <summary>
/// 追猎者 V2 大脑：接管感知与决策，移动/上下楼/硬直仍交给 MazeChaser。
///
/// P1 负责的三件事：
/// 1. 怀疑值（Suspicion）—— 不是“看见即追”，而是按距离、角度、姿态累积；
/// 2. 事件制听觉 —— 按玩家实际移动距离产生脚步事件，带延迟和落点误差，不再拿精确坐标；
/// 3. 丢失目标后的方向搜索 —— 沿玩家最后移动方向找一条扇区，而不是原地随机游荡。
///
/// 攻击（P2）会把 WindupSlash/WindupLunge/WindupSweep/Recover 接到这里；
/// 在那之前，起手、扑击、硬直仍走 MazeChaser 的旧分支。
/// </summary>
[DisallowMultipleComponent]
public class ChaserBrain : MonoBehaviour
{
    public enum State
    {
        Patrol,
        Suspicious,
        Search,
        Chase,
        WindupSlash,
        WindupLunge,
        WindupSweep,
        Recover,
        Stagger,
        Stunned,
        Snared,
        Climb
    }

    [Header("视觉")]
    public float visionRange = 14f;
    public float visionHalfAngle = 34f;
    public float eyeHeight = 1.55f;
    public float chestHeight = 1.05f;

    [Header("听觉（水平半径）")]
    public float hearSprintRadius = 18f;
    public float hearWalkRadius = 8f;
    public float hearCrouchRadius = 3.5f;

    [Header("怀疑值")]
    public float gainPerSecond = 2.2f;
    public float decayPerSecond = 0.85f;
    public float seeThreshold = 1f;
    public float investigateThreshold = 0.35f;
    public float memorySeconds = 3f;
    public float searchSeconds = 12f;

    [Header("速度与转向")]
    public float patrolSpeedScale = 0.55f;
    public float investigateSpeedScale = 0.78f;
    public float chaseSpeedScale = 1f;
    public float patrolTurn = 220f;
    public float chaseTurn = 420f;

    [Header("攻击节奏（P2）")]
    public float windupTurn = 120f;
    public float lungeSpeedScale = 1.9f;
    public float lungeDashTime = 0.26f;
    public float missRecoverBonus = 0.35f;

    public MazeChaser Chase { get; private set; }
    public MazeGameManager Game { get; private set; }

    public State Current { get; private set; }
    public float Suspicion { get; private set; }
    public Vector3 LastKnownPos { get; private set; }
    public Vector3 LastKnownDir { get; private set; }
    public bool SeesPlayer { get { return seesThisFrame; } }
    public bool IsHunting
    {
        get
        {
            return Current == State.Chase || Current == State.WindupSlash
                || Current == State.WindupLunge || Current == State.WindupSweep;
        }
    }

    MazePlayerController pc;
    Vector3 lastPlayerPos;
    Vector3 lastNoisePos;
    Vector3 playerVelocity;
    Vector3 wanderTarget;
    Vector3 searchTarget;
    float noiseAccum;
    float senseMemory;
    float searchTimer;
    float wanderTimer;
    float lastSeenTime = -99f;
    bool seesThisFrame;

    // 招式运行时状态
    ChaserAttackKind attackKind;
    float attackTimer;
    float attackPhaseTime;
    bool attackImpactDone;
    bool attackLanded;
    bool lungeDashing;
    readonly float[] cooldownUntil = new float[3];

    struct NoiseEvent
    {
        public Vector3 pos;
        public float due;
        public float radius;
    }

    readonly NoiseEvent[] noises = new NoiseEvent[8];
    int noiseCount;

    public void Init(MazeChaser chase, MazeGameManager game)
    {
        Chase = chase;
        Game = game;
        ResetBrain();
        ApplyVisionColor();
    }

    public void ResetBrain()
    {
        Suspicion = 0f;
        senseMemory = 0f;
        searchTimer = 0f;
        wanderTimer = 0f;
        noiseCount = 0;
        noiseAccum = 0f;
        lastSeenTime = -99f;
        seesThisFrame = false;
        attackTimer = 0f;
        attackPhaseTime = 0f;
        attackImpactDone = true;
        attackLanded = false;
        lungeDashing = false;
        for (int i = 0; i < cooldownUntil.Length; i++) cooldownUntil[i] = 0f;
        SetState(State.Patrol);
        if (Chase != null && Chase.Target != null)
        {
            lastPlayerPos = Chase.Target.position;
            lastNoisePos = lastPlayerPos;
            LastKnownPos = lastPlayerPos;
            wanderTarget = Chase.transform.position;
            searchTarget = Chase.transform.position;
        }
    }

    public void Tick()
    {
        if (Chase == null) return;
        if (Chase.Target == null) return;
        if (Game != null && !Game.IsPlaying) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (Chase.IsStunned)
        {
            CancelAttack();
            SetState(State.Stunned);
            Chase.BrainDrive(LastKnownPos, 0f, false, 1f, 90f);
            Chase.TickLegacy();
            return;
        }
        if (Chase.IsSnared)
        {
            CancelAttack();
            SetState(State.Snared);
            Chase.BrainDrive(LastKnownPos, 0f, false, 1f, 90f);
            Chase.TickLegacy();
            return;
        }

        if (Chase.IsClimbing)
        {
            CancelAttack();
            UpdateSenses(dt);
            Chase.BrainDrive(LastKnownPos, senseMemory, seesThisFrame, 1f, 900f);
            Chase.TickLegacy();
            return;
        }

        // 旧版起手只在 chaserBrainV2 关闭时出现；开着时 IsAttacking 恒为 false。
        if (Chase.IsAttacking)
        {
            UpdateSenses(dt);
            Chase.BrainDrive(LastKnownPos, senseMemory, seesThisFrame, 1f, 900f);
            Chase.TickLegacy();
            return;
        }

        UpdateSenses(dt);

        if (IsWindup(Current))
        {
            TickAttack(dt);
            Chase.TickLegacy();
            return;
        }
        if (Current == State.Recover)
        {
            TickRecover(dt);
            Chase.TickLegacy();
            return;
        }

        ChooseState(dt);

        // 进入追击后立刻看能不能出招；能出就直接进位到前摇，这一帧就开始慢转。
        if (Current == State.Chase && TryStartAttack())
        {
            TickAttack(0f);
            Chase.TickLegacy();
            return;
        }

        ApplyIntent();
        Chase.TickLegacy();
    }

    // ------------------------------------------------------------------
    // 感知
    // ------------------------------------------------------------------

    void UpdateSenses(float dt)
    {
        Transform t = Chase.Target;
        Vector3 p = t.position;
        pc = t.GetComponent<MazePlayerController>();

        if (dt > 0.0001f)
        {
            Vector3 v = (p - lastPlayerPos) / dt;
            v.y = 0f;
            if (v.sqrMagnitude > 0.01f) playerVelocity = v;
        }
        lastPlayerPos = p;

        seesThisFrame = CanSeePlayer(p);

        if (seesThisFrame)
        {
            float dist = FlatDist(Chase.transform.position, p);
            Vector3 flat = p - Chase.transform.position;
            flat.y = 0f;
            float angle = flat.sqrMagnitude > 0.0001f
                ? Vector3.Angle(Chase.transform.forward, flat)
                : 0f;

            float gain = SuspicionGain(
                dist, angle,
                pc != null && pc.IsSprinting,
                pc != null && pc.IsCrouching,
                visionRange, visionHalfAngle, gainPerSecond,
                dist < 2f);

            Suspicion = Mathf.Clamp01(Suspicion + gain * dt);
            lastSeenTime = Time.time;
            senseMemory = memorySeconds;
            searchTimer = 0f;
            wanderTimer = 0f;
            LastKnownPos = p;
            Vector3 moveDir = playerVelocity;
            if (moveDir.sqrMagnitude > 0.25f) LastKnownDir = moveDir.normalized;
        }
        else
        {
            if (Time.time - lastSeenTime > 0.4f)
                Suspicion = Mathf.Clamp01(Suspicion - decayPerSecond * dt);
            senseMemory = Mathf.Max(0f, senseMemory - dt);
        }

        UpdateHearing(dt, p);
        ProcessNoises();
    }

    bool CanSeePlayer(Vector3 playerPos)
    {
        Vector3 eye = EyePoint();
        Vector3 target = ChestPoint(playerPos);

        Vector3 to = target - eye;
        float dist = to.magnitude;
        if (dist > visionRange || dist < 0.01f) return false;

        Vector3 flat = new Vector3(to.x, 0f, to.z);
        if (flat.sqrMagnitude > 0.0001f)
        {
            if (Vector3.Angle(Chase.transform.forward, flat) > visionHalfAngle) return false;
        }

        RaycastHit hit;
        if (Physics.Raycast(eye, to / dist, out hit, dist - 0.25f, ~0, QueryTriggerInteraction.Ignore))
        {
            Transform h = hit.collider.transform;
            Transform body = Chase.Target;
            if (h != body && !h.IsChildOf(body) && !h.IsChildOf(Chase.transform)) return false;
        }
        return true;
    }

    void UpdateHearing(float dt, Vector3 p)
    {
        if (pc != null && pc.IsSilent)
        {
            noiseAccum = 0f;
            lastNoisePos = p;
            return;
        }

        float moved = FlatDist(p, lastNoisePos);
        lastNoisePos = p;
        if (moved > 0.001f) noiseAccum += moved;

        bool sprint = pc != null && pc.IsSprinting;
        bool crouch = pc != null && pc.IsCrouching;
        float step = sprint ? 2.2f : (crouch ? 4.5f : 3.0f);

        if (noiseAccum < step) return;
        noiseAccum = 0f;

        float radius = sprint ? hearSprintRadius : (crouch ? hearCrouchRadius : hearWalkRadius);
        int myLayer = LayerAt(Chase.transform.position.y);
        int tgLayer = LayerAt(p.y);
        bool cross = myLayer != tgLayer;
        float r = cross ? radius * 0.7f : radius;
        if (cross && Mathf.Abs(p.y - Chase.transform.position.y) > 6.5f) return;
        if (FlatDist(Chase.transform.position, p) > r) return;

        float err = sprint ? 3.5f : (crouch ? 0.8f : 2f);
        float delay = sprint ? 0.3f : (crouch ? 0.65f : 0.45f);
        EnqueueNoise(p, delay, err);
    }

    void EnqueueNoise(Vector3 pos, float delay, float radius)
    {
        // 环形覆盖：满了就替换最旧的一条，避免高频脚步把队列塞爆。
        int slot = noiseCount < noises.Length ? noiseCount++ : 0;
        if (noiseCount >= noises.Length)
        {
            float oldest = float.MaxValue;
            for (int i = 0; i < noises.Length; i++)
            {
                if (noises[i].due < oldest) { oldest = noises[i].due; slot = i; }
            }
        }
        noises[slot].pos = pos;
        noises[slot].due = Time.time + delay;
        noises[slot].radius = radius;
    }

    void ProcessNoises()
    {
        for (int i = 0; i < noiseCount; i++)
        {
            if (noises[i].due > Time.time) continue;

            Vector3 pos = noises[i].pos;
            float r = noises[i].radius;
            Vector3 noisy = new Vector3(
                pos.x + Random.Range(-r, r),
                pos.y,
                pos.z + Random.Range(-r, r));

            // 听觉只给一个带误差的方向/位置，永远不会是玩家的精确坐标。
            LastKnownPos = noisy;
            if (FlatDist(noisy, lastPlayerPos) > 0.01f && playerVelocity.sqrMagnitude > 0.25f)
                LastKnownDir = playerVelocity.normalized;
            Suspicion = Mathf.Max(Suspicion, 0.55f);
            senseMemory = Mathf.Max(senseMemory, 2f);
            searchTimer = 0f;

            noises[i] = noises[noiseCount - 1];
            noiseCount--;
            i--;
        }
    }

    /// <summary>陷阱上膛之类的外部响声：带 0.2s 延迟、1m 误差地并进感知。</summary>
    public void OnExternalNoise(Vector3 pos, float memory)
    {
        if (Chase == null) return;
        if (Chase.IsStunned || Chase.IsSnared) return;
        EnqueueNoise(pos, 0.2f, 1f);
        if (memory > 0f) senseMemory = Mathf.Max(senseMemory, Mathf.Min(memory, memorySeconds));
    }

    // ------------------------------------------------------------------
    // 攻击（P2）
    // ------------------------------------------------------------------

    public static bool IsWindup(State s)
    {
        return s == State.WindupSlash || s == State.WindupLunge || s == State.WindupSweep;
    }

    /// <summary>正在追或正在打：用来判断「进入追击」是不是一次新的发现。</summary>
    public static bool IsHuntingState(State s)
    {
        return s == State.Chase || IsWindup(s) || s == State.Recover
            || s == State.Stunned || s == State.Snared;
    }

    bool TryStartAttack()
    {
        Transform pt = Chase.Target;
        if (pt == null) return false;

        Vector3 c = Chase.transform.position;
        Vector3 tp = pt.position;
        float d = FlatDist(c, tp);
        Vector3 flat = tp - c;
        flat.y = 0f;
        float angle = flat.sqrMagnitude > 0.0001f
            ? Vector3.Angle(Chase.transform.forward, flat)
            : 0f;

        int pick = PickAttackIndex(d, angle, seesThisFrame,
            AttackReady(ChaserAttackKind.Slash),
            AttackReady(ChaserAttackKind.Lunge),
            AttackReady(ChaserAttackKind.Sweep));
        if (pick < 0) return false;

        StartAttack((ChaserAttackKind)pick);
        return true;
    }

    /// <summary>纯决策函数，自测直接喂数字。返回 0=挥砍 1=突进 2=横扫 -1=不出招。</summary>
    public static int PickAttackIndex(float dist, float angle, bool sees,
                                      bool slashReady, bool lungeReady, bool sweepReady)
    {
        ChaserAttackProfile s = ChaserCombat.Slash;
        ChaserAttackProfile l = ChaserCombat.Lunge;
        ChaserAttackProfile w = ChaserCombat.Sweep;

        // 刀够不到的 1.35~2.2m，或贴身绕到侧后方（仍在 200° 前弧内）→ 横扫。
        // 完全绕到背后（>100° 半角）横扫也够不着，这就是背后安全区的来源。
        if (sweepReady && dist <= w.range && angle <= w.halfAngle
            && (dist > s.range || angle > s.halfAngle)) return 2;
        // 正面贴身 → 快刀
        if (slashReady && dist <= s.range && angle <= s.halfAngle) return 0;
        // 中距离、看得见、在窄前弧 → 突进
        if (lungeReady && sees && dist >= 2.5f && dist <= 6.5f && angle <= l.halfAngle) return 1;
        return -1;
    }

    void StartAttack(ChaserAttackKind kind)
    {
        attackKind = kind;
        attackTimer = 0f;
        attackImpactDone = false;
        attackLanded = false;
        lungeDashing = false;
        attackPhaseTime = ChaserCombat.Get(kind).windup;
        SetState(kind == ChaserAttackKind.Slash ? State.WindupSlash
            : kind == ChaserAttackKind.Lunge ? State.WindupLunge : State.WindupSweep);
        if (Chase.Rig != null) Chase.Rig.PlaySwing((int)kind);
        if (Game != null)
            Game.PlayChaserCue(Chase.transform.position, MazeAudio.ChaserCue.Whoosh);
    }

    void TickAttack(float dt)
    {
        attackTimer += dt;

        ChaserAttackProfile prof = ChaserCombat.Get(attackKind);
        if (!attackImpactDone && attackTimer >= attackPhaseTime)
        {
            if (attackKind == ChaserAttackKind.Lunge && !lungeDashing)
            {
                // 前摇结束 → 直线扑出去，扑击段不减速。
                lungeDashing = true;
                attackTimer = 0f;
                attackPhaseTime = lungeDashTime;
            }
            else
            {
                DoImpact();
                SetState(State.Recover);
                attackTimer = 0f;
                attackPhaseTime = prof.recover + (attackLanded ? 0f : missRecoverBonus);
                if (Chase.Rig != null) Chase.Rig.PlayRecover(attackPhaseTime);
                return;
            }
        }

        // 扑击段：够到人就立刻收招。否则固定时长会从玩家身边冲过头，判定点落在身后。
        if (lungeDashing && !attackImpactDone && Chase.Target != null)
        {
            Vector3 gap = Chase.Target.position - Chase.transform.position;
            gap.y = 0f;
            if (gap.magnitude <= prof.range - 0.1f)
            {
                DoImpact();
                SetState(State.Recover);
                attackTimer = 0f;
                attackPhaseTime = prof.recover + (attackLanded ? 0f : missRecoverBonus);
                if (Chase.Rig != null) Chase.Rig.PlayRecover(attackPhaseTime);
                return;
            }
        }

        Vector3 aim = seesThisFrame ? Chase.Target.position : LastKnownPos;
        float speed = lungeDashing ? lungeSpeedScale : 0.08f;
        float turn = lungeDashing ? 60f : windupTurn;
        Chase.BrainDrive(aim, senseMemory, seesThisFrame, speed, turn);
    }

    void DoImpact()
    {
        attackImpactDone = true;
        if (Chase.Target == null) return;

        ChaserAttackProfile prof = ChaserCombat.Get(attackKind);
        Vector3 eye = EyePoint();
        Vector3 chest = ChestPoint(Chase.Target.position);

        // 视线单独查一遍：Resolve 里的 wallMask 会撞到玩家自己的碰撞体，所以这里传 0。
        bool los = HasLineTo(eye, chest);
        // 追猎者 transform 在胶囊中心、玩家 transform 在脚底，眼/胸口偏移会让竖直差虚高；
        // 竖直判定改用两个根节点的高度差（同层≈0.8m，跨层>3m）。
        float floorDelta = (Game != null && Game.player != null)
            ? Mathf.Abs(Chase.transform.position.y - Game.player.transform.position.y)
            : Mathf.Abs(chest.y - eye.y);
        attackLanded = los && ChaserCombat.Resolve(eye, Chase.transform.forward, chest, prof, 0, floorDelta);
        MarkAttackUsed(attackKind);

        if (attackLanded && Game != null)
            Game.OnChaserAttackHit(Chase, attackKind);
    }

    void TickRecover(float dt)
    {
        attackTimer += dt;
        // 后摇站桩，但眼睛还盯着玩家：这时候绕背是安全的，正面回来会被重新锁定。
        Chase.BrainDrive(LastKnownPos, senseMemory, seesThisFrame, 0f, 0f);
        if (attackTimer < attackPhaseTime) return;

        if (Suspicion >= investigateThreshold) SetState(State.Chase);
        else if (senseMemory > 0f) SetState(State.Suspicious);
        else SetState(State.Search);
    }

    /// <summary>被硬直/陷阱/上下楼打断时收刀，并吃掉这一招的冷却。</summary>
    void CancelAttack()
    {
        if (!IsWindup(Current)) return;
        if (Chase.Rig != null) Chase.Rig.CutSwing(0.12f);
        MarkAttackUsed(attackKind);
    }

    /// <summary>角色脚底高度：优先 CharacterController，其次任意非 Trigger 碰撞体；都没有就用 transform。</summary>
    Vector3 FeetOf(Transform t)
    {
        if (t == null) return Chase.transform.position;
        CharacterController cc = t.GetComponent<CharacterController>();
        if (cc != null) return new Vector3(t.position.x, cc.bounds.min.y, t.position.z);
        Collider[] cols = t.GetComponentsInChildren<Collider>();
        float lowest = float.MaxValue;
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i].isTrigger) continue;
            if (cols[i].bounds.min.y < lowest) lowest = cols[i].bounds.min.y;
        }
        if (lowest < float.MaxValue) return new Vector3(t.position.x, lowest, t.position.z);
        return t.position;
    }

    Vector3 EyePoint() { return FeetOf(Chase.transform) + Vector3.up * eyeHeight; }

    Vector3 ChestPoint(Vector3 playerPos)
    {
        // Chase.Target 可能挂在玩家脚下的子物体上（y≈0.08），胸口要以玩家根节点为准。
        Vector3 basePos = playerPos;
        if (Game != null && Game.player != null) basePos = Game.player.transform.position;
        float h = (pc != null && pc.IsCrouching) ? chestHeight * 0.55f : chestHeight;
        float feetY = (Game != null && Game.player != null) ? FeetOf(Game.player.transform).y : basePos.y;
        return new Vector3(basePos.x, feetY, basePos.z) + Vector3.up * h;
    }

    float CurrentChestHeight()
    {
        return (pc != null && pc.IsCrouching) ? chestHeight * 0.55f : chestHeight;
    }

    bool HasLineTo(Vector3 eye, Vector3 point)
    {
        Vector3 d = point - eye;
        float dist = d.magnitude;
        if (dist < 0.01f) return true;
        RaycastHit hit;
        if (!Physics.Raycast(eye, d / dist, out hit, dist - 0.2f, ~0, QueryTriggerInteraction.Ignore))
            return true;
        Transform h = hit.collider.transform;
        Transform body = Chase.Target;
        return h == body || h.IsChildOf(body) || h.IsChildOf(Chase.transform);
    }

    // ------------------------------------------------------------------
    // 决策
    // ------------------------------------------------------------------

    void ChooseState(float dt)
    {
        if (Chase.IsClimbing) { SetState(State.Climb); return; }

        if (Suspicion >= seeThreshold)
        {
            searchTimer = 0f;
            SetState(State.Chase);
            return;
        }

        if (Suspicion >= investigateThreshold || senseMemory > 0f)
        {
            SetState(State.Suspicious);
            return;
        }

        if (searchTimer < searchSeconds)
        {
            searchTimer += dt;
            SetState(State.Search);
            return;
        }

        SetState(State.Patrol);
    }

    void ApplyIntent()
    {
        Vector3 target;
        float speed;
        float turn;

        switch (Current)
        {
            case State.Chase:
                target = LastKnownPos;
                speed = chaseSpeedScale;
                turn = chaseTurn;
                break;
            case State.Suspicious:
                target = LastKnownPos;
                speed = investigateSpeedScale;
                turn = chaseTurn * 0.8f;
                break;
            case State.Search:
                if (FlatDist(Chase.transform.position, searchTarget) < 1.6f)
                    searchTarget = PickSearchPoint();
                target = searchTarget;
                speed = 0.7f;
                turn = patrolTurn + 80f;
                break;
            default:
                if (FlatDist(Chase.transform.position, wanderTarget) < 1.6f || wanderTimer <= 0f)
                {
                    wanderTarget = Chase.PickWanderCell(Chase.transform.position, 6, 14);
                    wanderTimer = 10f;
                }
                wanderTimer -= Time.deltaTime;
                target = wanderTarget;
                speed = patrolSpeedScale;
                turn = patrolTurn;
                break;
        }

        float memory = Current == State.Patrol ? 0f : senseMemory;
        Chase.BrainDrive(target, memory, seesThisFrame, speed, turn);
    }

    /// <summary>沿玩家最后移动方向找一个点，而不是围着最后位置转圈。</summary>
    Vector3 PickSearchPoint()
    {
        Vector3 fallback = Chase.PickWanderCell(LastKnownPos, 2, 6);
        if (LastKnownDir.sqrMagnitude < 0.01f) return fallback;

        for (int i = 0; i < 4; i++)
        {
            Vector3 c = Chase.PickWanderCell(LastKnownPos, 2, 6);
            Vector3 dir = c - LastKnownPos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) continue;
            if (Vector3.Dot(dir.normalized, LastKnownDir) > 0.25f) return c;
        }
        return fallback;
    }

    void SetState(State next)
    {
        if (Current == next) return;
        bool wasHunting = IsHuntingState(Current);
        Current = next;
        ApplyVisionColor();
        if (next == State.Chase && !wasHunting && Game != null)
            Game.PlayChaserCue(Chase.transform.position, MazeAudio.ChaserCue.Growl);
        if (next == State.Search)
        {
            searchTimer = 0f;
            searchTarget = PickSearchPoint();
        }
    }

    // ------------------------------------------------------------------
    // 表现：视野锥四色 + 状态切换提示音
    // ------------------------------------------------------------------

    void ApplyVisionColor()
    {
        if (Chase == null || Chase.Vision == null) return;
        Color c;
        switch (Current)
        {
            case State.Suspicious:
                c = new Color(1f, 0.85f, 0.30f);
                break;
            case State.Search:
                c = new Color(1f, 0.55f, 0.15f);
                break;
            case State.Chase:
            case State.WindupSlash:
            case State.WindupLunge:
            case State.WindupSweep:
            case State.Recover:
                c = new Color(1f, 0.22f, 0.18f);
                break;
            default:
                c = new Color(0.72f, 0.80f, 0.86f);
                break;
        }
        Chase.Vision.SetColor(c);
    }

    // ------------------------------------------------------------------
    // 纯函数：给了固定输入就能断言结果，自测脚本直接用
    // ------------------------------------------------------------------

    public static float DistanceFactor(float dist, float range)
    {
        if (range <= 0.01f) return 0f;
        return Mathf.Lerp(1f, 0.45f, Mathf.Clamp01((dist - 3f) / Mathf.Max(0.01f, range - 3f)));
    }

    public static float AngleFactor(float angle, float halfAngle)
    {
        if (halfAngle <= 0.01f) return 0f;
        float t = Mathf.Clamp01(Mathf.Abs(angle) / halfAngle);
        // 视野中心全额，边缘只剩三成
        if (t < 0.45f) return 1f;
        return Mathf.Lerp(1f, 0.3f, (t - 0.45f) / 0.55f);
    }

    public static float PoseFactor(bool sprinting, bool crouching)
    {
        if (sprinting) return 1.3f;
        if (crouching) return 0.35f;
        return 1f;
    }

    /// <summary>每秒怀疑值增量。背后（angle&gt;halfAngle）本来就是 0，不用特判。</summary>
    public static float SuspicionGain(float dist, float angle, bool sprinting, bool crouching,
                                      float range, float halfAngle, float baseGain, bool closeRange)
    {
        float g = baseGain
            * DistanceFactor(dist, range)
            * AngleFactor(angle, halfAngle)
            * PoseFactor(sprinting, crouching);
        if (closeRange && Mathf.Abs(angle) < 70f) g *= 2.5f;
        return g;
    }

    public static int LayerAt(float y)
    {
        if (y >= MazeChaser.UpperThreshold) return MazeChaser.LayerF2;
        if (y <= MazeChaser.LowerThreshold) return MazeChaser.LayerB1;
        return MazeChaser.LayerF1;
    }

    static float FlatDist(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // ------------------------------------------------------------------
    // P2 冷却接口
    // ------------------------------------------------------------------

    public bool AttackReady(ChaserAttackKind kind)
    {
        return Time.time >= cooldownUntil[(int)kind];
    }

    public void MarkAttackUsed(ChaserAttackKind kind)
    {
        cooldownUntil[(int)kind] = Time.time + ChaserCombat.Get(kind).cooldown;
    }
}
