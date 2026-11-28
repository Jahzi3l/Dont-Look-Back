using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 追猎者的精细构建段（partial）。
/// 用程序化网格替掉原先的胶囊/方块：连续曲面马头、长口鼻、竖耳、
/// 逐节手指与断腕骨茬、有弧度的厚刀身、破布下摆与肋骨。
/// 骨架节点与动画接口保持原样，动画代码一行没动。
/// </summary>
public partial class ChaserRig
{
    readonly List<Mesh> fineMeshes = new List<Mesh>();

    // =====================================================================
    // 材质 / 部件
    // =====================================================================
    Material MatFine(Color c, ProcSurface surface, float gloss, float metallic, bool emissive)
    {
        string key = "cf_" + (int)surface + "_" +
                     c.r.ToString("F3") + "_" + c.g.ToString("F3") + "_" + c.b.ToString("F3") + "_" +
                     gloss.ToString("F2") + "_" + metallic.ToString("F2") + (emissive ? "_e" : "");
        Material m;
        if (mats.TryGetValue(key, out m) && m != null) return m;

        m = new Material(Shader.Find("Standard"));
        m.name = "ChaserFine_" + key;
        m.color = new Color(c.r * 1.04f, c.g * 1.04f, c.b * 1.04f, c.a);
        m.SetFloat("_Glossiness", gloss);
        m.SetFloat("_Metallic", metallic);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emissive ? c * 2.2f : Color.black);
        ProcTexture.Apply(m, surface, 0.50f);
        mats[key] = m;
        return m;
    }

    Transform PartM(string name, Transform parent, Mesh mesh, Vector3 pos, Quaternion rot,
                    Color c, ProcSurface surface, float gloss, float metallic, bool emissive, bool tintable)
    {
        GameObject go = new GameObject(name);
        Transform t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        t.localRotation = rot;
        t.localScale = Vector3.one;

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;

        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = MatFine(c, surface, gloss, metallic, emissive);
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;

        if (tintable)
        {
            tintRnd.Add(mr);
            tintBase.Add(c);
        }
        return t;
    }

    Transform PartM(string name, Transform parent, Mesh mesh, Vector3 pos, Quaternion rot,
                    Color c, ProcSurface surface)
    {
        return PartM(name, parent, mesh, pos, rot, c, surface, 0.20f, 0f, false, true);
    }

    Transform PartM(string name, Transform parent, Mesh mesh, Vector3 pos, Quaternion rot,
                    Color c, ProcSurface surface, float gloss, float metallic)
    {
        return PartM(name, parent, mesh, pos, rot, c, surface, gloss, metallic, false, true);
    }

    // ---- 网格包装 ----
    Mesh TubeM(Vector3[] spine, float[] rx, float[] rz, int sides)
    {
        Mesh m = ProcMesh.Tube(spine, rx, rz, sides, true, true, 1);
        fineMeshes.Add(m);
        return m;
    }

    Mesh TubeM(Vector3 a, Vector3 b, float r0, float r1, int sides)
    {
        Mesh m = ProcMesh.Tube(a, b, r0, r1, sides, 1);
        fineMeshes.Add(m);
        return m;
    }

    Mesh BallM(Vector3 radii, int lon, int lat)
    {
        Mesh m = ProcMesh.Ball(radii, lon, lat);
        fineMeshes.Add(m);
        return m;
    }

    Mesh BlockM(Vector3 radii, float e, int lon, int lat)
    {
        Mesh m = ProcMesh.Block(radii, e, lon, lat);
        fineMeshes.Add(m);
        return m;
    }

    Mesh RibbonM(Vector3[] pts, float[] widths, Vector3 face, float wave, float freq, int subdiv)
    {
        Mesh m = ProcMesh.Ribbon(pts, widths, face, wave, freq, subdiv, true);
        fineMeshes.Add(m);
        return m;
    }

    Mesh RingM(float rx, float rz, float tubeR, float tubeZ, int segs, int tubeSides, float arc)
    {
        Mesh m = ProcMesh.Ring(rx, rz, tubeR, tubeZ, segs, tubeSides, arc);
        fineMeshes.Add(m);
        return m;
    }

    void DestroyFineMeshes()
    {
        for (int i = 0; i < fineMeshes.Count; i++)
            if (fineMeshes[i] != null) Destroy(fineMeshes[i]);
        fineMeshes.Clear();
    }

    // =====================================================================
    // 腿
    // =====================================================================
    void BuildLegs()
    {
        legL = Node("LegL", bodyRoot, new Vector3(-0.27f, 1.02f, 0f));
        legL.localRotation = Quaternion.Euler(0f, 0f, -3f);
        BuildOneLeg(legL, "L", true);

        legR = Node("LegR", bodyRoot, new Vector3(0.27f, 1.02f, 0f));
        legR.localRotation = Quaternion.Euler(0f, 0f, 3f);
        BuildOneLeg(legR, "R", false);
    }

    void BuildOneLeg(Transform leg, string side, bool left)
    {
        // 大腿：布裤裹着腐肉，膝盖处撕开
        Mesh thigh = TubeM(new Vector3[] {
            new Vector3(0f, 0.02f, 0f),
            new Vector3(0f, -0.14f, 0.01f),
            new Vector3(0f, -0.30f, 0.015f),
            new Vector3(0f, -0.46f, 0.02f) },
            new float[] { 0.190f, 0.185f, 0.160f, 0.135f },
            new float[] { 0.200f, 0.195f, 0.170f, 0.140f }, 18);
        PartM("Thigh" + side, leg, thigh, Vector3.zero, Quaternion.identity, C_CLOTH, ProcSurface.Cloth, 0.12f, 0f);

        // 大腿外侧破口：一道暗色内衬 + 一小块外露的肉
        Mesh thighRip = BlockM(new Vector3(0.020f, 0.150f, 0.045f), 0.40f, 10, 14);
        PartM("ThighRip" + side, leg, thighRip, new Vector3(left ? -0.175f : 0.175f, -0.20f, 0.02f),
              Quaternion.Euler(0f, 0f, left ? -6f : 6f), C_SKIN_DK, ProcSurface.Skin, 0.18f, 0f);
        Mesh thighRaw = BallM(new Vector3(0.030f, 0.060f, 0.026f), 12, 10);
        PartM("ThighRaw" + side, leg, thighRaw, new Vector3(left ? -0.190f : 0.190f, -0.18f, 0.03f),
              Quaternion.identity, C_BLOOD, ProcSurface.Skin, 0.30f, 0f);

        // 膝盖：布面鼓包 + 顶出来的膝骨
        Mesh knee = BallM(new Vector3(0.150f, 0.135f, 0.150f), 20, 16);
        PartM("Knee" + side, leg, knee, new Vector3(0f, -0.465f, 0.020f), Quaternion.identity, C_CLOTH_DK, ProcSurface.Cloth, 0.10f, 0f);
        Mesh kneeBone = BallM(new Vector3(0.062f, 0.055f, 0.048f), 14, 12);
        PartM("KneeBone" + side, leg, kneeBone, new Vector3(0f, -0.470f, 0.120f), Quaternion.identity, C_BONE_DARK, ProcSurface.Bone, 0.35f, 0f);

        // 小腿：左腿裤子撕到膝下（露腐肉），右腿还裹着布
        Transform shin = Node("Shin" + side, leg, new Vector3(0f, -0.48f, 0.02f));
        if (left) shinL = shin; else shinR = shin;

        Color calfCol = left ? C_SKIN : C_CLOTH_DK;
        ProcSurface calfSurf = left ? ProcSurface.Skin : ProcSurface.Cloth;
        Mesh calf = TubeM(new Vector3[] {
            new Vector3(0f, -0.01f, 0f),
            new Vector3(0f, -0.12f, 0.008f),
            new Vector3(0f, -0.25f, 0.012f),
            new Vector3(0f, -0.37f, 0.008f) },
            new float[] { 0.125f, 0.118f, 0.098f, 0.082f },
            new float[] { 0.128f, 0.122f, 0.100f, 0.084f }, 16);
        PartM("Calf" + side, shin, calf, Vector3.zero, Quaternion.identity, calfCol, calfSurf, 0.14f, 0f);

        // 胫骨：贴在皮肉外的一道硬骨
        Mesh tibia = TubeM(new Vector3(0f, -0.04f, 0.100f), new Vector3(0f, -0.30f, 0.078f), 0.028f, 0.020f, 10);
        PartM("Tibia" + side, shin, tibia, Vector3.zero, Quaternion.identity, C_BONE, ProcSurface.Bone, 0.40f, 0f);

        // 绷带：两圈脏布
        Mesh wrap0 = RingM(0.108f, 0.108f, 0.020f, 0.030f, 22, 8, 360f);
        PartM("Wrap" + side + "A", shin, wrap0, new Vector3(0f, -0.16f, 0.005f), Quaternion.identity, C_CLOTH_DK, ProcSurface.Cloth, 0.08f, 0f);
        Mesh wrap1 = RingM(0.098f, 0.098f, 0.018f, 0.028f, 22, 8, 360f);
        PartM("Wrap" + side + "B", shin, wrap1, new Vector3(0f, -0.22f, 0.005f), Quaternion.identity, C_CLOTH, ProcSurface.Cloth, 0.08f, 0f);

        // 右腿的干涸血块
        if (!left)
        {
            Mesh blood = BlockM(new Vector3(0.030f, 0.075f, 0.010f), 0.50f, 10, 14);
            PartM("CalfBloodR", shin, blood, new Vector3(0.055f, -0.12f, 0.112f), Quaternion.Euler(0f, 0f, -5f), C_BLOOD, ProcSurface.Skin, 0.25f, 0f);
        }

        // 脚：赤脚，脚背 + 脚跟 + 三根脚趾
        Transform foot = Node("Foot" + side, shin, new Vector3(0f, -0.40f, 0f));
        if (left) footL = foot; else footR = foot;

        Mesh footM = BlockM(new Vector3(0.100f, 0.062f, 0.155f), 0.55f, 16, 12);
        PartM("Foot" + side, foot, footM, new Vector3(0f, -0.060f, 0.060f), Quaternion.Euler(-4f, 0f, 0f), C_SKIN, ProcSurface.Skin, 0.22f, 0f);
        Mesh heel = BallM(new Vector3(0.085f, 0.075f, 0.070f), 14, 12);
        PartM("Heel" + side, foot, heel, new Vector3(0f, -0.070f, -0.050f), Quaternion.identity, C_SKIN_DK, ProcSurface.Skin, 0.20f, 0f);
        Mesh ankle = BallM(new Vector3(0.078f, 0.070f, 0.075f), 14, 12);
        PartM("Ankle" + side, foot, ankle, new Vector3(0f, 0.005f, -0.020f), Quaternion.identity, C_SKIN_DK, ProcSurface.Skin, 0.20f, 0f);

        for (int i = 0; i < 3; i++)
        {
            Mesh toe = BlockM(new Vector3(0.028f, 0.034f, 0.042f), 0.60f, 10, 10);
            PartM("Toe" + side + i, foot, toe,
                  new Vector3(-0.062f + i * 0.062f, -0.098f, 0.190f), Quaternion.identity,
                  C_SKIN_LT, ProcSurface.Skin, 0.24f, 0f);
        }

        Mesh toeNail = BallM(new Vector3(0.020f, 0.010f, 0.016f), 10, 8);
        PartM("ToeNail" + side, foot, toeNail, new Vector3(0f, -0.100f, 0.222f), Quaternion.identity, C_BONE_DARK, ProcSurface.Bone, 0.35f, 0f);
    }

    // =====================================================================
    // 躯干
    // =====================================================================
    void BuildTorso()
    {
        torsoPivot = Node("TorsoPivot", bodyRoot, new Vector3(0f, 1.02f, 0f));
        torsoPivot.localRotation = Quaternion.Euler(9f, 0f, 0f);

        // 里层：腐肉躯干（破衣下透出来的部分）
        Mesh guts = BallM(new Vector3(0.300f, 0.330f, 0.250f), 22, 18);
        PartM("Guts", torsoPivot, guts, new Vector3(0f, 0.300f, 0.030f), Quaternion.identity, C_SKIN_DK, ProcSurface.Skin, 0.16f, 0f);

        // 白布长衣：一团连续曲面，从肩到下摆
        Mesh tunic = TubeM(new Vector3[] {
            new Vector3(0f, 0.840f, 0.010f),
            new Vector3(0f, 0.640f, 0.020f),
            new Vector3(0f, 0.400f, 0.030f),
            new Vector3(0f, 0.150f, 0.020f),
            new Vector3(0f, -0.080f, 0.010f),
            new Vector3(0f, -0.260f, 0.000f) },
            new float[] { 0.310f, 0.345f, 0.340f, 0.330f, 0.345f, 0.360f },
            new float[] { 0.230f, 0.255f, 0.255f, 0.245f, 0.250f, 0.260f }, 22);
        PartM("Tunic", torsoPivot, tunic, Vector3.zero, Quaternion.identity, C_CLOTH, ProcSurface.Cloth, 0.06f, 0f);

        // 肩部布面：两侧各一块，避免肩线凹进去
        Mesh shoulderL = BallM(new Vector3(0.140f, 0.125f, 0.150f), 18, 14);
        PartM("TunicShoulderL", torsoPivot, shoulderL, new Vector3(-0.305f, 0.700f, 0.010f), Quaternion.identity, C_CLOTH, ProcSurface.Cloth, 0.06f, 0f);
        Mesh shoulderR = BallM(new Vector3(0.140f, 0.125f, 0.150f), 18, 14);
        PartM("TunicShoulderR", torsoPivot, shoulderR, new Vector3(0.305f, 0.700f, 0.010f), Quaternion.identity, C_CLOTH, ProcSurface.Cloth, 0.06f, 0f);

        // 下摆的破布：一圈长短不齐的布条（随风/步子微微摆）
        for (int i = 0; i < 9; i++)
        {
            float a = i * Mathf.PI * 2f / 9f;
            float r = 0.345f;
            float len = 0.20f + (i % 3) * 0.055f;
            Vector3 p0 = new Vector3(Mathf.Cos(a) * r, -0.250f, Mathf.Sin(a) * r);
            Vector3 p1 = new Vector3(Mathf.Cos(a) * (r + 0.010f), -0.250f - len * 0.55f, Mathf.Sin(a) * (r + 0.010f));
            Vector3 p2 = new Vector3(Mathf.Cos(a) * (r + 0.030f), -0.250f - len, Mathf.Sin(a) * (r + 0.030f));
            Mesh strip = RibbonM(new Vector3[] { p0, p1, p2 },
                                 new float[] { 0.070f, 0.062f, 0.050f },
                                 new Vector3(0f, 0f, 1f), 0.010f, 6f, 3);
            PartM("HemStrip" + i, torsoPivot, strip, Vector3.zero, Quaternion.identity,
                  i % 3 == 0 ? C_CLOTH_DK : C_CLOTH, ProcSurface.Cloth, 0.05f, 0f);
        }

        // 领口：一圈翻卷的布边
        Mesh collar = RingM(0.245f, 0.205f, 0.045f, 0.055f, 26, 10, 300f);
        PartM("Collar", torsoPivot, collar, new Vector3(0f, 0.815f, 0.010f), Quaternion.Euler(0f, 0f, 0f), C_CLOTH_LT, ProcSurface.Cloth, 0.06f, 0f);

        // 三颗旧纽扣
        for (int i = 0; i < 3; i++)
        {
            Mesh btn = BallM(new Vector3(0.030f, 0.012f, 0.030f), 12, 8);
            PartM("Button" + i, torsoPivot, btn, new Vector3(0.020f, 0.640f - i * 0.145f, 0.252f),
                  Quaternion.identity, C_IRON_DARK, ProcSurface.Metal, 0.55f, 0.70f);
        }

        // 胸口血渍：三块大小不一的薄片 + 一道往下淌的血痕
        Mesh bloodA = BlockM(new Vector3(0.095f, 0.130f, 0.008f), 0.55f, 12, 16);
        PartM("ChestBloodA", torsoPivot, bloodA, new Vector3(0.140f, 0.560f, 0.253f), Quaternion.Euler(0f, 0f, -14f), C_BLOOD, ProcSurface.Skin, 0.35f, 0f);
        Mesh bloodB = BlockM(new Vector3(0.055f, 0.100f, 0.008f), 0.55f, 10, 12);
        PartM("ChestBloodB", torsoPivot, bloodB, new Vector3(0.020f, 0.450f, 0.257f), Quaternion.Euler(0f, 0f, 8f), C_BLOOD, ProcSurface.Skin, 0.35f, 0f);
        Mesh bloodC = BlockM(new Vector3(0.016f, 0.090f, 0.007f), 0.60f, 8, 12);
        PartM("ChestBloodC", torsoPivot, bloodC, new Vector3(0.095f, 0.330f, 0.260f), Quaternion.Euler(0f, 0f, 3f), C_BLOOD, ProcSurface.Skin, 0.35f, 0f);

        // 左胸撕开的破口与三根肋骨
        Mesh chestRip = BlockM(new Vector3(0.115f, 0.130f, 0.014f), 0.50f, 12, 14);
        PartM("ChestRip", torsoPivot, chestRip, new Vector3(-0.215f, 0.455f, 0.240f), Quaternion.Euler(0f, 0f, 6f), C_IRON_DARK, ProcSurface.Cloth, 0.05f, 0f);
        for (int i = 0; i < 3; i++)
        {
            float y = 0.395f + i * 0.062f;
            Mesh rib = TubeM(new Vector3[] {
                new Vector3(-0.150f, y, 0.246f),
                new Vector3(-0.215f, y + 0.012f, 0.262f),
                new Vector3(-0.278f, y - 0.006f, 0.250f) },
                new float[] { 0.020f, 0.019f, 0.014f },
                new float[] { 0.020f, 0.019f, 0.014f }, 10);
            PartM("Rib" + i, torsoPivot, rib, Vector3.zero, Quaternion.identity, C_BONE_DARK, ProcSurface.Bone, 0.38f, 0f);
        }

        // 麻绳腰带 + 结 + 两截垂下的绳头
        Mesh belt = RingM(0.360f, 0.285f, 0.040f, 0.050f, 28, 10, 360f);
        PartM("RopeBelt", torsoPivot, belt, new Vector3(0f, 0.060f, 0.010f), Quaternion.identity, C_DIRT, ProcSurface.Cloth, 0.06f, 0f);
        Mesh knot = BallM(new Vector3(0.070f, 0.050f, 0.050f), 14, 10);
        PartM("RopeKnot", torsoPivot, knot, new Vector3(0.040f, 0.060f, 0.280f), Quaternion.identity, C_DIRT, ProcSurface.Cloth, 0.06f, 0f);
        Mesh tailA = TubeM(new Vector3(0.080f, 0.030f, 0.285f), new Vector3(0.115f, -0.140f, 0.270f), 0.022f, 0.014f, 8);
        PartM("RopeTailA", torsoPivot, tailA, Vector3.zero, Quaternion.identity, C_DIRT, ProcSurface.Cloth, 0.06f, 0f);
        Mesh tailB = TubeM(new Vector3(0.000f, 0.030f, 0.285f), new Vector3(-0.030f, -0.100f, 0.280f), 0.020f, 0.012f, 8);
        PartM("RopeTailB", torsoPivot, tailB, Vector3.zero, Quaternion.identity, C_DIRT, ProcSurface.Cloth, 0.06f, 0f);

        // 沿脖颈垂下来的鬃毛（后背）
        for (int i = 0; i < 4; i++)
        {
            float y0 = 0.980f - i * 0.150f;
            float z0 = -0.180f - i * 0.018f;
            Mesh mane = RibbonM(new Vector3[] {
                new Vector3(0.020f - i * 0.010f, y0, z0),
                new Vector3(0.010f, y0 - 0.080f, z0 - 0.035f),
                new Vector3(-0.015f, y0 - 0.160f, z0 - 0.045f) },
                new float[] { 0.075f, 0.065f, 0.040f },
                new Vector3(0f, 0f, 1f), 0.020f, 7f, 3);
            PartM("ManeStrand" + i, torsoPivot, mane, Vector3.zero, Quaternion.identity,
                  i % 2 == 0 ? C_HAIR : C_HAIR_LT, ProcSurface.Hair, 0.10f, 0f);
        }

        // 白布上的泥污
        Mesh grimeA = BlockM(new Vector3(0.085f, 0.045f, 0.007f), 0.55f, 10, 10);
        PartM("GrimeA", torsoPivot, grimeA, new Vector3(-0.190f, 0.180f, 0.245f), Quaternion.Euler(0f, 0f, 12f), C_DIRT, ProcSurface.Cloth, 0.04f, 0f);
        Mesh grimeB = BlockM(new Vector3(0.060f, 0.040f, 0.007f), 0.55f, 10, 10);
        PartM("GrimeB", torsoPivot, grimeB, new Vector3(0.190f, 0.100f, 0.245f), Quaternion.Euler(0f, 0f, -8f), C_DIRT, ProcSurface.Cloth, 0.04f, 0f);
    }

    // =====================================================================
    // 臂
    // =====================================================================
    void BuildArms()
    {
        armL = Node("ArmL", torsoPivot, new Vector3(-0.460f, 0.780f, 0f));
        armL.localRotation = Quaternion.Euler(-6f, 0f, -13f);
        BuildOneArm(armL, "L", true);

        armR = Node("ArmR", torsoPivot, new Vector3(0.460f, 0.780f, 0f));
        armR.localRotation = Quaternion.Euler(-10f, 0f, 17f);
        BuildOneArm(armR, "R", false);
    }

    void BuildOneArm(Transform arm, string side, bool left)
    {
        // 肩：布面裹着的球体，肩顶再压一道布褶
        Mesh shoulder = BallM(new Vector3(0.175f, 0.155f, 0.175f), 20, 16);
        PartM("Shoulder" + side, arm, shoulder, new Vector3(0f, -0.020f, 0f), Quaternion.identity, C_CLOTH, ProcSurface.Cloth, 0.08f, 0f);

        Mesh sleeve = TubeM(new Vector3[] {
            new Vector3(0f, -0.020f, 0f),
            new Vector3(0f, -0.140f, 0.005f),
            new Vector3(0f, -0.270f, 0.010f),
            new Vector3(0f, -0.372f, 0.010f) },
            new float[] { 0.165f, 0.158f, 0.148f, 0.152f },
            new float[] { 0.168f, 0.160f, 0.150f, 0.155f }, 18);
        PartM("Sleeve" + side, arm, sleeve, Vector3.zero, Quaternion.identity, C_CLOTH, ProcSurface.Cloth, 0.07f, 0f);

        // 袖口：卷起的布圈
        Mesh cuff = RingM(0.156f, 0.156f, 0.022f, 0.030f, 22, 8, 360f);
        PartM("SleeveCuff" + side, arm, cuff, new Vector3(0f, -0.372f, 0.010f), Quaternion.identity, C_CLOTH_DK, ProcSurface.Cloth, 0.05f, 0f);

        // 袖口撕开的布条
        Mesh rag = RibbonM(new Vector3[] {
            new Vector3(left ? -0.080f : 0.080f, -0.380f, 0.060f),
            new Vector3(left ? -0.150f : 0.150f, -0.440f, 0.045f),
            new Vector3(left ? -0.130f : 0.130f, -0.490f, 0.030f) },
            new float[] { 0.050f, 0.042f, 0.030f }, new Vector3(0f, 0f, 1f), 0.02f, 8f, 3);
        PartM("SleeveRag" + side, arm, rag, Vector3.zero, Quaternion.identity, C_CLOTH_DK, ProcSurface.Cloth, 0.05f, 0f);

        // 肩上的血渍
        Mesh blood = BlockM(new Vector3(0.050f, 0.075f, 0.010f), 0.50f, 10, 12);
        PartM("SleeveBlood" + side, arm, blood, new Vector3(0.055f, -0.230f, 0.140f), Quaternion.Euler(0f, 0f, 8f), C_BLOOD, ProcSurface.Cloth, 0.30f, 0f);

        // 前臂 / 断腕
        Transform fore = Node("Forearm" + side, arm, new Vector3(0f, -0.390f, 0.020f));
        if (left) { foreL = fore; fore.localRotation = Quaternion.Euler(-18f, 0f, 0f); }
        else { foreR = fore; fore.localRotation = Quaternion.Euler(-10f, 0f, 0f); }

        if (left)
        {
            Mesh lower = TubeM(new Vector3[] {
                new Vector3(0f, 0f, 0f),
                new Vector3(0f, -0.120f, 0.005f),
                new Vector3(0f, -0.250f, 0.006f),
                new Vector3(0f, -0.320f, 0f) },
                new float[] { 0.132f, 0.128f, 0.112f, 0.098f },
                new float[] { 0.134f, 0.130f, 0.114f, 0.100f }, 16);
            PartM("ForearmL", fore, lower, Vector3.zero, Quaternion.identity, C_SKIN, ProcSurface.Skin, 0.16f, 0f);

            Mesh wristWrap = RingM(0.104f, 0.104f, 0.020f, 0.028f, 20, 8, 360f);
            PartM("WristWrapL", fore, wristWrap, new Vector3(0f, -0.310f, 0.002f), Quaternion.identity, C_CLOTH_DK, ProcSurface.Cloth, 0.05f, 0f);

            // 手掌 + 三根扣在刀柄上的手指
            Mesh palm = BlockM(new Vector3(0.075f, 0.090f, 0.045f), 0.45f, 16, 14);
            PartM("PalmL", fore, palm, new Vector3(0f, -0.400f, 0.020f), Quaternion.Euler(8f, 0f, 0f), C_SKIN_LT, ProcSurface.Skin, 0.20f, 0f);
            for (int i = 0; i < 3; i++)
            {
                Mesh finger = TubeM(new Vector3[] {
                    new Vector3(-0.052f + i * 0.052f, -0.430f, 0.045f),
                    new Vector3(-0.052f + i * 0.052f, -0.470f, 0.085f),
                    new Vector3(-0.052f + i * 0.052f, -0.452f, 0.120f) },
                    new float[] { 0.024f, 0.022f, 0.019f },
                    new float[] { 0.026f, 0.024f, 0.020f }, 10);
                PartM("FingerL" + i, fore, finger, Vector3.zero, Quaternion.identity, C_SKIN_LT, ProcSurface.Skin, 0.20f, 0f);
            }
            Mesh thumb = TubeM(new Vector3(0.070f, -0.400f, 0.030f), new Vector3(0.105f, -0.430f, 0.070f), 0.026f, 0.020f, 10);
            PartM("ThumbL", fore, thumb, Vector3.zero, Quaternion.identity, C_SKIN_DK, ProcSurface.Skin, 0.20f, 0f);
        }
        else
        {
            // 右前臂断掉：绷带缠到断口，两根骨茬戳出来，血往下滴
            Mesh stump = TubeM(new Vector3[] {
                new Vector3(0f, 0f, 0f),
                new Vector3(0f, -0.080f, 0.005f),
                new Vector3(0f, -0.170f, 0.005f) },
                new float[] { 0.132f, 0.126f, 0.110f },
                new float[] { 0.134f, 0.128f, 0.112f }, 16);
            PartM("StumpR", fore, stump, Vector3.zero, Quaternion.identity, C_SKIN, ProcSurface.Skin, 0.18f, 0f);

            Mesh bandage0 = RingM(0.120f, 0.120f, 0.022f, 0.030f, 20, 8, 360f);
            PartM("BandageR0", fore, bandage0, new Vector3(0f, -0.120f, 0.002f), Quaternion.identity, C_CLOTH, ProcSurface.Cloth, 0.05f, 0f);
            Mesh bandage1 = RingM(0.112f, 0.112f, 0.020f, 0.028f, 20, 8, 360f);
            PartM("BandageR1", fore, bandage1, new Vector3(0f, -0.170f, 0.002f), Quaternion.identity, C_CLOTH_DK, ProcSurface.Cloth, 0.05f, 0f);

            Mesh stumpCap = BallM(new Vector3(0.105f, 0.055f, 0.105f), 18, 12);
            PartM("StumpCapR", fore, stumpCap, new Vector3(0f, -0.205f, 0.005f), Quaternion.identity, C_SKIN_DK, ProcSurface.Skin, 0.25f, 0f);
            Mesh bloodCap = BlockM(new Vector3(0.070f, 0.020f, 0.070f), 0.55f, 12, 10);
            PartM("StumpBloodR", fore, bloodCap, new Vector3(0f, -0.212f, 0.010f), Quaternion.identity, C_BLOOD, ProcSurface.Skin, 0.35f, 0f);

            Mesh bone0 = TubeM(new Vector3(0.020f, -0.190f, 0.030f), new Vector3(0.038f, -0.300f, 0.045f), 0.020f, 0.012f, 8);
            PartM("StumpBoneR", fore, bone0, Vector3.zero, Quaternion.identity, C_BONE, ProcSurface.Bone, 0.40f, 0f);
            Mesh bone1 = TubeM(new Vector3(-0.045f, -0.190f, 0.020f), new Vector3(-0.075f, -0.270f, 0.010f), 0.015f, 0.010f, 8);
            PartM("StumpBoneR2", fore, bone1, Vector3.zero, Quaternion.identity, C_BONE_DARK, ProcSurface.Bone, 0.38f, 0f);

            Mesh drip = TubeM(new Vector3(0.030f, -0.240f, 0.060f), new Vector3(0.036f, -0.360f, 0.055f), 0.010f, 0.006f, 6);
            PartM("StumpDripR", fore, drip, Vector3.zero, Quaternion.identity, C_BLOOD, ProcSurface.Skin, 0.30f, 0f);
            Mesh drop = BallM(new Vector3(0.016f, 0.022f, 0.016f), 10, 8);
            PartM("StumpDropR", fore, drop, new Vector3(0.037f, -0.380f, 0.054f), Quaternion.identity, C_BLOOD, ProcSurface.Skin, 0.30f, 0f);
        }
    }

    // =====================================================================
    // 刀
    // =====================================================================
    void BuildWeapon()
    {
        weaponPivot = Node("Cleaver", foreL, new Vector3(0f, -0.360f, 0.020f));
        weaponBaseRot = Quaternion.Euler(18f, 0f, 44f);
        weaponPivot.localRotation = weaponBaseRot;

        // 刀柄：略带弯曲的握把 + 缠绕的皮绳
        Mesh handle = TubeM(new Vector3[] {
            new Vector3(0f, -0.220f, 0f),
            new Vector3(0f, -0.020f, 0.004f),
            new Vector3(0f, 0.200f, 0.006f),
            new Vector3(0f, 0.420f, 0.002f) },
            new float[] { 0.038f, 0.046f, 0.048f, 0.042f },
            new float[] { 0.040f, 0.048f, 0.050f, 0.044f }, 14);
        PartM("Handle", weaponPivot, handle, Vector3.zero, Quaternion.identity, C_LEATHER_DK, ProcSurface.Leather, 0.30f, 0f);

        for (int i = 0; i < 5; i++)
        {
            Mesh wrap = RingM(0.050f, 0.050f, 0.010f, 0.014f, 16, 8, 360f);
            PartM("GripWrap" + i, weaponPivot, wrap, new Vector3(0f, -0.070f + i * 0.055f, 0.004f),
                  Quaternion.identity, C_LEATHER, ProcSurface.Leather, 0.22f, 0f);
        }

        Mesh pommel = BallM(new Vector3(0.070f, 0.070f, 0.070f), 16, 12);
        PartM("Pommel", weaponPivot, pommel, new Vector3(0f, -0.235f, 0f), Quaternion.identity, C_IRON, ProcSurface.Metal, 0.50f, 0.65f);

        // 护手：一道横铁，两端铜球
        Mesh guard = BlockM(new Vector3(0.160f, 0.035f, 0.060f), 0.45f, 16, 12);
        PartM("Guard", weaponPivot, guard, new Vector3(0f, 0.440f, 0.010f), Quaternion.identity, C_IRON, ProcSurface.Metal, 0.50f, 0.60f);
        Mesh guardTipA = BallM(new Vector3(0.045f, 0.045f, 0.045f), 12, 10);
        PartM("GuardTipA", weaponPivot, guardTipA, new Vector3(-0.160f, 0.440f, 0.010f), Quaternion.identity, C_BRASS, ProcSurface.Metal, 0.55f, 0.60f);
        Mesh guardTipB = BallM(new Vector3(0.045f, 0.045f, 0.045f), 12, 10);
        PartM("GuardTipB", weaponPivot, guardTipB, new Vector3(0.160f, 0.440f, 0.010f), Quaternion.identity, C_BRASS, ProcSurface.Metal, 0.55f, 0.60f);

        // 刀身：有弧度的厚片，根部宽、尖端窄，截面是扁椭圆
        Mesh blade = TubeM(new Vector3[] {
            new Vector3(0f, 0.470f, 0.030f),
            new Vector3(0f, 0.600f, 0.090f),
            new Vector3(0f, 0.760f, 0.160f),
            new Vector3(0f, 0.920f, 0.215f),
            new Vector3(0f, 1.050f, 0.245f) },
            new float[] { 0.036f, 0.034f, 0.031f, 0.026f, 0.012f },
            new float[] { 0.150f, 0.165f, 0.155f, 0.120f, 0.045f }, 20);
        PartM("Blade", weaponPivot, blade, Vector3.zero, Quaternion.identity, C_STEEL, ProcSurface.Metal, 0.55f, 0.55f);

        // 刀背：沿刀身上沿的一道厚铁脊
        Mesh spine = TubeM(new Vector3[] {
            new Vector3(0f, 0.500f, -0.120f),
            new Vector3(0f, 0.640f, -0.095f),
            new Vector3(0f, 0.800f, -0.045f),
            new Vector3(0f, 0.940f, 0.010f) },
            new float[] { 0.020f, 0.019f, 0.016f, 0.010f },
            new float[] { 0.034f, 0.032f, 0.026f, 0.014f }, 12);
        PartM("BladeSpineM", weaponPivot, spine, Vector3.zero, Quaternion.identity, C_IRON_DARK, ProcSurface.Metal, 0.40f, 0.50f);

        // 刃口：沿刀锋的细亮条
        Mesh edge = TubeM(new Vector3[] {
            new Vector3(0f, 0.500f, 0.160f),
            new Vector3(0f, 0.650f, 0.210f),
            new Vector3(0f, 0.810f, 0.245f),
            new Vector3(0f, 0.960f, 0.255f),
            new Vector3(0f, 1.060f, 0.185f) },
            new float[] { 0.010f, 0.010f, 0.009f, 0.007f, 0.004f },
            new float[] { 0.014f, 0.014f, 0.012f, 0.010f, 0.005f }, 8);
        PartM("CuttingEdge", weaponPivot, edge, Vector3.zero, Quaternion.identity, C_HOT, ProcSurface.Metal, 0.30f, 0.40f);

        // 刀面血锈与铆钉
        Mesh rustA = BlockM(new Vector3(0.006f, 0.075f, 0.045f), 0.55f, 8, 10);
        PartM("BladeRustA", weaponPivot, rustA, new Vector3(-0.033f, 0.720f, 0.240f), Quaternion.Euler(0f, 0f, -3f), C_BLOOD, ProcSurface.Metal, 0.35f, 0f);
        Mesh rustB = BlockM(new Vector3(0.006f, 0.055f, 0.032f), 0.55f, 8, 10);
        PartM("BladeRustB", weaponPivot, rustB, new Vector3(0.033f, 0.880f, 0.300f), Quaternion.Euler(0f, 0f, 4f), C_BLOOD, ProcSurface.Metal, 0.35f, 0f);

        for (int i = 0; i < 3; i++)
        {
            Mesh rivet = BallM(new Vector3(0.017f, 0.017f, 0.017f), 8, 8);
            PartM("Rivet" + i, weaponPivot, rivet, new Vector3(0.026f, 0.540f + i * 0.135f, 0.080f),
                  Quaternion.identity, C_BRASS, ProcSurface.Metal, 0.55f, 0.60f);
        }
    }

    // =====================================================================
    // 马头
    // =====================================================================
    void BuildHead()
    {
        headPivot = Node("HeadPivot", torsoPivot, new Vector3(0f, 1.075f, 0.055f));
        headPivot.localRotation = Quaternion.Euler(-4f, 0f, 0f);

        // 脖子：腐肉柱 + 两圈脏布
        Mesh neck = TubeM(new Vector3[] {
            new Vector3(0f, 0.880f, 0.020f),
            new Vector3(0f, 0.990f, 0.035f),
            new Vector3(0f, 1.085f, 0.040f) },
            new float[] { 0.215f, 0.198f, 0.182f },
            new float[] { 0.208f, 0.192f, 0.176f }, 18);
        PartM("Neck", torsoPivot, neck, Vector3.zero, Quaternion.identity, C_SKIN, ProcSurface.Skin, 0.20f, 0f);

        Mesh neckWrap = RingM(0.205f, 0.200f, 0.026f, 0.040f, 22, 8, 360f);
        PartM("NeckWrap", torsoPivot, neckWrap, new Vector3(0f, 0.930f, 0.022f), Quaternion.identity, C_CLOTH_DK, ProcSurface.Cloth, 0.06f, 0f);
        Mesh shirtCollar = RingM(0.245f, 0.238f, 0.030f, 0.045f, 24, 8, 360f);
        PartM("ShirtCollar", torsoPivot, shirtCollar, new Vector3(0f, 0.870f, 0.020f), Quaternion.identity, C_CLOTH_LT, ProcSurface.Cloth, 0.06f, 0f);

        // 马首人身：人的颅骨与面部结构 + 马的长吻、大鼻孔、竖耳与鬃
        Mesh skull = TubeM(new Vector3[] {
            new Vector3(0f, 0.170f, -0.090f),
            new Vector3(0f, 0.180f, 0.030f),
            new Vector3(0f, 0.155f, 0.130f),
            new Vector3(0f, 0.105f, 0.225f),
            new Vector3(0f, 0.040f, 0.290f),
            new Vector3(0f, -0.030f, 0.330f) },
            new float[] { 0.175f, 0.200f, 0.190f, 0.165f, 0.140f, 0.115f },
            new float[] { 0.175f, 0.200f, 0.188f, 0.168f, 0.148f, 0.128f }, 26);
        PartM("Skull", headPivot, skull, Vector3.zero, Quaternion.identity, C_SKIN, ProcSurface.Skin, 0.18f, 0f);

        Mesh crown = BallM(new Vector3(0.200f, 0.130f, 0.175f), 22, 16);
        PartM("Crown", headPivot, crown, new Vector3(0f, 0.235f, 0.015f), Quaternion.identity, C_SKIN_DK, ProcSurface.Skin, 0.18f, 0f);

        // 人的鼻梁：从眉间直落，端部渐宽
        Mesh nasal = TubeM(new Vector3[] {
            new Vector3(0f, 0.215f, 0.120f),
            new Vector3(0f, 0.170f, 0.175f),
            new Vector3(0f, 0.115f, 0.240f),
            new Vector3(0f, 0.070f, 0.295f) },
            new float[] { 0.018f, 0.022f, 0.026f, 0.032f },
            new float[] { 0.016f, 0.019f, 0.022f, 0.026f }, 12);
        PartM("NasalBridge", headPivot, nasal, Vector3.zero, Quaternion.identity, C_SKIN_LT, ProcSurface.Skin, 0.20f, 0f);

        // 马鼻：前伸的鼻端，两个大鼻孔
        Mesh nosePad = BallM(new Vector3(0.058f, 0.048f, 0.046f), 18, 14);
        PartM("NosePad", headPivot, nosePad, new Vector3(0f, 0.052f, 0.392f), Quaternion.identity, C_SKIN_LT, ProcSurface.Skin, 0.22f, 0f);
        for (int s = 0; s < 2; s++)
        {
            float sx = s == 0 ? -1f : 1f;
            Mesh nostril = BallM(new Vector3(0.024f, 0.020f, 0.012f), 12, 10);
            PartM("Nostril" + (s == 0 ? "L" : "R"), headPivot, nostril,
                  new Vector3(sx * 0.048f, 0.044f, 0.418f), Quaternion.Euler(0f, sx * 12f, 0f),
                  C_IRON_DARK, ProcSurface.Skin, 0.10f, 0f);
        }

        // 人的颧骨与下颌：把马脸拉回人的骨相
        for (int s = 0; s < 2; s++)
        {
            float sx = s == 0 ? -1f : 1f;
            Mesh cheek = BallM(new Vector3(0.040f, 0.048f, 0.055f), 14, 12);
            PartM("Cheek" + (s == 0 ? "L" : "R"), headPivot, cheek,
                  new Vector3(sx * 0.108f, 0.095f, 0.140f), Quaternion.Euler(0f, sx * -10f, 0f),
                  C_SKIN, ProcSurface.Skin, 0.20f, 0f);
        }

        // 人的嘴：上下唇，薄而宽
        Mesh lipUp = RibbonM(new Vector3[] {
            new Vector3(-0.062f, 0.012f, 0.382f),
            new Vector3(0f, 0.008f, 0.396f),
            new Vector3(0.062f, 0.012f, 0.382f) }, new float[] { 0.010f, 0.013f, 0.010f }, Vector3.up, 0f, 1f, 4);
        PartM("LipUp", headPivot, lipUp, Vector3.zero, Quaternion.identity, new Color(0.62f, 0.38f, 0.35f), ProcSurface.Skin, 0.26f, 0f);
        Mesh lipLo = RibbonM(new Vector3[] {
            new Vector3(-0.058f, -0.008f, 0.384f),
            new Vector3(0f, -0.012f, 0.398f),
            new Vector3(0.058f, -0.008f, 0.384f) }, new float[] { 0.011f, 0.014f, 0.011f }, Vector3.up, 0f, 1f, 4);
        PartM("LipLow", headPivot, lipLo, Vector3.zero, Quaternion.identity, new Color(0.66f, 0.42f, 0.38f), ProcSurface.Skin, 0.26f, 0f);

        // 下颌：收窄的骨，托住嘴部
        Mesh jaw = TubeM(new Vector3[] {
            new Vector3(0f, -0.075f, 0.120f),
            new Vector3(0f, -0.090f, 0.230f),
            new Vector3(0f, -0.070f, 0.305f) },
            new float[] { 0.105f, 0.088f, 0.062f },
            new float[] { 0.080f, 0.068f, 0.050f }, 16);
        PartM("Jaw", headPivot, jaw, Vector3.zero, Quaternion.identity, C_SKIN_DK, ProcSurface.Skin, 0.18f, 0f);

        // 露出的獠牙
        for (int i = 0; i < 3; i++)
        {
            for (int s = 0; s < 2; s++)
            {
                float sx = s == 0 ? -1f : 1f;
                Mesh tooth = BlockM(new Vector3(0.013f, 0.026f, 0.012f), 0.55f, 8, 10);
                PartM("Tooth" + (s == 0 ? "L" : "R") + i, headPivot, tooth,
                      new Vector3(sx * 0.040f, -0.028f, 0.300f + i * 0.022f),
                      Quaternion.Euler(8f, 0f, 0f), C_BONE, ProcSurface.Bone, 0.42f, 0f);
            }
        }

        // 眼窝与发光眼：人的正面眼位，嵌在颧骨上方
        for (int s = 0; s < 2; s++)
        {
            float sx = s == 0 ? -1f : 1f;
            Mesh socket = BallM(new Vector3(0.050f, 0.040f, 0.030f), 16, 12);
            PartM("EyeSocket" + (s == 0 ? "L" : "R"), headPivot, socket,
                  new Vector3(sx * 0.112f, 0.132f, 0.262f), Quaternion.Euler(0f, sx * -22f, 0f),
                  C_HAIR, ProcSurface.Skin, 0.06f, 0f);
        }
        Mesh eyeL = BallM(new Vector3(0.034f, 0.028f, 0.020f), 16, 12);
        Transform eyeTL = PartM("EyeL", headPivot, eyeL, new Vector3(-0.114f, 0.134f, 0.280f), Quaternion.Euler(0f, -22f, 0f), new Color(0.88f, 0.12f, 0.08f), ProcSurface.Plain, 0.70f, 0f, true, false);
        Mesh eyeR = BallM(new Vector3(0.034f, 0.028f, 0.020f), 16, 12);
        Transform eyeTR = PartM("EyeR", headPivot, eyeR, new Vector3(0.114f, 0.134f, 0.280f), Quaternion.Euler(0f, 22f, 0f), new Color(0.88f, 0.12f, 0.08f), ProcSurface.Plain, 0.70f, 0f, true, false);
        MeshRenderer eyeMr = eyeTL.GetComponent<MeshRenderer>();
        if (eyeMr != null) eyeMat = eyeMr.sharedMaterial;

        // 眉弓：压低的骨板，带一点人的浓眉
        for (int s = 0; s < 2; s++)
        {
            float sx = s == 0 ? -1f : 1f;
            Mesh brow = BlockM(new Vector3(0.052f, 0.016f, 0.032f), 0.50f, 12, 12);
            PartM("Brow" + (s == 0 ? "L" : "R"), headPivot, brow,
                  new Vector3(sx * 0.104f, 0.180f, 0.252f), Quaternion.Euler(0f, sx * -20f, sx * 7f),
                  C_BONE_DARK, ProcSurface.Bone, 0.40f, 0f);
        }

        // 竖耳：短而宽的三角耳
        for (int s = 0; s < 2; s++)
        {
            float sx = s == 0 ? -1f : 1f;
            Mesh ear = TubeM(new Vector3[] {
                new Vector3(sx * 0.145f, 0.230f, -0.030f),
                new Vector3(sx * 0.172f, 0.310f, -0.055f),
                new Vector3(sx * 0.182f, 0.372f, -0.070f) },
                new float[] { 0.048f, 0.032f, 0.009f },
                new float[] { 0.062f, 0.040f, 0.012f }, 12);
            PartM("Ear" + (s == 0 ? "L" : "R"), headPivot, ear, Vector3.zero, Quaternion.identity, C_SKIN_DK, ProcSurface.Skin, 0.16f, 0f);
            Mesh earIn = TubeM(new Vector3[] {
                new Vector3(sx * 0.143f, 0.240f, -0.016f),
                new Vector3(sx * 0.165f, 0.298f, -0.038f),
                new Vector3(sx * 0.174f, 0.334f, -0.048f) },
                new float[] { 0.020f, 0.013f, 0.004f },
                new float[] { 0.024f, 0.017f, 0.005f }, 10);
            PartM("EarInner" + (s == 0 ? "L" : "R"), headPivot, earIn, Vector3.zero, Quaternion.identity, C_HAIR, ProcSurface.Skin, 0.08f, 0f);
        }

        // 额前鬃毛：几缕向前耷拉的乱发
        for (int i = 0; i < 4; i++)
        {
            float x = -0.100f + i * 0.066f;
            Mesh fore = RibbonM(new Vector3[] {
                new Vector3(x, 0.275f, 0.010f),
                new Vector3(x * 1.10f, 0.250f, 0.110f),
                new Vector3(x * 1.15f, 0.205f, 0.170f) },
                new float[] { 0.040f, 0.034f, 0.022f },
                new Vector3(0f, 0f, 1f), 0.012f, 9f, 3);
            PartM("Forelock" + i, headPivot, fore, Vector3.zero, Quaternion.identity,
                  i % 2 == 0 ? C_HAIR : C_HAIR_LT, ProcSurface.Hair, 0.10f, 0f);
        }

        // 后颈的鬃毛
        for (int i = 0; i < 3; i++)
        {
            Mesh mane = RibbonM(new Vector3[] {
                new Vector3(0f, 0.180f - i * 0.090f, -0.200f - i * 0.010f),
                new Vector3(0f, 0.100f - i * 0.090f, -0.260f - i * 0.010f),
                new Vector3(0f, 0.010f - i * 0.090f, -0.270f - i * 0.010f) },
                new float[] { 0.070f, 0.055f, 0.030f },
                new Vector3(0f, 0f, 1f), 0.018f, 8f, 3);
            PartM("Mane" + i, headPivot, mane, Vector3.zero, Quaternion.identity,
                  i % 2 == 0 ? C_HAIR : C_HAIR_LT, ProcSurface.Hair, 0.10f, 0f);
        }

        // 残破的笼头：鼻梁横带 + 两侧颊带
        Mesh halterNose = TubeM(new Vector3(-0.120f, 0.060f, 0.300f), new Vector3(0.120f, 0.060f, 0.300f), 0.020f, 0.020f, 8);
        PartM("HalterNoseM", headPivot, halterNose, Vector3.zero, Quaternion.identity, C_LEATHER, ProcSurface.Leather, 0.22f, 0f);
        Mesh halterL = TubeM(new Vector3(-0.170f, 0.100f, 0.080f), new Vector3(-0.115f, 0.055f, 0.295f), 0.017f, 0.015f, 8);
        PartM("HalterCheekL", headPivot, halterL, Vector3.zero, Quaternion.identity, C_LEATHER, ProcSurface.Leather, 0.22f, 0f);
        Mesh halterR = TubeM(new Vector3(0.170f, 0.100f, 0.080f), new Vector3(0.115f, 0.055f, 0.295f), 0.017f, 0.015f, 8);
        PartM("HalterCheekR", headPivot, halterR, Vector3.zero, Quaternion.identity, C_LEATHER, ProcSurface.Leather, 0.22f, 0f);

        BuildHalterRing();

        // 红眼加法光晕
        eyeGlowMat = GlowMaterial("ChaserEyeGlow", new Color(1f, 0.09f, 0.05f, 0.70f));
        eyeGlowL = BuildGlowQuad("EyeGlowL", headPivot, new Vector3(-0.156f, 0.134f, 0.158f), new Vector3(0.145f, 0.105f, 1f), eyeGlowMat);
        eyeGlowR = BuildGlowQuad("EyeGlowR", headPivot, new Vector3(0.156f, 0.134f, 0.158f), new Vector3(0.145f, 0.105f, 1f), eyeGlowMat);

        headPivot.localScale = Vector3.one * 1.22f;
    }
}
