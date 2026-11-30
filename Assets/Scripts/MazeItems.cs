using UnityEngine;

/// <summary>第 7 步：消耗道具。摆在 F1/F2/B1 的房间里，走近自动拾取，按 2/3 使用；1 键爆闪由手电自带。</summary>
public enum MazeItemKind
{
    Flash = 0,        // 强光爆闪：已改为手电自带（1 键），不再作为地图道具生成
    Wedge = 1,        // 门楔：把当前门卡住 8 秒，追猎者撞不开
    Decoy = 2         // 诱饵：在身前 5 米制造响声，引追猎者过去
}

/// <summary>场景里的一个可拾取道具。不带 Collider，拾取由 MazeGameManager 按距离判定。</summary>
public class MazeItemPickup : MonoBehaviour
{
    public MazeItemKind Kind;
    public int Layer;

    static Material matRed;
    static Material matWhite;
    static Material matYellow;
    static Material matBlue;
    static Material matDark;

    float bobSeed;

    public static MazeItemPickup Create(Transform parent, MazeItemKind kind, int layer, int x, int y, int index)
    {
        GameObject go = new GameObject("Item_" + kind + "_L" + layer + "_" + index);
        go.transform.SetParent(parent, false);
        Vector3 p = MazeChaser.CellCenter(layer, x, y);
        p.y = MazeChaser.FloorY(layer) - MazeChaser.GroundY + 1.05f;
        go.transform.position = p;

        MazeItemPickup it = go.AddComponent<MazeItemPickup>();
        it.Kind = kind;
        it.Layer = layer;
        it.bobSeed = index * 1.37f + layer * 2.11f;
        it.BuildBody();
        return it;
    }

    void BuildBody()
    {
        switch (Kind)
        {
            case MazeItemKind.Flash:
                Part(PrimitiveType.Sphere, new Vector3(0f, 0.06f, 0f), new Vector3(0.16f, 0.16f, 0.16f), MatYellow());
                Part(PrimitiveType.Cylinder, new Vector3(0f, -0.10f, 0f), new Vector3(0.07f, 0.09f, 0.07f), MatDark());
                break;
            case MazeItemKind.Wedge:
                Part(PrimitiveType.Cube, new Vector3(0f, -0.02f, 0f), new Vector3(0.20f, 0.06f, 0.12f), MatRed());
                Part(PrimitiveType.Cube, new Vector3(0f, 0.04f, 0.01f), new Vector3(0.14f, 0.05f, 0.08f), MatWhite());
                break;
            default:
                Part(PrimitiveType.Cylinder, new Vector3(0f, 0f, 0f), new Vector3(0.10f, 0.12f, 0.10f), MatBlue());
                Part(PrimitiveType.Cylinder, new Vector3(0f, 0.14f, 0f), new Vector3(0.11f, 0.02f, 0.11f), MatYellow());
                Part(PrimitiveType.Cylinder, new Vector3(0f, 0.20f, 0f), new Vector3(0.012f, 0.08f, 0.012f), MatDark());
                break;
        }
    }

    void Part(PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject p = GameObject.CreatePrimitive(type);
        p.name = "Part";
        p.transform.SetParent(transform, false);
        p.transform.localPosition = localPos;
        p.transform.localScale = localScale;
        Collider c = p.GetComponent<Collider>();
        if (c != null) Object.Destroy(c);
        Renderer r = p.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
    }

    void Update()
    {
        transform.Rotate(0f, 70f * Time.deltaTime, 0f, Space.World);
        float bob = Mathf.Sin(Time.time * 2.2f + bobSeed) * 0.05f;
        Vector3 p = transform.position;
        p.y = MazeChaser.FloorY(Layer) - MazeChaser.GroundY + 1.05f + bob;
        transform.position = p;
    }

    static Material Make(Color c, float emission)
    {
        Shader sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Diffuse");
        Material m = new Material(sh);
        m.color = c;
        if (m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emission);
        }
        return m;
    }

    static Material MatRed() { if (matRed == null) matRed = Make(new Color(0.85f, 0.12f, 0.12f), 0.35f); return matRed; }
    static Material MatWhite() { if (matWhite == null) matWhite = Make(new Color(0.92f, 0.92f, 0.86f), 0.05f); return matWhite; }
    static Material MatYellow() { if (matYellow == null) matYellow = Make(new Color(1f, 0.82f, 0.18f), 0.9f); return matYellow; }
    static Material MatBlue() { if (matBlue == null) matBlue = Make(new Color(0.25f, 0.55f, 0.95f), 0.25f); return matBlue; }
    static Material MatDark() { if (matDark == null) matDark = Make(new Color(0.18f, 0.18f, 0.2f), 0.02f); return matDark; }
}
