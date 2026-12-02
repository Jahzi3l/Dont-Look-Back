using UnityEngine;

// 备用发电机的燃料罐：随机散落在三层，靠近后按 F 拾取。
// 玩家一次只能带一桶（由 MazeGameManager 维护 fuelCarried）。
public class MazeFuel : MonoBehaviour
{
    public int Layer;
    public int GridX;
    public int GridY;

    float bobSeed;

    public static MazeFuel Create(Transform parent, int layer, int x, int y, int index)
    {
        GameObject go = new GameObject("Fuel_" + layer + "_" + index);
        go.transform.SetParent(parent, false);

        Vector3 p = MazeChaser.CellCenter(layer, x, y);
        p.y = MazeChaser.FloorY(layer) - MazeChaser.GroundY + 0.27f;
        go.transform.position = p;

        MazeFuel f = go.AddComponent<MazeFuel>();
        f.Layer = layer;
        f.GridX = x;
        f.GridY = y;
        f.bobSeed = index * 1.37f;
        f.BuildVisual();
        return f;
    }

    void BuildVisual()
    {
        Material red = Make(new Color(0.62f, 0.13f, 0.09f), 0.20f);
        Material dark = Make(new Color(0.15f, 0.16f, 0.18f), 0f);
        Material metal = Make(new Color(0.30f, 0.32f, 0.35f), 0f);

        // 罐体
        Part(PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.42f, 0.52f, 0.34f), red);
        // 顶盖 / 提手
        Part(PrimitiveType.Cube, new Vector3(0.10f, 0.29f, 0.08f), new Vector3(0.12f, 0.06f, 0.12f), metal);
        Part(PrimitiveType.Cube, new Vector3(0f, 0.33f, 0f), new Vector3(0.30f, 0.05f, 0.05f), metal);
        Part(PrimitiveType.Cube, new Vector3(-0.14f, 0.30f, 0f), new Vector3(0.05f, 0.12f, 0.05f), metal);
        Part(PrimitiveType.Cube, new Vector3(0.14f, 0.30f, 0f), new Vector3(0.05f, 0.12f, 0.05f), metal);
        // 侧面色带，暗图里也能一眼认出
        Part(PrimitiveType.Cube, new Vector3(0f, 0.02f, -0.18f), new Vector3(0.30f, 0.14f, 0.02f), dark);

        // 地面微光环
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
        ring.name = "FuelRing";
        ring.transform.SetParent(transform, false);
        ring.transform.localPosition = new Vector3(0f, -0.265f, 0f);
        ring.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        ring.transform.localScale = new Vector3(0.9f, 0.9f, 1f);
        Destroy(ring.GetComponent<Collider>());
        Renderer rr = ring.GetComponent<Renderer>();
        rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rr.receiveShadows = false;
        rr.sharedMaterial = MakeAdditive(new Color(1f, 0.42f, 0.24f, 0.30f));
    }

    void Update()
    {
        // 油桶落地放着，不浮动、不自转。
    }

    void Part(PrimitiveType t, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(t);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        Destroy(go.GetComponent<Collider>());
        Renderer r = go.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sharedMaterial = mat;
    }

    static Material Make(Color c, float emission)
    {
        Shader sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Diffuse");
        Material m = new Material(sh);
        m.color = c;
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 22f);
        if (emission > 0f && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emission);
        }
        return m;
    }

    static Material MakeAdditive(Color c)
    {
        Shader sh = Shader.Find("Legacy Shaders/Particles/Additive");
        if (sh == null) sh = Shader.Find("Particles/Additive");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Unlit/Color");
        if (sh == null) sh = Shader.Find("Standard");
        if (sh == null)
        {
            Debug.LogWarning("[MazeFuel] 打包后找不到粒子着色器，使用内置错误着色器兜底");
            sh = Shader.Find("Hidden/InternalErrorShader");
        }
        Material m = new Material(sh);
        m.color = c;
        if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c);
        return m;
    }
}
