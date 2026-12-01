using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class MazePlayerController : MonoBehaviour
{
    public float moveSpeed = 6f;
    public float sprintSpeed = 9f;
    public float fatigueSpeed = 4.2f;
    public float turnSpeed = 720f;
    [HideInInspector] public float boostMul = 1f;
    public float gravity = -22f;
    public Transform viewCamera;
    [Tooltip("初始机位（相对角色），只用来决定镜头距离和初始俯角；运行时镜头由鼠标绕角色旋转。")]
    public Vector3 cameraOffset = new Vector3(0f, 0.75f, -3.5f);
    public bool controllable = true;

    [Header("蹲下")]
    [Tooltip("蹲行速度")]
    public float crouchSpeed = 2.6f;
    [Tooltip("蹲下时镜头枢轴高度（站直为 1.45m）")]
    public float crouchPivotHeight = 1.02f;
    [Tooltip("蹲下时体力恢复倍率")]
    public float crouchRegenMul = 1.35f;

    [Header("鼠标视角")]
    [Tooltip("鼠标横向灵敏度，约等于 0.01 度/像素 × 该值（默认 2.6 ≈ 0.26 度/像素）")]
    public float mouseSensitivity = 2.6f;
    [Tooltip("鼠标纵向灵敏度")]
    public float pitchSensitivity = 1.8f;
    [Tooltip("镜头最低仰角：越小越接近平视，但容易被墙挡住")]
    public float minPitch = -8f;
    [Tooltip("镜头最高仰角：越大越接近俯视")]
    public float maxPitch = 55f;
    [Tooltip("反转纵向：鼠标上移时镜头升高、视角下压")]
    public bool invertY = false;
    [Tooltip("游戏进行中锁定鼠标指针；按 Esc 临时释放，点左键重新锁定")]
    public bool lockCursor = true;

    public float staminaMax = 100f;
    public float staminaDrain = 25f;
    public float staminaRegen = 16f;
    public float regenDelay = 0.5f;
    public float fatigueExit = 35f;

    public float CurrentStamina { get; private set; }
    public bool IsSprinting { get; private set; }
    public bool IsFatigued { get; private set; }

    // ---------- 技能状态 ----------
    public bool IsStaminaLocked { get { return staminaLockTimer > 0f; } }
    public float StaminaLockLeft { get { return Mathf.Max(0f, staminaLockTimer); } }
    public bool IsSilent { get { return silenceTimer > 0f; } }
    public float SilenceLeft { get { return Mathf.Max(0f, silenceTimer); } }

    /// <summary>按 C 切换的蹲行状态。</summary>
    public bool IsCrouching { get; private set; }
    /// <summary>蹲下姿态平滑量：0 = 站直，1 = 完全蹲下（镜头与外观用）。</summary>
    public float CrouchK { get; private set; }

    // ---------- 陷阱交互 ----------
    /// <summary>正在长按激活陷阱（视觉层用来切俯身操作姿态）。</summary>
    public bool IsTrapInteracting { get; private set; }
    /// <summary>俯身程度：0 = 站直，1 = 完全蹲下去操作。由 Manager 每帧给目标值，这里平滑。</summary>
    public float TrapInteractK { get; private set; }
    /// <summary>陷阱激活瞬间的短脉冲（0→1→0），用来做按地/扳机关那一下。</summary>
    public float TrapSnap01 { get { return trapSnap01; } }

    private CharacterController controller;
    private float verticalSpeed;
    private float regenTimer;
    private float shakeTime;
    private float shakeAmp;
    private float staminaLockTimer;
    private float silenceTimer;
    private float trapInteractTarget;
    private float trapSnapTimer;
    private float trapSnap01;
    private bool crouchToggle;
    private const float trapSnapDuration = 0.42f;
    private Vector3 startPosition;
    private Quaternion startRotation;

    // ---------- 视角状态 ----------
    private float lookYaw;
    private float lookPitch;
    private float defaultPitch;
    private float orbitDistance;
    private Vector3 camPivot;
    private bool camPivotValid;
    private bool cursorLocked;
    private bool cursorReleased;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        startPosition = transform.position;
        startRotation = transform.rotation;
        CurrentStamina = staminaMax;
        lookYaw = transform.eulerAngles.y;
        InitOrbitFromOffset();
        camPivot = transform.position;
        camPivotValid = true;

        // 玩家视野锥（纯视觉提示，不改动任何玩法判定）
        VisionCone.Attach(gameObject, 34f, 9.5f, new Color(0.62f, 0.95f, 1f), 1.5f);

        // 人形外观：替换原来的胶囊，纯视觉，不参与碰撞与操控
        SurvivorRig.Attach(gameObject);
    }

    /// <summary>把 inspector 里的初始机位换算成绕角色的距离 + 俯角，保持原来的取景。</summary>
    void InitOrbitFromOffset()
    {
        float horizontal = new Vector2(cameraOffset.x, cameraOffset.z).magnitude;
        orbitDistance = Mathf.Max(1f, cameraOffset.magnitude);
        float elev = Mathf.Atan2(cameraOffset.y, Mathf.Max(0.01f, horizontal)) * Mathf.Rad2Deg;
        float lo = Mathf.Min(minPitch, maxPitch);
        float hi = Mathf.Max(minPitch, maxPitch);
        defaultPitch = Mathf.Clamp(elev, lo, hi);
        lookPitch = defaultPitch;
    }

    void Update()
    {
        if (!controllable)
        {
            SetCursorLocked(false);
            return;
        }

        UpdateCursorState();
        if (cursorLocked) ReadMouseLook();
        FaceLookDirection();

        // 蹲下：C 切换。做成切换而不是按住 Ctrl，避免在编辑器里触发 Unity 快捷键。
        if (Input.GetKeyDown(KeyCode.C)) crouchToggle = !crouchToggle;
        IsCrouching = crouchToggle;
        CrouchK = Mathf.MoveTowards(CrouchK, IsCrouching ? 1f : 0f, Time.deltaTime * 7f);

        // 陷阱交互姿态：俯身是慢的，直起来快一点；激活瞬间补一个短脉冲
        TrapInteractK = Mathf.MoveTowards(TrapInteractK, trapInteractTarget,
            Time.deltaTime * (trapInteractTarget > TrapInteractK ? 3.0f : 5.0f));
        IsTrapInteracting = TrapInteractK > 0.02f;
        if (trapSnapTimer > 0f)
        {
            trapSnapTimer -= Time.deltaTime;
            float snapT = 1f - Mathf.Clamp01(trapSnapTimer / trapSnapDuration);
            trapSnap01 = Mathf.Sin(snapT * Mathf.PI);
        }
        else
        {
            trapSnap01 = 0f;
        }

        if (silenceTimer > 0f) silenceTimer -= Time.deltaTime;

        float h = 0f;
        float v = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) h -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) h += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v -= 1f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v += 1f;

        // 移动改成相对镜头：W 永远是"往画面深处走"，转鼠标即转向。
        Quaternion yawRot = Quaternion.Euler(0f, lookYaw, 0f);
        Vector3 move = yawRot * new Vector3(h, 0f, v);
        if (move.sqrMagnitude > 1f) move.Normalize();

        bool moving = move.sqrMagnitude > 0.001f;
        bool wantSprint = moving && !IsCrouching && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        // 蹲在陷阱边操作时不再冲刺，避免滑步冲刺的怪姿态
        if (IsTrapInteracting) wantSprint = false;

        if (IsFatigued && CurrentStamina >= fatigueExit) IsFatigued = false;

        if (staminaLockTimer > 0f)
        {
            // 技能1：体力锁在上限，不消耗、不进疲劳，但冲刺速度照常
            staminaLockTimer -= Time.deltaTime;
            CurrentStamina = staminaMax;
            IsFatigued = false;
            regenTimer = 0f;
            IsSprinting = wantSprint;
        }
        else if (wantSprint && !IsFatigued && CurrentStamina > 0f)
        {
            IsSprinting = true;
            CurrentStamina -= staminaDrain * Time.deltaTime;
            regenTimer = regenDelay;
            if (CurrentStamina <= 0f)
            {
                CurrentStamina = 0f;
                IsSprinting = false;
                IsFatigued = true;
            }
        }
        else
        {
            IsSprinting = false;
            if (regenTimer > 0f) regenTimer -= Time.deltaTime;
            else if (CurrentStamina < staminaMax)
            {
                float regen = staminaRegen * Mathf.Lerp(1f, crouchRegenMul, CrouchK);
                CurrentStamina = Mathf.Min(staminaMax, CurrentStamina + regen * Time.deltaTime);
            }
        }

        float speed = IsSprinting ? sprintSpeed
            : (IsCrouching ? crouchSpeed : (IsFatigued ? fatigueSpeed : moveSpeed));
        // 蹲着操作陷阱时挪不快：要像在拧机关，而不是蹲着滑步
        speed *= Mathf.Lerp(1f, 0.32f, TrapInteractK);
        speed *= boostMul;

        if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += gravity * Time.deltaTime;

        Vector3 velocity = move * speed + Vector3.up * verticalSpeed;
        controller.Move(velocity * Time.deltaTime);
    }

    // =====================================================================
    // 鼠标视角
    // =====================================================================
    void ReadMouseLook()
    {
        float mx = Input.GetAxisRaw("Mouse X") * mouseSensitivity;
        float my = Input.GetAxisRaw("Mouse Y") * pitchSensitivity;
        if (invertY) my = -my;

        lookYaw = Mathf.Repeat(lookYaw + mx, 360f);
        lookPitch = Mathf.Clamp(lookPitch - my, Mathf.Min(minPitch, maxPitch), Mathf.Max(minPitch, maxPitch));
    }

    /// <summary>角色水平朝向跟住镜头；turnSpeed 决定转身快慢（胶囊体上看不出，但朝向数据是准的）。</summary>
    void FaceLookDirection()
    {
        Quaternion target = Quaternion.Euler(0f, lookYaw, 0f);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
    }

    void UpdateCursorState()
    {
        if (!lockCursor)
        {
            cursorReleased = true;
            SetCursorLocked(false);
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape)) cursorReleased = true;
        if (cursorReleased && Input.GetMouseButtonDown(0)) cursorReleased = false;

        SetCursorLocked(!cursorReleased);
    }

    void SetCursorLocked(bool locked)
    {
        if (cursorLocked == locked) return;
        cursorLocked = locked;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    void OnDisable()
    {
        if (!cursorLocked) return;
        cursorLocked = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) SetCursorLocked(false);
        else if (controllable && lockCursor && !cursorReleased) SetCursorLocked(true);
    }

    public void RestoreStamina(float amount)
    {
        if (IsStaminaLocked) return;
        CurrentStamina = Mathf.Clamp(CurrentStamina + amount, 0f, staminaMax);
    }

    public void EmptyStamina()
    {
        if (IsStaminaLocked) return;
        CurrentStamina = 0f;
        IsSprinting = false;
        IsFatigued = true;
        regenTimer = regenDelay;
    }

    /// <summary>技能1：立即回满体力，并在指定时间内把体力锁在上限。</summary>
    public void ActivateStaminaLock(float seconds)
    {
        staminaLockTimer = Mathf.Max(staminaLockTimer, seconds);
        CurrentStamina = staminaMax;
        IsFatigued = false;
        regenTimer = 0f;
    }

    /// <summary>技能3：进入无声状态，期间任何动作都不会发出声音吸引追猎者。</summary>
    public void ActivateSilence(float seconds)
    {
        silenceTimer = Mathf.Max(silenceTimer, seconds);
    }

    /// <summary>瞬间放到指定位置（安全落点用）。</summary>
    public void TeleportTo(Vector3 pos)
    {
        if (controller != null)
        {
            controller.enabled = false;
            transform.position = pos;
            controller.enabled = true;
        }
        else
        {
            transform.position = pos;
        }
        verticalSpeed = 0f;
        camPivotValid = false;   // 传送后镜头直接跟过去，不要飞一条长线
    }

    public void Knockback(Vector3 dir, float distance)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        dir.Normalize();
        if (controller != null && controller.enabled) controller.Move(dir * distance);
        else transform.position += dir * distance;
    }

    public void TriggerShake(float duration, float amplitude)
    {
        shakeTime = Mathf.Max(shakeTime, duration);
        shakeAmp = Mathf.Max(shakeAmp, amplitude);
    }

    /// <summary>Manager 长按激活陷阱期间每帧给目标：true = 俯身操作。</summary>
    public void SetTrapInteracting(bool on)
    {
        trapInteractTarget = on ? 1f : 0f;
    }

    /// <summary>陷阱激活瞬间：按地 / 扳机关那一下。</summary>
    public void TrapArmSnap()
    {
        trapSnapTimer = trapSnapDuration;
    }

    public void ResetToStart()
    {
        controller.enabled = false;
        transform.position = startPosition;
        transform.rotation = startRotation;
        controller.enabled = true;
        verticalSpeed = 0f;
        CurrentStamina = staminaMax;
        IsSprinting = false;
        IsFatigued = false;
        regenTimer = 0f;
        staminaLockTimer = 0f;
        silenceTimer = 0f;
        crouchToggle = false;
        IsCrouching = false;
        CrouchK = 0f;
        trapInteractTarget = 0f;
        TrapInteractK = 0f;
        IsTrapInteracting = false;
        trapSnapTimer = 0f;
        trapSnap01 = 0f;

        lookYaw = startRotation.eulerAngles.y;
        lookPitch = defaultPitch;
        camPivotValid = false;
        cursorReleased = false;
    }

    public void SetStart(Vector3 pos, Quaternion rot)
    {
        startPosition = pos;
        startRotation = rot;
        ResetToStart();
    }

    void LateUpdate()
    {
        if (viewCamera == null) return;

        // 背后跟随：枢轴放在胸口高度，镜头绕它转，不再从头顶俯视。
        float pivotHeight = Mathf.Lerp(1.45f, crouchPivotHeight, CrouchK);
        Vector3 targetPivot = transform.position + Vector3.up * pivotHeight;
        if (!camPivotValid)
        {
            camPivot = targetPivot;
            camPivotValid = true;
        }
        else
        {
            float k = 1f - Mathf.Exp(-12f * Time.deltaTime);
            camPivot = Vector3.Lerp(camPivot, targetPivot, k);
            if ((camPivot - targetPivot).sqrMagnitude > 64f) camPivot = targetPivot;
        }

        float elev = lookPitch * Mathf.Deg2Rad;
        Vector3 back = Quaternion.Euler(0f, lookYaw, 0f) * Vector3.back;
        Vector3 dir = back * Mathf.Cos(elev) + Vector3.up * Mathf.Sin(elev);
        float want = orbitDistance;

        // 贴墙时把镜头拉近，别穿进墙里
        float dist = want;
        RaycastHit[] hits = Physics.SphereCastAll(camPivot, 0.26f, dir, want, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;
            Transform ct = col.transform;
            if (ct == transform || ct.IsChildOf(transform)) continue;
            if (hits[i].distance < dist) dist = hits[i].distance;
        }
        if (dist < want) dist = Mathf.Max(0.75f, dist - 0.06f);

        Vector3 desired = camPivot + dir * dist;

        Vector3 shake = Vector3.zero;
        if (shakeTime > 0f)
        {
            shakeTime -= Time.deltaTime;
            float amp = shakeAmp * Mathf.Clamp01(shakeTime * 3f);
            shake = new Vector3(
                (Random.value - 0.5f) * 2f * amp,
                (Random.value - 0.5f) * 2f * amp,
                (Random.value - 0.5f) * 2f * amp * 0.6f);
            if (shakeTime <= 0f) shakeAmp = 0f;
        }

        viewCamera.position = desired + shake;
        viewCamera.LookAt(camPivot);
    }
}