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

    static Texture2D Bake(string name, System.Func<Color32[]> build)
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
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 4;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 512;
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
                    // 护墙：竖向刷痕，轻微不均
                    float streak = Fbm(u, v, 12, 3, 101);
                    c = Color.Lerp(wainA, wainB, Mathf.Clamp01(0.42f + (streak - 0.5f) * 1.2f));
                    // 底边深处更暗
                    if (v < 0.020f) c = Color.Lerp(c, trimC, 0.45f);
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
                        // 灰缝，带点积尘
                        float dirt = Fbm(uu * 0.5f, vv * 0.5f, 6, 2, 113);
                        c = Color.Lerp(grout, groutDirt, dirt * 0.45f);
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

                        // 釉面细麻点
                        float speck = Hash(x, y, 13);
                        if (speck > 0.955f) c *= 0.90f;
                    }
                }

                // 老化的低频污渍：柔和压暗，不做硬边
                float age = Fbm(u, v, 5, 4, 201);
                float flow = Fbm(u * 1.4f, v * 0.6f, 23, 2, 211);
                float dirty = Mathf.Clamp01((age - 0.42f) * 1.1f + (flow - 0.55f) * 0.55f);
                if (dirty > 0.02f)
                {
                    c = Color.Lerp(c, c * new Color(0.70f, 0.71f, 0.66f), Mathf.Clamp01(dirty) * 0.85f);
                }

                // 天花板渗水：顶部往下拖的黄褐色水痕
                if (v > vTrim)
                {
                    float damp = Mathf.Clamp01((v - 0.88f) / 0.12f);
                    float streak2 = Fbm(u * 9f, v * 1.6f, 31, 3, 331);
                    float water = damp * Mathf.Clamp01((streak2 - 0.30f) * 2.2f);
                    if (water > 0.01f)
                        c = Color.Lerp(c, new Color(0.30f, 0.27f, 0.19f), water * 0.55f);
                }

                // 瓷砖掉角/磕碰：极少量，只在砖边
                if (v > vTrim)
                {
                    float chip = Hash(x / 7, y / 7, 307);
                    if (chip > 0.992f) c = Color.Lerp(c, new Color(0.52f, 0.50f, 0.45f), 0.55f);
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

                // 大块柔和污渍
                float stain = Fbm(u, v, 4, 3, 411);
                if (stain > 0.50f)
                {
                    float k = Mathf.Clamp01((stain - 0.50f) * 1.7f);
                    c = Color.Lerp(c, c * new Color(0.62f, 0.63f, 0.58f), k * 0.7f);
                }

                // 鞋印/划痕：极淡的短线
                float scuff = Fbm(u * 3f, v * 1f, 40, 2, 421);
                if (scuff > 0.845f) c *= 0.90f;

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
                    c = new Color(0.605f, 0.600f, 0.552f);
                }
                else
                {
                    float n = Fbm(u, v, 8, 3, 501);
                    c = baseC * (0.95f + n * 0.10f);

                    float hole = Hash(x, y, 511);
                    if (hole > 0.935f) c *= 0.86f;
                }

                // 渗水黄斑：柔和
                float stain = Fbm(u, v, 4, 4, 521);
                if (stain > 0.585f)
                {
                    float k = Mathf.Clamp01((stain - 0.585f) * 1.6f);
                    c = Color.Lerp(c, new Color(0.585f, 0.520f, 0.370f), k * 0.55f);
                }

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
                if (chip > 0.720f)
                {
                    float k = Mathf.Clamp01((chip - 0.720f) * 3.0f);
                    c = Color.Lerp(c, new Color(0.470f, 0.480f, 0.445f), k * 0.85f);
                }

                // 锈斑
                float rust = Fbm(u, v, 8, 3, 621);
                if (rust > 0.815f)
                    c = Color.Lerp(c, new Color(0.395f, 0.235f, 0.115f), Mathf.Clamp01((rust - 0.815f) * 3.0f) * 0.80f);

                // 底部踢脚线一段深色
                if (v < 0.075f) c = Color.Lerp(c, new Color(0.105f, 0.115f, 0.100f), 0.75f);

                px[y * Size + x] = ToColor32(c);
            }
        }
        return px;
    }

    // =====================================================================
    // 噪声
    // =====================================================================
    static Color32 ToColor32(Color c)
    {
        return new Color32(
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.r * 255f), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * 255f), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * 255f), 0, 255),
            255);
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
