using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 逃生者的精细外观（partial）：连续曲面四肢、五根手指、带鞋带/鞋底的靴子、
/// 有开襟和褶皱的工装外套、软檐背包、有五官和头灯的头。
/// 骨架枢轴与 SurvivorRig.LateUpdate 的动画约定完全一致。
/// </summary>
public partial class SurvivorRig
{
    readonly List<Mesh> fineMeshes = new List<Mesh>();

    // =====================================================================
    // 材质 / 挂件
    // =====================================================================
    Material MatFine(Color c, ProcSurface surface, float gloss, float metallic, bool emissive)
    {
        string key = "fine_" + surface + "_" + c.r.ToString("F3") + "_" + c.g.ToString("F3") + "_" +
                     c.b.ToString("F3") + "_" + gloss.ToString("F2") + "_" + metallic.ToString("F2") +
                     (emissive ? "_e" : "");
        Material m;
        if (mats.TryGetValue(key, out m) && m != null) return m;

        m = new Material(Shader.Find("Standard"));
        m.name = "SurvivorFine_" + key;
        // 细贴图均值约 0.93，颜色略提亮补回来
        m.color = new Color(Mathf.Min(1f, c.r * 1.06f), Mathf.Min(1f, c.g * 1.06f), Mathf.Min(1f, c.b * 1.06f));
        m.SetFloat("_Glossiness", gloss);
        m.SetFloat("_Metallic", metallic);
        ProcTexture.Apply(m, surface, metallic > 0.4f ? 0.65f : 0.42f);
        // 自发光常开，染色反馈用 MaterialPropertyBlock 直接改 _EmissionColor
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emissive ? c * 1.35f : Color.black);
        mats[key] = m;
        return m;
    }

    Transform PartM(string name, Transform parent, Mesh mesh, Vector3 pos, Quaternion rot,
                    Color color, ProcSurface surface, float gloss = 0.18f, float metallic = 0f,
                    bool emissive = false)
    {
        if (mesh == null) return null;
        fineMeshes.Add(mesh);

        GameObject go = new GameObject(name);
        Transform t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        t.localRotation = rot;
        t.localScale = Vector3.one;

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;

        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = MatFine(color, surface, gloss, metallic, emissive);
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;

        tintRnd.Add(mr);
        tintBase.Add(color);
        return t;
    }

    Transform PartMParent(string name, Transform parent, Vector3 pos, Quaternion rot)
    {
        GameObject go = new GameObject(name);
        Transform t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        t.localRotation = rot;
        t.localScale = Vector3.one;
        return t;
    }

    void DestroyFineMeshes()
    {
        for (int i = 0; i < fineMeshes.Count; i++)
            if (fineMeshes[i] != null) Destroy(fineMeshes[i]);
        fineMeshes.Clear();
    }

    // =====================================================================
    // 几何小工具
    // =====================================================================
    Mesh Limb(Vector3[] pts, float[] radii, int sides, float squashZ, int smooth)
    {
        float[] rx = new float[pts.Length];
        float[] rz = new float[pts.Length];
        for (int i = 0; i < pts.Length; i++)
        {
            rx[i] = radii[i];
            rz[i] = radii[i] * squashZ;
        }
        return ProcMesh.Tube(pts, rx, rz, sides, true, true, smooth);
    }

    Mesh Limb(Vector3[] pts, float r0, float r1, int sides, float squashZ, int smooth)
    {
        float[] r = new float[pts.Length];
        for (int i = 0; i < pts.Length; i++)
            r[i] = Mathf.Lerp(r0, r1, i / (float)(pts.Length - 1));
        return Limb(pts, r, sides, squashZ, smooth);
    }

    Mesh BallAt(Vector3 radii, int lon, int lat)
    {
        return ProcMesh.Ball(radii, lon, lat);
    }

    Mesh BlockAt(Vector3 radii, float e, int lon, int lat)
    {
        return ProcMesh.Block(radii, e, lon, lat);
    }

    Mesh StripAt(Vector3[] pts, float[] widths, Vector3 face, float wave, float freq, int subdiv)
    {
        return ProcMesh.Ribbon(pts, widths, face, wave, freq, subdiv, true);
    }

    Mesh Ring360(float rx, float rz, float tubeR, float tubeZ, int seg)
    {
        return ProcMesh.Ring(rx, rz, tubeR, tubeZ, seg, 6, 360f);
    }

    static Vector3 V3(float x, float y, float z)
    {
        return new Vector3(x, y, z);
    }

    // =====================================================================
    // 腿与靴子
    // =====================================================================
    void BuildLegs()
    {
        // 髋 0.94 → 膝 0.54 → 踝 0.06 → 鞋底 0
        legL = Node("LegL", bodyRoot, V3(-0.095f, 0.94f, 0f));
        legL.localRotation = Quaternion.Euler(0f, 0f, -1.5f);
        BuildOneLeg(legL, true);

        legR = Node("LegR", bodyRoot, V3(0.095f, 0.94f, 0f));
        legR.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
        BuildOneLeg(legR, false);
    }

    void BuildOneLeg(Transform leg, bool left)
    {
        // 大腿：髋部略粗，往膝盖收，外侧带一点弧度，不再是直筒胶囊
        Mesh thigh = Limb(
            new Vector3[] { V3(0f, 0.02f, 0f), V3(0f, -0.12f, 0.008f), V3(0f, -0.30f, 0.004f), V3(0f, -0.40f, 0f) },
            new float[] { 0.083f, 0.078f, 0.067f, 0.060f }, 14, 0.94f, 3);
        PartM(left ? "ThighL" : "ThighR", leg, thigh, Vector3.zero, Quaternion.identity,
              C_PANTS, ProcSurface.Cloth, 0.10f);

        // 裤子的侧缝与膝盖后面的褶
        Mesh seam = StripAt(
            new Vector3[] { V3(0.004f, 0f, 0.052f), V3(0.006f, -0.18f, 0.058f), V3(0.004f, -0.36f, 0.048f) },
            new float[] { 0.012f, 0.010f, 0.008f }, Vector3.forward, 0.002f, 1.4f, 3);
        PartM("PantsSeam", leg, seam, Vector3.zero, Quaternion.identity,
              C_PANTS * 0.72f, ProcSurface.Cloth, 0.08f);

        // 膝盖处补一点体积，接缝不塌
        Mesh knee = BallAt(new Vector3(0.063f, 0.062f, 0.060f), 16, 12);
        PartM("Knee", leg, knee, V3(0f, -0.40f, 0.006f), Quaternion.identity,
              C_PANTS, ProcSurface.Cloth, 0.10f);

        Transform shin = Node(left ? "ShinL" : "ShinR", leg, V3(0f, -0.40f, 0f));
        if (left) shinL = shin; else shinR = shin;

        // 小腿：腓肠肌靠上鼓，踝前收
        Mesh calf = Limb(
            new Vector3[] { V3(0f, 0f, 0f), V3(0f, -0.10f, 0.012f), V3(0f, -0.28f, 0.004f), V3(0f, -0.46f, 0f) },
            new float[] { 0.061f, 0.059f, 0.046f, 0.038f }, 12, 0.95f, 3);
        PartM(left ? "CalfL" : "CalfR", shin, calf, Vector3.zero, Quaternion.identity,
              C_PANTS, ProcSurface.Cloth, 0.10f);

        // 外侧裤缝：一条压线，从膝到踝
        float ox = left ? -1f : 1f;
        Mesh sideSeam = ProcMesh.Tube(
            new Vector3[] { V3(ox * 0.060f, -0.02f, 0.004f), V3(ox * 0.055f, -0.20f, 0.006f), V3(ox * 0.046f, -0.42f, 0.004f) },
            new float[] { 0.0026f, 0.0024f, 0.0020f },
            new float[] { 0.0026f, 0.0024f, 0.0020f }, 6, true, true, 3);
        PartM("SideSeam", shin, sideSeam, Vector3.zero, Quaternion.identity,
              C_PANTS * 0.66f, ProcSurface.Cloth, 0.08f);

        // 裤脚堆在靴口上：一圈略外翻的布边
        Mesh cuff = Ring360(0.048f, 0.044f, 0.008f, 0.011f, 12);
        PartM("PantCuff", shin, cuff, V3(0f, -0.445f, 0f), Quaternion.identity,
              C_PANTS * 0.80f, ProcSurface.Cloth, 0.09f);

        Transform foot = Node(left ? "AnkleL" : "AnkleR", shin, V3(0f, -0.48f, 0f));
        if (left) footL = foot; else footR = foot;

        BuildBoot(foot);
    }

    void BuildBoot(Transform foot)
    {
        // 靴筒：包住脚踝，口沿外翻
        Mesh shaft = Limb(
            new Vector3[] { V3(0f, 0.085f, 0f), V3(0f, 0.02f, 0.006f), V3(0f, -0.03f, 0.012f) },
            new float[] { 0.056f, 0.053f, 0.058f }, 12, 0.96f, 2);
        PartM("BootShaft", foot, shaft, Vector3.zero, Quaternion.identity,
              C_BOOT, ProcSurface.Leather, 0.30f);

        // 靴身：前掌低、脚背高，超椭球做出圆润的鞋型
        Mesh upper = BlockAt(new Vector3(0.071f, 0.050f, 0.132f), 0.44f, 18, 12);
        PartM("BootUpper", foot, upper, V3(0f, -0.014f, 0.062f), Quaternion.identity,
              C_BOOT, ProcSurface.Leather, 0.32f);

        // 鞋头包边
        Mesh toe = BlockAt(new Vector3(0.064f, 0.036f, 0.034f), 0.55f, 16, 10);
        PartM("BootToe", foot, toe, V3(0f, -0.014f, 0.184f), Quaternion.identity,
              C_BOOT * 1.18f, ProcSurface.Leather, 0.36f);

        // 鞋底：前后各一块，中间略收，走路时能看出鞋底的厚度
        Mesh soleF = BlockAt(new Vector3(0.073f, 0.014f, 0.105f), 0.30f, 14, 8);
        PartM("SoleFront", foot, soleF, V3(0f, -0.060f, 0.095f), Quaternion.identity,
              new Color(0.05f, 0.05f, 0.055f), ProcSurface.Leather, 0.12f);
        Mesh soleB = BlockAt(new Vector3(0.066f, 0.016f, 0.060f), 0.30f, 14, 8);
        PartM("SoleBack", foot, soleB, V3(0f, -0.058f, -0.030f), Quaternion.identity,
              new Color(0.05f, 0.05f, 0.055f), ProcSurface.Leather, 0.12f);

        // 鞋底齿：四道横向防滑纹
        for (int i = 0; i < 4; i++)
        {
            Mesh tread = BlockAt(new Vector3(0.066f, 0.007f, 0.010f), 0.30f, 10, 8);
            PartM("Tread" + i, foot, tread, V3(0f, -0.070f, 0.030f + i * 0.030f), Quaternion.identity,
                  new Color(0.035f, 0.035f, 0.040f), ProcSurface.Leather, 0.10f);
        }

        // 后跟襻
        Mesh heel = BlockAt(new Vector3(0.056f, 0.040f, 0.016f), 0.4f, 12, 8);
        PartM("HeelTab", foot, heel, V3(0f, 0.026f, -0.062f), Quaternion.identity,
              C_BOOT * 1.25f, ProcSurface.Leather, 0.28f);

        // 鞋舌
        Mesh tongue = BlockAt(new Vector3(0.044f, 0.016f, 0.040f), 0.55f, 12, 8);
        PartM("Tongue", foot, tongue, V3(0f, 0.038f, 0.058f), Quaternion.Euler(-16f, 0f, 0f),
              C_BOOT * 1.12f, ProcSurface.Leather, 0.25f);

        // 三道鞋带：横跨脚背，带一点弧度
        for (int i = 0; i < 3; i++)
        {
            float z = 0.030f + i * 0.032f;
            float y = 0.034f - i * 0.006f;
            Mesh lace = StripAt(
                new Vector3[] { V3(-0.048f, y, z), V3(0f, y + 0.010f, z + 0.002f), V3(0.048f, y, z) },
                new float[] { 0.009f, 0.010f, 0.009f }, Vector3.up, 0.002f, 1f, 3);
            PartM("Lace", foot, lace, Vector3.zero, Quaternion.identity,
                  new Color(0.62f, 0.50f, 0.32f), ProcSurface.Cloth, 0.14f);
        }

        // 鞋带两端的金属扣眼
        for (int i = 0; i < 3; i++)
        {
            float z = 0.030f + i * 0.032f;
            Mesh eye = BallAt(new Vector3(0.008f, 0.008f, 0.006f), 10, 8);
            PartM("EyeletL", foot, eye, V3(-0.049f, 0.038f - i * 0.006f, z), Quaternion.identity,
                  new Color(0.55f, 0.50f, 0.40f), ProcSurface.Metal, 0.55f, 0.75f);
            Mesh eye2 = BallAt(new Vector3(0.008f, 0.008f, 0.006f), 10, 8);
            PartM("EyeletR", foot, eye2, V3(0.049f, 0.038f - i * 0.006f, z), Quaternion.identity,
                  new Color(0.55f, 0.50f, 0.40f), ProcSurface.Metal, 0.55f, 0.75f);
        }
    }

    // =====================================================================
    // 躯干与外套
    // =====================================================================
    void BuildTorso()
    {
        torsoPivot = Node("TorsoPivot", bodyRoot, V3(0f, 1.00f, 0f));

        // 骨盆：裤腰包住胯，侧面比正面略宽
        Mesh pelvis = BallAt(new Vector3(0.152f, 0.126f, 0.126f), 20, 14);
        PartM("Pelvis", torsoPivot, pelvis, V3(0f, -0.030f, 0f), Quaternion.identity,
              C_PANTS, ProcSurface.Cloth, 0.10f);

        // 躯干外壳（外套主体）：腰收、胸鼓、肩塌，连续曲面
        Mesh coat = Limb(
            new Vector3[] {
                V3(0f, -0.055f, 0f), V3(0f, 0.055f, 0.004f), V3(0f, 0.20f, 0.012f),
                V3(0f, 0.33f, 0.010f), V3(0f, 0.415f, 0.006f), V3(0f, 0.452f, 0f)
            },
            new float[] { 0.158f, 0.163f, 0.176f, 0.194f, 0.200f, 0.150f },
            20, 0.73f, 4);
        PartM("Coat", torsoPivot, coat, Vector3.zero, Quaternion.identity,
              C_JACKET, ProcSurface.Cloth, 0.10f);

        // 外套下摆：稍微外翻，站姿和走动时都有布料的重量感
        Mesh hem = ProcMesh.Ring(0.166f, 0.126f, 0.012f, 0.020f, 26, 7, 360f);
        PartM("CoatHem", torsoPivot, hem, V3(0f, -0.052f, 0f), Quaternion.identity,
              C_JACKET_DARK, ProcSurface.Cloth, 0.10f);

        // 下摆明线：两道嵌线，布料的收边
        for (int i = 0; i < 2; i++)
        {
            Mesh stitch = ProcMesh.Ring(0.167f + i * 0.002f, 0.127f + i * 0.002f, 0.0022f, 0.0030f, 26, 5, 360f);
            PartM("HemStitch" + i, torsoPivot, stitch, V3(0f, -0.040f - i * 0.014f, 0f), Quaternion.identity,
                  C_JACKET_DARK * 0.86f, ProcSurface.Cloth, 0.10f);
        }

        // 开襟：前中线两侧各一条略深的压边，从领口斜到腹部
        for (int s = -1; s <= 1; s += 2)
        {
            Mesh lapel = ProcMesh.Tube(
                new Vector3[] { V3(s * 0.030f, 0.452f, 0.118f), V3(s * 0.024f, 0.30f, 0.138f),
                                V3(s * 0.020f, 0.12f, 0.130f), V3(s * 0.018f, -0.02f, 0.120f) },
                new float[] { 0.0042f, 0.0048f, 0.0048f, 0.0042f },
                new float[] { 0.0042f, 0.0048f, 0.0048f, 0.0042f }, 8, true, true, 3);
            PartM("Lapel", torsoPivot, lapel, Vector3.zero, Quaternion.identity,
                  C_JACKET * 0.82f, ProcSurface.Cloth, 0.11f);
        }

        // 拉链：金属细链，末端一个拉头
        Mesh zip = ProcMesh.Tube(
            new Vector3[] { V3(0f, -0.020f, 0.121f), V3(0f, 0.14f, 0.134f), V3(0f, 0.31f, 0.146f),
                            V3(0f, 0.445f, 0.138f) },
            new float[] { 0.005f, 0.005f, 0.005f, 0.004f },
            new float[] { 0.005f, 0.005f, 0.005f, 0.004f }, 7, true, true, 3);
        PartM("Zipper", torsoPivot, zip, Vector3.zero, Quaternion.identity,
              new Color(0.42f, 0.40f, 0.36f), ProcSurface.Metal, 0.55f, 0.65f);
        Mesh pull = BlockAt(new Vector3(0.012f, 0.020f, 0.008f), 0.35f, 10, 8);
        PartM("ZipperPull", torsoPivot, pull, V3(0f, 0.462f, 0.140f), Quaternion.identity,
              new Color(0.50f, 0.46f, 0.40f), ProcSurface.Metal, 0.60f, 0.70f);

        // 胸袋：左右各一，带小袋盖
        for (int s = -1; s <= 1; s += 2)
        {
            Mesh pocket = BlockAt(new Vector3(0.052f, 0.046f, 0.016f), 0.45f, 14, 10);
            PartM("Pocket", torsoPivot, pocket, V3(s * 0.112f, 0.115f, 0.122f),
                  Quaternion.Euler(0f, s * -8f, 0f), C_JACKET_DARK, ProcSurface.Cloth, 0.10f);

            Mesh flap = BlockAt(new Vector3(0.054f, 0.014f, 0.010f), 0.45f, 12, 8);
            PartM("PocketFlap", torsoPivot, flap, V3(s * 0.112f, 0.150f, 0.124f),
                  Quaternion.Euler(8f, s * -8f, 0f), C_JACKET, ProcSurface.Cloth, 0.12f);
        }

        // 腰带：深色皮革 + 金属扣
        Mesh belt = ProcMesh.Ring(0.160f, 0.121f, 0.010f, 0.016f, 26, 6, 360f);
        PartM("Belt", torsoPivot, belt, V3(0f, 0.005f, 0f), Quaternion.identity,
              new Color(0.20f, 0.14f, 0.09f), ProcSurface.Leather, 0.28f);
        Mesh buckle = BlockAt(new Vector3(0.026f, 0.022f, 0.008f), 0.35f, 10, 8);
        PartM("Buckle", torsoPivot, buckle, V3(0f, 0.005f, 0.128f), Quaternion.identity,
              new Color(0.62f, 0.55f, 0.40f), ProcSurface.Metal, 0.6f, 0.75f);

        // 领口：立领压住脖子根
        Mesh collar = ProcMesh.Ring(0.118f, 0.098f, 0.014f, 0.030f, 22, 7, 360f);
        PartM("Collar", torsoPivot, collar, V3(0f, 0.470f, 0.004f), Quaternion.identity,
              C_JACKET_DARK, ProcSurface.Cloth, 0.10f);

        // 兜帽：堆在后颈，正面看不到，背面像一团软布
        Mesh hood = BlockAt(new Vector3(0.132f, 0.082f, 0.086f), 0.52f, 16, 12);
        PartM("Hood", torsoPivot, hood, V3(0f, 0.440f, -0.130f), Quaternion.Euler(12f, 0f, 0f),
              C_JACKET_DARK, ProcSurface.Cloth, 0.10f);

        // 外套背面的横向褶：弯腰/疲劳时不会是一块平板
        for (int i = 0; i < 2; i++)
        {
            Mesh fold = StripAt(
                new Vector3[] { V3(-0.115f, 0.26f - i * 0.075f, -0.118f), V3(0f, 0.245f - i * 0.075f, -0.132f),
                                V3(0.115f, 0.26f - i * 0.075f, -0.118f) },
                new float[] { 0.012f, 0.016f, 0.012f }, Vector3.back, 0.003f, 1.5f, 3);
            PartM("CoatFold", torsoPivot, fold, Vector3.zero, Quaternion.identity,
                  C_JACKET_DARK * 0.9f, ProcSurface.Cloth, 0.09f);
        }
    }

    // =====================================================================
    // 手臂与手
    // =====================================================================
    void BuildArms()
    {
        // 肩 0.43（torso 局部）→ 肘 -0.28 → 腕 -0.26（前臂局部）
        armL = Node("ArmL", torsoPivot, V3(-0.203f, 0.43f, 0f));
        armL.localRotation = Quaternion.Euler(0f, 0f, -4f);
        BuildOneArm(armL, true, 1f);

        armR = Node("ArmR", torsoPivot, V3(0.203f, 0.43f, 0f));
        armR.localRotation = Quaternion.Euler(0f, 0f, 4f);
        BuildOneArm(armR, false, -1f);
    }

    void BuildOneArm(Transform arm, bool left, float inner)
    {
        // 肩三角肌：球体埋进外套里，只露一个圆肩
        // 肩三角肌：收小，埋进外套肩头，只露一个圆肩
        Mesh deltoid = BallAt(new Vector3(0.062f, 0.058f, 0.062f), 18, 14);
        PartM(left ? "ShoulderL" : "ShoulderR", arm, deltoid, V3(0f, -0.036f, 0f), Quaternion.identity,
              C_JACKET, ProcSurface.Cloth, 0.10f);

        // 上臂：从肩头到肘，外侧略鼓
        Mesh upper = Limb(
            new Vector3[] { V3(0f, 0.030f, 0f), V3(0f, -0.075f, 0.006f), V3(0f, -0.20f, 0.004f), V3(0f, -0.275f, 0f) },
            new float[] { 0.070f, 0.063f, 0.053f, 0.047f }, 12, 0.96f, 3);
        PartM(left ? "UpperArmL" : "UpperArmR", arm, upper, Vector3.zero, Quaternion.identity,
              C_JACKET_DARK, ProcSurface.Cloth, 0.10f);

        // 肩缝：袖山一道压线
        Mesh shoulderLine = ProcMesh.Tube(
            new Vector3[] { V3(-0.060f, 0.052f, -0.028f), V3(0f, 0.070f, 0.006f), V3(0.060f, 0.052f, -0.028f) },
            new float[] { 0.004f, 0.005f, 0.004f }, new float[] { 0.004f, 0.005f, 0.004f }, 6, true, true, 3);
        PartM("ShoulderLine", arm, shoulderLine, Vector3.zero, Quaternion.identity,
              C_JACKET_DARK, ProcSurface.Cloth, 0.10f);

        Transform fore = Node(left ? "ForearmL" : "ForearmR", arm, V3(0f, -0.28f, 0f));
        if (left) foreL = fore; else foreR = fore;

        // 前臂：肘部粗、腕部细，袖子在腕口收住
        Mesh lower = Limb(
            new Vector3[] { V3(0f, 0f, 0f), V3(0f, -0.08f, 0.008f), V3(0f, -0.18f, 0.006f), V3(0f, -0.245f, 0f) },
            new float[] { 0.060f, 0.056f, 0.046f, 0.040f }, 12, 0.95f, 3);
        PartM(left ? "ForearmL" : "ForearmR", fore, lower, Vector3.zero, Quaternion.identity,
              C_JACKET_DARK, ProcSurface.Cloth, 0.11f);

        // 袖口：一圈厚布边，露出一截手腕
        Mesh cuff = Ring360(0.041f, 0.039f, 0.009f, 0.012f, 12);
        PartM("Cuff", fore, cuff, V3(0f, -0.238f, 0f), Quaternion.identity,
              C_JACKET, ProcSurface.Cloth, 0.12f);

        // 肘后褶皱：一条短布条，弯曲时不会穿帮
        Mesh elbowFold = StripAt(
            new Vector3[] { V3(-0.045f, -0.010f, -0.038f), V3(0f, -0.030f, -0.048f), V3(0.045f, -0.010f, -0.038f) },
            new float[] { 0.012f, 0.016f, 0.012f }, Vector3.back, 0.002f, 1f, 3);
        PartM("ElbowFold", fore, elbowFold, Vector3.zero, Quaternion.identity,
              C_JACKET_DARK * 0.9f, ProcSurface.Cloth, 0.10f);

        BuildHand(fore, inner);
    }

    void BuildHand(Transform fore, float inner)
    {
        // 手腕：从袖口里露出来的一小段皮肤
        Mesh wrist = Limb(
            new Vector3[] { V3(0f, -0.238f, 0f), V3(0f, -0.266f, 0.002f) },
            new float[] { 0.033f, 0.031f }, 10, 0.92f, 1);
        PartM("Wrist", fore, wrist, Vector3.zero, Quaternion.identity,
              C_SKIN, ProcSurface.Skin, 0.30f);

        // 手掌：宽扁、掌心微微内收
        Mesh palm = BlockAt(new Vector3(0.046f, 0.057f, 0.026f), 0.50f, 16, 12);
        PartM("Palm", fore, palm, V3(0f, -0.302f, 0.004f), Quaternion.identity,
              C_SKIN, ProcSurface.Skin, 0.32f);

        // 手背的掌骨起伏：一条浅沟
        Mesh back = StripAt(
            new Vector3[] { V3(-0.026f, -0.272f, -0.018f), V3(0f, -0.268f, -0.021f), V3(0.026f, -0.272f, -0.018f) },
            new float[] { 0.005f, 0.006f, 0.005f }, Vector3.back, 0.001f, 1f, 3);
        PartM("HandBack", fore, back, Vector3.zero, Quaternion.identity,
              C_SKIN * 0.86f, ProcSurface.Skin, 0.30f);

        // 四根手指：根在掌根，向前微弯，指节略涨
        float[] xs = { -0.0240f, -0.0080f, 0.0080f, 0.0240f };
        float[] lens = { 0.039f, 0.045f, 0.042f, 0.033f };
        for (int i = 0; i < 4; i++)
        {
            float x = xs[i];
            float L = lens[i];
            float y0 = -0.346f;
            Vector3[] pts = {
                V3(x, y0, 0.006f),
                V3(x, y0 - L * 0.36f, 0.012f),
                V3(x, y0 - L * 0.72f, 0.016f),
                V3(x, y0 - L * 0.97f, 0.010f)
            };
            float r = 0.0128f - i * 0.0008f;
            Mesh finger = Limb(pts, new float[] { r, r * 0.96f, r * 0.82f, r * 0.62f }, 8, 0.92f, 3);
            PartM("Finger", fore, finger, Vector3.zero, Quaternion.identity,
                  C_SKIN, ProcSurface.Skin, 0.32f);

            // 两个指节球，让手指不是一根光滑的香肠
            Mesh knuckle = BallAt(new Vector3(0.010f, 0.009f, 0.010f), 10, 8);
            PartM("Knuckle", fore, knuckle, V3(x, y0 - L * 0.36f, 0.012f), Quaternion.identity,
                  C_SKIN * 0.94f, ProcSurface.Skin, 0.33f);
            Mesh knuckle2 = BallAt(new Vector3(0.0085f, 0.008f, 0.0085f), 10, 8);
            PartM("Knuckle", fore, knuckle2, V3(x, y0 - L * 0.72f, 0.016f), Quaternion.identity,
                  C_SKIN * 0.94f, ProcSurface.Skin, 0.33f);

            // 指甲
            Mesh nail = BlockAt(new Vector3(0.005f, 0.0065f, 0.002f), 0.45f, 8, 6);
            PartM("Nail", fore, nail, V3(x, y0 - L * 0.90f, 0.022f), Quaternion.Euler(14f, 0f, 0f),
                  new Color(0.90f, 0.76f, 0.70f), ProcSurface.Plain, 0.42f);
        }

        // 拇指：从掌侧伸出来，斜向前下方，和四指分开
        Vector3[] thumbPts = {
            V3(inner * 0.034f, -0.286f, 0.008f),
            V3(inner * 0.046f, -0.312f, 0.024f),
            V3(inner * 0.044f, -0.338f, 0.040f),
            V3(inner * 0.038f, -0.352f, 0.046f)
        };
        Mesh thumb = Limb(thumbPts, new float[] { 0.011f, 0.0105f, 0.0092f, 0.0068f }, 8, 0.92f, 3);
        PartM("Thumb", fore, thumb, Vector3.zero, Quaternion.identity,
              C_SKIN, ProcSurface.Skin, 0.32f);
        Mesh thumbJ = BallAt(new Vector3(0.011f, 0.010f, 0.011f), 10, 8);
        PartM("ThumbJoint", fore, thumbJ, V3(inner * 0.046f, -0.312f, 0.024f), Quaternion.identity,
              C_SKIN * 0.95f, ProcSurface.Skin, 0.32f);
        Mesh thumbNail = BlockAt(new Vector3(0.006f, 0.007f, 0.002f), 0.45f, 8, 6);
        PartM("ThumbNail", fore, thumbNail, V3(inner * 0.038f, -0.349f, 0.049f),
              Quaternion.Euler(40f, 0f, 0f), new Color(0.90f, 0.76f, 0.70f), ProcSurface.Plain, 0.42f);
    }

    // =====================================================================
    // 头
    // =====================================================================
    void BuildHead()
    {
        headPivot = Node("HeadPivot", torsoPivot, V3(0f, 0.462f, 0f));

        // 脖子：短而粗，领口包住根
        Mesh neck = Limb(
            new Vector3[] { V3(0f, 0.446f, 0.002f), V3(0f, 0.484f, 0.004f), V3(0f, 0.514f, 0.002f) },
            new float[] { 0.066f, 0.062f, 0.058f }, 18, 0.94f, 2);
        PartM("Neck", torsoPivot, neck, Vector3.zero, Quaternion.identity,
              new Color(0.70f, 0.50f, 0.38f), ProcSurface.Skin, 0.34f);

        // 头：一整块颅骨。额头微后倾、太阳穴收、颧骨外扩、下颌收成下巴
        const float rx = 0.122f, ry = 0.132f, rz = 0.126f;
        Mesh head = ProcMesh.Ball(new Vector3(rx, ry, rz), 40, 32, u =>
        {
            float ax = Mathf.Abs(u.x);
            float sx = u.x >= 0f ? 1f : -1f;
            float px = u.x * rx, py = u.y * ry, pz = u.z * rz;

            // 额头：上三分之一略扁，前额后倾
            float forehead = Mathf.Clamp01((u.y - 0.20f) / 0.80f);
            py -= forehead * 0.014f;
            pz -= forehead * Mathf.Clamp01(u.z) * 0.026f;

            // 太阳穴：上方两侧收窄
            float temple = Mathf.Clamp01((0.42f - Mathf.Abs(u.y - 0.24f)) / 0.26f) * Mathf.Clamp01((ax - 0.52f) / 0.48f);
            px -= sx * temple * 0.010f;

            // 鼻梁：面部中线自上而下前推，做出挺起的鼻背
            float nx = Mathf.Exp(-Mathf.Pow(u.x / 0.15f, 2f));
            float ny = Mathf.Exp(-Mathf.Pow((u.y - 0.20f) / 0.30f, 2f));
            float nose = nx * ny * Mathf.Clamp01(u.z * 1.7f);
            pz += nose * 0.030f;

            // 颧骨：眼下外扩
            float cheek = Mathf.Exp(-Mathf.Pow((u.y - 0.02f) / 0.20f, 2f)) * Mathf.Clamp01((ax - 0.32f) / 0.68f) * Mathf.Clamp01(u.z * 1.9f);
            px += sx * cheek * 0.012f;
            pz += cheek * 0.007f;

            // 面颊：鼻翼两侧内凹，让颧骨显出来
            float hollow = Mathf.Exp(-Mathf.Pow((ax - 0.50f) / 0.16f, 2f)) * Mathf.Exp(-Mathf.Pow((u.y + 0.14f) / 0.16f, 2f)) * Mathf.Clamp01(u.z);
            pz -= hollow * 0.010f;

            // 下颌：下三分之一收窄，略收短
            float jaw = Mathf.Clamp01((-0.16f - u.y) / 0.84f);
            px *= 1f - jaw * 0.32f;
            py += jaw * 0.012f;

            // 下巴：轻微前凸、略收圆
            float chin = Mathf.Exp(-Mathf.Pow((u.y + 0.80f) / 0.18f, 2f)) * Mathf.Clamp01((u.z - 0.10f) / 0.90f);
            pz += chin * 0.012f;
            px *= 1f - chin * 0.08f;

            // 后脑：饱满
            float occ = Mathf.Clamp01((-u.z - 0.22f) / 0.78f);
            pz -= occ * 0.008f;

            // 眼窝：眼位处往里压
            float ex = Mathf.Abs(ax - 0.385f);
            float ey = Mathf.Abs(u.y - 0.155f);
            float pit = Mathf.Clamp01(1f - (ex * ex + ey * ey) / 0.020f) * Mathf.Clamp01(u.z * 1.25f);
            pz -= pit * 0.032f;

            // 眉弓：眼窝上方横向凸起
            float browBand = Mathf.Exp(-Mathf.Pow((u.y - 0.34f) / 0.09f, 2f)) * Mathf.Clamp01((ax - 0.08f) / 0.52f) * Mathf.Clamp01(u.z * 1.3f);
            pz += browBand * 0.011f;

            return new Vector3(px, py, pz);
        });
        PartM("Head", headPivot, head, V3(0f, 0.160f, 0.002f), Quaternion.identity,
              C_SKIN, ProcSurface.Skin, 0.32f);

        // 耳朵：叶片状，略微外翻
        for (int s = -1; s <= 1; s += 2)
        {
            Mesh ear = BallAt(new Vector3(0.0080f, 0.0205f, 0.0145f), 14, 12);
            PartM("Ear", headPivot, ear, V3(s * 0.1145f, 0.174f, -0.012f),
                  Quaternion.Euler(0f, s * -6f, s * -9f), C_SKIN * 0.97f, ProcSurface.Skin, 0.30f);
            Mesh earHole = BallAt(new Vector3(0.0032f, 0.0095f, 0.0062f), 10, 8);
            PartM("EarHole", headPivot, earHole, V3(s * 0.1155f, 0.176f, -0.002f), Quaternion.identity,
                  C_SKIN * 0.84f, ProcSurface.Skin, 0.24f);
        }

        // 眼睛：压在眼窝里，眼白薄片、虹膜与瞳孔贴面
        for (int s = -1; s <= 1; s += 2)
        {
            Mesh white = BallAt(new Vector3(0.0128f, 0.0096f, 0.0060f), 18, 14);
            PartM("EyeWhite", headPivot, white, V3(s * 0.047f, 0.1805f, 0.0980f), Quaternion.identity,
                  new Color(0.88f, 0.86f, 0.82f), ProcSurface.Plain, 0.30f);

            Mesh iris = BallAt(new Vector3(0.0068f, 0.0074f, 0.0030f), 14, 10);
            PartM("Iris", headPivot, iris, V3(s * 0.0465f, 0.1798f, 0.1010f), Quaternion.identity,
                  new Color(0.27f, 0.17f, 0.10f), ProcSurface.Plain, 0.55f);

            Mesh pupil = BallAt(new Vector3(0.0034f, 0.0040f, 0.0018f), 10, 8);
            PartM("Pupil", headPivot, pupil, V3(s * 0.0465f, 0.1798f, 0.1046f), Quaternion.identity,
                  C_EYE, ProcSurface.Plain, 0.60f);

            Mesh glint = BallAt(new Vector3(0.0013f, 0.0013f, 0.0009f), 8, 6);
            PartM("EyeGlint", headPivot, glint, V3(s * 0.0465f - 0.0020f, 0.1828f, 0.1052f), Quaternion.identity,
                  Color.white, ProcSurface.Plain, 0.80f, 0f, true);

            // 上眼睑：压住眼白上缘，眼睛才不是一块贴片
            Mesh lid = StripAt(
                new Vector3[] { V3(s * 0.0325f, 0.1872f, 0.1005f), V3(s * 0.047f, 0.1892f, 0.1045f),
                                V3(s * 0.0615f, 0.1862f, 0.0985f) },
                new float[] { 0.0046f, 0.0058f, 0.0042f }, Vector3.forward, 0f, 1f, 4);
            PartM("UpperLid", headPivot, lid, Vector3.zero, Quaternion.identity,
                  C_SKIN * 0.93f, ProcSurface.Skin, 0.30f);

            // 下眼睑：一条浅弧的眼袋
            Mesh lidLo = StripAt(
                new Vector3[] { V3(s * 0.0355f, 0.1725f, 0.097f), V3(s * 0.047f, 0.1715f, 0.101f),
                                V3(s * 0.0585f, 0.1725f, 0.095f) },
                new float[] { 0.0030f, 0.0038f, 0.0028f }, Vector3.forward, 0f, 1f, 4);
            PartM("LowerLid", headPivot, lidLo, Vector3.zero, Quaternion.identity,
                  C_SKIN * 0.88f, ProcSurface.Skin, 0.28f);

        }

        // 眉毛：顺着眉弓的短弧
        for (int s = -1; s <= 1; s += 2)
        {
            Mesh brow = StripAt(
                new Vector3[] { V3(s * 0.020f, 0.2125f, 0.110f), V3(s * 0.044f, 0.2165f, 0.112f),
                                V3(s * 0.066f, 0.2105f, 0.105f) },
                new float[] { 0.0044f, 0.0058f, 0.0038f }, Vector3.forward, 0.001f, 1f, 4);
            PartM("Brow", headPivot, brow, Vector3.zero, Quaternion.identity,
                  C_HAIR, ProcSurface.Hair, 0.18f);
        }

        // 鼻子：从眉间落下来的鼻梁 + 鼻头 + 两翼
        Mesh noseBridge = Limb(
            new Vector3[] { V3(0f, 0.188f, 0.108f), V3(0f, 0.174f, 0.120f), V3(0f, 0.160f, 0.132f) },
            new float[] { 0.0092f, 0.0120f, 0.0144f }, 14, 0.95f, 2);
        PartM("NoseBridge", headPivot, noseBridge, Vector3.zero, Quaternion.identity,
              C_SKIN * 1.01f, ProcSurface.Skin, 0.32f);
        Mesh noseTip = BallAt(new Vector3(0.0150f, 0.0095f, 0.0100f), 16, 12);
        PartM("Nose", headPivot, noseTip, V3(0f, 0.1428f, 0.1352f), Quaternion.identity,
              C_SKIN * 1.02f, ProcSurface.Skin, 0.33f);
        for (int s = -1; s <= 1; s += 2)
        {
            Mesh wing = BallAt(new Vector3(0.0056f, 0.0044f, 0.0054f), 12, 10);
            PartM("NoseWing", headPivot, wing, V3(s * 0.0152f, 0.1394f, 0.1258f), Quaternion.identity,
                  C_SKIN * 0.98f, ProcSurface.Skin, 0.30f);
            Mesh nostril = BallAt(new Vector3(0.0030f, 0.0026f, 0.0026f), 10, 8);
            PartM("Nostril", headPivot, nostril, V3(s * 0.0104f, 0.1382f, 0.1320f), Quaternion.identity,
                  C_SKIN * 0.70f, ProcSurface.Skin, 0.24f);
        }

        // 嘴：上下唇 + 唇缝
        Mesh lipUp = StripAt(
            new Vector3[] { V3(-0.0270f, 0.1268f, 0.1212f), V3(0f, 0.1292f, 0.1292f), V3(0.0270f, 0.1268f, 0.1212f) },
            new float[] { 0.0036f, 0.0044f, 0.0036f }, Vector3.forward, 0f, 1f, 4);
        PartM("LipUp", headPivot, lipUp, Vector3.zero, Quaternion.identity,
              new Color(0.70f, 0.45f, 0.40f), ProcSurface.Skin, 0.30f);
        Mesh lipLo = StripAt(
            new Vector3[] { V3(-0.0250f, 0.1130f, 0.1208f), V3(0f, 0.1108f, 0.1272f), V3(0.0250f, 0.1130f, 0.1208f) },
            new float[] { 0.0034f, 0.0042f, 0.0034f }, Vector3.forward, 0f, 1f, 4);
        PartM("LipLow", headPivot, lipLo, Vector3.zero, Quaternion.identity,
              new Color(0.72f, 0.47f, 0.42f), ProcSurface.Skin, 0.30f);
        Mesh mouthLine = StripAt(
            new Vector3[] { V3(-0.0215f, 0.1196f, 0.1242f), V3(0f, 0.1190f, 0.1310f), V3(0.0215f, 0.1196f, 0.1242f) },
            new float[] { 0.0018f, 0.0024f, 0.0018f }, Vector3.forward, 0f, 1f, 4);
        PartM("MouthLine", headPivot, mouthLine, Vector3.zero, Quaternion.identity,
              new Color(0.34f, 0.20f, 0.18f), ProcSurface.Skin, 0.24f);

        // 头发：只留一撮压在颅顶的短发，不再包住整颗头
        Mesh hair = ProcMesh.Ball(new Vector3(0.106f, 0.038f, 0.106f), 32, 24);
        PartM("Hair", headPivot, hair, V3(0f, 0.258f, -0.004f), Quaternion.identity,
              C_HAIR, ProcSurface.Hair, 0.20f);

        // 一缕斜刘海
        Mesh fringe = StripAt(
            new Vector3[] { V3(-0.054f, 0.232f, 0.104f), V3(-0.010f, 0.240f, 0.116f), V3(0.040f, 0.236f, 0.106f) },
            new float[] { 0.012f, 0.017f, 0.010f }, Vector3.forward, 0.004f, 2.2f, 5);
        PartM("Fringe", headPivot, fringe, Vector3.zero, Quaternion.identity,
              C_HAIR, ProcSurface.Hair, 0.22f);

        // 鬓角
        for (int s = -1; s <= 1; s += 2)
        {
            Mesh side = BlockAt(new Vector3(0.006f, 0.018f, 0.010f), 0.62f, 10, 8);
            PartM("Sideburn", headPivot, side, V3(s * 0.116f, 0.196f, 0.020f),
                  Quaternion.Euler(0f, s * 12f, 0f), C_HAIR, ProcSurface.Hair, 0.20f);
        }

        // 头灯绑带
        Mesh band = ProcMesh.Ring(0.118f, 0.112f, 0.004f, 0.008f, 28, 6, 360f);
        PartM("LampBand", headPivot, band, V3(0f, 0.232f, -0.004f), Quaternion.Euler(6f, 0f, 0f),
              C_JACKET_DARK, ProcSurface.Leather, 0.22f);

        Mesh lampBase = BlockAt(new Vector3(0.026f, 0.016f, 0.012f), 0.40f, 12, 8);
        PartM("LampBase", headPivot, lampBase, V3(0f, 0.232f, 0.120f), Quaternion.Euler(-8f, 0f, 0f),
              C_JACKET_DARK, ProcSurface.Leather, 0.24f);
        Mesh lamp = BallAt(new Vector3(0.018f, 0.011f, 0.008f), 14, 10);
        PartM("Lamp", headPivot, lamp, V3(0f, 0.232f, 0.130f), Quaternion.Euler(-8f, 0f, 0f),
              C_ACCENT, ProcSurface.Plain, 0.55f, 0f, true);
    }

    // =====================================================================
    // 背包
    // =====================================================================
    void BuildPack()
    {
        // 主包：圆角方包，贴在后背
        Mesh body = BlockAt(new Vector3(0.132f, 0.168f, 0.082f), 0.52f, 20, 14);
        PartM("Backpack", torsoPivot, body, V3(0f, 0.258f, -0.240f), Quaternion.identity,
              C_PACK, ProcSurface.Cloth, 0.14f);

        // 顶部翻盖：向前压住包口
        Mesh flap = BlockAt(new Vector3(0.128f, 0.040f, 0.088f), 0.48f, 18, 10);
        PartM("PackFlap", torsoPivot, flap, V3(0f, 0.402f, -0.238f), Quaternion.Euler(-6f, 0f, 0f),
              C_PACK_DARK, ProcSurface.Leather, 0.24f);

        // 侧面两个小袋
        for (int s = -1; s <= 1; s += 2)
        {
            Mesh side = BlockAt(new Vector3(0.036f, 0.078f, 0.052f), 0.45f, 14, 10);
            PartM("PackSide", torsoPivot, side, V3(s * 0.142f, 0.225f, -0.238f), Quaternion.identity,
                  C_PACK_DARK, ProcSurface.Cloth, 0.13f);
        }

        // 背面反光条（沿包背中线）：银灰不发光，手电扫过才亮
        Mesh light = BlockAt(new Vector3(0.030f, 0.070f, 0.006f), 0.35f, 12, 10);
        PartM("PackLight", torsoPivot, light, V3(0f, 0.270f, -0.324f), Quaternion.identity,
              C_REFLECT, ProcSurface.Metal, 0.42f, 0.55f);

        // 横向压缩带 + 金属扣
        for (int i = 0; i < 2; i++)
        {
            float y = 0.318f - i * 0.115f;
            Mesh strap = StripAt(
                new Vector3[] { V3(-0.130f, y, -0.238f), V3(0f, y + 0.006f, -0.330f), V3(0.130f, y, -0.238f) },
                new float[] { 0.020f, 0.024f, 0.020f }, Vector3.back, 0.002f, 1f, 3);
            PartM("PackStrap", torsoPivot, strap, Vector3.zero, Quaternion.identity,
                  C_STRAP, ProcSurface.Leather, 0.22f);

            Mesh buckle = BlockAt(new Vector3(0.020f, 0.018f, 0.008f), 0.35f, 10, 8);
            PartM("PackBuckle", torsoPivot, buckle, V3(0f, y + 0.004f, -0.336f), Quaternion.identity,
                  new Color(0.58f, 0.52f, 0.38f), ProcSurface.Metal, 0.55f, 0.72f);
        }

        // 双肩带：从包顶绕过肩，落到胸前
        for (int s = -1; s <= 1; s += 2)
        {
            Mesh strap = StripAt(
                new Vector3[] {
                    V3(s * 0.092f, 0.425f, -0.210f), V3(s * 0.130f, 0.452f, -0.090f),
                    V3(s * 0.118f, 0.395f, 0.060f), V3(s * 0.100f, 0.245f, 0.118f),
                    V3(s * 0.078f, 0.120f, 0.126f)
                },
                new float[] { 0.038f, 0.042f, 0.040f, 0.036f, 0.032f },
                Vector3.up, 0.003f, 1.4f, 4);
            PartM("ShoulderStrap", torsoPivot, strap, Vector3.zero, Quaternion.identity,
                  C_STRAP, ProcSurface.Leather, 0.20f);

            // 胸前的调节扣
            Mesh adjust = BlockAt(new Vector3(0.018f, 0.026f, 0.010f), 0.35f, 10, 8);
            PartM("StrapBuckle", torsoPivot, adjust, V3(s * 0.082f, 0.190f, 0.132f), Quaternion.identity,
                  new Color(0.50f, 0.46f, 0.36f), ProcSurface.Metal, 0.5f, 0.65f);
        }

        // 底部挂着的卷垫：一个小圆筒，增加轮廓层次
        Mesh roll = Limb(
            new Vector3[] { V3(-0.105f, 0.085f, -0.250f), V3(0.105f, 0.085f, -0.250f) },
            new float[] { 0.030f, 0.030f }, 12, 1f, 1);
        PartM("Bedroll", torsoPivot, roll, Vector3.zero, Quaternion.identity,
              new Color(0.30f, 0.22f, 0.14f), ProcSurface.Cloth, 0.10f);
    }
}
