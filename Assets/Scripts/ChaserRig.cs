using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 追猎者外观：程序化拼装的僵尸马头人（耳尖约 2.5 m）。
/// 长马脸、竖耳、背鬃，穿发黄的白色破衣；左手抡巨型剁骨刀，右前臂断掉、缠布露骨。
/// 只接管视觉，不碰寻路、命中与网格；追猎者根节点仍在 y=0.9，模型脚底落在局部 -0.9。
/// 由 MazeChaser 在 BuildVisual 里 Attach。
/// </summary>
[DisallowMultipleComponent]
public class ChaserRig : MonoBehaviour
{
    public bool IsBuilt { get { return built; } }

    // ---------------- 配色：腐肉、白布、脏鬃、旧铁 ----------------
    static readonly Color C_SKIN       = new Color(0.55f, 0.58f, 0.46f);   // 灰绿腐肉
    static readonly Color C_SKIN_LT    = new Color(0.66f, 0.68f, 0.55f);   // 口鼻 / 手背
    static readonly Color C_SKIN_DK    = new Color(0.37f, 0.40f, 0.31f);   // 凹陷 / 腐斑
    static readonly Color C_CLOTH      = new Color(0.77f, 0.75f, 0.67f);   // 发黄的白布
    static readonly Color C_CLOTH_LT   = new Color(0.86f, 0.84f, 0.75f);
    static readonly Color C_CLOTH_DK   = new Color(0.52f, 0.50f, 0.41f);   // 布边 / 缠布
    static readonly Color C_DIRT       = new Color(0.34f, 0.30f, 0.23f);   // 泥污 / 麻绳
    static readonly Color C_HAIR       = new Color(0.12f, 0.10f, 0.08f);   // 鬃毛
    static readonly Color C_HAIR_LT    = new Color(0.22f, 0.19f, 0.14f);
    static readonly Color C_BONE       = new Color(0.85f, 0.82f, 0.70f);
    static readonly Color C_BONE_DARK  = new Color(0.58f, 0.54f, 0.42f);
    static readonly Color C_IRON       = new Color(0.22f, 0.24f, 0.28f);
    static readonly Color C_IRON_DARK  = new Color(0.10f, 0.11f, 0.13f);
    static readonly Color C_LEATHER    = new Color(0.28f, 0.20f, 0.13f);
    static readonly Color C_LEATHER_DK = new Color(0.14f, 0.10f, 0.07f);
    static readonly Color C_BLOOD      = new Color(0.38f, 0.04f, 0.04f);
    static readonly Color C_BRASS      = new Color(0.58f, 0.44f, 0.20f);
    static readonly Color C_STEEL      = new Color(0.33f, 0.36f, 0.40f);
    static readonly Color C_EYE        = new Color(1.00f, 0.06f, 0.04f);
    static readonly Color C_HOT        = new Color(0.86f, 0.16f, 0.03f);

    // ---------------- 骨架 ----------------
    Transform rigRoot;
    Transform bodyRoot;
    Transform torsoPivot;
    Transform headPivot;
    Transform armL, armR, foreL, foreR;   // armL = 持刀臂；armR = 断手侧
    Transform legL, legR, shinL, shinR, footL, footR;
    Transform weaponPivot;
    Transform shadowT;
    Transform auraT;
    Transform eyeGlowL, eyeGlowR;

    Quaternion weaponBaseRot;

    // ---------------- 染色 / 材质 ----------------
    readonly List<Renderer> tintRnd = new List<Renderer>();
    readonly List<Color> tintBase = new List<Color>();
    readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    Material auraMat;
    Material eyeGlowMat;
    MaterialPropertyBlock block;

    // 视野 / 攻击 / 硬直
    Material eyeMat;
    bool sightOn;
    float sightK;
    float attackTimer;
    public const float AttackDuration = 1.20f;
    const float attackDur = AttackDuration;
    // 刀落到最低点的那一拍；伤害等到这一拍再结算，才对得上动作
    public const float ImpactPhase = 0.66f;
    float recoverTimer;
    float recoverDur;
    float actionWeight;

    Light menaceLight;
    Color lightBaseColor = new Color(1f, 0.20f, 0.07f);
    float lightBaseIntensity = 1.9f;

    // ---------------- 动画 ----------------
    Vector3 lastPos;
    float walkPhase;
    float speedSmooth;
    float idleTime;
    bool built;
    bool tintOn;
    float lastK = -1f;
    Color lastTint;

    // =====================================================================
    // 构建
    // =====================================================================
    public static ChaserRig Attach(GameObject owner)
    {
        if (owner == null) return null;
        ChaserRig rig = owner.GetComponent<ChaserRig>();
        if (rig == null) rig = owner.AddComponent<ChaserRig>();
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

        block = new MaterialPropertyBlock();

        // 追猎者根在 y=0.9，模型自身以脚底为原点，所以整体下沉 0.9
        rigRoot = Node("ChaserRig", transform, new Vector3(0f, -0.9f, 0f));
        bodyRoot = Node("Body", rigRoot, Vector3.zero);
        lastPos = transform.position;

        BuildLegs();
        BuildTorso();
        BuildArms();
        BuildWeapon();
        BuildHead();
        BuildShadow();
        BuildAura();
        BuildLight();
    }

    void BuildLegs()
    {
        // 髋 1.02 → 膝 0.54 → 脚底 0；白色脏裤，左小腿裤腿撕开
        legL = Node("LegL", bodyRoot, new Vector3(-0.27f, 1.02f, 0f));
        legL.localRotation = Quaternion.Euler(0f, 0f, -3f);
        Capsule("TrouserL", legL, new Vector3(0f, -0.23f, 0f), 0.175f, 0.50f, C_CLOTH);
        Sphere("KneeL", legL, new Vector3(0f, -0.48f, 0.02f), new Vector3(0.34f, 0.32f, 0.34f), C_CLOTH_DK);
        Box("TrouserDirtL", legL, new Vector3(0.01f, -0.36f, 0.15f), new Vector3(0.16f, 0.18f, 0.02f), C_DIRT);
        Sphere("KneeBoneL", legL, new Vector3(0f, -0.47f, 0.10f), new Vector3(0.15f, 0.13f, 0.11f), C_SKIN_DK);

        shinL = Node("ShinL", legL, new Vector3(0f, -0.48f, 0.02f));
        Capsule("ShinL", shinL, new Vector3(0f, -0.20f, 0f), 0.125f, 0.40f, C_SKIN);   // 裤子撕到膝盖下
        Sphere("ShinBoneL", shinL, new Vector3(0.055f, -0.16f, 0.115f), new Vector3(0.09f, 0.17f, 0.05f), C_BONE_DARK);
        Cylinder("ShinCuffL", shinL, new Vector3(0f, -0.02f, 0f), 0.15f, 0.10f, C_CLOTH_DK);
        Cylinder("ShinWrapL", shinL, new Vector3(0f, -0.32f, 0f), 0.13f, 0.08f, C_CLOTH_DK);

        footL = Node("FootL", shinL, new Vector3(0f, -0.40f, 0f));
        BuildFoot("L", footL);

        legR = Node("LegR", bodyRoot, new Vector3(0.27f, 1.02f, 0f));
        legR.localRotation = Quaternion.Euler(0f, 0f, 3f);
        Capsule("TrouserR", legR, new Vector3(0f, -0.23f, 0f), 0.175f, 0.50f, C_CLOTH);
        Sphere("KneeR", legR, new Vector3(0f, -0.48f, 0.02f), new Vector3(0.34f, 0.32f, 0.34f), C_CLOTH_DK);
        Box("TrouserDirtR", legR, new Vector3(-0.06f, -0.28f, 0.14f), new Vector3(0.14f, 0.20f, 0.02f), C_DIRT);

        shinR = Node("ShinR", legR, new Vector3(0f, -0.48f, 0.02f));
        Capsule("ShinR", shinR, new Vector3(0f, -0.20f, 0f), 0.125f, 0.40f, C_CLOTH_DK);
        Cylinder("ShinCuffR", shinR, new Vector3(0f, -0.36f, 0f), 0.14f, 0.10f, C_CLOTH);
        Box("ShinBloodR", shinR, new Vector3(0.05f, -0.12f, 0.13f), new Vector3(0.08f, 0.14f, 0.02f), C_BLOOD);

        footR = Node("FootR", shinR, new Vector3(0f, -0.40f, 0f));
        BuildFoot("R", footR);
    }

    void BuildFoot(string side, Transform parent)
    {
        // 赤脚：脚背 + 三根脚趾，脚底落在地面附近
        Box("Foot" + side, parent, new Vector3(0f, -0.06f, 0.03f), new Vector3(0.22f, 0.12f, 0.32f), C_SKIN);
        Box("Heel" + side, parent, new Vector3(0f, -0.055f, -0.10f), new Vector3(0.17f, 0.13f, 0.10f), C_SKIN_DK);
        for (int i = 0; i < 3; i++)
            Box("Toe" + side + i, parent, new Vector3(-0.07f + i * 0.07f, -0.075f, 0.205f),
                new Vector3(0.055f, 0.075f, 0.08f), C_SKIN_LT);
        Sphere("Ankle" + side, parent, new Vector3(0f, 0.02f, -0.02f), new Vector3(0.16f, 0.14f, 0.16f), C_SKIN_DK);
    }

    void BuildTorso()
    {
        torsoPivot = Node("TorsoPivot", bodyRoot, new Vector3(0f, 1.02f, 0f));
        torsoPivot.localRotation = Quaternion.Euler(9f, 0f, 0f);

        // 里层腐肉
        Sphere("Pelvis", torsoPivot, new Vector3(0f, 0.03f, 0f), new Vector3(0.60f, 0.44f, 0.50f), C_SKIN_DK);
        Sphere("Belly", torsoPivot, new Vector3(0f, 0.26f, 0.06f), new Vector3(0.62f, 0.48f, 0.54f), C_SKIN);

        // 白色破衣：胸、腹、下摆
        Sphere("TunicChest", torsoPivot, new Vector3(0f, 0.55f, 0.02f), new Vector3(0.80f, 0.58f, 0.64f), C_CLOTH);
        Sphere("TunicBelly", torsoPivot, new Vector3(0f, 0.24f, 0.05f), new Vector3(0.70f, 0.50f, 0.58f), C_CLOTH);
        Cylinder("TunicSkirt", torsoPivot, new Vector3(0f, -0.13f, 0.02f), 0.36f, 0.44f, C_CLOTH);

        // 下摆的破布条，一圈长短不齐
        for (int i = 0; i < 7; i++)
        {
            float a = i * Mathf.PI * 2f / 7f;
            float r = 0.355f;
            Transform strip = Box("HemStrip" + i, torsoPivot,
                new Vector3(Mathf.Cos(a) * r, -0.34f - (i % 2) * 0.035f, 0.02f + Mathf.Sin(a) * r),
                new Vector3(0.075f, 0.16f, 0.02f), i % 3 == 0 ? C_CLOTH_DK : C_CLOTH);
            strip.localRotation = Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f);
        }

        // 泥污下摆与血渍
        Box("HemDirtA", torsoPivot, new Vector3(-0.12f, -0.30f, 0.345f), new Vector3(0.22f, 0.10f, 0.015f), C_DIRT, Quaternion.Euler(0f, 0f, -6f), false);
        Box("HemDirtB", torsoPivot, new Vector3(0.14f, -0.28f, 0.34f), new Vector3(0.16f, 0.09f, 0.015f), C_DIRT, Quaternion.Euler(0f, 0f, 5f), false);

        // 领口
        Box("CollarL", torsoPivot, new Vector3(-0.10f, 0.77f, 0.29f), new Vector3(0.15f, 0.16f, 0.05f), C_CLOTH_LT, Quaternion.Euler(0f, 0f, 32f), false);
        Box("CollarR", torsoPivot, new Vector3(0.10f, 0.77f, 0.29f), new Vector3(0.15f, 0.16f, 0.05f), C_CLOTH_LT, Quaternion.Euler(0f, 0f, -32f), false);
        Box("CollarGap", torsoPivot, new Vector3(0f, 0.74f, 0.305f), new Vector3(0.10f, 0.16f, 0.02f), C_SKIN_DK);

        // 三颗旧纽扣
        for (int i = 0; i < 3; i++)
            Sphere("Button" + i, torsoPivot, new Vector3(0.02f, 0.63f - i * 0.14f, 0.345f),
                new Vector3(0.045f, 0.045f, 0.02f), C_IRON_DARK);

        // 胸口血渍：大小不一的三块，加一道往下淌的血痕
        Box("ChestBloodA", torsoPivot, new Vector3(0.15f, 0.57f, 0.338f), new Vector3(0.17f, 0.22f, 0.012f), C_BLOOD, Quaternion.Euler(0f, 0f, -16f), false);
        Box("ChestBloodB", torsoPivot, new Vector3(0.02f, 0.46f, 0.340f), new Vector3(0.09f, 0.17f, 0.012f), C_BLOOD, Quaternion.Euler(0f, 0f, 9f), false);
        Box("ChestBloodC", torsoPivot, new Vector3(0.10f, 0.33f, 0.340f), new Vector3(0.025f, 0.14f, 0.012f), C_BLOOD, Quaternion.Euler(0f, 0f, 3f), false);

        // 左胸衣服撕开，露出三根长短不一的肋骨
        Box("ChestRip", torsoPivot, new Vector3(-0.21f, 0.46f, 0.315f), new Vector3(0.20f, 0.20f, 0.02f), C_IRON_DARK, Quaternion.Euler(0f, 0f, 6f), false);
        Box("Rib0", torsoPivot, new Vector3(-0.225f, 0.398f, 0.334f), new Vector3(0.115f, 0.022f, 0.018f), C_BONE_DARK, Quaternion.Euler(0f, 0f, 9f), false);
        Box("Rib1", torsoPivot, new Vector3(-0.230f, 0.462f, 0.336f), new Vector3(0.135f, 0.022f, 0.018f), C_BONE_DARK, Quaternion.Euler(0f, 0f, 13f), false);
        Box("Rib2", torsoPivot, new Vector3(-0.220f, 0.520f, 0.334f), new Vector3(0.100f, 0.022f, 0.018f), C_BONE_DARK, Quaternion.Euler(0f, 0f, 7f), false);

        // 麻绳腰带 + 绳结 + 两截垂下的绳头
        Cylinder("RopeBelt", torsoPivot, new Vector3(0f, 0.05f, 0f), 0.375f, 0.075f, C_DIRT);
        Sphere("RopeKnot", torsoPivot, new Vector3(0.04f, 0.05f, 0.355f), new Vector3(0.15f, 0.10f, 0.10f), C_DIRT);
        Box("RopeTailA", torsoPivot, new Vector3(0.08f, -0.08f, 0.355f), new Vector3(0.05f, 0.22f, 0.03f), C_DIRT, Quaternion.Euler(0f, 0f, -8f), false);
        Box("RopeTailB", torsoPivot, new Vector3(-0.01f, -0.06f, 0.36f), new Vector3(0.04f, 0.18f, 0.03f), C_DIRT, Quaternion.Euler(0f, 0f, 6f), false);

        // 沿脖颈垂到后背的鬃毛
        Sphere("BackMane0", torsoPivot, new Vector3(0f, 0.96f, -0.22f), new Vector3(0.24f, 0.22f, 0.16f), C_HAIR);
        Sphere("BackMane1", torsoPivot, new Vector3(0f, 0.82f, -0.29f), new Vector3(0.22f, 0.26f, 0.14f), C_HAIR);
        Sphere("BackMane2", torsoPivot, new Vector3(0f, 0.62f, -0.32f), new Vector3(0.17f, 0.26f, 0.12f), C_HAIR);
        Sphere("BackMane3", torsoPivot, new Vector3(0f, 0.42f, -0.32f), new Vector3(0.13f, 0.22f, 0.10f), C_HAIR);
        Box("ManeStrand", torsoPivot, new Vector3(0.03f, 0.30f, -0.33f), new Vector3(0.05f, 0.30f, 0.05f), C_HAIR_LT, Quaternion.Euler(0f, 0f, 4f), false);

        // 白布上的泥污和干涸血斑，破掉“干净白袍”的整洁感
        Box("GrimeChest", torsoPivot, new Vector3(-0.19f, 0.18f, 0.338f), new Vector3(0.14f, 0.08f, 0.010f), C_DIRT, Quaternion.Euler(0f, 0f, 13f), false);
        Box("GrimeBelly", torsoPivot, new Vector3(0.19f, 0.10f, 0.342f), new Vector3(0.10f, 0.07f, 0.010f), C_DIRT, Quaternion.Euler(0f, 0f, -9f), false);
        Box("GrimeSkirt", torsoPivot, new Vector3(-0.11f, -0.18f, 0.338f), new Vector3(0.12f, 0.06f, 0.010f), C_DIRT, Quaternion.Euler(0f, 0f, 4f), false);
        Box("BloodDryChest", torsoPivot, new Vector3(-0.06f, 0.65f, 0.344f), new Vector3(0.07f, 0.06f, 0.010f), C_BLOOD, Quaternion.Euler(0f, 0f, -5f), false);
    }

    void BuildArms()
    {
        // 左臂：持刀臂。白袖，袖口撕开，露小臂
        armL = Node("ArmL", torsoPivot, new Vector3(-0.46f, 0.78f, 0f));
        armL.localRotation = Quaternion.Euler(-6f, 0f, -13f);
        Sphere("ShoulderL", armL, new Vector3(0f, -0.015f, 0f), new Vector3(0.33f, 0.30f, 0.33f), C_CLOTH);
        Capsule("SleeveL", armL, new Vector3(0f, -0.21f, 0f), 0.17f, 0.36f, C_CLOTH);
        Cylinder("SleeveCuffL", armL, new Vector3(0f, -0.38f, 0f), 0.175f, 0.09f, C_CLOTH_DK);
        Box("SleeveRagL", armL, new Vector3(-0.10f, -0.42f, 0.05f), new Vector3(0.08f, 0.16f, 0.03f), C_CLOTH_DK, Quaternion.Euler(0f, 0f, -14f), false);
        Box("SleeveBloodL", armL, new Vector3(0.06f, -0.26f, 0.13f), new Vector3(0.10f, 0.16f, 0.02f), C_BLOOD, Quaternion.Euler(0f, 0f, 8f), false);
        Box("SleeveDirtL", armL, new Vector3(-0.06f, -0.10f, 0.135f), new Vector3(0.09f, 0.07f, 0.010f), C_DIRT, Quaternion.Euler(0f, 0f, 11f), false);

        foreL = Node("ForearmL", armL, new Vector3(0f, -0.39f, 0.02f));
        foreL.localRotation = Quaternion.Euler(-18f, 0f, 0f);
        Capsule("ForearmL", foreL, new Vector3(0f, -0.16f, 0f), 0.135f, 0.34f, C_SKIN);
        Cylinder("WristWrapL", foreL, new Vector3(0f, -0.30f, 0f), 0.145f, 0.08f, C_CLOTH_DK);
        Sphere("HandL", foreL, new Vector3(0f, -0.36f, 0.01f), new Vector3(0.23f, 0.25f, 0.23f), C_SKIN_LT);
        for (int i = 0; i < 3; i++)
            Sphere("KnuckleL" + i, foreL, new Vector3(-0.07f + i * 0.07f, -0.44f, 0.10f),
                new Vector3(0.055f, 0.075f, 0.06f), C_SKIN_DK);

        // 右臂：断手。上臂正常，前臂在腕部断掉，缠布、露骨、滴血
        armR = Node("ArmR", torsoPivot, new Vector3(0.46f, 0.78f, 0f));
        armR.localRotation = Quaternion.Euler(-10f, 0f, 17f);
        Sphere("ShoulderR", armR, new Vector3(0f, -0.015f, 0f), new Vector3(0.33f, 0.30f, 0.33f), C_CLOTH);
        Capsule("SleeveR", armR, new Vector3(0f, -0.21f, 0f), 0.17f, 0.36f, C_CLOTH);
        Cylinder("SleeveCuffR", armR, new Vector3(0f, -0.38f, 0f), 0.175f, 0.09f, C_CLOTH_DK);
        Box("SleeveRagR", armR, new Vector3(0.09f, -0.43f, 0.05f), new Vector3(0.08f, 0.18f, 0.03f), C_CLOTH_DK, Quaternion.Euler(0f, 0f, 16f), false);
        Box("SleeveBloodR", armR, new Vector3(0.05f, -0.30f, 0.13f), new Vector3(0.11f, 0.14f, 0.02f), C_BLOOD, Quaternion.Euler(0f, 0f, -6f), false);
        Box("SleeveDirtR", armR, new Vector3(-0.06f, -0.12f, 0.135f), new Vector3(0.08f, 0.07f, 0.010f), C_DIRT, Quaternion.Euler(0f, 0f, -10f), false);
        // 右肩衣服破开一道口子，露出底下的腐肉，避免两颗白球太整齐
        Box("ShoulderRipR", armR, new Vector3(0.05f, 0.015f, 0.145f), new Vector3(0.13f, 0.09f, 0.020f), C_SKIN_DK, Quaternion.Euler(0f, 0f, -14f), false);
        Box("ShoulderRibR", armR, new Vector3(0.06f, 0.015f, 0.158f), new Vector3(0.09f, 0.018f, 0.010f), C_BONE, Quaternion.Euler(0f, 0f, -14f), false);

        foreR = Node("ForearmR", armR, new Vector3(0f, -0.39f, 0.02f));
        foreR.localRotation = Quaternion.Euler(-10f, 0f, 0f);
        Capsule("StumpR", foreR, new Vector3(0f, -0.12f, 0f), 0.135f, 0.24f, C_SKIN);
        Cylinder("BandageR0", foreR, new Vector3(0f, -0.17f, 0f), 0.15f, 0.08f, C_CLOTH);
        Cylinder("BandageR1", foreR, new Vector3(0f, -0.225f, 0f), 0.15f, 0.08f, C_CLOTH_DK);
        Sphere("StumpCapR", foreR, new Vector3(0f, -0.27f, 0f), new Vector3(0.19f, 0.13f, 0.19f), C_SKIN_DK);
        Cylinder("StumpBoneR", foreR, new Vector3(0.02f, -0.30f, 0.03f), 0.035f, 0.13f, C_BONE, Quaternion.Euler(6f, 0f, -8f));
        Cylinder("StumpBoneR2", foreR, new Vector3(-0.055f, -0.295f, 0.01f), 0.022f, 0.10f, C_BONE, Quaternion.Euler(-14f, 0f, 18f));
        Box("StumpBloodR", foreR, new Vector3(0f, -0.27f, 0.10f), new Vector3(0.13f, 0.08f, 0.02f), C_BLOOD, Quaternion.identity, false);
        Box("StumpDripR", foreR, new Vector3(0.04f, -0.37f, 0.05f), new Vector3(0.022f, 0.10f, 0.018f), C_BLOOD, Quaternion.Euler(0f, 0f, 3f), false);
        Sphere("StumpDropR", foreR, new Vector3(0.045f, -0.425f, 0.05f), new Vector3(0.03f, 0.04f, 0.03f), C_BLOOD);
    }

    void BuildWeapon()
    {
        // 左手持刀：整把剁骨刀挂在左前臂的腕部
        weaponPivot = Node("Cleaver", foreL, new Vector3(0f, -0.36f, 0.02f));
        weaponBaseRot = Quaternion.Euler(18f, 0f, 44f);
        weaponPivot.localRotation = weaponBaseRot;

        // 握柄
        Cylinder("Handle", weaponPivot, new Vector3(0f, 0.13f, 0f), 0.045f, 0.58f, C_LEATHER_DK);
        Cylinder("GripWrap", weaponPivot, new Vector3(0f, 0.08f, 0f), 0.052f, 0.20f, C_LEATHER);
        Sphere("Pommel", weaponPivot, new Vector3(0f, -0.17f, 0f), new Vector3(0.12f, 0.12f, 0.12f), C_IRON);

        // 扣在柄上的三节指骨与拇指
        for (int i = 0; i < 3; i++)
            Box("FingerL" + i, weaponPivot, new Vector3(-0.02f + i * 0.02f, 0.02f, 0.075f),
                new Vector3(0.075f, 0.045f, 0.085f), C_SKIN_LT, Quaternion.Euler(0f, 0f, i * 6f), false);
        Box("ThumbL", weaponPivot, new Vector3(0.06f, 0.08f, 0.05f), new Vector3(0.05f, 0.10f, 0.05f), C_SKIN_DK, Quaternion.Euler(0f, 0f, -20f), false);

        // 护手
        Box("Guard", weaponPivot, new Vector3(0f, 0.44f, 0.02f), new Vector3(0.30f, 0.07f, 0.12f), C_IRON);
        Sphere("GuardTipA", weaponPivot, new Vector3(-0.15f, 0.44f, 0.02f), new Vector3(0.09f, 0.09f, 0.09f), C_BRASS);
        Sphere("GuardTipB", weaponPivot, new Vector3(0.15f, 0.44f, 0.02f), new Vector3(0.09f, 0.09f, 0.09f), C_BRASS);

        // 刀背 + 刀身 + 刃口
        Box("BladeSpine", weaponPivot, new Vector3(0f, 0.89f, -0.015f), new Vector3(0.085f, 0.82f, 0.09f), C_IRON_DARK);
        Box("Blade", weaponPivot, new Vector3(0f, 0.82f, 0.25f), new Vector3(0.055f, 0.62f, 0.55f), C_STEEL, Quaternion.identity, false);
        Box("BladeTip", weaponPivot, new Vector3(0f, 1.17f, 0.33f), new Vector3(0.056f, 0.12f, 0.26f), C_STEEL, Quaternion.Euler(-30f, 0f, 0f), false);
        Box("CuttingEdge", weaponPivot, new Vector3(0f, 0.82f, 0.50f), new Vector3(0.058f, 0.58f, 0.030f), C_HOT, Quaternion.identity, true, false);

        // 刀面血锈 + 铆钉
        Box("BladeRustA", weaponPivot, new Vector3(-0.031f, 0.70f, 0.44f), new Vector3(0.008f, 0.14f, 0.07f), C_BLOOD, Quaternion.identity, false);
        Box("BladeRustB", weaponPivot, new Vector3(0.031f, 0.90f, 0.47f), new Vector3(0.008f, 0.10f, 0.05f), C_BLOOD, Quaternion.identity, false);
        for (int i = 0; i < 3; i++)
            Sphere("Rivet" + i, weaponPivot, new Vector3(0.035f, 0.58f + i * 0.30f, 0.02f),
                new Vector3(0.055f, 0.055f, 0.055f), C_BRASS);

        // 刀柄尾端的铁环
        Box("ChainLink", weaponPivot, new Vector3(0f, -0.24f, 0.02f), new Vector3(0.10f, 0.12f, 0.03f), C_IRON);
    }

    void BuildHead()
    {
        headPivot = Node("HeadPivot", torsoPivot, new Vector3(0f, 1.015f, 0.10f));
        headPivot.localRotation = Quaternion.Euler(-4f, 0f, 0f);

        // 脖子：腐肉 + 领口
        Cylinder("Neck", torsoPivot, new Vector3(0f, 0.93f, 0.02f), 0.19f, 0.22f, C_SKIN);
        Cylinder("NeckWrap", torsoPivot, new Vector3(0f, 0.87f, 0.02f), 0.215f, 0.12f, C_CLOTH_DK);
        Cylinder("ShirtCollar", torsoPivot, new Vector3(0f, 0.81f, 0.02f), 0.245f, 0.10f, C_CLOTH_LT);

        // 马头：宽颅骨 + 前拉的长脸 + 长口鼻
        Sphere("Skull", headPivot, new Vector3(0f, 0.08f, 0.02f), new Vector3(0.44f, 0.40f, 0.44f), C_SKIN);
        Sphere("Forehead", headPivot, new Vector3(0f, 0.19f, 0.06f), new Vector3(0.36f, 0.20f, 0.34f), C_SKIN_DK);
        Sphere("Face", headPivot, new Vector3(0f, -0.03f, 0.24f), new Vector3(0.32f, 0.34f, 0.34f), C_SKIN);
        Sphere("Muzzle", headPivot, new Vector3(0f, -0.13f, 0.40f), new Vector3(0.27f, 0.26f, 0.30f), C_SKIN_LT);
        Sphere("Nose", headPivot, new Vector3(0f, -0.20f, 0.535f), new Vector3(0.26f, 0.18f, 0.14f), C_SKIN_DK);
        Sphere("NostrilL", headPivot, new Vector3(-0.07f, -0.21f, 0.592f), new Vector3(0.06f, 0.05f, 0.03f), C_IRON_DARK);
        Sphere("NostrilR", headPivot, new Vector3(0.07f, -0.21f, 0.592f), new Vector3(0.06f, 0.05f, 0.03f), C_IRON_DARK);

        // 鼻梁上的白骨，收窄成一条脊，别糊成一整块白补丁
        Box("NasalBone", headPivot, new Vector3(0f, 0.015f, 0.35f), new Vector3(0.09f, 0.05f, 0.18f), C_BONE_DARK);

        // 两侧颧骨与凹陷的眼窝
        Sphere("CheekL", headPivot, new Vector3(-0.215f, -0.02f, 0.19f), new Vector3(0.14f, 0.20f, 0.16f), C_SKIN_DK);
        Sphere("CheekR", headPivot, new Vector3(0.215f, -0.02f, 0.19f), new Vector3(0.14f, 0.20f, 0.16f), C_SKIN_DK);
        Sphere("EyeSocketL", headPivot, new Vector3(-0.195f, 0.10f, 0.15f), new Vector3(0.17f, 0.16f, 0.12f), C_HAIR);
        Sphere("EyeSocketR", headPivot, new Vector3(0.195f, 0.10f, 0.15f), new Vector3(0.17f, 0.16f, 0.12f), C_HAIR);
        Sphere("EyeL", headPivot, new Vector3(-0.205f, 0.10f, 0.195f), new Vector3(0.10f, 0.075f, 0.08f), C_EYE,
            Quaternion.identity, true, false);
        Sphere("EyeR", headPivot, new Vector3(0.205f, 0.10f, 0.195f), new Vector3(0.10f, 0.075f, 0.08f), C_EYE,
            Quaternion.identity, true, false);

        // 两颗眼球共用同一份材质，熄灯时一起压暗
        Transform eyeT = headPivot.Find("EyeL");
        if (eyeT != null)
        {
            MeshRenderer eyeMr = eyeT.GetComponent<MeshRenderer>();
            if (eyeMr != null) eyeMat = eyeMr.sharedMaterial;
        }

        // 压低的眉骨
        Box("BrowL", headPivot, new Vector3(-0.11f, 0.185f, 0.19f), new Vector3(0.19f, 0.06f, 0.12f),
            C_BONE_DARK, Quaternion.Euler(0f, 0f, -10f), false);
        Box("BrowR", headPivot, new Vector3(0.11f, 0.185f, 0.19f), new Vector3(0.19f, 0.06f, 0.12f),
            C_BONE_DARK, Quaternion.Euler(0f, 0f, 10f), false);

        // 竖耳：耳廓 + 深色内耳
        Sphere("EarL", headPivot, new Vector3(-0.16f, 0.28f, -0.04f), new Vector3(0.10f, 0.28f, 0.08f),
            C_SKIN_DK, Quaternion.Euler(-8f, 0f, 18f), false);
        Sphere("EarInnerL", headPivot, new Vector3(-0.165f, 0.29f, -0.005f), new Vector3(0.05f, 0.19f, 0.03f),
            C_HAIR, Quaternion.Euler(-8f, 0f, 18f), false);
        Sphere("EarR", headPivot, new Vector3(0.16f, 0.28f, -0.04f), new Vector3(0.10f, 0.28f, 0.08f),
            C_SKIN_DK, Quaternion.Euler(-8f, 0f, -18f), false);
        Sphere("EarInnerR", headPivot, new Vector3(0.165f, 0.29f, -0.005f), new Vector3(0.05f, 0.19f, 0.03f),
            C_HAIR, Quaternion.Euler(-8f, 0f, -18f), false);

        // 额前鬃毛：向前搭在眉骨上的几绺乱发（不是竖起来的鸡冠）
        Box("ForelockA", headPivot, new Vector3(-0.075f, 0.235f, 0.185f), new Vector3(0.050f, 0.14f, 0.040f),
            C_HAIR, Quaternion.Euler(118f, 0f, -14f), false);
        Box("ForelockB", headPivot, new Vector3(-0.015f, 0.242f, 0.195f), new Vector3(0.055f, 0.16f, 0.040f),
            C_HAIR_LT, Quaternion.Euler(122f, 0f, 2f), false);
        Box("ForelockC", headPivot, new Vector3(0.045f, 0.235f, 0.185f), new Vector3(0.045f, 0.13f, 0.035f),
            C_HAIR, Quaternion.Euler(126f, 0f, 14f), false);
        Box("ForelockD", headPivot, new Vector3(0.095f, 0.226f, 0.175f), new Vector3(0.035f, 0.10f, 0.030f),
            C_HAIR, Quaternion.Euler(130f, 0f, 20f), false);
        Sphere("ManeCrest", headPivot, new Vector3(0f, 0.20f, -0.20f), new Vector3(0.22f, 0.22f, 0.22f), C_HAIR);
        Sphere("ManeNape", headPivot, new Vector3(0f, 0.02f, -0.25f), new Vector3(0.20f, 0.26f, 0.18f), C_HAIR);
        Sphere("ManeNape2", headPivot, new Vector3(0f, -0.14f, -0.24f), new Vector3(0.16f, 0.22f, 0.14f), C_HAIR_LT);

        // 腐烂的下颌与露出的牙
        Box("Jaw", headPivot, new Vector3(0f, -0.335f, 0.33f), new Vector3(0.24f, 0.07f, 0.30f),
            C_SKIN_DK, Quaternion.Euler(8f, 0f, 0f), false);
        Box("MouthGap", headPivot, new Vector3(0f, -0.255f, 0.34f), new Vector3(0.22f, 0.06f, 0.28f), C_IRON_DARK);
        Box("Tongue", headPivot, new Vector3(0f, -0.285f, 0.35f), new Vector3(0.11f, 0.03f, 0.20f), C_BLOOD);
        for (int i = 0; i < 3; i++)
        {
            float z = 0.26f + i * 0.07f;
            Box("ToothL" + i, headPivot, new Vector3(-0.075f, -0.27f, z), new Vector3(0.045f, 0.07f, 0.045f), C_BONE);
            Box("ToothR" + i, headPivot, new Vector3(0.075f, -0.27f, z), new Vector3(0.045f, 0.07f, 0.045f), C_BONE);
        }
        Sphere("Chin", headPivot, new Vector3(0f, -0.36f, 0.46f), new Vector3(0.14f, 0.10f, 0.10f), C_SKIN_DK);

        // 残存的马笼头：鼻梁横带 + 两侧颊带 + 断掉的铜环
        Box("HalterNose", headPivot, new Vector3(0f, -0.10f, 0.50f), new Vector3(0.32f, 0.055f, 0.04f), C_LEATHER);
        Box("HalterCheekL", headPivot, new Vector3(-0.165f, 0.02f, 0.30f), new Vector3(0.035f, 0.05f, 0.34f), C_LEATHER);
        Box("HalterCheekR", headPivot, new Vector3(0.165f, 0.02f, 0.30f), new Vector3(0.035f, 0.05f, 0.34f), C_LEATHER);
        BuildHalterRing();

        // 双目的加法光晕，永远面向相机（真正的“眼冒红光”）
        eyeGlowMat = GlowMaterial("ChaserEyeGlow", new Color(1f, 0.09f, 0.05f, 0.70f));
        eyeGlowL = BuildGlowQuad("EyeGlowL", headPivot, new Vector3(-0.205f, 0.10f, 0.265f), new Vector3(0.145f, 0.105f, 1f), eyeGlowMat);
        eyeGlowR = BuildGlowQuad("EyeGlowR", headPivot, new Vector3(0.205f, 0.10f, 0.265f), new Vector3(0.145f, 0.105f, 1f), eyeGlowMat);

        // 头略放大：俯视剪影里让长脸和竖耳压过肩膀
        headPivot.localScale = Vector3.one * 1.14f;
    }

    void BuildHalterRing()
    {
        GameObject go = new GameObject("HalterRing");
        go.transform.SetParent(headPivot, false);
        go.transform.localPosition = new Vector3(-0.205f, -0.11f, 0.46f);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = 14;
        lr.widthMultiplier = 0.012f;
        Material m = new Material(UnlitShader());
        m.color = C_BRASS;
        lr.material = m;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;
        for (int i = 0; i < 14; i++)
        {
            float a = i * Mathf.PI * 2f / 14f;
            lr.SetPosition(i, new Vector3(0f, Mathf.Sin(a) * 0.055f, Mathf.Cos(a) * 0.055f));
        }
        mats["halterring"] = m;
    }

    // =====================================================================
    // 氛围：影子 / 红光 / 点光源
    // =====================================================================
    void BuildShadow()
    {
        Texture2D tex = RadialTexture("ChaserShadow", 2.0f, 0.60f);
        GameObject go = new GameObject("Shadow");
        shadowT = go.transform;
        shadowT.SetParent(transform, false);
        shadowT.localPosition = new Vector3(0f, 0.02f, 0f);
        shadowT.localRotation = Quaternion.Euler(90f, 0f, 0f);
        shadowT.localScale = new Vector3(1.9f, 1.9f, 1f);

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = PrimitiveMesh(PrimitiveType.Quad);
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        Material m = new Material(Shader.Find("Sprites/Default"));
        m.SetTexture("_MainTex", tex);
        m.color = Color.white;
        mr.sharedMaterial = m;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mats["shadow"] = m;
    }

    void BuildAura()
    {
        // 脚下的血色雾气：贴地铺开，俯视时是一圈红，而不是竖在身后挡人的红板
        Texture2D tex = RadialTexture("ChaserAura", 2.6f, 1f);
        auraMat = GlowMaterial("ChaserAuraMat", new Color(0.70f, 0.05f, 0.04f, 0.10f));
        if (auraMat.HasProperty("_MainTex")) auraMat.SetTexture("_MainTex", tex);
        auraT = BuildGlowQuad("Aura", transform, new Vector3(0f, 0f, 0f), new Vector3(3.4f, 3.4f, 1f), auraMat);
        auraT.rotation = Quaternion.Euler(90f, 0f, 0f);
    }

    void BuildLight()
    {
        GameObject go = new GameObject("MenaceLight");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 1.15f, 0.10f);
        menaceLight = go.AddComponent<Light>();
        menaceLight.type = LightType.Point;
        menaceLight.color = lightBaseColor;
        menaceLight.intensity = lightBaseIntensity;
        menaceLight.range = 5.2f;
        menaceLight.shadows = LightShadows.None;
        menaceLight.renderMode = LightRenderMode.Auto;
    }

    Material GlowMaterial(string name, Color c)
    {
        Shader sh = Shader.Find("Maze/ChaserGlow");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        Material m = new Material(sh);
        m.name = name;
        m.SetColor("_Color", c);
        mats[name] = m;
        return m;
    }

    Transform BuildGlowQuad(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material m)
    {
        GameObject go = new GameObject(name);
        Transform t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        t.localScale = localScale;

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = PrimitiveMesh(PrimitiveType.Quad);

        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return t;
    }

    // =====================================================================
    // 动画
    // =====================================================================
    void LateUpdate()
    {
        if (!built) return;

        Camera cam = Camera.main;
        if (cam != null)
        {
            // 眼部的加法光晕始终正对镜头
            if (eyeGlowL != null) eyeGlowL.rotation = cam.transform.rotation;
            if (eyeGlowR != null) eyeGlowR.rotation = cam.transform.rotation;

            // 血色雾气贴地：跟着脚下地面，轻微呼吸
            if (auraT != null)
            {
                auraT.rotation = Quaternion.Euler(90f, 0f, 0f);
                Vector3 ap = transform.position;
                RaycastHit ah;
                if (Physics.Raycast(ap + Vector3.up * 0.35f, Vector3.down, out ah, 3f, ~0, QueryTriggerInteraction.Ignore))
                    auraT.position = new Vector3(ah.point.x, ah.point.y + 0.018f, ah.point.z);
                else
                    auraT.position = new Vector3(ap.x, 0.018f, ap.z);
                float pulse = 1f + Mathf.Sin(Time.time * 1.6f) * 0.06f;
                auraT.localScale = new Vector3(3.4f * pulse, 3.4f * pulse, 1f);
            }
        }

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        UpdateSight(dt);

        Vector3 delta = transform.position - lastPos;
        delta.y = 0f;
        lastPos = transform.position;
        float rawSpeed = delta.magnitude / dt;
        if (rawSpeed > 20f) rawSpeed = 0f;   // 传送不算跑动
        speedSmooth = Mathf.Lerp(speedSmooth, rawSpeed, 1f - Mathf.Exp(-9f * dt));

        float move = Mathf.Clamp01(speedSmooth / 6.5f);
        bool moving = speedSmooth > 0.3f;
        idleTime += dt;
        if (moving) walkPhase += dt * (3.3f + speedSmooth * 1.15f);

        float s = moving ? Mathf.Sin(walkPhase) : 0f;

        // 腿：沉重、步幅大，脚掌保持贴地
        float ampLeg = Mathf.Lerp(6f, 30f, move);
        legL.localRotation = Quaternion.Euler(-s * ampLeg, 0f, -3f);
        legR.localRotation = Quaternion.Euler(s * ampLeg, 0f, 3f);

        float bendL = Mathf.Max(0f, Mathf.Sin(walkPhase + 0.5f)) * Mathf.Lerp(3f, 40f, move);
        float bendR = Mathf.Max(0f, Mathf.Sin(walkPhase + 0.5f + Mathf.PI)) * Mathf.Lerp(3f, 40f, move);
        shinL.localRotation = Quaternion.Euler(bendL, 0f, 0f);
        shinR.localRotation = Quaternion.Euler(bendR, 0f, 0f);
        footL.localRotation = Quaternion.Euler(s * ampLeg - bendL, 0f, 0f);
        footR.localRotation = Quaternion.Euler(-s * ampLeg - bendR, 0f, 0f);

        // 手臂：持刀左臂稳住刀，右断臂随步幅甩动
        float ampArm = ampLeg * 0.55f;
        armL.localRotation = Quaternion.Euler(-6f - s * ampArm * 0.30f, 0f, -13f);
        foreL.localRotation = Quaternion.Euler(-18f, 0f, 0f);
        weaponPivot.localRotation = weaponBaseRot * Quaternion.Euler(0f, 0f, -Mathf.Sin(idleTime * 1.5f) * 1.4f);

        armR.localRotation = Quaternion.Euler(-10f + s * ampArm, 0f, 17f);
        float elbowR = 14f + Mathf.Max(0f, s) * 9f * move;
        foreR.localRotation = Quaternion.Euler(-elbowR, 0f, 0f);

        // 躯干：前倾、左右压步、呼吸
        float lean = 9f + Mathf.Clamp01(speedSmooth / 8f) * 4f;
        float roll = s * 2.6f * move;
        float yaw = -s * 3.0f * move;
        Quaternion torsoTarget = Quaternion.Euler(lean + Mathf.Sin(idleTime * 1.4f) * 0.8f * (1f - move), yaw, roll);
        torsoPivot.localRotation = Quaternion.Slerp(torsoPivot.localRotation, torsoTarget, 1f - Mathf.Exp(-10f * dt));

        // 头：压低，慢慢左右扫视
        float scan = Mathf.Sin(idleTime * 0.65f) * 5f * (1f - move);
        Quaternion headTarget = Quaternion.Euler(-lean * 0.55f - 1f + Mathf.Sin(idleTime * 2.1f) * 1.2f, scan - yaw * 0.5f, 0f);
        headPivot.localRotation = Quaternion.Slerp(headPivot.localRotation, headTarget, 1f - Mathf.Exp(-8f * dt));

        // 整体的踏步起伏（追猎者根节点自己还有 4 cm 浮动，这里只补一点点）
        float bob = Mathf.Abs(Mathf.Sin(walkPhase)) * Mathf.Lerp(0f, 0.035f, move);
        float breathe = Mathf.Sin(idleTime * 1.4f) * 0.009f * (1f - move);
        bodyRoot.localPosition = new Vector3(0f, bob + breathe, 0f);

        // 攻击 / 硬直姿态最后覆盖步态
        UpdateAction(dt);

        // 影子贴地
        if (shadowT != null)
        {
            Vector3 p = transform.position;
            RaycastHit hit;
            if (Physics.Raycast(p + Vector3.up * 0.35f, Vector3.down, out hit, 3f, ~0, QueryTriggerInteraction.Ignore))
                shadowT.position = new Vector3(hit.point.x, hit.point.y + 0.012f, hit.point.z);
            else
                shadowT.position = new Vector3(p.x, 0.012f, p.z);
        }
    }

    // =====================================================================
    // 视野：只有真的看见逃生者，眼睛才亮
    // =====================================================================
    public void SetSight(bool on)
    {
        sightOn = on;
    }

    void UpdateSight(float dt)
    {
        sightK = Mathf.MoveTowards(sightK, sightOn ? 1f : 0f, dt * (sightOn ? 9f : 3.5f));

        if (eyeGlowMat != null)
        {
            float pulse = 1f + Mathf.Sin(Time.time * 7.5f) * 0.10f * sightK;
            eyeGlowMat.SetColor("_Color", new Color(1f, 0.09f, 0.05f, 0.70f * sightK * pulse));

            // 自定义加法着色器不乘 _Color.a，光晕得靠缩放一起收掉
            float glowScale = Mathf.Max(0.0001f, sightK * pulse);
            if (eyeGlowL != null) eyeGlowL.localScale = new Vector3(0.145f * glowScale, 0.105f * glowScale, 1f);
            if (eyeGlowR != null) eyeGlowR.localScale = new Vector3(0.145f * glowScale, 0.105f * glowScale, 1f);
        }
        if (eyeMat != null)
        {
            // 不看时连底色一起压暗，否则红色眼珠会被威胁灯的微光点亮
            eyeMat.SetColor("_Color", Color.Lerp(new Color(0.10f, 0.015f, 0.015f), C_EYE, sightK));
            eyeMat.SetColor("_EmissionColor", Color.Lerp(C_EYE * 0.02f, C_EYE * 2.6f, sightK));
        }

        // 灯只在自己看得见时点；被眩晕染色时交给 SetTint 管
        if (menaceLight != null && !tintOn)
        {
            menaceLight.color = Color.Lerp(new Color(0.70f, 0.22f, 0.09f), lightBaseColor, sightK);
            menaceLight.intensity = Mathf.Lerp(0.45f, 1.55f, sightK);
        }
    }

    // =====================================================================
    // 攻击 / 硬直擦刀
    // =====================================================================
    public float AttackImpactDelay { get { return attackDur * ImpactPhase; } }
    public bool IsAttacking { get { return attackTimer > 0f; } }
    public float RemainingSwing { get { return attackTimer; } }

    /// <summary>只起手挥刀，不附带硬直；伤害由 MazeChaser 在刀落下的那一拍结算。</summary>
    public void PlaySwing()
    {
        attackTimer = attackDur;
        sightOn = false;
    }

    /// <summary>只开始擦刀硬直，不重播挥砍。</summary>
    public void PlayRecover(float seconds)
    {
        recoverDur = Mathf.Max(0.45f, seconds);
        recoverTimer = recoverDur;
    }

    /// <summary>把还没挥完的刀砍短，直接接硬直。</summary>
    public void CutSwing(float keepSeconds)
    {
        if (attackTimer > keepSeconds) attackTimer = Mathf.Max(0f, keepSeconds);
    }

    public void PlayHit(float stunSeconds)
    {
        PlaySwing();
        PlayRecover(stunSeconds - attackDur);
        sightOn = false;
    }

    public void CancelActions()
    {
        attackTimer = 0f;
        recoverTimer = 0f;
    }

    void UpdateAction(float dt)
    {
        if (attackTimer > 0f)
        {
            attackTimer -= dt;
            if (attackTimer < 0f) attackTimer = 0f;
        }
        else if (recoverTimer > 0f)
        {
            recoverTimer -= dt;
            if (recoverTimer < 0f) recoverTimer = 0f;
        }

        bool acting = attackTimer > 0f || recoverTimer > 0f;
        actionWeight = Mathf.MoveTowards(actionWeight, acting ? 1f : 0f, dt * (acting ? 26f : 5f));
        if (actionWeight <= 0.001f) return;

        float w = actionWeight;

        if (attackTimer > 0f)
        {
            // 1.2 秒：举刀过顶 → 顶点停一拍 → 全力劈下 → 落点定住 → 收势
            float a = 1f - attackTimer / attackDur;
            float armX, foreX, wpnX, leanX;

            if (a < 0.36f)
            {
                float u = Mathf.SmoothStep(0f, 1f, a / 0.36f);
                armX = Mathf.Lerp(-12f, -162f, u);
                foreX = Mathf.Lerp(-22f, -72f, u);
                wpnX = Mathf.Lerp(0f, 52f, u);
                leanX = Mathf.Lerp(9f, -18f, u);
            }
            else if (a < 0.46f)
            {
                // 顶点定住，让玩家看清刀已经高高举起
                float u = Mathf.SmoothStep(0f, 1f, (a - 0.36f) / 0.10f);
                armX = Mathf.Lerp(-162f, -170f, u);
                foreX = Mathf.Lerp(-72f, -78f, u);
                wpnX = Mathf.Lerp(52f, 46f, u);
                leanX = Mathf.Lerp(-18f, -21f, u);
            }
            else if (a < 0.66f)
            {
                float u = Mathf.SmoothStep(0f, 1f, (a - 0.46f) / 0.20f);
                armX = Mathf.Lerp(-170f, 6f, u);
                foreX = Mathf.Lerp(-78f, -2f, u);
                wpnX = Mathf.Lerp(46f, -92f, u);
                leanX = Mathf.Lerp(-21f, 38f, u);
            }
            else if (a < 0.78f)
            {
                // 落点定住：刀砸到最低处，停一瞬再收
                float u = Mathf.SmoothStep(0f, 1f, (a - 0.66f) / 0.12f);
                armX = Mathf.Lerp(6f, 10f, u);
                foreX = Mathf.Lerp(-2f, -6f, u);
                wpnX = Mathf.Lerp(-92f, -88f, u);
                leanX = Mathf.Lerp(38f, 36f, u);
            }
            else
            {
                float u = Mathf.SmoothStep(0f, 1f, (a - 0.78f) / 0.22f);
                armX = Mathf.Lerp(10f, -12f, u);
                foreX = Mathf.Lerp(-6f, -22f, u);
                wpnX = Mathf.Lerp(-88f, 0f, u);
                leanX = Mathf.Lerp(36f, 9f, u);
            }

            armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(armX, 0f, -14f), w);
            foreL.localRotation = Quaternion.Slerp(foreL.localRotation, Quaternion.Euler(foreX, 0f, 0f), w);
            weaponPivot.localRotation = Quaternion.Slerp(weaponPivot.localRotation, weaponBaseRot * Quaternion.Euler(wpnX, 0f, 0f), w);
            torsoPivot.localRotation = Quaternion.Slerp(torsoPivot.localRotation, Quaternion.Euler(leanX, 0f, 0f), w);
            headPivot.localRotation = Quaternion.Slerp(headPivot.localRotation, Quaternion.Euler(leanX * 0.25f - 6f, 0f, 0f), w);
            // 断臂向后甩，平衡这一刀
            armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.Euler(12f - armX * 0.12f, 0f, 26f), w);
            foreR.localRotation = Quaternion.Slerp(foreR.localRotation, Quaternion.Euler(-34f, 0f, 0f), w);
            // 挥砍时人还在向前走：腿继续迈步，只让上身做劈砍，免得看起来像滑行
            float strikeStride = Mathf.Sin(walkPhase) * 20f;
            legL.localRotation = Quaternion.Slerp(legL.localRotation, Quaternion.Euler(-28f + strikeStride, 0f, -6f), w);
            legR.localRotation = Quaternion.Slerp(legR.localRotation, Quaternion.Euler(22f - strikeStride, 0f, 6f), w);
            return;
        }

        // 硬直：刀横在胸前，断腕在刀面上来回来回擦，头低下去看刀
        float r = recoverDur > 0f ? 1f - recoverTimer / recoverDur : 1f;
        float wipe = Mathf.Sin(r * Mathf.PI * 3f) * w;
        float hold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.10f, r))
                   * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.84f, 1f, r)));

        armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(-50f, 0f, -32f), hold);
        foreL.localRotation = Quaternion.Slerp(foreL.localRotation, Quaternion.Euler(-98f, 0f, 0f), hold);
        weaponPivot.localRotation = Quaternion.Slerp(weaponPivot.localRotation, weaponBaseRot * Quaternion.Euler(6f, 0f, 62f), hold);
        armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.Euler(-58f, 0f, 6f), hold);
        foreR.localRotation = Quaternion.Slerp(foreR.localRotation, Quaternion.Euler(-74f + wipe * 32f, 0f, -wipe * 14f), hold);
        torsoPivot.localRotation = Quaternion.Slerp(torsoPivot.localRotation, Quaternion.Euler(19f + Mathf.Sin(r * Mathf.PI * 2f) * 1.5f, 0f, 0f), hold);
        headPivot.localRotation = Quaternion.Slerp(headPivot.localRotation, Quaternion.Euler(16f, Mathf.Sin(r * Mathf.PI * 2f) * 3f, -5f), hold);
        legL.localRotation = Quaternion.Slerp(legL.localRotation, Quaternion.Euler(-6f, 0f, -8f), hold);
        legR.localRotation = Quaternion.Slerp(legR.localRotation, Quaternion.Euler(6f, 0f, 8f), hold);
    }

    // =====================================================================
    // 染色（眩晕 / 陷阱反馈）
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
            block.SetColor("_Color", Color.Lerp(tintBase[i], target, k * 0.18f));
            block.SetColor("_EmissionColor", target * (k * 0.75f));
            r.SetPropertyBlock(block);
        }

        if (auraMat != null)
        {
            Color aura = on ? Color.Lerp(new Color(0.75f, 0.05f, 0.04f, 0.14f),
                new Color(target.r, target.g, target.b, 0.34f), k) : new Color(0.75f, 0.05f, 0.04f, 0.14f);
            auraMat.SetColor("_Color", aura);
        }

        if (menaceLight != null)
        {
            menaceLight.color = on ? Color.Lerp(lightBaseColor, target, k * 0.8f) : lightBaseColor;
            menaceLight.intensity = on ? Mathf.Lerp(lightBaseIntensity, 2.4f, k) : lightBaseIntensity;
        }

        tintOn = on;
    }

    public void ClearTint()
    {
        if (!built) return;
        for (int i = 0; i < tintRnd.Count; i++)
            if (tintRnd[i] != null) tintRnd[i].SetPropertyBlock(null);
        if (auraMat != null)
            auraMat.SetColor("_Color", new Color(0.75f, 0.05f, 0.04f, 0.14f));
        if (menaceLight != null)
        {
            menaceLight.color = lightBaseColor;
            menaceLight.intensity = lightBaseIntensity;
        }
        tintOn = false;
        lastK = -1f;
    }

    void OnDestroy()
    {
        foreach (KeyValuePair<string, Material> kv in mats)
            if (kv.Value != null) Destroy(kv.Value);
        mats.Clear();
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
                   Color color, Quaternion rot, bool emissive, bool tintable, float gloss, float metallic)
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
        mr.sharedMaterial = MaterialFor(color, emissive, gloss, metallic);
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;

        if (tintable)
        {
            tintRnd.Add(mr);
            tintBase.Add(color);
        }
        return t;
    }

    Transform Part(string name, Transform parent, PrimitiveType type, Vector3 localPos, Vector3 localScale,
                   Color color, Quaternion rot, bool emissive)
    {
        return Part(name, parent, type, localPos, localScale, color, rot, emissive, true, 0.20f, 0f);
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

    Transform Sphere(string name, Transform parent, Vector3 pos, Vector3 size, Color c, Quaternion rot, bool emissive)
    {
        return Part(name, parent, PrimitiveType.Sphere, pos, size, c, rot, emissive);
    }
    Transform Sphere(string name, Transform parent, Vector3 pos, Vector3 size, Color c, Quaternion rot, bool emissive, bool tintable)
    {
        return Part(name, parent, PrimitiveType.Sphere, pos, size, c, rot, emissive, tintable, 0.20f, 0f);
    }


    Transform Box(string name, Transform parent, Vector3 pos, Vector3 size, Color c)
    {
        return Part(name, parent, PrimitiveType.Cube, pos, size, c, Quaternion.identity, false);
    }

    Transform Box(string name, Transform parent, Vector3 pos, Vector3 size, Color c, Quaternion rot, bool emissive)
    {
        return Part(name, parent, PrimitiveType.Cube, pos, size, c, rot, emissive);
    }

    Transform Box(string name, Transform parent, Vector3 pos, Vector3 size, Color c, Quaternion rot, bool emissive, bool tintable)
    {
        return Part(name, parent, PrimitiveType.Cube, pos, size, c, rot, emissive, tintable, 0.20f, 0f);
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

    Material MaterialFor(Color c, bool emissive, float gloss, float metallic)
    {
        string key = c.r.ToString("F3") + "_" + c.g.ToString("F3") + "_" + c.b.ToString("F3") +
                     (emissive ? "_e" : "") + "_" + gloss.ToString("F2") + "_" + metallic.ToString("F2");
        Material m;
        if (mats.TryGetValue(key, out m) && m != null) return m;

        m = new Material(Shader.Find("Standard"));
        m.name = "Chaser_" + key;
        m.color = c;
        m.SetFloat("_Glossiness", gloss);
        m.SetFloat("_Metallic", metallic);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emissive ? c * 2.2f : Color.black);
        mats[key] = m;
        return m;
    }

    static Texture2D RadialTexture(string name, float power, float alpha)
    {
        const int n = 64;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.name = name;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(d, power) * alpha));
            }
        }
        tex.Apply();
        return tex;
    }

    static Shader UnlitShader()
    {
        Shader s = Shader.Find("Unlit/Color");
        if (s == null) s = Shader.Find("Sprites/Default");
        if (s == null) s = Shader.Find("Standard");
        return s;
    }

    static readonly Dictionary<PrimitiveType, Mesh> meshCache = new Dictionary<PrimitiveType, Mesh>();

    static Mesh PrimitiveMesh(PrimitiveType type)
    {
        Mesh m;
        if (meshCache.TryGetValue(type, out m) && m != null) return m;

        GameObject tmp = GameObject.CreatePrimitive(type);
        MeshFilter mf = tmp.GetComponent<MeshFilter>();
        m = mf != null ? mf.sharedMesh : null;
        tmp.SetActive(false);
        Destroy(tmp);
        meshCache[type] = m;
        return m;
    }
}
