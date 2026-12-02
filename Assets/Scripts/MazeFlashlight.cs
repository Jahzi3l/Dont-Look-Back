using UnityEngine;

/// <summary>
/// 手电：V 开关，电量随时间消耗；按 1 强光爆闪（不再需要道具，消耗电量）。
/// 满电 100、开局 100、每秒 0.25；开灯 16m / 强度 2.6 / 锥角 58°，关灯 4m 微光；
/// 低于 20% 闪烁，低于 5% 自动熄灭；拾取电池 +35%。
/// 爆闪：25 电、3 秒冷却、10 米内定身 3 秒。
/// </summary>
public class MazeFlashlight : MonoBehaviour
{
    public float maxCharge = 100f;
    public float startCharge = 100f;
    public float drainPerSecond = 0.25f;
    public float rangeOn = 16f;
    public float rangeOff = 4f;
    public float lowThreshold = 20f;
    public float cutOffThreshold = 5f;
    public float spotAngle = 58f;
    public float intensityOn = 2.6f;
    public float intensityOff = 0.18f;

    [Header("强光爆闪")]
    public float flashCost = 25f;
    public float flashCooldown = 3f;
    public float flashRadius = 10f;
    public float flashStunSeconds = 3f;

    public float Charge { get; private set; }
    public bool IsOn { get; private set; }
    public float FlashCooldown01 { get { return flashCooldown > 0f ? Mathf.Clamp01(flashCd / flashCooldown) : 0f; } }
    public bool FlashReady { get { return flashCd <= 0f && Charge >= flashCost; } }
    public float Charge01 { get { return maxCharge > 0f ? Mathf.Clamp01(Charge / maxCharge) : 0f; } }

    Light spot;
    GameObject lightGo;
    MazePlayerController playerCtl;
    Camera cachedCam;
    float flickerSeed;
    float flashCd;
    bool exhausted;

    void Awake()
    {
        Charge = Mathf.Clamp(startCharge, 0f, maxCharge);
        flickerSeed = Random.value * 10f;
        BuildLight();
    }

    void BuildLight()
    {
        Transform old = transform.Find("Flashlight");
        if (old != null) DestroyImmediate(old.gameObject);

        GameObject go = new GameObject("Flashlight");
        lightGo = go;
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0.18f, 1.32f, 0.28f);
        go.transform.localRotation = Quaternion.identity;

        spot = go.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = new Color(1f, 0.94f, 0.82f);
        spot.range = rangeOff;
        spot.spotAngle = spotAngle;
        spot.intensity = intensityOff;
        spot.shadows = LightShadows.Soft;
        spot.renderMode = LightRenderMode.Auto;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.V)) Toggle();
        if (flashCd > 0f) flashCd = Mathf.Max(0f, flashCd - Time.deltaTime);

        if (IsOn && Charge > 0f)
        {
            Charge = Mathf.Max(0f, Charge - drainPerSecond * Time.deltaTime);
            if (Charge <= cutOffThreshold)
            {
                Charge = 0f;
                SetOn(false);
                exhausted = true;
            }
        }

        if (exhausted && Charge > cutOffThreshold) exhausted = false;
        ApplyVisual();
    }

    public void Toggle()
    {
        if (!IsOn && (Charge <= cutOffThreshold || exhausted))
        {
            MazeAudio.Ui(MazeAudio.Sfx.Deny, 0.45f);
            return;
        }
        SetOn(!IsOn);
        MazeAudio.Ui(MazeAudio.Sfx.ItemUse, 0.45f);
    }

    public void SetOn(bool on)
    {
        IsOn = on;
        ApplyVisual();
    }

    /// <summary>强光爆闪：扣电、进冷却；冷却中或电量不够返回 false。</summary>
    public bool TrySpendFlash()
    {
        if (flashCd > 0f) return false;
        if (Charge < flashCost) return false;
        Charge = Mathf.Max(0f, Charge - flashCost);
        flashCd = flashCooldown;
        MazeAudio.Ui(MazeAudio.Sfx.Flash, 0.75f);
        if (Charge <= cutOffThreshold)
        {
            Charge = 0f;
            SetOn(false);
            exhausted = true;
        }
        return true;
    }

    /// <summary>拾取电池：+30%，上限 100。</summary>
    public void AddCharge(float amount)
    {
        Charge = Mathf.Clamp(Charge + amount, 0f, maxCharge);
        if (Charge > cutOffThreshold) exhausted = false;
    }

    /// <summary>新一局开始：回到开局电量，手电关闭。</summary>
    public void ResetCharge()
    {
        Charge = Mathf.Clamp(startCharge, 0f, maxCharge);
        IsOn = false;
        exhausted = false;
        flashCd = 0f;
        ApplyVisual();
    }

    void ApplyVisual()
    {
        if (spot == null) return;

        float targetRange = IsOn ? rangeOn : rangeOff;
        float targetIntensity = IsOn ? intensityOn : intensityOff;

        if (IsOn && Charge < lowThreshold)
        {
            float k = 1f - Mathf.Clamp01(Charge / lowThreshold);
            float f = Mathf.PerlinNoise(Time.time * (10f + 8f * k), flickerSeed);
            targetIntensity *= Mathf.Lerp(0.35f, 1f, f) * (1f - 0.25f * k);
            targetRange *= Mathf.Lerp(0.65f, 1f, f);
        }

        spot.range = Mathf.Lerp(spot.range, targetRange, 12f * Time.deltaTime);
        spot.intensity = Mathf.Lerp(spot.intensity, targetIntensity, 14f * Time.deltaTime);
    }

    // 手电挂在视点上：抬头低头、转身，光斑都跟着眼睛走。
    void LateUpdate()
    {
        if (lightGo == null) return;

        Transform view = ResolveView();
        if (view == null) view = transform;

        if (lightGo.transform.parent != view)
        {
            lightGo.transform.SetParent(view, false);
            lightGo.transform.localPosition = new Vector3(0.14f, -0.10f, 0.22f);
            lightGo.transform.localRotation = Quaternion.identity;
        }
    }

    Transform ResolveView()
    {
        if (playerCtl == null) playerCtl = GetComponent<MazePlayerController>();
        if (playerCtl != null && playerCtl.viewCamera != null) return playerCtl.viewCamera;
        if (cachedCam == null) cachedCam = Camera.main;
        return cachedCam != null ? cachedCam.transform : null;
    }

    void OnGUI()
    {
        float s = Mathf.Clamp(Screen.height / 720f, 0.8f, 2.2f);
        float w = 190f * s;
        float h = 10f * s;
        Rect bar = new Rect(42f * s, Screen.height - 150f * s, w, h);

        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(new Rect(bar.x - 2f, bar.y - 2f, bar.width + 4f, bar.height + 4f), Texture2D.whiteTexture);

        float ratio = Charge01;
        GUI.color = ratio < 0.2f ? new Color(1f, 0.36f, 0.28f) : new Color(0.55f, 0.9f, 1f);
        GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * ratio, bar.height), Texture2D.whiteTexture);

        GUI.color = Color.white;
        GUI.Label(new Rect(bar.x, bar.y - 22f * s, 240f * s, 20f * s),
            "手电 " + Mathf.RoundToInt(ratio * 100f) + "%" + (IsOn ? " · 开" : " · 关") + "   [V]");

        string flashText = flashCd > 0f
            ? "爆闪 [1] 冷却 " + flashCd.ToString("0.0") + "s"
            : (Charge >= flashCost ? "爆闪 [1] 就绪" : "爆闪 [1] 电量不足");
        GUI.Label(new Rect(bar.x, bar.y + 14f * s, 260f * s, 20f * s), flashText);
    }
}
