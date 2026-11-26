using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class MazePlayerController : MonoBehaviour
{
    public float moveSpeed = 6f;
    public float sprintSpeed = 9f;
    public float fatigueSpeed = 4.2f;
    public float turnSpeed = 720f;
    public float gravity = -22f;
    public Transform viewCamera;
    public Vector3 cameraOffset = new Vector3(0f, 14f, -10f);
    public bool controllable = true;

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
    public bool IsPhasing { get; private set; }
    public float PhaseLeft { get { return Mathf.Max(0f, phaseTimer); } }

    private CharacterController controller;
    private float verticalSpeed;
    private float regenTimer;
    private float shakeTime;
    private float shakeAmp;
    private float staminaLockTimer;
    private float phaseTimer;
    private float phaseMoveSpeed = 8f;
    private Vector3 startPosition;
    private Quaternion startRotation;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        startPosition = transform.position;
        startRotation = transform.rotation;
        CurrentStamina = staminaMax;
    }

    void Update()
    {
        if (!controllable) return;

        float h = 0f;
        float v = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) h -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) h += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v -= 1f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v += 1f;

        Vector3 move = new Vector3(h, 0f, v);
        if (move.sqrMagnitude > 1f) move.Normalize();

        bool moving = move.sqrMagnitude > 0.001f;
        bool wantSprint = moving && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));

        // ---------- 穿墙模式：不走 CharacterController，直接平移，y 轴锁死 ----------
        if (IsPhasing)
        {
            phaseTimer -= Time.deltaTime;
            if (phaseTimer < 0f) phaseTimer = 0f;

            if (moving)
            {
                Quaternion target = Quaternion.LookRotation(move, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
                Vector3 step = move * phaseMoveSpeed * Time.deltaTime;
                transform.position += step;
            }

            IsSprinting = false;
            return;
        }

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
                CurrentStamina = Mathf.Min(staminaMax, CurrentStamina + staminaRegen * Time.deltaTime);
        }

        float speed = IsSprinting ? sprintSpeed : (IsFatigued ? fatigueSpeed : moveSpeed);

        if (moving)
        {
            Quaternion target = Quaternion.LookRotation(move, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
        }

        if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += gravity * Time.deltaTime;

        Vector3 velocity = move * speed + Vector3.up * verticalSpeed;
        controller.Move(velocity * Time.deltaTime);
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

    /// <summary>技能3：进入穿墙模式，速度固定，y 不变，直到 GameManager 判定穿完或超时。</summary>
    public void BeginPhase(float maxSeconds, float speed)
    {
        if (IsPhasing) return;
        IsPhasing = true;
        phaseTimer = Mathf.Max(0.2f, maxSeconds);
        phaseMoveSpeed = Mathf.Max(1f, speed);
        verticalSpeed = 0f;
        IsSprinting = false;
    }

    public void EndPhase()
    {
        IsPhasing = false;
        phaseTimer = 0f;
        verticalSpeed = 0f;
        if (controller != null)
        {
            controller.enabled = false;
            controller.enabled = true;
        }
    }

    /// <summary>瞬间放到指定位置（穿墙超时的安全落点用）。</summary>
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
        IsPhasing = false;
        phaseTimer = 0f;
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
        Vector3 desired = transform.position + cameraOffset;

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

        float k = 1f - Mathf.Exp(-8f * Time.deltaTime);
        viewCamera.position = Vector3.Lerp(viewCamera.position, desired, k) + shake;
        viewCamera.LookAt(transform.position + Vector3.up * 1.2f);
    }
}
