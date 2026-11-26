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

    private CharacterController controller;
    private float verticalSpeed;
    private float regenTimer;
    private float shakeTime;
    private float shakeAmp;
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

        if (IsFatigued && CurrentStamina >= fatigueExit) IsFatigued = false;

        if (wantSprint && !IsFatigued && CurrentStamina > 0f)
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
        CurrentStamina = Mathf.Clamp(CurrentStamina + amount, 0f, staminaMax);
    }

    public void EmptyStamina()
    {
        CurrentStamina = 0f;
        IsSprinting = false;
        IsFatigued = true;
        regenTimer = regenDelay;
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