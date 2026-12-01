using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 逃生者外观：程序化拼装的低多边形人形（约 1.75 m），带步行 / 冲刺 / 疲劳 / 待机动画。
/// 只接管视觉，不改 CharacterController 与任何玩法数值；Player 上原来的胶囊会被隐藏。
/// 挂在 Player 上由 MazePlayerController 在 Awake 里 Attach。
/// </summary>
[DisallowMultipleComponent]
public partial class SurvivorRig : MonoBehaviour
{
    public bool IsBuilt { get { return built; } }

    // ---------------- 配色 ----------------
    static readonly Color C_JACKET      = new Color(0.92f, 0.43f, 0.12f);   // 琥珀橙外套
    static readonly Color C_JACKET_DARK = new Color(0.62f, 0.25f, 0.07f);   // 袖子 / 领口
    static readonly Color C_PANTS       = new Color(0.15f, 0.17f, 0.23f);   // 深蓝黑裤
    static readonly Color C_BOOT        = new Color(0.09f, 0.10f, 0.13f);
    static readonly Color C_SKIN        = new Color(0.85f, 0.64f, 0.50f);
    static readonly Color C_HAIR        = new Color(0.20f, 0.16f, 0.14f);
    static readonly Color C_PACK        = new Color(0.10f, 0.28f, 0.32f);   // 深青背包
    static readonly Color C_PACK_DARK   = new Color(0.05f, 0.16f, 0.19f);
    static readonly Color C_STRAP       = new Color(0.28f, 0.19f, 0.11f);
    static readonly Color C_ACCENT      = new Color(0.40f, 0.95f, 1.00f);   // 头灯
    static readonly Color C_REFLECT     = new Color(0.55f, 0.60f, 0.61f);   // 背包反光条（银灰，不发光）
    static readonly Color C_EYE         = new Color(0.05f, 0.04f, 0.04f);

    // ---------------- 骨架 ----------------
    Transform rigRoot;
    Transform bodyRoot;
    Transform torsoPivot;
    Transform headPivot;
    Transform armL, armR, foreL, foreR;
    Transform legL, legR, shinL, shinR;
    Transform footL, footR;
    Transform shadowT;
    Transform glowT;
    Renderer glowRnd;
    Material glowMat;

    readonly List<Renderer> tintRnd = new List<Renderer>();
    readonly List<Color> tintBase = new List<Color>();
    readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    MaterialPropertyBlock block;

    MazePlayerController player;
    Vector3 lastPos;
    float walkPhase;
    float speedSmooth;
    float idleTime;
    float baseY;
    bool built;
    bool tintOn;
    float lastK = -1f;
    Color lastTint;

    // =====================================================================
    // 构建
    // =====================================================================
    /// <summary>给角色挂上（或复用）人形外观。owner 为空时返回 null。</summary>
    public static SurvivorRig Attach(GameObject owner)
    {
        if (owner == null) return null;
        SurvivorRig rig = owner.GetComponent<SurvivorRig>();
        if (rig == null) rig = owner.AddComponent<SurvivorRig>();
        rig.Build();
        return rig;
    }

    void Awake()
    {
        if (!built) Build();
    }

    void Build()
    {
        if (built) return;
        built = true;

        player = GetComponent<MazePlayerController>();
        block = new MaterialPropertyBlock();

        // 藏掉原来的胶囊，只保留 CharacterController
        MeshRenderer capsule = GetComponent<MeshRenderer>();
        if (capsule != null) capsule.enabled = false;

        baseY = -0.05f;   // 让鞋底贴住地面（CharacterController 底边略高于地面）
        rigRoot = Node("SurvivorRig", transform, new Vector3(0f, baseY, 0f));
        bodyRoot = Node("Body", rigRoot, Vector3.zero);
        lastPos = transform.position;

        BuildLegs();
        BuildTorso();
        BuildArms();
        BuildHead();
        BuildPack();
        BuildShadow();
        BuildGlow();
    }

    // 精细构建段见 SurvivorRigFine.cs（partial 类）

    void BuildShadow()
    {
        // 脚下的软阴影：64x64 径向渐变，让模型落在地面上而不是飘着
        const int n = 64;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.name = "SurvivorShadow";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                tex.SetPixel(x, y, new Color(0f, 0f, 0f, a * a * 0.55f));
            }
        }
        tex.Apply();

        GameObject go = new GameObject("Shadow");
        shadowT = go.transform;
        shadowT.SetParent(transform, false);
        shadowT.localPosition = new Vector3(0f, 0.02f, 0f);
        shadowT.localRotation = Quaternion.Euler(90f, 0f, 0f);
        shadowT.localScale = new Vector3(1.05f, 1.05f, 1f);

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = PrimitiveMesh(PrimitiveType.Quad);

        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        Material m = new Material(Shader.Find("Sprites/Default"));
        m.name = "SurvivorShadowMat";
        m.SetTexture("_MainTex", tex);
        m.color = Color.white;
        mr.sharedMaterial = m;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mats["shadow"] = m;
    }

    void BuildGlow()
    {
        // 柔光环：贴镜头的小圆环 Quad，中心透、边缘亮，染色时人身上罩一层光而不是换色
        const int n = 64;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.name = "SurvivorHalo";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                // 中心亮、向外柔和衰减：贴在人背后就是一圈弥散光，而不是一个圆环
                float soft = Mathf.Pow(Mathf.Clamp01(1f - d), 1.6f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, soft));
            }
        }
        tex.Apply();

        GameObject go = new GameObject("Glow");
        glowT = go.transform;
        glowT.SetParent(transform, false);
        glowT.localPosition = new Vector3(0f, 0.9f, 0f);
        glowT.localScale = new Vector3(2.05f, 2.65f, 1f);

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = PrimitiveMesh(PrimitiveType.Quad);

        glowRnd = go.AddComponent<MeshRenderer>();
        Shader sh = Shader.Find("Maze/GlowAdditive");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        glowMat = new Material(sh);
        glowMat.name = "SurvivorHaloMat";
        if (glowMat.HasProperty("_MainTex")) glowMat.SetTexture("_MainTex", tex);
        glowMat.SetColor("_Color", new Color(1f, 1f, 1f, 0f));
        glowRnd.sharedMaterial = glowMat;
        glowRnd.shadowCastingMode = ShadowCastingMode.Off;
        glowRnd.receiveShadows = false;

        mats["glow"] = glowMat;
        go.SetActive(false);
    }

    // =====================================================================
    // 动画
    // =====================================================================
    void LateUpdate()
    {
        if (!built) return;

        // 先让光晕面向镜头、并退到人身后：只露出轮廓外的一圈柔光，不盖住身体
        // （Time.timeScale = 0 时 dt 为 0，下面的动画会直接 return，所以这段放在前面）
        if (glowT != null && glowT.gameObject.activeSelf && Camera.main != null)
        {
            Transform camT = Camera.main.transform;
            glowT.rotation = camT.rotation;
            glowT.position = transform.position + Vector3.up * 0.95f + camT.forward * 0.45f;
        }

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector3 delta = transform.position - lastPos;
        delta.y = 0f;
        lastPos = transform.position;
        float rawSpeed = delta.magnitude / dt;
        if (rawSpeed > 20f) rawSpeed = 0f;   // 传送瞬移不算跑步
        speedSmooth = Mathf.Lerp(speedSmooth, rawSpeed, 1f - Mathf.Exp(-10f * dt));

        float move = Mathf.Clamp01(speedSmooth / 6.2f);
        bool moving = speedSmooth > 0.35f;
        bool sprinting = player != null && player.IsSprinting;
        bool fatigued = player != null && player.IsFatigued;
        bool silent = player != null && player.IsSilent;
        float interactK = player != null ? Mathf.Clamp01(player.TrapInteractK) : 0f;
        float snapK = player != null ? Mathf.Clamp01(player.TrapSnap01) : 0f;
        float crouchK = player != null ? Mathf.Clamp01(player.CrouchK) : 0f;

        idleTime += dt;

        // 三种步态的清晰差分：
        //   冲刺 —— 步频更快、迈腿和摆臂都接近两倍，身体压低前倾；
        //   疲劳 —— 步频掉到六成、步幅收成小碎步，弓着背、手臂垂在身侧；
        //   正常 —— 原来的基准步态。
        float cadence = sprinting ? 1.24f : (fatigued ? 0.58f : 1f);
        if (moving) walkPhase += dt * (4.6f + speedSmooth * 1.55f) * cadence;

        float s = moving ? Mathf.Sin(walkPhase) : 0f;
        float ampLeg = sprinting ? Mathf.Lerp(20f, 56f, move)
                     : fatigued ? Mathf.Lerp(5f, 20f, move)
                     : Mathf.Lerp(8f, 38f, move);
        float ampArm = sprinting ? ampLeg * 1.04f
                     : fatigued ? ampLeg * 0.40f
                     : ampLeg * 0.72f;

        // 双腿
        legL.localRotation = Quaternion.Euler(-s * ampLeg - crouchK * 34f, 0f, -1.5f);
        legR.localRotation = Quaternion.Euler(s * ampLeg - crouchK * 30f, 0f, 1.5f);

        float kneeNear = sprinting ? 66f : (fatigued ? 30f : 55f);
        float bendL = Mathf.Max(0f, Mathf.Sin(walkPhase + 0.55f)) * Mathf.Lerp(4f, kneeNear, move);
        float bendR = Mathf.Max(0f, Mathf.Sin(walkPhase + 0.55f + Mathf.PI)) * Mathf.Lerp(4f, kneeNear, move);
        shinL.localRotation = Quaternion.Euler(bendL + crouchK * 58f, 0f, 0f);
        shinR.localRotation = Quaternion.Euler(bendR + crouchK * 54f, 0f, 0f);

        // 鞋底抵消腿摆 + 膝弯的俯仰，走路时不会鞋跟朝天
        footL.localRotation = Quaternion.Euler(s * ampLeg - bendL - crouchK * 24f, 0f, 0f);
        footR.localRotation = Quaternion.Euler(-s * ampLeg - bendR - crouchK * 20f, 0f, 0f);

        // 双臂：与腿反相，手肘朝前弯。冲刺时肘夹紧、摆幅大；疲劳时手臂几乎不摆
        float shoulderL = sprinting ? -1f : (fatigued ? -7f : -4f);
        float shoulderR = sprinting ? 1f : (fatigued ? 7f : 4f);
        armL.localRotation = Quaternion.Euler(s * ampArm - crouchK * 12f, 0f, shoulderL);
        armR.localRotation = Quaternion.Euler(-s * ampArm - crouchK * 12f, 0f, shoulderR);
        float elbowNear = sprinting ? 72f : (fatigued ? 10f : 24f);
        float elbowBoost = sprinting ? 18f : 12f;
        if (fatigued) elbowBoost = 4f;
        float elbowL = Mathf.Lerp(8f, elbowNear, move) + Mathf.Max(0f, -s) * elbowBoost + crouchK * 18f;
        float elbowR = Mathf.Lerp(8f, elbowNear, move) + Mathf.Max(0f, s) * elbowBoost + crouchK * 18f;
        foreL.localRotation = Quaternion.Euler(-elbowL, 0f, 0f);
        foreR.localRotation = Quaternion.Euler(-elbowR, 0f, 0f);

        // 上下起伏 + 待机呼吸；冲刺弹得高一点，疲劳几乎拖在地上
        float bobMul = sprinting ? 0.075f : (fatigued ? 0.028f : 0.05f);
        float bob = Mathf.Abs(Mathf.Sin(walkPhase)) * Mathf.Lerp(0f, bobMul, move);
        float breathe = Mathf.Sin(idleTime * 1.9f) * 0.007f * (1f - move);
        // 冲刺/疲劳都把重心压低一点；操作陷阱时蹲得更深
        float crouch = (sprinting ? 0.03f : (fatigued ? 0.05f : 0f)) + interactK * 0.11f + snapK * 0.05f + crouchK * 0.20f;
        bodyRoot.localPosition = new Vector3(0f, bob + breathe - crouch, 0f);

        // 阴影贴着地面走（向下探一下，悬空和埋地都能兜住）
        if (shadowT != null)
        {
            Vector3 p = transform.position;
            RaycastHit hit;
            if (Physics.Raycast(p + Vector3.up * 0.35f, Vector3.down, out hit, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                shadowT.position = new Vector3(hit.point.x, hit.point.y + 0.012f, hit.point.z);
            else
                shadowT.position = new Vector3(p.x, 0.012f, p.z);
        }

        // 上身：走快了前倾；冲刺压得更低，疲劳整个弓起来，无声时步子更轻
        float lean = Mathf.Lerp(0f, 4.5f, move)
                   + (sprinting ? 12f : 0f)
                   + (fatigued ? 22f : 0f)
                   + (silent ? 1.2f : 0f)
                   + crouchK * 10f;
        float sway = s * (sprinting ? 3.4f : (fatigued ? 1.2f : 2.4f)) * move;
        float roll = s * (sprinting ? 2.4f : (fatigued ? 0.9f : 1.6f)) * move;
        Quaternion torsoTarget = Quaternion.Euler(lean + Mathf.Sin(idleTime * 1.9f) * 0.7f * (1f - move), sway, roll);
        torsoPivot.localRotation = Quaternion.Slerp(torsoPivot.localRotation, torsoTarget, 1f - Mathf.Exp(-14f * dt));

        // 头：正常时保持看向前方；疲劳时头跟着背一起低下去，操作陷阱时盯着手边
        float headCounter = fatigued ? 0.28f : (interactK > 0.01f ? 0.20f : 0.55f);
        Quaternion headTarget = Quaternion.Euler(-lean * headCounter + Mathf.Sin(idleTime * 2.3f) * 1.2f * (1f - move), -sway * 0.4f, 0f);
        headPivot.localRotation = Quaternion.Slerp(headPivot.localRotation, headTarget, 1f - Mathf.Exp(-12f * dt));

        // 蹲下操作陷阱：半蹲、上身压向地面、右手伸到机关上，左手扶膝；
        // 激活瞬间（snapK 脉冲）再补一拍按下去。权重用 interactK，松手自然直起来。
        if (interactK > 0.001f)
        {
            float work = Mathf.Sin(idleTime * 7.5f) * 3.2f * interactK;
            ApplyLocal(legL, Quaternion.Euler(-28f - snapK * 4f, 0f, -3f), interactK);
            ApplyLocal(legR, Quaternion.Euler(-22f - snapK * 4f, 0f, 3f), interactK);
            ApplyLocal(shinL, Quaternion.Euler(56f + snapK * 6f, 0f, 0f), interactK);
            ApplyLocal(shinR, Quaternion.Euler(48f + snapK * 6f, 0f, 0f), interactK);
            ApplyLocal(footL, Quaternion.Euler(-28f, 0f, 0f), interactK);
            ApplyLocal(footR, Quaternion.Euler(-26f, 0f, 0f), interactK);
            ApplyLocal(armR, Quaternion.Euler(-58f - snapK * 16f, 0f, 6f), interactK);
            ApplyLocal(foreR, Quaternion.Euler(-30f - snapK * 10f + work, 0f, 0f), interactK);
            ApplyLocal(armL, Quaternion.Euler(-34f, 0f, -14f), interactK);
            ApplyLocal(foreL, Quaternion.Euler(-78f, 0f, 0f), interactK);
            ApplyLocal(torsoPivot, Quaternion.Euler(lean + 34f + snapK * 6f, 0f, 0f), interactK);
        }
    }

    static void ApplyLocal(Transform t, Quaternion target, float w)
    {
        if (t == null) return;
        t.localRotation = Quaternion.Slerp(t.localRotation, target, Mathf.Clamp01(w));
    }

    // =====================================================================
    // 染色（技能 / 受伤反馈）
    // =====================================================================
    public void SetTint(Color target, float k)
    {
        if (!built) return;
        k = Mathf.Clamp01(k);
        if (tintOn && Mathf.Abs(k - lastK) < 0.002f && (target - lastTint).maxColorComponent < 0.002f) return;

        lastK = k;
        lastTint = target;
        bool on = k > 0.0005f;

        for (int i = 0; i < tintRnd.Count; i++)
        {
            Renderer r = tintRnd[i];
            if (r == null) continue;
            if (!on)
            {
                r.SetPropertyBlock(null);
                continue;
            }
            r.GetPropertyBlock(block);
            // 原配色只做轻微偏移，反馈主要交给发光，不再整身换色
            block.SetColor("_Color", Color.Lerp(tintBase[i], target, k * 0.07f));
            block.SetColor("_EmissionColor", target * (k * 0.26f));
            r.SetPropertyBlock(block);
        }

        if (glowT != null)
        {
            bool glowOn = on && glowMat != null;
            glowT.gameObject.SetActive(glowOn);
            if (glowOn)
                glowMat.SetColor("_Color", new Color(target.r, target.g, target.b, Mathf.Clamp01(k)));
        }

        tintOn = on;
    }

    public void ClearTint()
    {
        if (!built) return;
        for (int i = 0; i < tintRnd.Count; i++)
        {
            Renderer r = tintRnd[i];
            if (r != null) r.SetPropertyBlock(null);
        }
        if (glowT != null) glowT.gameObject.SetActive(false);
        tintOn = false;
        lastK = -1f;
    }

    void OnDestroy()
    {
        foreach (KeyValuePair<string, Material> kv in mats)
            if (kv.Value != null) Destroy(kv.Value);
        mats.Clear();
        DestroyFineMeshes();
    }

    // =====================================================================
    // 小工具
    // =====================================================================
    Transform Node(string name, Transform parent, Vector3 localPos)
    {
        GameObject go = new GameObject(name);
        Transform t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;
        return t;
    }

    Transform Part(string name, Transform parent, PrimitiveType type, Vector3 localPos, Vector3 localScale,
                   Color color, Quaternion rot, bool emissive)
    {
        GameObject go = new GameObject(name);
        Transform t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        t.localRotation = rot;
        t.localScale = localScale;

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = PrimitiveMesh(type);

        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = MaterialFor(color, emissive);
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;

        tintRnd.Add(mr);
        tintBase.Add(color);
        return t;
    }

    Transform Capsule(string name, Transform parent, Vector3 pos, float radius, float height, Color c)
    {
        return Part(name, parent, PrimitiveType.Capsule, pos,
                    new Vector3(radius * 2f, height * 0.5f, radius * 2f), c, Quaternion.identity, false);
    }

    Transform Sphere(string name, Transform parent, Vector3 pos, Vector3 size, Color c)
    {
        return Part(name, parent, PrimitiveType.Sphere, pos, size, c, Quaternion.identity, false);
    }

    Transform Box(string name, Transform parent, Vector3 pos, Vector3 size, Color c, Quaternion rot, bool emissive)
    {
        return Part(name, parent, PrimitiveType.Cube, pos, size, c, rot, emissive);
    }

    Transform Box(string name, Transform parent, Vector3 pos, Vector3 size, Color c)
    {
        return Part(name, parent, PrimitiveType.Cube, pos, size, c, Quaternion.identity, false);
    }

    Transform Cylinder(string name, Transform parent, Vector3 pos, float radius, float height, Color c)
    {
        return Part(name, parent, PrimitiveType.Cylinder, pos,
                    new Vector3(radius * 2f, height * 0.5f, radius * 2f), c, Quaternion.identity, false);
    }

    Transform Cylinder(string name, Transform parent, Vector3 pos, float radius, float height, Color c, Quaternion rot)
    {
        return Part(name, parent, PrimitiveType.Cylinder, pos,
                    new Vector3(radius * 2f, height * 0.5f, radius * 2f), c, rot, false);
    }

    Transform Cylinder(string name, Transform parent, Vector3 pos, float radius, float height, Color c, Quaternion rot, bool emissive)
    {
        return Part(name, parent, PrimitiveType.Cylinder, pos,
                    new Vector3(radius * 2f, height * 0.5f, radius * 2f), c, rot, emissive);
    }

    Material MaterialFor(Color c, bool emissive)
    {
        string key = c.r.ToString("F3") + "_" + c.g.ToString("F3") + "_" + c.b.ToString("F3") + (emissive ? "_e" : "");
        Material m;
        if (mats.TryGetValue(key, out m) && m != null) return m;

        m = new Material(Shader.Find("Standard"));
        m.name = "Survivor_" + key;
        m.color = c;
        m.SetFloat("_Glossiness", 0.18f);
        m.SetFloat("_Metallic", 0f);
        // 自发光通道常开，染色反馈时用 MaterialPropertyBlock 直接调 _EmissionColor
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emissive ? c * 1.25f : Color.black);
        mats[key] = m;
        return m;
    }

    static readonly Dictionary<PrimitiveType, Mesh> meshCache = new Dictionary<PrimitiveType, Mesh>();

    static Mesh PrimitiveMesh(PrimitiveType type)
    {
        Mesh m;
        if (meshCache.TryGetValue(type, out m) && m != null) return m;

        // 用内置图元取 mesh，立刻隐藏再销毁，避免场景里闪一帧带碰撞体的临时物体
        GameObject tmp = GameObject.CreatePrimitive(type);
        MeshFilter mf = tmp.GetComponent<MeshFilter>();
        m = mf != null ? mf.sharedMesh : null;
        tmp.SetActive(false);
        Destroy(tmp);
        meshCache[type] = m;
        return m;
    }
}
