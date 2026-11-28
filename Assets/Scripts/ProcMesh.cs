using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 程序化网格工具箱：用连续曲面替代“球 + 胶囊 + 方块”的积木拼装。
/// 所有网格都以局部原点为基准、尺寸 1 左右，调用方继续用 Transform 的 position/rotation/scale 摆放。
/// </summary>
public static class ProcMesh
{
    // =====================================================================
    // 沿路径放样：四肢、手指、角、绳子、刀刃、尾巴
    // =====================================================================
    /// <summary>
    /// 沿 spine 放样椭圆截面管。spine 至少 2 点，rx/rz 与 spine 等长。
    /// smooth 为每段 Catmull-Rom 细分数；2 点直线可传 1。
    /// </summary>
    public static Mesh Tube(Vector3[] spine, float[] rx, float[] rz, int sides,
                            bool capStart, bool capEnd, int smooth)
    {
        if (spine == null || spine.Length < 2 || sides < 3) return null;

        List<Vector3> pts;
        List<float> ax, az;
        BuildSpine(spine, rx, rz, Mathf.Max(1, smooth), out pts, out ax, out az);

        int rings = pts.Count;
        List<Vector3> verts = new List<Vector3>(rings * sides + 2);
        List<Vector2> uvs = new List<Vector2>(rings * sides + 2);

        // 平行传输帧，避免扭转
        Vector3 t0 = SafeDir(pts[1] - pts[0]);
        Vector3 seed = Mathf.Abs(Vector3.Dot(t0, Vector3.up)) < 0.85f ? Vector3.up : Vector3.forward;
        Vector3 right = Vector3.Cross(t0, seed).normalized;

        for (int k = 0; k < rings; k++)
        {
            Vector3 t = k == 0 ? SafeDir(pts[1] - pts[0])
                      : k == rings - 1 ? SafeDir(pts[rings - 1] - pts[rings - 2])
                      : SafeDir(pts[k + 1] - pts[k - 1]);

            // 把上一圈的 right 投影到当前截面
            Vector3 r = right - t * Vector3.Dot(right, t);
            if (r.sqrMagnitude < 1e-6f)
            {
                Vector3 alt = Mathf.Abs(Vector3.Dot(t, Vector3.up)) < 0.85f ? Vector3.up : Vector3.forward;
                r = Vector3.Cross(t, alt);
            }
            r.Normalize();
            right = r;
            Vector3 up = Vector3.Cross(t, r).normalized;

            for (int j = 0; j < sides; j++)
            {
                float a = j / (float)sides * Mathf.PI * 2f;
                Vector3 p = pts[k] + r * (Mathf.Cos(a) * ax[k]) + up * (Mathf.Sin(a) * az[k]);
                verts.Add(p);
                uvs.Add(new Vector2(j / (float)sides, k / (float)(rings - 1)));
            }
        }

        List<int> tris = new List<int>(sides * (rings - 1) * 6 + sides * 6);
        for (int k = 0; k < rings - 1; k++)
        {
            for (int j = 0; j < sides; j++)
            {
                int j1 = (j + 1) % sides;
                int a = k * sides + j;
                int b = k * sides + j1;
                int c = (k + 1) * sides + j;
                int d = (k + 1) * sides + j1;
                AddQuad(tris, a, b, c, d);
            }
        }

        // 端盖：锥形收口的关节处基本被遮住，但刀尖/绳头这类会露出来
        if (capStart) AddCap(verts, uvs, tris, 0, sides, true);
        if (capEnd) AddCap(verts, uvs, tris, rings - 1, sides, false);

        Mesh m = new Mesh();
        m.name = "Tube";
        m.vertices = verts.ToArray();
        m.uv = uvs.ToArray();
        m.triangles = tris.ToArray();
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    /// <summary>两半径直线管（胶囊退化成圆润圆柱的替代）。2 点、无弯曲。</summary>
    public static Mesh Tube(Vector3 a, Vector3 b, float r0, float r1, int sides, int caps)
    {
        return Tube(new Vector3[] { a, b }, new float[] { r0, r1 }, new float[] { r0, r1 },
                    sides, caps > 0, caps > 0, 1);
    }

    static void BuildSpine(Vector3[] spine, float[] rx, float[] rz, int smooth,
                           out List<Vector3> pts, out List<float> ax, out List<float> az)
    {
        pts = new List<Vector3>();
        ax = new List<float>();
        az = new List<float>();
        int n = spine.Length;
        if (smooth <= 1 || n < 3)
        {
            for (int i = 0; i < n; i++)
            {
                pts.Add(spine[i]);
                ax.Add(rx[i]);
                az.Add(rz[i]);
            }
            return;
        }

        for (int i = 0; i < n - 1; i++)
        {
            Vector3 p0 = spine[Mathf.Max(0, i - 1)];
            Vector3 p1 = spine[i];
            Vector3 p2 = spine[i + 1];
            Vector3 p3 = spine[Mathf.Min(n - 1, i + 2)];
            float r0x = rx[Mathf.Max(0, i - 1)], r1x = rx[i], r2x = rx[i + 1], r3x = rx[Mathf.Min(n - 1, i + 2)];
            float r0z = rz[Mathf.Max(0, i - 1)], r1z = rz[i], r2z = rz[i + 1], r3z = rz[Mathf.Min(n - 1, i + 2)];
            for (int k = 0; k < smooth; k++)
            {
                float t = k / (float)smooth;
                pts.Add(CatmullRom(p0, p1, p2, p3, t));
                ax.Add(CatmullRom(r0x, r1x, r2x, r3x, t));
                az.Add(CatmullRom(r0z, r1z, r2z, r3z, t));
            }
        }
        pts.Add(spine[n - 1]);
        ax.Add(rx[n - 1]);
        az.Add(rz[n - 1]);
    }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * ((2f * p1) + (-p0 + p2) * t +
                       (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                       (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    static float CatmullRom(float p0, float p1, float p2, float p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * ((2f * p1) + (-p0 + p2) * t +
                       (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                       (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    static void AddCap(List<Vector3> verts, List<Vector2> uvs, List<int> tris, int ring, int sides, bool start)
    {
        Vector3 center = Vector3.zero;
        for (int j = 0; j < sides; j++) center += verts[ring * sides + j];
        center /= sides;

        int c = verts.Count;
        verts.Add(center);
        uvs.Add(new Vector2(0.5f, start ? 0f : 1f));

        for (int j = 0; j < sides; j++)
        {
            int j1 = (j + 1) % sides;
            int a = ring * sides + j;
            int b = ring * sides + j1;
            if (start) { tris.Add(c); tris.Add(b); tris.Add(a); }
            else { tris.Add(c); tris.Add(a); tris.Add(b); }
        }
    }

    // =====================================================================
    // 球 / 圆角块（头、肩、胸、手、蹄、鞋、背包）
    // =====================================================================
    /// <summary>经纬球，radii 为三轴半径。deform 可选，传入单位球面坐标并返回偏移后的点（用于压扁脸、拉长口鼻）。</summary>
    public static Mesh Ball(Vector3 radii, int lon, int lat, Func<Vector3, Vector3> deform)
    {
        lon = Mathf.Max(6, lon);
        lat = Mathf.Max(4, lat);

        int rings = lat - 1;
        int vcount = 2 + rings * lon;
        Vector3[] verts = new Vector3[vcount];
        Vector2[] uvs = new Vector2[vcount];

        Vector3 top = new Vector3(0f, radii.y, 0f);
        Vector3 bottom = new Vector3(0f, -radii.y, 0f);
        verts[0] = top;
        verts[1] = bottom;
        uvs[0] = new Vector2(0.5f, 1f);
        uvs[1] = new Vector2(0.5f, 0f);

        for (int k = 0; k < rings; k++)
        {
            float v = (k + 1f) / lat * Mathf.PI;      // 0..pi
            float sv = Mathf.Sin(v), cv = Mathf.Cos(v);
            for (int j = 0; j < lon; j++)
            {
                float u = j / (float)lon * Mathf.PI * 2f;
                Vector3 unit = new Vector3(sv * Mathf.Cos(u), cv, sv * Mathf.Sin(u));
                Vector3 p = new Vector3(unit.x * radii.x, unit.y * radii.y, unit.z * radii.z);
                if (deform != null) p = deform(unit);
                verts[2 + k * lon + j] = p;
                uvs[2 + k * lon + j] = new Vector2(j / (float)lon, 1f - (k + 1f) / lat);
            }
        }

        List<int> tris = new List<int>();
        // 顶盖
        for (int j = 0; j < lon; j++)
        {
            int a = 2 + j;
            int b = 2 + (j + 1) % lon;
            tris.Add(0); tris.Add(a); tris.Add(b);
        }
        // 中间
        for (int k = 0; k < rings - 1; k++)
        {
            for (int j = 0; j < lon; j++)
            {
                int j1 = (j + 1) % lon;
                int a = 2 + k * lon + j;
                int b = 2 + k * lon + j1;
                int c = 2 + (k + 1) * lon + j;
                int d = 2 + (k + 1) * lon + j1;
                AddQuad(tris, a, b, c, d);
            }
        }
        // 底盖
        int last = 2 + (rings - 1) * lon;
        for (int j = 0; j < lon; j++)
        {
            int a = last + j;
            int b = last + (j + 1) % lon;
            tris.Add(1); tris.Add(a); tris.Add(b);
        }

        Mesh m = MakeMesh(verts, uvs, tris);
        EnsureOutward(m);
        m.name = "Ball";
        return m;
    }

    public static Mesh Ball(Vector3 radii, int lon, int lat)
    {
        return Ball(radii, lon, lat, null);
    }

    /// <summary>
    /// 超椭球：e=1 是球，e≈0.45 是圆角块，e≈0.2 接近方盒但边缘仍有倒角。
    /// 用于背包、鞋、刀背、护手、石块。
    /// </summary>
    public static Mesh Block(Vector3 radii, float e, int lon, int lat)
    {
        lon = Mathf.Max(8, lon);
        lat = Mathf.Max(6, lat);
        e = Mathf.Clamp(e, 0.12f, 1f);

        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        int rings = lat + 1;
        for (int k = 0; k <= lat; k++)
        {
            float v = (k / (float)lat) * Mathf.PI;
            float sv = Mathf.Sin(v), cv = Mathf.Cos(v);
            for (int j = 0; j < lon; j++)
            {
                float u = j / (float)lon * Mathf.PI * 2f;
                float x = radii.x * SignPow(sv, e) * SignPow(Mathf.Cos(u), e);
                float y = radii.y * SignPow(cv, e);
                float z = radii.z * SignPow(sv, e) * SignPow(Mathf.Sin(u), e);
                verts.Add(new Vector3(x, y, z));
                uvs.Add(new Vector2(j / (float)lon, 1f - k / (float)lat));
            }
        }

        List<int> tris = new List<int>();
        for (int k = 0; k < lat; k++)
        {
            for (int j = 0; j < lon; j++)
            {
                int j1 = (j + 1) % lon;
                int a = k * lon + j;
                int b = k * lon + j1;
                int c = (k + 1) * lon + j;
                int d = (k + 1) * lon + j1;
                AddQuad(tris, a, b, c, d);
            }
        }

        Mesh m = MakeMesh(verts.ToArray(), uvs.ToArray(), tris);
        EnsureOutward(m);
        m.name = "Block";
        return m;
    }

    // =====================================================================
    // 布带 / 毛发 / 缠布（下摆、破布、鬃毛、笼头）
    // =====================================================================
    /// <summary>
    /// 沿 points 生成一条布带。widths 给每点宽度，face 为带面朝向（大致沿表面法线）。
    /// wave/waveFreq 让布面有起伏，避免像纸片。
    /// </summary>
    public static Mesh Ribbon(Vector3[] points, float[] widths, Vector3 face,
                              float wave, float waveFreq, int subdiv, bool doubleSided)
    {
        if (points == null || points.Length < 2) return null;

        List<Vector3> pts = new List<Vector3>();
        List<float> ws = new List<float>();
        int n = points.Length;
        if (subdiv <= 1 || n < 3)
        {
            pts.AddRange(points);
            ws.AddRange(widths);
        }
        else
        {
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 p0 = points[Mathf.Max(0, i - 1)];
                Vector3 p1 = points[i];
                Vector3 p2 = points[i + 1];
                Vector3 p3 = points[Mathf.Min(n - 1, i + 2)];
                float w0 = widths[Mathf.Max(0, i - 1)], w1 = widths[i];
                float w2 = widths[i + 1], w3 = widths[Mathf.Min(n - 1, i + 2)];
                for (int k = 0; k < subdiv; k++)
                {
                    float t = k / (float)subdiv;
                    pts.Add(CatmullRom(p0, p1, p2, p3, t));
                    ws.Add(CatmullRom(w0, w1, w2, w3, t));
                }
            }
            pts.Add(points[n - 1]);
            ws.Add(widths[n - 1]);
        }

        int count = pts.Count;
        List<Vector3> verts = new List<Vector3>(count * 2);
        List<Vector2> uvs = new List<Vector2>(count * 2);
        Vector3 faceN = face.sqrMagnitude > 1e-6f ? face.normalized : Vector3.forward;

        for (int i = 0; i < count; i++)
        {
            Vector3 tan = i == 0 ? SafeDir(pts[1] - pts[0])
                        : i == count - 1 ? SafeDir(pts[count - 1] - pts[count - 2])
                        : SafeDir(pts[i + 1] - pts[i - 1]);
            Vector3 side = Vector3.Cross(tan, faceN);
            if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(tan, Vector3.up);
            side.Normalize();
            Vector3 normal = Vector3.Cross(side, tan).normalized;

            float w = Mathf.Max(0.001f, ws[i]);
            float waveK = wave * Mathf.Sin(i / (float)Mathf.Max(1, count - 1) * Mathf.PI * 2f * waveFreq);
            float waveEdge = wave * 0.45f * Mathf.Sin(i * 1.7f);
            verts.Add(pts[i] - side * (w * 0.5f) + normal * (waveK - waveEdge));
            verts.Add(pts[i] + side * (w * 0.5f) + normal * (waveK + waveEdge));
            uvs.Add(new Vector2(0f, i / (float)(count - 1)));
            uvs.Add(new Vector2(1f, i / (float)(count - 1)));
        }

        List<int> tris = new List<int>(count * 6);
        for (int i = 0; i < count - 1; i++)
        {
            int a = i * 2, b = i * 2 + 1, c = (i + 1) * 2, d = (i + 1) * 2 + 1;
            AddQuad(tris, a, b, c, d);
            if (doubleSided)
            {
                AddQuad(tris, a, d, b, c);
            }
        }

        Mesh m = MakeMesh(verts.ToArray(), uvs.ToArray(), tris);
        m.name = "Ribbon";
        return m;
    }

    // =====================================================================
    // 环 / 带子（腰带、笼头、指环、缠布圈）
    // =====================================================================
    /// <summary>绕 Y 轴的椭圆环。tubeR 为截面半径，可做扁平带（tubeZ 单独给）。</summary>
    public static Mesh Ring(float radiusX, float radiusZ, float tubeR, float tubeZ,
                            int segments, int tubeSides, float arcDegrees)
    {
        segments = Mathf.Max(6, segments);
        tubeSides = Mathf.Max(4, tubeSides);
        float arc = Mathf.Clamp(arcDegrees, 10f, 360f) * Mathf.Deg2Rad;

        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();

        for (int i = 0; i <= segments; i++)
        {
            float a = i / (float)segments * arc;
            Vector3 center = new Vector3(Mathf.Cos(a) * radiusX, 0f, Mathf.Sin(a) * radiusZ);
            Vector3 tangent = new Vector3(-Mathf.Sin(a) * radiusX, 0f, Mathf.Cos(a) * radiusZ).normalized;
            Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 up = Vector3.up;
            for (int j = 0; j < tubeSides; j++)
            {
                float b = j / (float)tubeSides * Mathf.PI * 2f;
                Vector3 p = center + radial * (Mathf.Cos(b) * tubeR) + up * (Mathf.Sin(b) * tubeZ);
                verts.Add(p);
                uvs.Add(new Vector2(i / (float)segments, j / (float)tubeSides));
            }
        }

        for (int i = 0; i < segments; i++)
        {
            for (int j = 0; j < tubeSides; j++)
            {
                int j1 = (j + 1) % tubeSides;
                int a = i * tubeSides + j;
                int b = i * tubeSides + j1;
                int c = (i + 1) * tubeSides + j;
                int d = (i + 1) * tubeSides + j1;
                AddQuad(tris, a, b, c, d);
            }
        }

        Mesh m = MakeMesh(verts.ToArray(), uvs.ToArray(), tris);
        m.RecalculateNormals();
        m.RecalculateBounds();
        m.name = "Ring";
        return m;
    }

    // =====================================================================
    // 工具
    // =====================================================================
    static Mesh MakeMesh(Vector3[] verts, Vector2[] uvs, List<int> tris)
    {
        Mesh m = new Mesh();
        m.vertices = verts;
        m.uv = uvs;
        m.triangles = tris.ToArray();
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static void AddQuad(List<int> tris, int a, int b, int c, int d)
    {
        tris.Add(a); tris.Add(b); tris.Add(c);
        tris.Add(b); tris.Add(d); tris.Add(c);
    }

    /// <summary>凸体统一朝外；发现整体翻面就反转全部索引。</summary>
    static void EnsureOutward(Mesh m)
    {
        Vector3[] v = m.vertices;
        int[] t = m.triangles;
        Vector3 center = Vector3.zero;
        for (int i = 0; i < v.Length; i++) center += v[i];
        center /= Mathf.Max(1, v.Length);

        for (int i = 0; i + 2 < t.Length; i += 3)
        {
            Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) continue;
            Vector3 dir = (a + b + c) / 3f - center;
            if (Vector3.Dot(n, dir) < 0f)
            {
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    int tmp = t[k + 1]; t[k + 1] = t[k + 2]; t[k + 2] = tmp;
                }
                m.triangles = t;
                m.RecalculateNormals();
            }
            break;
        }
    }

    static float SignPow(float v, float e)
    {
        if (v == 0f) return 0f;
        return Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);
    }

    static Vector3 SafeDir(Vector3 v)
    {
        float m = v.magnitude;
        return m < 1e-6f ? Vector3.up : v / m;
    }
}
