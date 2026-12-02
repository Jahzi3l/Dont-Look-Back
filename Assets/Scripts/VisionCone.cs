using UnityEngine;

/// <summary>
/// 3D 锥形视野：从角色眼睛高度斜射到地面的半透明体积光锥。
/// 每条边界射线都是 3D 的（眼睛 → 地面弧点），命中墙体时整条边收缩，
/// 所以锥体被墙截断时是立体的、不会穿墙。
/// 只做视觉表现，不参与任何 AI、命中或感知判定。
/// </summary>
[DisallowMultipleComponent]
public class VisionCone : MonoBehaviour
{
    [Header("范围")]
    [Tooltip("半张角（度），全角 = 2 × 该值")]
    public float halfAngle = 34f;
    [Tooltip("最远距离（米）")]
    public float range = 9.5f;
    [Tooltip("眼睛离地高度（米）—— 光锥的尖就落在这个高度")]
    public float eyeHeight = 1.4f;
    [Tooltip("锥底贴地高度（世界 Y）")]
    public float groundY = 0.06f;
    [Range(8, 96)]
    public int segments = 40;

    [Header("颜色")]
    public Color fillColor = new Color(0.62f, 0.95f, 1f, 0.42f);
    public Color edgeColor = new Color(0.80f, 1f, 1f, 0.92f);
    public float edgeWidth = 0.08f;

    [Header("遮挡")]
    [Tooltip("用射线裁掉墙后的部分")]
    public bool clipByWalls = true;
    public LayerMask occluderMask = ~0;

    Transform visual;
    Mesh mesh;
    MeshFilter meshFilter;
    MeshRenderer meshRenderer;
    Material fillMaterial;
    LineRenderer outline;
    Material outlineMaterial;
    Vector3[] verts;
    Color[] colors;
    Vector3[] outlinePoints;
    float dim;
    float dimTarget;

    // =====================================================================
    // 挂载
    // =====================================================================
    /// <summary>给角色挂上（或更新）视野锥。owner 为空时返回 null。</summary>
    public static VisionCone Attach(GameObject owner, float halfAngle, float range, Color color, float eyeHeight = 1.4f, float groundY = 0.06f)
    {
        if (owner == null) return null;
        VisionCone cone = owner.GetComponent<VisionCone>();
        if (cone == null) cone = owner.AddComponent<VisionCone>();
        cone.halfAngle = halfAngle;
        cone.range = range;
        cone.eyeHeight = eyeHeight;
        cone.groundY = groundY;
        cone.fillColor = new Color(color.r, color.g, color.b, 0.42f);
        cone.edgeColor = new Color(color.r, color.g, color.b, 0.60f);
        cone.Rebuild();
        return cone;
    }

    /// <summary>眩晕等状态下压暗视野；参数为 true 变暗，false 恢复。</summary>
    public void SetDim(bool on)
    {
        dimTarget = on ? 1f : 0f;
    }

    /// <summary>
    /// 按追猎者的警觉状态换色（巡逻灰白 / 怀疑黄 / 搜索橙 / 追击红）。
    /// 只改字段，几何与顶点色每帧重算，不需要重建网格。
    /// </summary>
    public void SetColor(Color c)
    {
        fillColor = new Color(c.r, c.g, c.b, 0.42f);
        edgeColor = new Color(c.r, c.g, c.b, 0.60f);
    }

    /// <summary>当前锥体填充色，给自动化测试判断颜色状态用。</summary>
    public Color FillColor { get { return fillColor; } }

    void Awake()
    {
        Rebuild();
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (fillMaterial != null) Destroy(fillMaterial);
        if (outlineMaterial != null) Destroy(outlineMaterial);
    }

    void Rebuild()
    {
        if (visual == null)
        {
            GameObject vg = new GameObject("VisionConeVisual");
            vg.transform.SetParent(transform, false);
            visual = vg.transform;

            meshFilter = vg.AddComponent<MeshFilter>();
            mesh = new Mesh();
            mesh.name = "VisionConeMesh";
            mesh.MarkDynamic();
            meshFilter.sharedMesh = mesh;

            meshRenderer = vg.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            fillMaterial = new Material(UnlitShader());
            fillMaterial.color = Color.white;
            fillMaterial.renderQueue = 3000;
            meshRenderer.sharedMaterial = fillMaterial;

            GameObject og = new GameObject("VisionConeOutline");
            og.transform.SetParent(visual, false);
            outline = og.AddComponent<LineRenderer>();
            outline.useWorldSpace = false;
            outline.loop = false;
            outline.widthMultiplier = edgeWidth;
            outline.numCornerVertices = 2;
            outline.numCapVertices = 2;
            outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            outline.receiveShadows = false;
            outlineMaterial = new Material(UnlitShader());
            outlineMaterial.color = edgeColor;
            outlineMaterial.renderQueue = 3010;
            outline.material = outlineMaterial;
        }

        int n = Mathf.Clamp(segments, 8, 96);
        // 顶点：0 = 锥尖，1..n+1 = 地面弧点，n+2 = 地面中心
        if (verts == null || verts.Length != n + 3)
        {
            verts = new Vector3[n + 3];
            colors = new Color[n + 3];
            outlinePoints = new Vector3[n + 3];

            int[] tris = new int[(n + 2) * 3];
            // 顶面（锥尖 → 地面弧）
            for (int i = 0; i < n; i++)
            {
                tris[i * 3] = 0;
                tris[i * 3 + 1] = i + 1;
                tris[i * 3 + 2] = i + 2;
            }
            // 左侧面
            tris[n * 3] = 0;
            tris[n * 3 + 1] = n + 2;
            tris[n * 3 + 2] = 1;
            // 右侧面
            tris[(n + 1) * 3] = 0;
            tris[(n + 1) * 3 + 1] = n + 1;
            tris[(n + 1) * 3 + 2] = n + 2;

            mesh.Clear();
            mesh.vertices = verts;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(new Vector3(0f, eyeHeight * 0.5f, range * 0.5f),
                                     new Vector3(range * 2f, eyeHeight + 0.5f, range * 2f));
            outline.positionCount = n + 3;
        }

        outline.widthMultiplier = edgeWidth;
        outlineMaterial.color = edgeColor;
        meshRenderer.sharedMaterial = fillMaterial;

        UpdateGeometry();
    }

    static Shader UnlitShader()
    {
        // 内置、透明、支持顶点色，打包后一定存在。
        Shader s = Shader.Find("Sprites/Default");
        if (s == null) s = Shader.Find("UI/Default");
        if (s == null) s = Shader.Find("Unlit/Color");
        return s;
    }

    // =====================================================================
    // 每帧跟随
    // =====================================================================
    void LateUpdate()
    {
        if (visual == null) return;

        if (dim != dimTarget)
            dim = Mathf.MoveTowards(dim, dimTarget, Time.deltaTime * 5f);

        // 锥底贴地：世界高度固定，不跟着角色上下浮动
        visual.localPosition = new Vector3(0f, groundY - transform.position.y, 0f);
        // 只取水平朝向
        visual.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        UpdateGeometry();
    }

    void UpdateGeometry()
    {
        int n = Mathf.Clamp(segments, 8, 96);
        if (verts == null || verts.Length != n + 3) return;

        float step = (halfAngle * 2f) / n;
        Vector3 ownerPos = transform.position;
        Quaternion coneRot = visual.rotation;
        float dimMul = 1f - dim * 0.6f;
        float eyeH = Mathf.Max(0.2f, eyeHeight);

        // 锥尖在世界里的位置（visual 局部 y=0 对应 groundY 平面）
        Vector3 eyeWorld = new Vector3(ownerPos.x, groundY + eyeH, ownerPos.z);

        verts[0] = new Vector3(0f, eyeH, 0f);
        colors[0] = new Color(fillColor.r, fillColor.g, fillColor.b, fillColor.a * dimMul);

        for (int i = 0; i <= n; i++)
        {
            float ang = (-halfAngle + step * i) * Mathf.Deg2Rad;
            Vector3 localDir = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
            Vector3 worldDir = coneRot * localDir;
            float dist = range;

            if (clipByWalls)
            {
                // 从眼睛往地面目标点打 3D 射线，命中则整条边收缩
                Vector3 target = new Vector3(eyeWorld.x + worldDir.x * range,
                                             groundY + 0.02f,
                                             eyeWorld.z + worldDir.z * range);
                Vector3 delta = target - eyeWorld;
                float len = Mathf.Max(0.01f, delta.magnitude);
                RaycastHit hit;
                if (Physics.Raycast(eyeWorld, delta / len, out hit, len, occluderMask, QueryTriggerInteraction.Ignore))
                {
                    float flat = Vector2.Distance(
                        new Vector2(hit.point.x, hit.point.z),
                        new Vector2(eyeWorld.x, eyeWorld.z));
                    dist = Mathf.Clamp(flat - 0.05f, 0.5f, range);
                }
            }

            verts[1 + i] = localDir * dist;

            float t = Mathf.Clamp01(dist / Mathf.Max(0.01f, range));
            float fade = (1f - t) * (1f - t);
            float a = fillColor.a * (0.35f + 0.50f * fade) * dimMul;
            colors[1 + i] = new Color(fillColor.r, fillColor.g, fillColor.b, a);
        }

        // 地面中心点（给两个侧面收口用）
        verts[n + 2] = Vector3.zero;
        colors[n + 2] = new Color(fillColor.r, fillColor.g, fillColor.b, fillColor.a * 0.45f * dimMul);

        mesh.SetVertices(verts);
        mesh.SetColors(colors);
        mesh.bounds = new Bounds(new Vector3(0f, eyeH * 0.5f, range * 0.5f),
                                 new Vector3(range * 2f, eyeH + 0.5f, range * 2f));

        if (outline != null)
        {
            // 轮廓：锥尖 → 地面弧 → 锥尖
            outlinePoints[0] = verts[0];
            for (int i = 0; i <= n; i++) outlinePoints[i + 1] = verts[i + 1];
            outlinePoints[n + 2] = verts[0];
            outline.positionCount = n + 3;
            outline.SetPositions(outlinePoints);
            outlineMaterial.color = new Color(edgeColor.r, edgeColor.g, edgeColor.b, edgeColor.a * dimMul);
        }
    }
}
