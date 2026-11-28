using UnityEngine;

/// <summary>
/// 地面陷阱：未激活 → 长按 F 激活 → 追猎者踩中一次后失效 → 冷却结束回到未激活。
/// 外观是扁平琥珀色六齿夹，和出口（绿色光柱）、传送门（紫盘蓝柱）刻意拉开距离。
/// </summary>
[DisallowMultipleComponent]
public class MazeTrap : MonoBehaviour
{
    public enum TrapState
    {
        Inactive,
        Armed,
        Spent
    }

    public TrapState State { get; private set; }
    public float RecoverLeft { get; private set; }
    public float RecoverTotal { get; private set; }
    public float Recover01
    {
        get { return RecoverTotal <= 0f ? 0f : Mathf.Clamp01(1f - RecoverLeft / RecoverTotal); }
    }
    public Vector3 Pos { get { return transform.position; } }

    Material hubMat;
    Material toothMat;
    Material coreMat;
    Material ringMat;
    Transform pulseRoot;
    Transform jawRoot;
    Transform ringRoot;
    Transform coreT;
    float phase;
    float armPop;
    float jawSnap;
    float recoverFlash;

    public static MazeTrap Create(Transform parent, Vector3 pos, int index)
    {
        GameObject go = new GameObject("Trap_" + index);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, 0.02f, pos.z);
        go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        MazeTrap trap = go.AddComponent<MazeTrap>();
        trap.Build();
        trap.State = TrapState.Inactive;
        trap.ApplyStateColors();
        return trap;
    }

    void Build()
    {
        Shader std = Shader.Find("Standard");
        if (std == null) std = Shader.Find("Unlit/Color");

        hubMat = new Material(std);
        toothMat = new Material(std);
        coreMat = new Material(std);
        ringMat = new Material(std);

        pulseRoot = new GameObject("Pulse").transform;
        pulseRoot.SetParent(transform, false);

        // 底盘：扁平圆盘，几乎贴地，避免和出口/传送门的竖向体块撞形。
        MakeDisc("Pad", pulseRoot, new Vector3(0f, 0.008f, 0f), new Vector3(1.92f, 0.016f, 1.92f), hubMat);
        // 中央轮毂
        MakeDisc("Hub", pulseRoot, new Vector3(0f, 0.045f, 0f), new Vector3(0.78f, 0.05f, 0.78f), hubMat);

        // 六枚齿：绕中心张开，激活时整体轻微咬合。
        jawRoot = new GameObject("Jaws").transform;
        jawRoot.SetParent(pulseRoot, false);
        for (int i = 0; i < 6; i++)
        {
            Transform pivot = new GameObject("Jaw_" + i).transform;
            pivot.SetParent(jawRoot, false);
            pivot.localRotation = Quaternion.Euler(0f, i * 60f, 0f);

            GameObject tooth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tooth.name = "Tooth";
            tooth.transform.SetParent(pivot, false);
            tooth.transform.localPosition = new Vector3(0f, 0.085f, 0.58f);
            // 绕自身长轴转 45°，让方条在断面看是菱形尖齿。
            tooth.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            tooth.transform.localScale = new Vector3(0.15f, 0.15f, 0.52f);
            tooth.GetComponent<Renderer>().sharedMaterial = toothMat;
            NoCollider(tooth);
        }

        // 中央核心小球：远处也能一眼看到陷阱是否亮着。
        GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        core.name = "Core";
        core.transform.SetParent(pulseRoot, false);
        core.transform.localPosition = new Vector3(0f, 0.17f, 0f);
        core.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
        core.GetComponent<Renderer>().sharedMaterial = coreMat;
        NoCollider(core);
        coreT = core.transform;

        // 地面感应环（LineRenderer，无光柱）。
        GameObject ringGo = new GameObject("Ring");
        ringGo.transform.SetParent(transform, false);
        ringGo.transform.localPosition = new Vector3(0f, 0.032f, 0f);
        LineRenderer ring = ringGo.AddComponent<LineRenderer>();
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.positionCount = 48;
        ring.startWidth = 0.075f;
        ring.endWidth = 0.075f;
        ring.numCapVertices = 4;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;
        ring.sharedMaterial = ringMat;
        for (int i = 0; i < 48; i++)
        {
            float a = (i / 48f) * Mathf.PI * 2f;
            ring.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.94f, 0f, Mathf.Sin(a) * 0.94f));
        }
        ringRoot = ringGo.transform;
    }

    static void MakeDisc(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = name;
        disc.transform.SetParent(parent, false);
        disc.transform.localPosition = localPos;
        disc.transform.localScale = localScale;
        disc.GetComponent<Renderer>().sharedMaterial = mat;
        NoCollider(disc);
    }

    static void NoCollider(GameObject go)
    {
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.Destroy(c);
    }

    public void Arm()
    {
        if (State != TrapState.Inactive) return;
        State = TrapState.Armed;
        armPop = 0.28f;
        phase = 0f;
        ApplyStateColors();
    }

    public void Trigger(float recoverSeconds)
    {
        if (State != TrapState.Armed) return;
        RecoverTotal = Mathf.Max(1f, recoverSeconds);
        RecoverLeft = RecoverTotal;
        jawSnap = 0.45f;
        State = TrapState.Spent;
        ApplyStateColors();
    }

    public void Tick(float dt)
    {
        phase += dt;

        if (State == TrapState.Spent)
        {
            RecoverLeft -= dt;
            if (RecoverLeft <= 0f)
            {
                RecoverLeft = 0f;
                State = TrapState.Inactive;
                recoverFlash = 0.6f;
                ApplyStateColors();
            }
        }

        if (recoverFlash > 0f)
        {
            recoverFlash -= dt;
            if (recoverFlash <= 0f) ApplyStateColors();
        }
        if (armPop > 0f) armPop -= dt;
        if (jawSnap > 0f) jawSnap -= dt;

        Animate(dt);
    }

    void Animate(float dt)
    {
        float sine = Mathf.Sin(phase * 3.4f);

        if (State == TrapState.Armed)
        {
            float pop = Mathf.Clamp01(armPop / 0.28f);
            float s = 1f + 0.02f * sine + 0.10f * pop;
            pulseRoot.localScale = new Vector3(s, 1f + 0.04f * pop, s);

            float ringS = 1f + 0.035f * sine;
            ringRoot.localScale = new Vector3(ringS, 1f, ringS);
            ringRoot.Rotate(0f, 70f * dt, 0f, Space.Self);
            coreT.localScale = new Vector3(0.2f, 0.2f, 0.2f) * (1f + 0.2f * sine);
        }
        else if (State == TrapState.Spent)
        {
            pulseRoot.localScale = Vector3.one;
            // 恢复进度环：从很小的一圈慢慢长满，长满即复位。
            float ringS = Mathf.Lerp(0.22f, 0.94f, Recover01);
            ringRoot.localScale = new Vector3(ringS, 1f, ringS);
            ringRoot.Rotate(0f, -42f * dt, 0f, Space.Self);
            coreT.localScale = Vector3.one * 0.2f;

            float near = Mathf.Clamp01((Recover01 - 0.72f) / 0.28f);
            float blink = 0.5f + 0.5f * Mathf.Sin(phase * 11f);
            Color c = Color.Lerp(new Color(0.42f, 0.18f, 0.14f), new Color(0.38f, 0.82f, 0.74f), near * blink);
            ringMat.color = c;
            ringMat.EnableKeyword("_EMISSION");
            ringMat.SetColor("_EmissionColor", c * (0.45f + 2.4f * near * blink));
        }
        else
        {
            pulseRoot.localScale = Vector3.one;
            ringRoot.localScale = Vector3.one;
            ringRoot.Rotate(0f, 12f * dt, 0f, Space.Self);
            coreT.localScale = Vector3.one * 0.2f * (1f + 0.06f * Mathf.Sin(phase * 1.7f));

            if (recoverFlash > 0f)
            {
                float k = Mathf.Clamp01(recoverFlash / 0.6f);
                Color c = Color.Lerp(new Color(0.45f, 0.85f, 0.78f), new Color(0.34f, 0.58f, 0.62f), 1f - k);
                ringMat.color = c;
                ringMat.SetColor("_EmissionColor", c * (0.8f + 2.2f * k));
            }
        }

        if (jawSnap > 0f)
        {
            float k = Mathf.Clamp01(jawSnap / 0.45f);
            float bite = 1f - Mathf.Sin(k * Mathf.PI) * 0.34f;
            jawRoot.localScale = new Vector3(bite, 1f, bite);
        }
        else
        {
            jawRoot.localScale = Vector3.one;
        }
    }

    void ApplyStateColors()
    {
        if (State == TrapState.Inactive)
        {
            // 暖锈褐：熄了火的老捕兽夹，与出口的绿光柱、传送门的蓝紫盘面拉开距离。
            SetMat(hubMat, new Color(0.26f, 0.18f, 0.11f), new Color(0.40f, 0.20f, 0.06f) * 0.30f);
            SetMat(toothMat, new Color(0.58f, 0.43f, 0.27f), new Color(0.32f, 0.17f, 0.05f) * 0.22f);
            SetMat(coreMat, new Color(0.82f, 0.55f, 0.22f), new Color(0.90f, 0.48f, 0.10f) * 0.55f);
            SetRing(new Color(0.70f, 0.45f, 0.18f), new Color(0.78f, 0.40f, 0.08f) * 0.45f);
        }
        else if (State == TrapState.Armed)
        {
            // 橙红：危险的、已经张开的夹子。
            SetMat(hubMat, new Color(0.36f, 0.12f, 0.02f), new Color(1f, 0.34f, 0.03f) * 1.10f);
            SetMat(toothMat, new Color(0.92f, 0.52f, 0.16f), new Color(1f, 0.40f, 0.05f) * 0.85f);
            SetMat(coreMat, new Color(1f, 0.56f, 0.16f), new Color(1f, 0.44f, 0.05f) * 2.6f);
            SetRing(new Color(1f, 0.57f, 0.13f), new Color(1f, 0.45f, 0.06f) * 2.0f);
        }
        else
        {
            // 暗灰：咬死了，只剩恢复环在走。
            SetMat(hubMat, new Color(0.09f, 0.08f, 0.075f), Color.black);
            SetMat(toothMat, new Color(0.26f, 0.24f, 0.22f), Color.black);
            SetMat(coreMat, new Color(0.24f, 0.16f, 0.13f), new Color(0.35f, 0.12f, 0.06f) * 0.25f);
            SetRing(new Color(0.42f, 0.18f, 0.14f), new Color(0.45f, 0.14f, 0.08f) * 0.35f);
        }
    }

    static void SetMat(Material m, Color albedo, Color emission)
    {
        if (m == null) return;
        m.color = albedo;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emission);
    }

    void SetRing(Color albedo, Color emission)
    {
        if (ringMat == null) return;
        ringMat.color = albedo;
        ringMat.EnableKeyword("_EMISSION");
        ringMat.SetColor("_EmissionColor", emission);
    }

    void OnDestroy()
    {
        if (hubMat != null) Destroy(hubMat);
        if (toothMat != null) Destroy(toothMat);
        if (coreMat != null) Destroy(coreMat);
        if (ringMat != null) Destroy(ringMat);
    }
}
