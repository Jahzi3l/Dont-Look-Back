using System.IO;
using UnityEngine;
using UnityEditor;

/// <summary>
/// 废弃医院主题的程序化贴图。生成 PNG 落到 Assets/Textures，再按 Repeat 导入，
/// 这样材质是资产、重启 Unity 不会丢贴图。
/// </summary>
public static class HospitalTexture
{
    const int Size = 256;
    const string Dir = "Assets/Textures";

    public static Texture2D WallTile()
    {
        return Bake("HospWallTile", BuildWall);
    }

    public static Texture2D FloorTerrazzo()
    {
        return Bake("HospFloorTerrazzo", BuildFloor);
    }

    public static Texture2D CeilPanel()
    {
        return Bake("HospCeilPanel", BuildCeil);
    }

    public static Texture2D DoorPaint()
    {
        return Bake("HospDoorPaint", BuildDoor);
    }

    /// <summary>血迹贴花 A/B：带 alpha 的不规则血斑，贴地铺，Clamp 导入。</summary>
    public static Texture2D BloodDecalA() { return Bake("HospBloodDecalA", BuildBloodA, true, TextureWrapMode.Clamp); }
    public static Texture2D BloodDecalB() { return Bake("HospBloodDecalB", BuildBloodB, true, TextureWrapMode.Clamp); }

    static Texture2D Bake(string name, System.Func<Color32[]> build,
        bool alpha = false, TextureWrapMode wrap = TextureWrapMode.Repeat)
    {
        if (!Directory.Exists(Dir)) Directory.CreateDirectory(Dir);
        string path = Dir + "/" + name + ".png";

        Color32[] px = build();
        Texture2D tmp = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        tmp.SetPixels32(px);
        tmp.Apply(false);
        File.WriteAllBytes(path, tmp.EncodeToPNG());
        Object.DestroyImmediate(tmp);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null)
        {
            ti.wrapMode = wrap;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = alpha ? 1 : 4;
            ti.mipmapEnabled = !alpha;
            ti.maxTextureSize = 512;
            if (alpha)
            {
                ti.alphaIsTransparency = true;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
            }
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // =====================================================================
    // 墙：下半 1.26m 灰绿护墙 + 深色收边 + 上半脏白瓷砖（8 块宽 × 10 块高）
    // =====================================================================
    static Color32[] BuildWall()
    {
        Color32[] px = new Color32[Size * Size];

        Color tileA = new Color(0.615f, 0.628f, 0.605f);
        Color tileB = new Color(0.540f, 0.552f, 0.530f);
        Color grout = new Color(0.400f, 0.405f, 0.382f);
        Color groutDirt = new Color(0.300f, 0.302f, 0.272f);
        Color wainA = new Color(0.110f, 0.180f, 0.140f);
        Color wainB = new Color(0.150f, 0.230f, 0.178f);
        Color trimC = new Color(0.082f, 0.118f, 0.096f);

        const float vWain = 0.355f;  // 护墙顶（4.2m 墙上的 1.49m）
        const float vTrim = 0.392f;  // 收边顶
        const float groutW = 0.020f;

        for (int y = 0; y < Size; y++)
        {
            float v = (y + 0.5f) / Size;
            for (int x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size;
                Color c;

                if (v < vWain)
                {
                    // 护墙：竖向刷痕 + 返潮霉斑 + 大片脏污
                    float streak = Fbm(u, v, 12, 3, 101);
                    c = Color.Lerp(wainA, wainB, Mathf.Clamp01(0.42f + (streak - 0.5f) * 1.2f));
                    float grime = Fbm(u * 1.3f, v * 0.8f, 6, 4, 149);
                    c = Color.Lerp(c, new Color(0.070f, 0.082f, 0.062f),
                        Mathf.Clamp01((grime - 0.30f) * 1.5f) * 0.62f);
                    float damp = Mathf.Clamp01((0.105f - v) / 0.105f);
                    float mold = Fbm(u * 8f, v * 3.2f, 26, 3, 145);
                    c = Color.Lerp(c, new Color(0.048f, 0.066f, 0.045f),
                        damp * Mathf.Clamp01((mold - 0.22f) * 1.9f) * 0.90f);
                    // 底边深处更暗
                    if (v < 0.024f) c = Color.Lerp(c, trimC, 0.62f);
                }
                else if (v < vTrim)
                {
                    c = trimC;
                }
                else
                {
                    // 瓷砖：8 块宽 × 10 块高
                    float uu = u * 8f;
                    float vv = (v - vTrim) / (1f - vTrim) * 10f;
                    int ix = Mathf.FloorToInt(uu);
                    int iy = Mathf.FloorToInt(vv);
                    float fx = uu - ix;
                    float fy = vv - iy;

                    float gx = Mathf.Min(fx, 1f - fx);
                    float gy = Mathf.Min(fy, 1f - fy);
                    float edge = Mathf.Min(gx, gy);

                    if (edge < groutW)
                    {
                        // 灰缝，积尘很重
                        float dirt = Fbm(uu * 0.5f, vv * 0.5f, 6, 2, 113);
                        c = Color.Lerp(grout, groutDirt, Mathf.Clamp01(dirt * 0.78f + 0.22f));
                    }
                    else
                    {
                        // 每块砖略微不同的色差
                        float t = Hash(ix, iy, 7);
                        c = Color.Lerp(tileA, tileB, t * 0.55f);

                        // 靠近灰缝的一圈微微发暗（勾缝阴影）
                        if (edge < groutW + 0.012f)
                        {
                            float k = 1f - (edge - groutW) / 0.012f;
                            c *= (1f - 0.075f * k);
                        }

                        // 釉面细麻点 + 霉点
                        float speck = Hash(x, y, 13);
                        if (speck > 0.845f) c *= 0.84f;
                        if (speck > 0.978f) c = Color.Lerp(c, new Color(0.13f, 0.15f, 0.11f), 0.55f);
                    }
                }

                // 老化的低频污渍：整体压暗、扩大覆盖面，不做硬边
                float age = Fbm(u, v, 5, 4, 201);
                float flow = Fbm(u * 1.4f, v * 0.6f, 23, 2, 211);
                float dirty = Mathf.Clamp01((age - 0.24f) * 1.25f + (flow - 0.32f) * 0.75f);
                if (dirty > 0.02f)
                {
                    c = Color.Lerp(c, c * new Color(0.60f, 0.61f, 0.56f), Mathf.Clamp01(dirty) * 1.0f);
                }

                // 墙面流挂：从砖缝往下拖的深色细流
                float runs = Fbm(u * 14f, v * 1.2f, 34, 3, 217);
                if (runs > 0.66f)
                    c = Color.Lerp(c, new Color(0.20f, 0.19f, 0.15f), Mathf.Clamp01((runs - 0.66f) * 3.2f) * 0.55f);

                // 干涸的血手印 / 抓痕：很少、很暗，不细看看不出来
                float smear = Fbm(u * 10f, v * 1.8f, 44, 2, 355);
                if (smear > 0.795f && v > vTrim && v < 0.86f)
                    c = Color.Lerp(c, new Color(0.20f, 0.085f, 0.06f), Mathf.Clamp01((smear - 0.795f) * 2.6f) * 0.45f);

                // 天花板渗水：顶部往下拖的黄褐色水痕，范围放宽
                if (v > vTrim)
                {
                    float damp = Mathf.Clamp01((v - 0.74f) / 0.26f);
                    float streak2 = Fbm(u * 9f, v * 1.6f, 31, 3, 331);
                    float water = damp * Mathf.Clamp01((streak2 - 0.26f) * 2.4f);
                    if (water > 0.01f)
                        c = Color.Lerp(c, new Color(0.28f, 0.24f, 0.16f), water * 0.75f);
                    float moldTop = Fbm(u * 6f, v * 2.2f, 27, 3, 337);
                    if (moldTop > 0.72f)
                        c = Color.Lerp(c, new Color(0.10f, 0.11f, 0.07f),
                            Mathf.Clamp01((moldTop - 0.72f) * 2.8f) * 0.55f * damp);
                }

                // 瓷砖掉角/磕碰：更多，只在砖边
                if (v > vTrim)
                {
                    float chip = Hash(x / 7, y / 7, 307);
                    if (chip > 0.972f) c = Color.Lerp(c, new Color(0.50f, 0.47f, 0.40f), 0.62f);
                }

                px[y * Size + x] = ToColor32(c);
            }
        }
        return px;
    }

    // =====================================================================
    // 地：浅灰水磨石 / PVC 地胶（600 方块 + 骨料 + 柔和污渍）
    // =====================================================================
    static Color32[] BuildFloor()
    {
        Color32[] px = new Color32[Size * Size];
        Color baseC = new Color(0.505f, 0.512f, 0.492f);

        for (int y = 0; y < Size; y++)
        {
            float v = (y + 0.5f) / Size;
            for (int x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size;

                float n = Fbm(u, v, 9, 4, 401);
                Color c = baseC * (0.93f + n * 0.13f);

                // 骨料
                float agg = Hash(x / 2, y / 2, 409);
                if (agg > 0.905f)
                    c = Color.Lerp(c, new Color(0.700f, 0.705f, 0.655f), 0.70f);
                else if (agg < 0.055f)
                    c = Color.Lerp(c, new Color(0.285f, 0.290f, 0.268f), 0.60f);
                else if (agg > 0.840f && agg < 0.875f)
                    c = Color.Lerp(c, new Color(0.585f, 0.520f, 0.435f), 0.45f);

                // 600mm 方块缝
                float du = Mathf.Abs(Mathf.Repeat(u * 6f, 1f) - 0.5f);
                float dv = Mathf.Abs(Mathf.Repeat(v * 6f, 1f) - 0.5f);
                float edge = 0.5f - Mathf.Max(du, dv);
                if (edge < 0.006f)
                    c = Color.Lerp(c, new Color(0.330f, 0.335f, 0.315f), 0.70f);

                // 大块污渍：成片发黑，重度
                float stain = Fbm(u, v, 4, 3, 411);
                if (stain > 0.34f)
                {
                    float k = Mathf.Clamp01((stain - 0.34f) * 1.55f);
                    c = Color.Lerp(c, c * new Color(0.55f, 0.56f, 0.50f), k * 0.88f);
                }

                // 积水 / 湿痕：压暗、稍偏冷
                float wet = Fbm(u * 2.1f, v * 2.3f, 7, 3, 431);
                if (wet > 0.575f)
                {
                    float k = Mathf.Clamp01((wet - 0.575f) * 2.4f);
                    c = Color.Lerp(c, new Color(0.255f, 0.275f, 0.255f), k * 0.55f);
                }

                // 裂缝：细、断续、发黑
                float ridge = Mathf.Abs(Fbm(u * 3.3f, v * 1.7f, 13, 3, 441) - 0.5f);
                if (ridge < 0.010f) c *= 0.42f;

                // 鞋印 / 担架轮拖痕：更密
                float scuff = Fbm(u * 3f, v * 1f, 40, 2, 421);
                if (scuff > 0.70f) c *= Mathf.Lerp(0.90f, 0.74f, Mathf.Clamp01((scuff - 0.70f) * 3f));

                px[y * Size + x] = ToColor32(c);
            }
        }
        return px;
    }

    // =====================================================================
    // 顶：米白矿棉板 + 板缝 + 吸音孔 + 水渍
    // =====================================================================
    static Color32[] BuildCeil()
    {
        Color32[] px = new Color32[Size * Size];
        Color baseC = new Color(0.800f, 0.790f, 0.742f);

        for (int y = 0; y < Size; y++)
        {
            float v = (y + 0.5f) / Size;
            for (int x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size;

                float pu = Mathf.Repeat(u * 3f, 1f);
                float pv = Mathf.Repeat(v * 3f, 1f);
                float edge = Mathf.Min(Mathf.Min(pu, 1f - pu), Mathf.Min(pv, 1f - pv));
                bool seam = edge < 0.018f;

                Color c;
                if (seam)
                {
                    c = new Color(0.505f, 0.500f, 0.455f);
                }
                else
                {
                    float n = Fbm(u, v, 8, 3, 501);
                    c = baseC * (0.93f + n * 0.11f);

                    float hole = Hash(x, y, 511);
                    if (hole > 0.880f) c *= 0.82f;
                }

                // 渗水黄斑 + 霉点：范围大、更深
                float stain = Fbm(u, v, 4, 4, 521);
                if (stain > 0.40f)
                {
                    float k = Mathf.Clamp01((stain - 0.40f) * 1.7f);
                    c = Color.Lerp(c, new Color(0.55f, 0.48f, 0.33f), k * 0.78f);
                }
                float mold = Fbm(u * 5f, v * 4f, 21, 3, 527);
                if (mold > 0.66f)
                    c = Color.Lerp(c, new Color(0.26f, 0.26f, 0.20f), Mathf.Clamp01((mold - 0.66f) * 2.6f) * 0.55f);

                px[y * Size + x] = ToColor32(c);
            }
        }
        return px;
    }

    // =====================================================================
    // 门：灰绿病区铁门，竖向刷痕 + 掉漆 + 锈
    // =====================================================================
    static Color32[] BuildDoor()
    {
        Color32[] px = new Color32[Size * Size];
        Color baseC = new Color(0.235f, 0.300f, 0.250f);

        for (int y = 0; y < Size; y++)
        {
            float v = (y + 0.5f) / Size;
            for (int x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size;

                // 竖向刷痕
                float brush = Fbm(u, v, 34, 2, 601);
                Color c = baseC * (0.88f + brush * 0.22f);

                // 掉漆露底
                float chip = Fbm(u, v, 5, 4, 611);
                if (chip > 0.600f)
                {
                    float k = Mathf.Clamp01((chip - 0.600f) * 2.8f);
                    c = Color.Lerp(c, new Color(0.455f, 0.465f, 0.430f), k * 0.92f);
                }

                // 锈斑
                float rust = Fbm(u, v, 8, 3, 621);
                if (rust > 0.660f)
                    c = Color.Lerp(c, new Color(0.370f, 0.215f, 0.100f), Mathf.Clamp01((rust - 0.660f) * 3.2f) * 0.90f);

                // 底部踢脚线一段深色 + 湿污
                if (v < 0.120f) c = Color.Lerp(c, new Color(0.085f, 0.095f, 0.080f), 0.85f);

                px[y * Size + x] = ToColor32(c);
            }
        }
        return px;
    }

    // =====================================================================
    // 血迹贴花：不规则分瓣 + 干涸圈 + 飞溅点，带 alpha
    // =====================================================================
    static Color32[] BuildBloodA() { return BuildBlood(611, 1.00f, 0f); }
    static Color32[] BuildBloodB() { return BuildBlood(977, 0.82f, 1.7f); }

    static Color32[] BuildBlood(int seed, float size, float phase)
    {
        Color32[] px = new Color32[Size * Size];
        Color deep = new Color(0.170f, 0.020f, 0.016f);
        Color mid = new Color(0.290f, 0.038f, 0.028f);
        Color dry = new Color(0.135f, 0.048f, 0.030f);

        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size;
                float v = (y + 0.5f) / Size;
                float du = (u - 0.5f) * 2f / size;
                float dv = (v - 0.5f) * 2f / size;
                float r = Mathf.Sqrt(du * du + dv * dv);
                float ang = Mathf.Atan2(dv, du);

                float lobe = 0.105f * Mathf.Sin(ang * 3f + 1.10f + phase)
                           + 0.062f * Mathf.Sin(ang * 5f - 0.40f + phase * 1.7f)
                           + 0.040f * Mathf.Sin(ang * 9f + 2.30f - phase);
                float warp = Fbm(u * 2.7f, v * 2.7f, 3, 4, seed) - 0.5f;
                float rr = r + lobe + warp * 0.17f;

                float a = 1f - Smooth01(0.54f, 0.93f, rr);
                float rim = Smooth01(0.56f, 0.74f, rr) * (1f - Smooth01(0.78f, 0.94f, rr));
                float grain = Fbm(u * 11f, v * 11f, 4, 3, seed + 37);
                a *= 0.80f + 0.20f * grain;

                Color c = rr < 0.42f
                    ? Color.Lerp(deep, mid, Smooth01(0.10f, 0.42f, rr) * 0.65f)
                    : Color.Lerp(mid, dry, Smooth01(0.42f, 0.85f, rr));
                c = Color.Lerp(c, dry, rim * 0.55f) * (0.86f + 0.14f * grain);
                a = Mathf.Clamp01(a);

                // 飞溅：主斑外撒 7 颗小点
                for (int k = 0; k < 7; k++)
                {
                    float sx = 0.5f + (Hash(k, 11, seed) - 0.5f) * 1.06f;
                    float sy = 0.5f + (Hash(k, 23, seed) - 0.5f) * 1.06f;
                    float rad = 0.010f + Hash(k, 31, seed) * 0.018f;
                    float dx = u - sx, dy = v - sy;
                    float d2 = dx * dx + dy * dy;
                    if (d2 >= rad * rad) continue;
                    float t = Mathf.Sqrt(d2) / rad;
                    float sa = (1f - t) * (1f - t) * 1.25f;
                    if (sa <= a) continue;
                    a = Mathf.Clamp01(sa);
                    c = Color.Lerp(c, mid, 0.55f);
                }

                // 贴花外圈归零，Quad 边界不会露方框
                if (rr > 0.97f) a = 0f;

                px[y * Size + x] = ToColor32(c, a);
            }
        }
        return px;
    }

    static float Smooth01(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / Mathf.Max(0.0001f, b - a));
        return t * t * (3f - 2f * t);
    }

    // =====================================================================
    // 噪声
    // =====================================================================
    static Color32 ToColor32(Color c)
    {
        return ToColor32(c, 1f);
    }

    static Color32 ToColor32(Color c, float a)
    {
        return new Color32(
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.r * 255f), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * 255f), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * 255f), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
    }

    static float Fbm(float u, float v, int period, int octaves, int seed)
    {
        float sum = 0f, amp = 0.58f, norm = 0f;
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
        int x0 = Mathf.FloorToInt(x);
        int y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);

        int x1 = Wrap(x0 + 1, period);
        int y1 = Wrap(y0 + 1, period);
        x0 = Wrap(x0, period);
        y0 = Wrap(y0, period);

        float a = Hash(x0, y0, seed);
        float b = Hash(x1, y0, seed);
        float c = Hash(x0, y1, seed);
        float d = Hash(x1, y1, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    static int Wrap(int v, int period)
    {
        return ((v % period) + period) % period;
    }

    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            int n = x * 374761393 + y * 668265263 + seed * 1442695041;
            n = (n ^ (n >> 13)) * 1274126177;
            n = n ^ (n >> 16);
            return (n & 0xFFFFFF) / 16777215f;
        }
    }
}
