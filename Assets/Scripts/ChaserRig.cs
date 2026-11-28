using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 追猎者外观：程序化拼装的牛头人刽子手（角尖约 2.4 m），宽肩、低头、手持巨型剁骨刀。
/// 只接管视觉，不碰寻路、命中与网格；追猎者根节点仍在 y=0.9，模型脚底落在局部 -0.9。
/// 由 MazeChaser 在 BuildVisual 里 Attach。
/// </summary>
[DisallowMultipleComponent]
public class ChaserRig : MonoBehaviour
{
    public bool IsBuilt { get { return built; } }

    // ---------------- 配色 ----------------
    static readonly Color C_HIDE       = new Color(0.29f, 0.18f, 0.13f);   // 深褐牛皮
    static readonly Color C_HIDE_DARK  = new Color(0.13f, 0.08f, 0.06f);
    static readonly Color C_HIDE_LIGHT = new Color(0.34f, 0.22f, 0.16f);   // 口鼻 / 关节
    static readonly Color C_FUR        = new Color(0.09f, 0.06f, 0.05f);   // 鬃毛 / 眉骨
    static readonly Color C_BONE       = new Color(0.86f, 0.81f, 0.67f);   // 犄角 / 骨刺
    static readonly Color C_BONE_DARK  = new Color(0.58f, 0.52f, 0.40f);
    static readonly Color C_IRON       = new Color(0.22f, 0.24f, 0.28f);
    static readonly Color C_IRON_DARK  = new Color(0.10f, 0.11f, 0.13f);
    static readonly Color C_LEATHER    = new Color(0.30f, 0.17f, 0.09f);
    static readonly Color C_LEATHER_DK = new Color(0.15f, 0.09f, 0.05f);
    static readonly Color C_BLOOD      = new Color(0.36f, 0.03f, 0.03f);
    static readonly Color C_BRASS      = new Color(0.66f, 0.48f, 0.18f);
    static readonly Color C_STEEL      = new Color(0.33f, 0.36f, 0.40f);
    static readonly Color C_EYE        = new Color(1.00f, 0.06f, 0.04f);
    static readonly Color C_HOT        = new Color(0.86f, 0.16f, 0.03f);

    // ---------------- 骨架 ----------------
    Transform rigRoot;
    Transform bodyRoot;
    Transform torsoPivot;
    Transform headPivot;
    Transform armL, armR, foreL, foreR;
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
        // 髋 1.02 → 膝 0.54 → 蹄底 0
        legL = Node("LegL", bodyRoot, new Vector3(-0.27f, 1.02f, 0f));
        legL.localRotation = Quaternion.Euler(0f, 0f, -3f);
        Capsule("ThighL", legL, new Vector3(0f, -0.23f, 0f), 0.175f, 0.50f, C_HIDE);
        Sphere("KneeL", legL, new Vector3(0f, -0.48f, 0.02f), new Vector3(0.34f, 0.32f, 0.34f), C_HIDE_LIGHT);
        Sphere("KneeIronL", legL, new Vector3(0f, -0.47f, 0.10f), new Vector3(0.28f, 0.24f, 0.20f), C_IRON);

        shinL = Node("ShinL", legL, new Vector3(0f, -0.48f, 0.02f));
        Capsule("ShinL", shinL, new Vector3(0f, -0.20f, 0f), 0.125f, 0.40f, C_HIDE);
        Cylinder("GreaveL", shinL, new Vector3(0f, -0.16f, 0.015f), 0.145f, 0.20f, C_IRON);

        footL = Node("HoofL", shinL, new Vector3(0f, -0.40f, 0f));
        BuildHoof("L", footL);

        legR = Node("LegR", bodyRoot, new Vector3(0.27f, 1.02f, 0f));
        legR.localRotation = Quaternion.Euler(0f, 0f, 3f);
        Capsule("ThighR", legR, new Vector3(0f, -0.23f, 0f), 0.175f, 0.50f, C_HIDE);
        Sphere("KneeR", legR, new Vector3(0f, -0.48f, 0.02f), new Vector3(0.34f, 0.32f, 0.34f), C_HIDE_LIGHT);
        Sphere("KneeIronR", legR, new Vector3(0f, -0.47f, 0.10f), new Vector3(0.28f, 0.24f, 0.20f), C_IRON);

        shinR = Node("ShinR", legR, new Vector3(0f, -0.48f, 0.02f));
        Capsule("ShinR", shinR, new Vector3(0f, -0.20f, 0f), 0.125f, 0.40f, C_HIDE);
        Cylinder("GreaveR", shinR, new Vector3(0f, -0.16f, 0.015f), 0.145f, 0.20f, C_IRON);

        footR = Node("HoofR", shinR, new Vector3(0f, -0.40f, 0f));
        BuildHoof("R", footR);
    }

    void BuildHoof(string side, Transform parent)
    {
        // 两瓣蹄子：中间留缝，俯视时是两条深色短柱
        Box("HoofTop" + side, parent, new Vector3(0f, 0.045f, 0.02f), new Vector3(0.26f, 0.12f, 0.30f), C_HIDE_DARK);
        Box("ToeA" + side, parent, new Vector3(-0.062f, -0.03f, 0.11f), new Vector3(0.13f, 0.16f, 0.26f), C_IRON_DARK);
        Box("ToeB" + side, parent, new Vector3(0.062f, -0.03f, 0.11f), new Vector3(0.13f, 0.16f, 0.26f), C_IRON_DARK);
        Box("Heel" + side, parent, new Vector3(0f, -0.02f, -0.08f), new Vector3(0.20f, 0.13f, 0.12f), C_IRON_DARK);
    }

    void BuildTorso()
    {
        torsoPivot = Node("TorsoPivot", bodyRoot, new Vector3(0f, 1.02f, 0f));
        torsoPivot.localRotation = Quaternion.Euler(9f, 0f, 0f);

        // 盆骨 / 腹部 / 桶状胸腔
        Sphere("Pelvis", torsoPivot, new Vector3(0f, 0.03f, 0f), new Vector3(0.64f, 0.46f, 0.52f), C_HIDE);
        Sphere("Belly", torsoPivot, new Vector3(0f, 0.27f, 0.10f), new Vector3(0.66f, 0.50f, 0.56f), C_HIDE_LIGHT);
        Capsule("Chest", torsoPivot, new Vector3(0f, 0.52f, 0.01f), 0.34f, 0.76f, C_HIDE);
        Sphere("ChestBulk", torsoPivot, new Vector3(0f, 0.60f, 0.03f), new Vector3(0.84f, 0.62f, 0.66f), C_HIDE);

        // 肩背的鬃毛，压住头和肩的连接
        Sphere("Mantle", torsoPivot, new Vector3(0f, 0.80f, -0.03f), new Vector3(1.00f, 0.30f, 0.60f), C_FUR);
        Sphere("ManeBack", torsoPivot, new Vector3(0f, 0.68f, -0.28f), new Vector3(0.54f, 0.48f, 0.26f), C_FUR);

        // 皮质腰带 + 铁扣 + 腰布
        Cylinder("Belt", torsoPivot, new Vector3(0f, 0.08f, 0f), 0.365f, 0.13f, C_LEATHER);
        Box("Buckle", torsoPivot, new Vector3(0f, 0.08f, 0.345f), new Vector3(0.17f, 0.15f, 0.05f), C_IRON);
        Box("BucklePin", torsoPivot, new Vector3(0f, 0.08f, 0.372f), new Vector3(0.05f, 0.07f, 0.02f), C_BRASS);

        Box("Apron", torsoPivot, new Vector3(0f, -0.23f, 0.285f), new Vector3(0.52f, 0.64f, 0.055f), C_LEATHER_DK);
        Box("ApronHem", torsoPivot, new Vector3(0f, -0.53f, 0.285f), new Vector3(0.54f, 0.10f, 0.06f), C_LEATHER);
        Box("ApronBlood", torsoPivot, new Vector3(-0.07f, -0.33f, 0.318f), new Vector3(0.28f, 0.30f, 0.012f), C_BLOOD);

        // 交叉胸带
        Box("StrapL", torsoPivot, new Vector3(-0.11f, 0.56f, 0.365f), new Vector3(0.10f, 0.62f, 0.045f),
            C_LEATHER, Quaternion.Euler(0f, 0f, -20f), false);
        Box("StrapR", torsoPivot, new Vector3(0.11f, 0.56f, 0.365f), new Vector3(0.10f, 0.62f, 0.045f),
            C_LEATHER, Quaternion.Euler(0f, 0f, 20f), false);
        Box("StrapBuckle", torsoPivot, new Vector3(0f, 0.58f, 0.395f), new Vector3(0.14f, 0.11f, 0.03f), C_BRASS);

        // 胸口的血色战纹，近看是两道斜杠
        Box("WarPaintA", torsoPivot, new Vector3(-0.04f, 0.66f, 0.385f), new Vector3(0.40f, 0.055f, 0.012f),
            C_BLOOD, Quaternion.Euler(0f, 0f, -14f), false);
        Box("WarPaintB", torsoPivot, new Vector3(0.05f, 0.55f, 0.385f), new Vector3(0.34f, 0.045f, 0.012f),
            C_BLOOD, Quaternion.Euler(0f, 0f, 12f), false);

        // 腰带正中挂一枚骨制小头骨
        Sphere("BeltSkull", torsoPivot, new Vector3(0f, 0.015f, 0.355f), new Vector3(0.17f, 0.15f, 0.12f), C_BONE_DARK);
        Sphere("BeltSkullEyeL", torsoPivot, new Vector3(-0.045f, 0.025f, 0.412f), new Vector3(0.045f, 0.045f, 0.03f), C_IRON_DARK);
        Sphere("BeltSkullEyeR", torsoPivot, new Vector3(0.045f, 0.025f, 0.412f), new Vector3(0.045f, 0.045f, 0.03f), C_IRON_DARK);

        // 背脊上的两根小骨刺
        for (int i = 0; i < 2; i++)
        {
            Sphere("SpineSpike" + i, torsoPivot, new Vector3(0f, 0.64f + i * 0.17f, -0.34f),
                new Vector3(0.10f, 0.30f, 0.10f), C_BONE_DARK);
        }
    }

    void BuildArms()
    {
        // 左臂：空手，垂在身侧，拳头大
        armL = Node("ArmL", torsoPivot, new Vector3(-0.46f, 0.78f, 0f));
        armL.localRotation = Quaternion.Euler(-4f, 0f, -10f);
        Sphere("ShoulderL", armL, Vector3.zero, new Vector3(0.36f, 0.34f, 0.36f), C_HIDE);
        Capsule("UpperArmL", armL, new Vector3(0f, -0.20f, 0f), 0.155f, 0.38f, C_HIDE);
        Sphere("ElbowL", armL, new Vector3(0f, -0.39f, 0.02f), new Vector3(0.27f, 0.26f, 0.27f), C_HIDE_LIGHT);

        foreL = Node("ForearmL", armL, new Vector3(0f, -0.39f, 0.02f));
        foreL.localRotation = Quaternion.Euler(-18f, 0f, 0f);
        Capsule("ForearmL", foreL, new Vector3(0f, -0.16f, 0f), 0.135f, 0.34f, C_HIDE);
        Cylinder("BracerL", foreL, new Vector3(0f, -0.20f, 0f), 0.155f, 0.17f, C_IRON);
        Sphere("HandL", foreL, new Vector3(0f, -0.36f, 0.01f), new Vector3(0.23f, 0.25f, 0.23f), C_HIDE_LIGHT);
        for (int i = 0; i < 3; i++)
        {
            Sphere("KnuckleL" + i, foreL, new Vector3(-0.07f + i * 0.07f, -0.45f, 0.09f),
                new Vector3(0.055f, 0.075f, 0.055f), C_BONE_DARK);
        }

        // 臂甲：铁底座 + 三根骨刺，俯视也能靠白尖认出来
        Sphere("PauldronL", armL, new Vector3(-0.055f, 0.06f, 0f), new Vector3(0.54f, 0.34f, 0.52f), C_IRON);
        Sphere("SpikeL1", armL, new Vector3(-0.16f, 0.20f, 0.02f), new Vector3(0.10f, 0.30f, 0.10f), C_BONE,
            Quaternion.Euler(0f, 0f, -28f), false);
        Sphere("SpikeL2", armL, new Vector3(-0.02f, 0.24f, -0.10f), new Vector3(0.09f, 0.26f, 0.09f), C_BONE);
        Sphere("SpikeL3", armL, new Vector3(0.08f, 0.18f, 0.10f), new Vector3(0.08f, 0.24f, 0.08f), C_BONE,
            Quaternion.Euler(18f, 0f, 20f), false);

        // 右臂：持刀臂，抬得更高、更外展
        armR = Node("ArmR", torsoPivot, new Vector3(0.46f, 0.78f, 0f));
        armR.localRotation = Quaternion.Euler(-12f, 0f, 14f);
        Sphere("ShoulderR", armR, Vector3.zero, new Vector3(0.38f, 0.36f, 0.38f), C_HIDE);
        Capsule("UpperArmR", armR, new Vector3(0f, -0.20f, 0f), 0.16f, 0.38f, C_HIDE);
        Sphere("ElbowR", armR, new Vector3(0f, -0.39f, 0.02f), new Vector3(0.28f, 0.27f, 0.28f), C_HIDE_LIGHT);

        foreR = Node("ForearmR", armR, new Vector3(0f, -0.39f, 0.02f));
        foreR.localRotation = Quaternion.Euler(-22f, 0f, 0f);
        Capsule("ForearmR", foreR, new Vector3(0f, -0.16f, 0f), 0.14f, 0.34f, C_HIDE);
        Cylinder("BracerR", foreR, new Vector3(0f, -0.20f, 0f), 0.16f, 0.17f, C_IRON);
        Box("WristStrapR", foreR, new Vector3(0f, -0.30f, 0f), new Vector3(0.24f, 0.05f, 0.24f), C_LEATHER);
        Sphere("HandR", foreR, new Vector3(0f, -0.36f, 0.01f), new Vector3(0.24f, 0.26f, 0.24f), C_HIDE_LIGHT);

        Sphere("PauldronR", armR, new Vector3(0.06f, 0.07f, 0f), new Vector3(0.56f, 0.36f, 0.54f), C_IRON);
        Sphere("SpikeR1", armR, new Vector3(0.17f, 0.22f, 0.02f), new Vector3(0.11f, 0.32f, 0.11f), C_BONE,
            Quaternion.Euler(0f, 0f, 30f), false);
        Sphere("SpikeR2", armR, new Vector3(0.03f, 0.26f, -0.10f), new Vector3(0.10f, 0.28f, 0.10f), C_BONE);
        Sphere("SpikeR3", armR, new Vector3(-0.06f, 0.19f, 0.10f), new Vector3(0.08f, 0.24f, 0.08f), C_BONE,
            Quaternion.Euler(15f, 0f, -18f), false);
    }

    void BuildWeapon()
    {
        weaponPivot = Node("Cleaver", foreR, new Vector3(0f, -0.36f, 0.02f));
        weaponBaseRot = Quaternion.Euler(18f, 0f, -26f);
        weaponPivot.localRotation = weaponBaseRot;

        // 握柄
        Cylinder("Handle", weaponPivot, new Vector3(0f, 0.13f, 0f), 0.045f, 0.58f, C_LEATHER_DK);
        Cylinder("GripWrap", weaponPivot, new Vector3(0f, 0.08f, 0f), 0.052f, 0.20f, C_LEATHER);
        Sphere("Pommel", weaponPivot, new Vector3(0f, -0.17f, 0f), new Vector3(0.12f, 0.12f, 0.12f), C_IRON);

        // 护手
        Box("Guard", weaponPivot, new Vector3(0f, 0.44f, 0.02f), new Vector3(0.30f, 0.07f, 0.12f), C_IRON);
        Sphere("GuardTipA", weaponPivot, new Vector3(-0.15f, 0.44f, 0.02f), new Vector3(0.09f, 0.09f, 0.09f), C_BRASS);
        Sphere("GuardTipB", weaponPivot, new Vector3(0.15f, 0.44f, 0.02f), new Vector3(0.09f, 0.09f, 0.09f), C_BRASS);

        // 刀背 + 刀身 + 刃口
        Box("BladeSpine", weaponPivot, new Vector3(0f, 0.89f, -0.015f), new Vector3(0.085f, 0.82f, 0.09f), C_IRON_DARK);
        Box("Blade", weaponPivot, new Vector3(0f, 0.82f, 0.25f), new Vector3(0.055f, 0.62f, 0.55f),
            C_STEEL, Quaternion.identity, false);
        Box("BladeTip", weaponPivot, new Vector3(0f, 1.17f, 0.33f), new Vector3(0.056f, 0.12f, 0.26f),
            C_STEEL, Quaternion.Euler(-30f, 0f, 0f), false);
        Box("CuttingEdge", weaponPivot, new Vector3(0f, 0.82f, 0.50f), new Vector3(0.058f, 0.58f, 0.030f),
            C_HOT, Quaternion.identity, true, false);

        // 刀面血锈 + 铆钉
        Box("BladeRustA", weaponPivot, new Vector3(-0.031f, 0.70f, 0.44f), new Vector3(0.008f, 0.14f, 0.07f),
            C_BLOOD, Quaternion.identity, false);
        Box("BladeRustB", weaponPivot, new Vector3(0.031f, 0.90f, 0.47f), new Vector3(0.008f, 0.10f, 0.05f),
            C_BLOOD, Quaternion.identity, false);
        for (int i = 0; i < 3; i++)
        {
            Sphere("Rivet" + i, weaponPivot, new Vector3(0.035f, 0.58f + i * 0.30f, 0.02f),
                new Vector3(0.055f, 0.055f, 0.055f), C_BRASS);
        }

        // 刀柄尾端的铁环，增加“刑具”的感觉
        Box("ChainLink", weaponPivot, new Vector3(0f, -0.24f, 0.02f), new Vector3(0.10f, 0.12f, 0.03f), C_IRON);
    }

    void BuildHead()
    {
        headPivot = Node("HeadPivot", torsoPivot, new Vector3(0f, 1.00f, 0.06f));
        headPivot.localRotation = Quaternion.Euler(-7f, 0f, 0f);

        // 脖子 + 带骨刺的项圈
        Cylinder("Neck", torsoPivot, new Vector3(0f, 0.94f, 0.03f), 0.19f, 0.20f, C_HIDE);
        Cylinder("Collar", torsoPivot, new Vector3(0f, 0.93f, 0.03f), 0.245f, 0.11f, C_IRON);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 2f / 8f;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Transform sp = Sphere("CollarSpike" + i, torsoPivot,
                new Vector3(dir.x * 0.24f, 0.93f, 0.03f + dir.z * 0.24f), new Vector3(0.09f, 0.09f, 0.24f), C_BONE_DARK);
            sp.localRotation = Quaternion.LookRotation(dir, Vector3.up);
        }

        // 牛头：宽颅骨、前突口鼻、深眼窝
        Sphere("Skull", headPivot, new Vector3(0f, 0.08f, 0f), new Vector3(0.50f, 0.44f, 0.52f), C_HIDE);
        Sphere("Forehead", headPivot, new Vector3(0f, 0.20f, 0.12f), new Vector3(0.38f, 0.16f, 0.30f), C_FUR);
        Sphere("Muzzle", headPivot, new Vector3(0f, -0.05f, 0.30f), new Vector3(0.38f, 0.30f, 0.38f), C_HIDE_LIGHT);
        Sphere("Nose", headPivot, new Vector3(0f, -0.02f, 0.47f), new Vector3(0.28f, 0.16f, 0.13f), new Color(0.10f, 0.07f, 0.06f));
        Sphere("NostrilL", headPivot, new Vector3(-0.075f, -0.02f, 0.535f), new Vector3(0.065f, 0.045f, 0.03f), C_IRON_DARK);
        Sphere("NostrilR", headPivot, new Vector3(0.075f, -0.02f, 0.535f), new Vector3(0.065f, 0.045f, 0.03f), C_IRON_DARK);

        Box("Jaw", headPivot, new Vector3(0f, -0.17f, 0.30f), new Vector3(0.32f, 0.13f, 0.30f), C_HIDE_DARK);
        Box("MouthGap", headPivot, new Vector3(0f, -0.115f, 0.435f), new Vector3(0.25f, 0.045f, 0.025f), C_FUR);
        for (int i = 0; i < 4; i++)
        {
            float x = -0.105f + i * 0.07f;
            Box("Tooth" + i, headPivot, new Vector3(x, -0.105f, 0.442f), new Vector3(0.032f, 0.075f, 0.028f), C_BONE);
        }
        // 从下颚向上翘的獠牙
        Sphere("TuskL", headPivot, new Vector3(-0.155f, -0.12f, 0.38f), new Vector3(0.06f, 0.21f, 0.06f), C_BONE,
            Quaternion.Euler(0f, 0f, 18f), false);
        Sphere("TuskR", headPivot, new Vector3(0.155f, -0.12f, 0.38f), new Vector3(0.06f, 0.21f, 0.06f), C_BONE,
            Quaternion.Euler(0f, 0f, -18f), false);

        // 眼睛：鼓在颅骨两侧，带一圈黑眼窝，正面和俯视都能看到红点
        Sphere("EyeSocketL", headPivot, new Vector3(-0.215f, 0.105f, 0.175f), new Vector3(0.17f, 0.15f, 0.10f), C_FUR);
        Sphere("EyeSocketR", headPivot, new Vector3(0.215f, 0.105f, 0.175f), new Vector3(0.17f, 0.15f, 0.10f), C_FUR);
        Sphere("EyeL", headPivot, new Vector3(-0.222f, 0.105f, 0.215f), new Vector3(0.105f, 0.075f, 0.085f), C_EYE,
            Quaternion.identity, true, false);
        Sphere("EyeR", headPivot, new Vector3(0.222f, 0.105f, 0.215f), new Vector3(0.105f, 0.075f, 0.085f), C_EYE,
            Quaternion.identity, true, false);

        // 两颗眼球共用同一份材质，熄灯时一起压暗
        Transform eyeT = headPivot.Find("EyeL");
        if (eyeT != null)
        {
            MeshRenderer eyeMr = eyeT.GetComponent<MeshRenderer>();
            if (eyeMr != null) eyeMat = eyeMr.sharedMaterial;
        }

        // 压低的眉骨，让红眼从眉下透出来
        Box("BrowL", headPivot, new Vector3(-0.13f, 0.175f, 0.235f), new Vector3(0.24f, 0.075f, 0.10f),
            C_FUR, Quaternion.Euler(0f, 0f, -12f), false);
        Box("BrowR", headPivot, new Vector3(0.13f, 0.175f, 0.235f), new Vector3(0.24f, 0.075f, 0.10f),
            C_FUR, Quaternion.Euler(0f, 0f, 12f), false);

        // 耳朵
        Sphere("EarL", headPivot, new Vector3(-0.275f, 0.05f, -0.01f), new Vector3(0.10f, 0.16f, 0.06f), C_HIDE_LIGHT,
            Quaternion.Euler(0f, 0f, -20f), false);
        Sphere("EarR", headPivot, new Vector3(0.275f, 0.05f, -0.01f), new Vector3(0.10f, 0.16f, 0.06f), C_HIDE_LIGHT,
            Quaternion.Euler(0f, 0f, 20f), false);

        BuildHorn(true);
        BuildHorn(false);
        BuildNoseRing();

        // 双目的加法光晕，永远面向相机（真正的“眼冒红光”）
        eyeGlowMat = GlowMaterial("ChaserEyeGlow", new Color(1f, 0.09f, 0.05f, 0.85f));
        eyeGlowL = BuildGlowQuad("EyeGlowL", headPivot, new Vector3(-0.222f, 0.105f, 0.315f), new Vector3(0.23f, 0.17f, 1f), eyeGlowMat);
        eyeGlowR = BuildGlowQuad("EyeGlowR", headPivot, new Vector3(0.222f, 0.105f, 0.315f), new Vector3(0.23f, 0.17f, 1f), eyeGlowMat);

        // 头略放大：俯视剪影里让角和口鼻压过肩甲
        headPivot.localScale = Vector3.one * 1.12f;
    }

    void BuildHorn(bool right)
    {
        float s = right ? 1f : -1f;
        Vector3 p = new Vector3(0.20f * s, 0.17f, 0.03f);
        Vector3[] dirs =
        {
            new Vector3(0.92f * s, 0.26f, 0.12f).normalized,
            new Vector3(0.60f * s, 0.64f, 0.32f).normalized,
            new Vector3(0.24f * s, 0.52f, 0.80f).normalized
        };
        float[] lens = { 0.20f, 0.22f, 0.22f };
        float[] radii = { 0.10f, 0.078f, 0.052f };
        string side = right ? "R" : "L";

        for (int i = 0; i < 3; i++)
        {
            Vector3 dir = dirs[i];
            Vector3 center = p + dir * (lens[i] * 0.5f);
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir);
            Cylinder("Horn" + side + i, headPivot, center, radii[i], lens[i], i == 2 ? C_BONE_DARK : C_BONE, rot);
            if (i > 0)
                Sphere("HornJoint" + side + i, headPivot, p, Vector3.one * (radii[i] * 1.8f), C_BONE);
            p += dir * lens[i];
        }
        Sphere("HornTip" + side, headPivot, p, new Vector3(0.075f, 0.075f, 0.075f), C_BONE_DARK);
    }

    void BuildNoseRing()
    {
        GameObject go = new GameObject("NoseRing");
        go.transform.SetParent(headPivot, false);
        go.transform.localPosition = new Vector3(0f, -0.11f, 0.53f);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = 16;
        lr.widthMultiplier = 0.016f;
        Material m = new Material(UnlitShader());
        m.color = C_BRASS;
        lr.material = m;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI * 2f / 16f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.07f, Mathf.Sin(a) * 0.09f, 0f));
        }
        mats["nosering"] = m;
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

        // 腿：沉重、步幅大，蹄子保持贴地
        float ampLeg = Mathf.Lerp(6f, 30f, move);
        legL.localRotation = Quaternion.Euler(-s * ampLeg, 0f, -3f);
        legR.localRotation = Quaternion.Euler(s * ampLeg, 0f, 3f);

        float bendL = Mathf.Max(0f, Mathf.Sin(walkPhase + 0.5f)) * Mathf.Lerp(3f, 40f, move);
        float bendR = Mathf.Max(0f, Mathf.Sin(walkPhase + 0.5f + Mathf.PI)) * Mathf.Lerp(3f, 40f, move);
        shinL.localRotation = Quaternion.Euler(bendL, 0f, 0f);
        shinR.localRotation = Quaternion.Euler(bendR, 0f, 0f);
        footL.localRotation = Quaternion.Euler(s * ampLeg - bendL, 0f, 0f);
        footR.localRotation = Quaternion.Euler(-s * ampLeg - bendR, 0f, 0f);

        // 手臂：左臂摆动大，持刀臂克制，刀身随呼吸轻晃
        float ampArm = ampLeg * 0.55f;
        armL.localRotation = Quaternion.Euler(-4f + s * ampArm, 0f, -10f);
        float elbowL = 18f + Mathf.Max(0f, -s) * 10f * move;
        foreL.localRotation = Quaternion.Euler(-elbowL, 0f, 0f);

        armR.localRotation = Quaternion.Euler(-12f - s * ampArm * 0.35f, 0f, 14f);
        foreR.localRotation = Quaternion.Euler(-22f, 0f, 0f);
        weaponPivot.localRotation = weaponBaseRot * Quaternion.Euler(0f, 0f, Mathf.Sin(idleTime * 1.5f) * 1.3f);

        // 躯干：前倾、左右压步、呼吸
        float lean = 9f + Mathf.Clamp01(speedSmooth / 8f) * 4f;
        float roll = s * 2.6f * move;
        float yaw = -s * 3.0f * move;
        Quaternion torsoTarget = Quaternion.Euler(lean + Mathf.Sin(idleTime * 1.4f) * 0.8f * (1f - move), yaw, roll);
        torsoPivot.localRotation = Quaternion.Slerp(torsoPivot.localRotation, torsoTarget, 1f - Mathf.Exp(-10f * dt));

        // 头：压低，慢慢左右扫视
        float scan = Mathf.Sin(idleTime * 0.65f) * 5f * (1f - move);
        Quaternion headTarget = Quaternion.Euler(-lean * 0.62f - 3f + Mathf.Sin(idleTime * 2.1f) * 1.2f, scan - yaw * 0.5f, 0f);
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
            eyeGlowMat.SetColor("_Color", new Color(1f, 0.09f, 0.05f, 0.85f * sightK * pulse));

            // 自定义加法着色器不乘 _Color.a，光晕得靠缩放一起收掉
            float glowScale = Mathf.Max(0.0001f, sightK * pulse);
            if (eyeGlowL != null) eyeGlowL.localScale = new Vector3(0.23f * glowScale, 0.17f * glowScale, 1f);
            if (eyeGlowR != null) eyeGlowR.localScale = new Vector3(0.23f * glowScale, 0.17f * glowScale, 1f);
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
            menaceLight.intensity = Mathf.Lerp(0.45f, 2.05f, sightK);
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

            armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.Euler(armX, 0f, 14f), w);
            foreR.localRotation = Quaternion.Slerp(foreR.localRotation, Quaternion.Euler(foreX, 0f, 0f), w);
            weaponPivot.localRotation = Quaternion.Slerp(weaponPivot.localRotation, weaponBaseRot * Quaternion.Euler(wpnX, 0f, 0f), w);
            torsoPivot.localRotation = Quaternion.Slerp(torsoPivot.localRotation, Quaternion.Euler(leanX, 0f, 0f), w);
            headPivot.localRotation = Quaternion.Slerp(headPivot.localRotation, Quaternion.Euler(leanX * 0.25f - 6f, 0f, 0f), w);
            armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(-30f - wpnX * 0.25f, 0f, -18f), w);
            foreL.localRotation = Quaternion.Slerp(foreL.localRotation, Quaternion.Euler(-26f, 0f, 0f), w);
            // 挥砍时人还在向前走：腿继续迈步，只让上身做劈砍，免得看起来像滑行
            float strikeStride = Mathf.Sin(walkPhase) * 20f;
            legL.localRotation = Quaternion.Slerp(legL.localRotation, Quaternion.Euler(-28f + strikeStride, 0f, -6f), w);
            legR.localRotation = Quaternion.Slerp(legR.localRotation, Quaternion.Euler(22f - strikeStride, 0f, 6f), w);
            return;
        }

        // 硬直：把刀横到胸前，左手在刀面上来回来回擦，头低下去看刀
        float r = recoverDur > 0f ? 1f - recoverTimer / recoverDur : 1f;
        float wipe = Mathf.Sin(r * Mathf.PI * 3f) * w;
        float hold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.10f, r))
                   * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.84f, 1f, r)));

        armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.Euler(-50f, 0f, 32f), hold);
        foreR.localRotation = Quaternion.Slerp(foreR.localRotation, Quaternion.Euler(-98f, 0f, 0f), hold);
        weaponPivot.localRotation = Quaternion.Slerp(weaponPivot.localRotation, weaponBaseRot * Quaternion.Euler(6f, 0f, -62f), hold);
        armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(-58f, 0f, -6f), hold);
        foreL.localRotation = Quaternion.Slerp(foreL.localRotation, Quaternion.Euler(-74f + wipe * 32f, 0f, wipe * 14f), hold);
        torsoPivot.localRotation = Quaternion.Slerp(torsoPivot.localRotation, Quaternion.Euler(19f + Mathf.Sin(r * Mathf.PI * 2f) * 1.5f, 0f, 0f), hold);
        headPivot.localRotation = Quaternion.Slerp(headPivot.localRotation, Quaternion.Euler(16f, Mathf.Sin(r * Mathf.PI * 2f) * 3f, 0f), hold);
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
