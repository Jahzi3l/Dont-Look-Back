using System.Collections.Generic;
using UnityEngine;

/// <summary>表面类型：只影响贴图细节和默认光泽，不影响颜色。</summary>
public enum ProcSurface
{
    Plain,
    Cloth,
    Skin,
    Leather,
    Metal,
    Wood,
    Hair,
    Bone,
}

/// <summary>
/// 程序化表面细节：给纯色 Standard 材质加可平铺的织物/皮肤/皮革/金属/木纹/毛发贴图与法线，
/// 让近景不再是塑料球。全部在首次使用时生成一次并缓存。
/// </summary>
public static class ProcTexture
{
    const int Size = 128;

    static readonly Dictionary<ProcSurface, Texture2D> s_albedo = new Dictionary<ProcSurface, Texture2D>();
    static readonly Dictionary<ProcSurface, Texture2D> s_normal = new Dictionary<ProcSurface, Texture2D>();

    public static Texture2D Detail(ProcSurface surface)
    {
        Texture2D t;
        if (s_albedo.TryGetValue(surface, out t) && t != null) return t;
        t = Build(surface);
        s_albedo[surface] = t;
        return t;
    }

    public static Texture2D NormalMap(ProcSurface surface)
    {
        Texture2D t;
        if (s_normal.TryGetValue(surface, out t) && t != null) return t;
        t = BuildNormal(Detail(surface));
        s_normal[surface] = t;
        return t;
    }

    /// <summary>把细节贴图和法线接到一个 Standard 材质上。</summary>
    public static void Apply(Material m, ProcSurface surface, float normalStrength)
    {
        if (m == null || surface == ProcSurface.Plain) return;
        m.SetTexture("_MainTex", Detail(surface));
        m.SetTexture("_BumpMap", NormalMap(surface));
        m.EnableKeyword("_NORMALMAP");
        m.SetFloat("_BumpScale", Mathf.Clamp(normalStrength, 0f, 3f));
    }

    // =====================================================================
    // 生成
    // =====================================================================
    static Texture2D Build(ProcSurface surface)
    {
        Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true);
        tex.name = "Proc_" + surface;
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 4;

        Color32[] px = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
        {
            float v = y / (float)Size;
            for (int x = 0; x < Size; x++)
            {
                float u = x / (float)Size;
                float k = Sample(surface, u, v);
                byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(k * 255f), 0, 255);
                px[y * Size + x] = new Color32(g, g, g, 255);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(true);
        return tex;
    }

    static Texture2D BuildNormal(Texture2D albedo)
    {
        Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true);
        tex.name = albedo.name + "_N";
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 4;

        Color32[] src = albedo.GetPixels32();
        Color32[] px = new Color32[Size * Size];
        const float strength = 2.2f;

        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float hl = Lum(src[y * Size + Wrap(x - 1)]);
                float hr = Lum(src[y * Size + Wrap(x + 1)]);
                float hd = Lum(src[Wrap(y - 1) * Size + x]);
                float hu = Lum(src[Wrap(y + 1) * Size + x]);

                Vector3 n = new Vector3((hl - hr) * strength, (hd - hu) * strength, 1f).normalized;
                px[y * Size + x] = new Color32(
                    (byte)Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f),
                    (byte)Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f),
                    (byte)Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f),
                    255);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(true);
        return tex;
    }

    static int Wrap(int i)
    {
        return ((i % Size) + Size) % Size;
    }

    static float Lum(Color32 c)
    {
        return (c.r * 0.299f + c.g * 0.587f + c.b * 0.114f) / 255f;
    }

    // =====================================================================
    // 各表面亮度场（0..1，越亮越高）
    // =====================================================================
    static float Sample(ProcSurface s, float u, float v)
    {
        switch (s)
        {
            case ProcSurface.Cloth:
            {
                // 细密织纹 + 低频污渍 + 一点毛边
                float weave = Mathf.Sin(u * Mathf.PI * 2f * 26f) * Mathf.Sin(v * Mathf.PI * 2f * 26f);
                float dirt = Fbm(u, v, 4, 3, 11) - 0.5f;
                float fiber = (float)Hash(Mathf.FloorToInt(u * 512f), Mathf.FloorToInt(v * 512f), 512, 3) - 0.5f;
                return Mathf.Clamp(0.955f + weave * 0.022f + dirt * 0.075f + fiber * 0.012f, 0f, 1f);
            }
            case ProcSurface.Skin:
            {
                float mottle = Fbm(u, v, 5, 4, 21);
                float pores = Fbm(u, v, 32, 2, 27);
                float blotch = Fbm(u, v, 9, 3, 33);
                float k = 0.93f + (mottle - 0.5f) * 0.10f + (pores - 0.5f) * 0.035f;
                if (blotch > 0.72f) k -= (blotch - 0.72f) * 0.55f; // 暗斑
                return Mathf.Clamp(k, 0f, 1f);
            }
            case ProcSurface.Leather:
            {
                // 粒面：高频细胞状 + 裂纹
                float grain = Fbm(u, v, 28, 3, 41);
                float ridge = 1f - Mathf.Abs(Fbm(u, v, 9, 3, 45) * 2f - 1f);
                float wear = Fbm(u, v, 4, 2, 49);
                float k = 0.92f + (grain - 0.5f) * 0.07f + ridge * 0.03f + (wear - 0.5f) * 0.06f;
                return Mathf.Clamp(k, 0f, 1f);
            }
            case ProcSurface.Metal:
            {
                // 拉丝 + 锈蚀
                float brush = (float)Hash(0, Mathf.FloorToInt(v * 900f), 900, 53) - 0.5f;
                float rust = Fbm(u, v, 5, 4, 57);
                float k = 0.945f + brush * 0.035f;
                if (rust > 0.62f) k -= (rust - 0.62f) * 0.8f;
                return Mathf.Clamp(k, 0f, 1f);
            }
            case ProcSurface.Wood:
            {
                float warp = Fbm(u, v, 4, 3, 61);
                float rings = Mathf.Sin((v * 9f + warp * 3.5f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                float grain = Fbm(u, v, 60, 2, 65);
                float k = 0.90f + rings * 0.07f + (grain - 0.5f) * 0.05f;
                return Mathf.Clamp(k, 0f, 1f);
            }
            case ProcSurface.Hair:
            {
                // 沿 v 的细长条纹，模拟毛发
                float strand = Fbm(u * 4f, v, 24, 3, 71);
                float fine = (float)Hash(Mathf.FloorToInt(u * 700f), Mathf.FloorToInt(v * 24f), 700, 73) - 0.5f;
                float k = 0.86f + (strand - 0.5f) * 0.18f + fine * 0.06f;
                return Mathf.Clamp(k, 0f, 1f);
            }
            case ProcSurface.Bone:
            {
                float mottle = Fbm(u, v, 6, 4, 81);
                float crack = 1f - Mathf.Abs(Fbm(u, v, 14, 2, 85) * 2f - 1f);
                float k = 0.94f + (mottle - 0.5f) * 0.08f - Mathf.Pow(crack, 8f) * 0.18f;
                return Mathf.Clamp(k, 0f, 1f);
            }
            default:
                return 1f;
        }
    }

    // =====================================================================
    // 可平铺值噪声
    // =====================================================================
    static float Fbm(float u, float v, int period, int octaves, int seed)
    {
        float sum = 0f, amp = 0.55f, norm = 0f;
        int p = period;
        for (int i = 0; i < octaves; i++)
        {
            sum += amp * Noise(u * p, v * p, p, seed + i * 17);
            norm += amp;
            amp *= 0.5f;
            p *= 2;
        }
        return sum / Mathf.Max(0.0001f, norm);
    }

    static float Noise(float x, float y, int period, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);

        float a = Hash(x0, y0, period, seed);
        float b = Hash(x0 + 1, y0, period, seed);
        float c = Hash(x0, y0 + 1, period, seed);
        float d = Hash(x0 + 1, y0 + 1, period, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    static float Hash(int x, int y, int period, int seed)
    {
        x = ((x % period) + period) % period;
        y = ((y % period) + period) % period;
        unchecked
        {
            int n = x * 374761393 + y * 668265263 + seed * 1442695041;
            n = (n ^ (n >> 13)) * 1274126177;
            n = n ^ (n >> 16);
            return (n & 0xFFFFFF) / 16777215f;
        }
    }
}
