using UnityEngine;

/// <summary>
/// 地面陷阱：未激活 → 长按 F 激活 → 追猎者踩中一次后失效 → 冷却结束回到未激活。
/// 外观走「黑铁 + 猩红」的危险语言：双层尖刺、外圈锯刃、血眼核心、地面警戒环。
/// 与出口（淡绿光晕）刻意拉开。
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

    Transform trapGlow;
    Material glowMat;
    static Texture2D radialTex;
    Transform[] outerSpikes = new Transform[8];
    Transform[] innerSpikes = new Transform[8];
    Material hubMat;
    Material toothMat;
    Material coreMat;
    Material ringMat;
    Transform pulseRoot;
    Transform jawRoot;
    Transform ringRoot;
    Transform coreT;
    Transform bladeRoot;
    Transform spikeRoot;
    Transform alertRoot;
    Light pulseLight;
    static Mesh coneMesh;
    float phase;
    float armPop;
    float jawSnap;
    float recoverFlash;

    Color coreBase;
    Color ringEmitBase;

    public static MazeTrap Create(Transform parent, Vector3 pos, int index, float floorY = 0f)
    {
        GameObject go = new GameObject("Trap_" + index);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, floorY + 0.02f, pos.z);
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

        // 底盘：黑铁圆盘 + 外沿一圈暗红警示边。
        MakeDisc("Pad", pulseRoot, new Vector3(0f, 0.012f, 0f), new Vector3(1.86f, 0.015f, 1.86f), hubMat);
        MakeRing("PadRim", pulseRoot, 0.94f, 0.055f, 0.034f, ringMat, 48);
        MakeDisc("Hub", pulseRoot, new Vector3(0f, 0.055f, 0f), new Vector3(0.58f, 0.04f, 0.58f), hubMat);

        // 外圈锯刃：12 枚细锥水平朝外，像圆锯的齿。
        bladeRoot = new GameObject("Blades").transform;
        bladeRoot.SetParent(pulseRoot, false);
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f;
            Transform pivot = new GameObject("Blade_" + i).transform;
            pivot.SetParent(bladeRoot, false);
            pivot.localRotation = Quaternion.Euler(0f, a, 0f);

            MakeSpike(pivot, "Blade", new Vector3(0f, 0.10f, 1.02f), 0.062f, 0.20f, 80f, toothMat);
        }

        // 双层主尖刺：外层 6 枚外倾，内层 6 枚内倾，咬合时两圈交错。
        spikeRoot = new GameObject("Spikes").transform;
        spikeRoot.SetParent(pulseRoot, false);
        jawRoot = new GameObject("Jaws").transform;
        jawRoot.SetParent(spikeRoot, false);
        for (int i = 0; i < 8; i++)
        {
            float a = i * 45f;
            Transform pivot = new GameObject("Jaw_" + i).transform;
            pivot.SetParent(jawRoot, false);
            pivot.localRotation = Quaternion.Euler(0f, a, 0f);

            outerSpikes[i] = MakeSpike(pivot, "OuterSpike", new Vector3(0f, 0f, 0.70f), 0.132f, 1.04f, 64f, toothMat);

            Transform inner = new GameObject("InnerJaw_" + i).transform;
            inner.SetParent(jawRoot, false);
            inner.localRotation = Quaternion.Euler(0f, a + 22.5f, 0f);
            innerSpikes[i] = MakeSpike(inner, "InnerSpike", new Vector3(0f, 0f, 0.40f), 0.104f, 0.78f, 72f, toothMat);
        }

        // 血眼：中心发光球 + 暗色护圈。
        GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        core.name = "Core";
        core.transform.SetParent(pulseRoot, false);
        core.transform.localPosition = new Vector3(0f, 0.24f, 0f);
        core.transform.localScale = new Vector3(0.32f, 0.32f, 0.32f);
        core.GetComponent<Renderer>().sharedMaterial = coreMat;
        NoCollider(core);
        coreT = core.transform;

        MakeRing("CoreRing", pulseRoot, 0.40f, 0.045f, 0.10f, ringMat, 32);

        // 地面警戒：内圈实线 + 外圈断续刻度。
        alertRoot = new GameObject("Alert").transform;
        alertRoot.SetParent(transform, false);
        MakeRing("AlertRing", alertRoot, 1.46f, 0.045f, 0.032f, ringMat, 56);
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f;
            GameObject dash = GameObject.CreatePrimitive(PrimitiveType.Cube);
            dash.name = "Dash_" + i;
            dash.transform.SetParent(alertRoot, false);
            dash.transform.localPosition = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 1.66f, 0.022f, Mathf.Sin(a * Mathf.Deg2Rad) * 1.66f);
            dash.transform.localRotation = Quaternion.Euler(0f, -a + 90f, 0f);
            dash.transform.localScale = new Vector3(0.22f, 0.012f, 0.055f);
            dash.GetComponent<Renderer>().sharedMaterial = ringMat;
            NoCollider(dash);
        }

        // 恢复进度环（Spent 时使用），独立于警戒环以免互相干扰。
        ringRoot = new GameObject("RecoverRing").transform;
        ringRoot.SetParent(transform, false);
        MakeRing("Ring", ringRoot, 1f, 0.075f, 0.036f, ringMat, 48);

        GameObject lightGo = new GameObject("TrapLight");
        lightGo.transform.SetParent(transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.4f, 0f);
        pulseLight = lightGo.AddComponent<Light>();
        pulseLight.type = LightType.Point;
        pulseLight.color = new Color(1f, 0.16f, 0.07f);
        pulseLight.range = 3.6f;
        pulseLight.intensity = 0.35f;
        pulseLight.shadows = LightShadows.None;

        MakeTrapGlow();
    }

    void MakeTrapGlow()
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "TrapGlow";
        quad.transform.SetParent(transform, false);
        quad.transform.localPosition = new Vector3(0f, 0.045f, 0f);
        quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        quad.transform.localScale = new Vector3(3.0f, 3.0f, 1f);

        Shader sh = Shader.Find("Maze/GlowAdditive");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        glowMat = new Material(sh);
        glowMat.mainTexture = GetRadialTexture();
        glowMat.color = new Color(1f, 0.10f, 0.05f, 0.5f);
        quad.GetComponent<Renderer>().sharedMaterial = glowMat;
        NoCollider(quad);
        trapGlow = quad.transform;
    }

    static Texture2D GetRadialTexture()
    {
        if (radialTex != null) return radialTex;
        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "TrapRadialGlow";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                px[y * size + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        radialTex = tex;
        return radialTex;
    }

    static Mesh GetConeMesh()
    {
        if (coneMesh != null) return coneMesh;
        GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Mesh m = tmp.GetComponent<MeshFilter>().mesh;
        Vector3[] v = m.vertices;
        for (int i = 0; i < v.Length; i++)
        {
            if (v[i].y > 0.5f)
            {
                v[i].x = 0f;
                v[i].z = 0f;
            }
        }
        m.vertices = v;
        m.RecalculateNormals();
        m.RecalculateBounds();
        m.name = "TrapCone";
        coneMesh = m;
        Object.Destroy(tmp);
        return coneMesh;
    }

    static Transform MakeSpike(Transform parent, string name, Vector3 localPos, float radius, float height, float outwardTilt, Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(outwardTilt, 0f, 0f);
        go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = GetConeMesh();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    static void MakeRing(string name, Transform parent, float radius, float width, float y, Material mat, int segs)
    {
        GameObject ringGo = new GameObject(name);
        ringGo.transform.SetParent(parent, false);
        ringGo.transform.localPosition = new Vector3(0f, y, 0f);
        LineRenderer ring = ringGo.AddComponent<LineRenderer>();
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.positionCount = segs;
        ring.startWidth = width;
        ring.endWidth = width;
        ring.numCapVertices = 3;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;
        ring.sharedMaterial = mat;
        for (int i = 0; i < segs; i++)
        {
            float a = (i / (float)segs) * Mathf.PI * 2f;
            ring.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }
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
        // 心跳：陡峭的尖峰，像有什么东西在底下搏动。
        float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(phase * 3.1f)), 6f);

        if (State == TrapState.Armed)
        {
            float pop = Mathf.Clamp01(armPop / 0.28f);
            float s = 1f + 0.02f * sine + 0.09f * pop;
            pulseRoot.localScale = new Vector3(s, 1f + 0.06f * pop, s);

            // 齿圈开合：张着，但一直在试探，像夹子随时会合上。
            float open = 1f + 0.085f * Mathf.Sin(phase * 3.1f);
            jawRoot.localScale = new Vector3(open, 1f, open);

            bladeRoot.Rotate(0f, 165f * dt, 0f, Space.Self);
            alertRoot.Rotate(0f, -52f * dt, 0f, Space.Self);
            ringRoot.localScale = Vector3.zero;

            coreT.localScale = Vector3.one * 0.32f * (1f + 0.46f * beat);
            if (pulseLight != null) pulseLight.intensity = 1.15f + 1.95f * beat;

            SetEmission(coreMat, coreBase * (1f + 2.4f * beat));
            SetEmission(ringMat, ringEmitBase * (0.75f + 1.9f * beat));

            if (trapGlow != null && glowMat != null)
            {
                trapGlow.localScale = new Vector3(3.0f, 3.0f, 1f) * (0.85f + 0.30f * beat);
                Color gc = glowMat.color;
                gc.a = 0.26f + 0.34f * beat;
                glowMat.color = gc;
            }
        }
        else if (State == TrapState.Spent)
        {
            pulseRoot.localScale = new Vector3(0.94f, 0.90f, 0.94f);
            jawRoot.localScale = Vector3.one;

            float ringS = Mathf.Lerp(0.20f, 1f, Recover01);
            ringRoot.localScale = new Vector3(ringS, 1f, ringS);
            ringRoot.Rotate(0f, -42f * dt, 0f, Space.Self);
            coreT.localScale = Vector3.one * 0.32f;

            float near = Mathf.Clamp01((Recover01 - 0.72f) / 0.28f);
            float blink = 0.5f + 0.5f * Mathf.Sin(phase * 9f);
            Color c = Color.Lerp(new Color(0.46f, 0.48f, 0.52f), new Color(0.42f, 0.85f, 0.80f), near * blink);
            SetMatColor(ringMat, c, c * (0.35f + 2.6f * near * blink));

            if (pulseLight != null)
            {
                pulseLight.intensity = 0.25f + 0.55f * near * blink;
                pulseLight.color = Color.Lerp(new Color(0.45f, 0.62f, 0.66f), new Color(0.55f, 0.90f, 0.92f), near * blink);
            }
            SetEmission(coreMat, coreBase * (0.45f + 0.55f * blink));
        }
        else
        {
            float breathe = 0.5f + 0.5f * Mathf.Sin(phase * 1.2f);
            pulseRoot.localScale = new Vector3(1f + 0.006f * sine, 1f, 1f + 0.006f * sine);
            jawRoot.localScale = Vector3.one;
            ringRoot.localScale = Vector3.one;
            ringRoot.Rotate(0f, 12f * dt, 0f, Space.Self);

            coreT.localScale = Vector3.one * 0.32f * (1f + 0.10f * beat + 0.03f * breathe);
            if (pulseLight != null) pulseLight.intensity = 0.22f + 0.20f * beat + 0.05f * breathe;

            SetEmission(coreMat, coreBase * (1.0f + 1.2f * beat));
            SetEmission(ringMat, ringEmitBase * (0.65f + 0.45f * beat));

            if (recoverFlash > 0f)
            {
                float k = Mathf.Clamp01(recoverFlash / 0.6f);
                Color c = Color.Lerp(new Color(0.45f, 0.85f, 0.78f), new Color(0.34f, 0.58f, 0.62f), 1f - k);
                SetMatColor(ringMat, c, c * (0.8f + 2.2f * k));
            }
        }

        if (jawSnap > 0f)
        {
            float k = Mathf.Clamp01(jawSnap / 0.45f);
            float bite = 1f - Mathf.Sin(k * Mathf.PI) * 0.55f;
            jawRoot.localScale = new Vector3(bite, 1f, bite);
        }
    }

    void SetSpikeTilt(float outerDeg, float innerDeg, float lengthScale)
    {
        for (int i = 0; i < outerSpikes.Length; i++)
        {
            if (outerSpikes[i] == null) continue;
            Vector3 e = outerSpikes[i].localEulerAngles;
            e.x = outerDeg;
            outerSpikes[i].localEulerAngles = e;
            Vector3 sc = outerSpikes[i].localScale;
            sc.y = 0.52f * lengthScale;
            outerSpikes[i].localScale = sc;
        }
        for (int i = 0; i < innerSpikes.Length; i++)
        {
            if (innerSpikes[i] == null) continue;
            Vector3 e = innerSpikes[i].localEulerAngles;
            e.x = innerDeg;
            innerSpikes[i].localEulerAngles = e;
            Vector3 sc = innerSpikes[i].localScale;
            sc.y = 0.39f * lengthScale;
            innerSpikes[i].localScale = sc;
        }
    }

    void ApplyStateColors()
    {
        if (State == TrapState.Inactive)
        {
            // 未上膛：尖刺全部收拢贴盘，只有中心一星暗红，警戒环关闭。
            SetSpikeTilt(78f, 86f, 0.55f);
            alertRoot.gameObject.SetActive(false);
            if (trapGlow != null) trapGlow.gameObject.SetActive(false);
            ringRoot.localScale = Vector3.one;

            SetMat(hubMat, new Color(0.075f, 0.068f, 0.06f), new Color(0.20f, 0.03f, 0.015f) * 0.25f);
            SetMat(toothMat, new Color(0.26f, 0.235f, 0.21f), new Color(0.30f, 0.06f, 0.02f) * 0.16f);
            SetMat(coreMat, new Color(0.42f, 0.08f, 0.05f), new Color(0.70f, 0.09f, 0.03f) * 0.70f);
            SetRing(new Color(0.44f, 0.13f, 0.09f), new Color(0.78f, 0.14f, 0.04f) * 0.95f);
            coreBase = new Color(0.70f, 0.09f, 0.03f) * 0.70f;
            ringEmitBase = new Color(0.78f, 0.14f, 0.04f) * 0.95f;
        }
        else if (State == TrapState.Armed)
        {
            // 上膛：尖刺全部立起张开，血红自发光，外圈警戒环点亮。
            SetSpikeTilt(-20f, -14f, 1.0f);
            alertRoot.gameObject.SetActive(true);
            if (trapGlow != null) trapGlow.gameObject.SetActive(true);
            ringRoot.localScale = Vector3.zero;

            SetMat(hubMat, new Color(0.055f, 0.028f, 0.02f), new Color(0.55f, 0.06f, 0.02f) * 0.28f);
            SetMat(toothMat, new Color(1.0f, 0.10f, 0.04f), new Color(1.0f, 0.07f, 0.02f) * 1.55f);
            SetMat(coreMat, new Color(1.0f, 0.12f, 0.05f), new Color(1.0f, 0.09f, 0.02f) * 4.2f);
            SetRing(new Color(1.0f, 0.11f, 0.04f), new Color(1.0f, 0.09f, 0.02f) * 2.8f);
            coreBase = new Color(1.0f, 0.09f, 0.02f) * 4.2f;
            ringEmitBase = new Color(1.0f, 0.09f, 0.02f) * 2.8f;
        }
        else
        {
            // 失效：齿被咬塌、歪倒，整盘焦黑，警戒环灭，只剩灰白恢复环。
            SetSpikeTilt(92f, 108f, 0.70f);
            alertRoot.gameObject.SetActive(false);
            if (trapGlow != null) trapGlow.gameObject.SetActive(false);
            ringRoot.localScale = Vector3.zero;

            SetMat(hubMat, new Color(0.045f, 0.040f, 0.035f), Color.black);
            SetMat(toothMat, new Color(0.15f, 0.13f, 0.12f), Color.black);
            SetMat(coreMat, new Color(0.50f, 0.58f, 0.60f), new Color(0.50f, 0.78f, 0.82f) * 1.5f);
            SetRing(new Color(0.55f, 0.66f, 0.70f), new Color(0.52f, 0.80f, 0.86f) * 1.6f);
            coreBase = new Color(0.50f, 0.78f, 0.82f) * 1.5f;
            ringEmitBase = new Color(0.52f, 0.80f, 0.86f) * 1.6f;
        }
    }

    static void SetMat(Material m, Color albedo, Color emission)
    {
        if (m == null) return;
        m.color = albedo;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emission);
    }

    static void SetMatColor(Material m, Color albedo, Color emission)
    {
        SetMat(m, albedo, emission);
    }

    static void SetEmission(Material m, Color emission)
    {
        if (m == null) return;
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
