using UnityEngine;
using UnityEditor;

/// <summary>
/// 废弃医院主题的材质库。全部存在 Assets/Materials 下，重复生成只更新参数、不新建设资产。
/// </summary>
public static class HospitalMaterials
{
    const string Dir = "Assets/Materials";

    public static Material Wall()
    {
        return Ensure("HospWall", HospitalTexture.WallTile(),
            Color.white, 0.06f, 0.42f, Color.black);
    }

    public static Material Floor()
    {
        Material m = Ensure("HospFloor", HospitalTexture.FloorTerrazzo(),
            Color.white, 0.05f, 0.38f, Color.black);
        // 楼板/地板是几十米的大块 Cube，UV 0..1 会把骨料拉成色块，靠平铺压回来
        if (m != null) m.SetTextureScale("_MainTex", new Vector2(12f, 12f));
        return m;
    }

    public static Material Ceil()
    {
        Material m = Ensure("HospCeil", HospitalTexture.CeilPanel(),
            Color.white, 0.00f, 0.10f, Color.black);
        if (m != null) m.SetTextureScale("_MainTex", new Vector2(33f, 33f));
        return m;
    }

    public static Material Door()
    {
        return Ensure("HospDoor", HospitalTexture.DoorPaint(),
            Color.white, 0.14f, 0.30f, Color.black);
    }

    /// <summary>深灰金属：栏杆、楼梯扶手、踢脚、设备外壳。</summary>
    public static Material Trim()
    {
        return Ensure("HospTrim", null,
            new Color(0.155f, 0.165f, 0.150f), 0.35f, 0.32f, Color.black);
    }

    /// <summary>灯盘：自发光冷白。</summary>
    public static Material LampGlow()
    {
        return Ensure("HospLampGlow", null,
            new Color(0.60f, 0.66f, 0.70f), 0f, 0.20f,
            new Color(0.80f, 0.92f, 1.00f) * 2.6f);
    }

    /// <summary>安全出口牌：自发光绿。</summary>
    public static Material ExitGlow()
    {
        return Ensure("HospExitGlow", null,
            new Color(0.06f, 0.22f, 0.10f), 0f, 0.30f,
            new Color(0.10f, 1.00f, 0.35f) * 3.0f);
    }

    /// <summary>白漆/搪瓷：病床架、柜台面。</summary>
    public static Material Enamel()
    {
        return Ensure("HospEnamel", null,
            new Color(0.700f, 0.705f, 0.670f), 0.10f, 0.52f, Color.black);
    }

    /// <summary>旧布：床单、枕头、帘子。</summary>
    public static Material Sheet()
    {
        return Ensure("HospSheet", null,
            new Color(0.660f, 0.660f, 0.615f), 0f, 0.08f, Color.black);
    }

    /// <summary>生锈深铁：太平间柜门、推车。</summary>
    public static Material Rust()
    {
        return Ensure("HospRust", null,
            new Color(0.240f, 0.205f, 0.170f), 0.55f, 0.22f, Color.black);
    }

    /// <summary>血/污渍。</summary>
    public static Material Stain()
    {
        return Ensure("HospStain", null,
            new Color(0.150f, 0.030f, 0.025f), 0f, 0.35f, Color.black);
    }

    /// <summary>血迹贴花 A：透明 Standard，贴地、不写深度、不投影。</summary>
    public static Material BloodDecalA()
    {
        return EnsureDecal("HospBloodDecalA", HospitalTexture.BloodDecalA());
    }

    /// <summary>血迹贴花 B：更碎的一版，叠在 A 上打散轮廓。</summary>
    public static Material BloodDecalB()
    {
        return EnsureDecal("HospBloodDecalB", HospitalTexture.BloodDecalB());
    }

    static Material EnsureDecal(string assetName, Texture2D tex)
    {
        string path = Dir + "/" + assetName + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Standard");
            if (sh == null)
            {
                Debug.LogError("[HospitalMaterials] 找不到 Standard Shader");
                return null;
            }
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }

        m.SetTexture("_MainTex", tex);
        m.color = Color.white;
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Glossiness", 0.08f);
        m.SetFloat("_Mode", 3f);
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.DisableKeyword("_ALPHATEST_ON");
        m.EnableKeyword("_ALPHABLEND_ON");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        m.SetOverrideTag("RenderType", "Transparent");
        m.DisableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", Color.black);

        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>抛光不锈钢：输液架、器械盘。</summary>
    public static Material Steel()
    {
        return Ensure("HospSteel", null,
            new Color(0.560f, 0.575f, 0.585f), 0.85f, 0.70f, Color.black);
    }

    /// <summary>裸露混凝土：B1 顶板、梁、未装修结构。</summary>
    public static Material Concrete()
    {
        return Ensure("HospConcrete", null,
            new Color(0.365f, 0.355f, 0.335f), 0.05f, 0.12f, Color.black);
    }

    // =====================================================================
    static Material Ensure(string assetName, Texture2D tex, Color color,
        float metallic, float smoothness, Color emission)
    {
        string path = Dir + "/" + assetName + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Standard");
            if (sh == null) sh = Shader.Find("Diffuse");
            if (sh == null)
            {
                Debug.LogError("[HospitalMaterials] 找不到 Standard Shader");
                return null;
            }
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }

        m.color = color;
        m.SetTexture("_MainTex", tex);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smoothness);

        if (emission.maxColorComponent > 0.01f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
        }

        EditorUtility.SetDirty(m);
        return m;
    }
}
