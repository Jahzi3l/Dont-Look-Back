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
    public bool controllable = true;

    [Header("第一人称")]
    [Tooltip("站立时眼睛离地高度")]
    public float eyeHeight = 1.62f;
    [Tooltip("蹲下时眼睛离地高度")]
    public float crouchEyeHeight = 1.05f;
    [Tooltip("抬头极限（度）")]
    public float lookUpLimit = 78f;
    [Tooltip("低头极限（度）")]
    public float lookDownLimit = 82f;
    [Tooltip("第一人称视野角")]
    public float fieldOfView = 72f;
    [Tooltip("走路时镜头起伏幅度（米）")]
    public float walkBobAmount = 0.028f;

    [Header("蹲下")]
    [Tooltip("蹲行速度")]
    public float crouchSpeed = 2.6f;
    [Tooltip("蹲下时体力恢复倍率")]
    public float crouchRegenMul = 1.35f;

    [Header("鼠标视角")]
    [Tooltip("鼠标横向灵敏度，约等于 0.01 度/像素 × 该值（默认 2.6 ≈ 0.26 度/像素）")]
    public float mouseSensitivity = 2.6f;
    [Tooltip("鼠标纵向灵敏度")]
    public float pitchSensitivity = 1.8f;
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
    private float bobPhase;
    private float bobBlend;
    private bool cursorLocked;
    private bool cursorReleased;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        startPosition = transform.position;
        startRotation = transform.rotation;
        CurrentStamina = staminaMax;
        lookYaw = transform.eulerAngles.y;
        lookPitch = 0f;

        if (viewCamera != null)
        {
            Camera cam = viewCamera.GetComponent<Camera>();
            if (cam != null) cam.fieldOfView = fieldOfView;
        }

        mouseSensitivity = GameSettings.Sensitivity;
        pitchSensitivity = mouseSensitivity * (1.8f / 2.6f);
        invertY = GameSettings.InvertY;

        // 第一人称下不再绘制地面视野锥（第三人称的提示会糊住半个屏幕）

        // 人形外观：替换原来的胶囊，纯视觉，不参与碰撞与操控
        SurvivorRig.Attach(gameObject);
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
        lookPitch = Mathf.Clamp(lookPitch - my, -lookUpLimit, lookDownLimit);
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

        if (cursorReleased && Input.GetMouseButtonDown(0)) cursorReleased = false;

        SetCursorLocked(!cursorReleased);
    }

    /// <summary>暂停由 MazeGameManager 调用：冻结操控、放出鼠标。</summary>
    public void SetPaused(bool paused)
    {
        controllable = !paused;
        cursorReleased = paused;
        SetCursorLocked(!paused);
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
        lookPitch = 0f;
        bobPhase = 0f;
        bobBlend = 0f;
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

        // 第一人称：镜头钉在眼睛高度，视角直接由鼠标驱动。
        float eye = Mathf.Lerp(eyeHeight, crouchEyeHeight, CrouchK);
        eye -= Mathf.Lerp(0f, 0.16f, TrapInteractK);   // 俯身操作机关时再低一点

        float speed = new Vector2(controller.velocity.x, controller.velocity.z).magnitude;
        bool moving = speed > 0.35f && controller.isGrounded;
        bobBlend = Mathf.MoveTowards(bobBlend, moving ? 1f : 0f, Time.deltaTime * 6f);
        bobPhase += Time.deltaTime * (7.2f + speed * 0.55f);
        float bob = Mathf.Sin(bobPhase * 2f) * walkBobAmount * bobBlend
                    * Mathf.Clamp01(speed / Mathf.Max(0.01f, moveSpeed));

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

        viewCamera.position = transform.position + Vector3.up * (eye + bob) + shake;
        viewCamera.rotation = Quaternion.Euler(lookPitch, lookYaw, 0f);
    }
}
