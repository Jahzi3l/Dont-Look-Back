using System.Collections.Generic;
using UnityEngine;

// 可开合的储物柜：靠墙摆放，按 F 打开/关上，柜门与柜体都带碰撞。
// 柜内可以藏拾取道具，由 MazeGameManager.HideItemsInCabinets 摆放。
public class MazeCabinet : MonoBehaviour
{
    public static readonly List<MazeCabinet> All = new List<MazeCabinet>();

    public int Layer;
    public bool IsOpen;
    public string DisplayName = "储物柜";

    float open01;
    float target;
    Transform hingeL;
    Transform hingeR;
    BoxCollider doorColL;
    BoxCollider doorColR;

    Material doorMat;
    Material lootDoorMat;
    Material handleMat;
    Material lootHandleMat;
    Renderer doorRenL;
    Renderer doorRenR;
    Renderer handleRenL;
    Renderer handleRenR;

    public float Open01 { get { return open01; } }
    public bool Animating { get { return Mathf.Abs(open01 - target) > 0.01f; } }
    public string PromptText
    {
        get { return IsOpen ? "按 F 关上" + DisplayName : "按 F 打开" + DisplayName; }
    }

    void Awake()
    {
        All.Add(this);
    }

    void OnDestroy()
    {
        All.Remove(this);
    }

    public static MazeCabinet Create(Transform parent, int layer, Vector3 groundPos, float yaw, int index, string label)
    {
        GameObject go = new GameObject("Cabinet_" + layer + "_" + index);
        go.transform.SetParent(parent, false);
        go.transform.position = groundPos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        MazeCabinet c = go.AddComponent<MazeCabinet>();
        c.Layer = layer;
        c.DisplayName = label;
        c.Build();
        return c;
    }

    void Build()
    {
        // 柜体深绿灰、柜门近黑：手电扫过去是金属明暗结构，暗处不会糊成一块白板。
        // 标语板是浅色横牌，两者一眼能分。
        Material body = MakeMat(new Color(0.26f, 0.31f, 0.29f), 0f);
        doorMat = MakeMat(new Color(0.17f, 0.20f, 0.19f), 0f);
        Material door = doorMat;
        lootDoorMat = MakeMat(new Color(0.46f, 0.33f, 0.20f), 0f);
        handleMat = MakeMat(new Color(0.80f, 0.75f, 0.60f), 0f);
        lootHandleMat = MakeMat(new Color(0.82f, 0.62f, 0.22f), 0f);
        Material dark = MakeMat(new Color(0.16f, 0.18f, 0.18f), 0f);
        Material paper = MakeMat(new Color(0.58f, 0.56f, 0.48f), 0f);
        Material tagMat = MakeMat(new Color(0.84f, 0.82f, 0.72f), 0f);

        // 柜体：背板、两侧、顶底、隔板、踢脚
        Part("Back", new Vector3(0f, 0.96f, -0.20f), new Vector3(0.98f, 1.92f, 0.04f), body);
        Part("Left", new Vector3(-0.47f, 0.96f, 0f), new Vector3(0.04f, 1.92f, 0.42f), body);
        Part("Right", new Vector3(0.47f, 0.96f, 0f), new Vector3(0.04f, 1.92f, 0.42f), body);
        Part("Top", new Vector3(0f, 1.90f, 0f), new Vector3(0.98f, 0.04f, 0.42f), body);
        Part("Bottom", new Vector3(0f, 0.02f, 0f), new Vector3(0.98f, 0.04f, 0.42f), dark);
        Part("Shelf", new Vector3(0f, 1.02f, 0f), new Vector3(0.90f, 0.03f, 0.40f), body);
        Part("Kick", new Vector3(0f, 0.07f, 0.19f), new Vector3(0.98f, 0.12f, 0.03f), dark);

        // 隔板上的文件夹，门一开能看见里面不是空的
        for (int i = 0; i < 4; i++)
        {
            Part("FileL_" + i, new Vector3(-0.30f + i * 0.075f, 1.16f, 0.02f),
                new Vector3(0.06f, 0.24f, 0.26f), paper);
            Part("FileR_" + i, new Vector3(0.10f + i * 0.075f, 0.74f, 0.02f),
                new Vector3(0.06f, 0.22f, 0.24f), paper);
        }

        // 柜体碰撞（整体一个盒子，挡住玩家）
        BoxCollider bodyCol = gameObject.AddComponent<BoxCollider>();
        bodyCol.center = new Vector3(0f, 0.96f, 0f);
        bodyCol.size = new Vector3(0.98f, 1.92f, 0.44f);

        // 两扇门：铰链在前沿两侧，向外开
        hingeL = new GameObject("HingeL").transform;
        hingeL.SetParent(transform, false);
        hingeL.localPosition = new Vector3(-0.49f, 0.96f, 0.21f);
        BuildDoor(hingeL, 1, door, tagMat, out doorColL, out doorRenL, out handleRenL);

        hingeR = new GameObject("HingeR").transform;
        hingeR.SetParent(transform, false);
        hingeR.localPosition = new Vector3(0.49f, 0.96f, 0.21f);
        BuildDoor(hingeR, -1, door, tagMat, out doorColR, out doorRenR, out handleRenR);

        open01 = 0f;
        target = 0f;
        Apply();
    }

    void BuildDoor(Transform hinge, int side, Material mat, Material tagMat, out BoxCollider col, out Renderer ren, out Renderer handleRen)
    {
        GameObject doorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        doorGo.name = "Door";
        doorGo.transform.SetParent(hinge, false);
        doorGo.transform.localPosition = new Vector3(0.2425f * side, 0f, 0f);
        doorGo.transform.localScale = new Vector3(0.475f, 1.86f, 0.035f);
        Renderer r = doorGo.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        r.receiveShadows = true;
        r.sharedMaterial = mat;
        ren = r;
        col = doorGo.GetComponent<BoxCollider>();

        // 把手加大一点，暗光里能看出是柜门
        GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        handle.name = "Handle";
        // 挂在 hinge 而不是门下面：门节点有非等比缩放，子物体会被一起拉伸变形。
        handle.transform.SetParent(hinge, false);
        handle.transform.localPosition = new Vector3(0.404f * side, 0f, 0.036f);
        handle.transform.localScale = new Vector3(0.13f, 0.035f, 0.035f);
        Object.Destroy(handle.GetComponent<Collider>());
        Renderer hr = handle.GetComponent<Renderer>();
        hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        hr.receiveShadows = true;
        hr.sharedMaterial = handleMat;
        handleRen = hr;

        // 门上贴一块浅色编号牌：近看是柜子细节，远看和标语的白板区分开
        GameObject tag = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tag.name = "Tag";
        // 同上：不要父级带动缩放的 transform，否则 0.58 会被乘成 1.08，牌子飞到柜顶上。
        tag.transform.SetParent(hinge, false);
        tag.transform.localPosition = new Vector3(0.2425f * side, 0.55f, 0.026f);
        tag.transform.localScale = new Vector3(0.20f, 0.085f, 0.014f);
        Object.Destroy(tag.GetComponent<Collider>());
        Renderer tr = tag.GetComponent<Renderer>();
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;
        tr.sharedMaterial = tagMat;
    }

    // 有货柜子换成旧木门 + 黄铜把手，远处就能分辨；不发光，关着门看不到里面。
    public void SetHasLoot(bool has)
    {
        if (doorRenL != null) doorRenL.sharedMaterial = has ? lootDoorMat : doorMat;
        if (doorRenR != null) doorRenR.sharedMaterial = has ? lootDoorMat : doorMat;
        if (handleRenL != null) handleRenL.sharedMaterial = has ? lootHandleMat : handleMat;
        if (handleRenR != null) handleRenR.sharedMaterial = has ? lootHandleMat : handleMat;
    }

    public void Toggle()
    {
        IsOpen = !IsOpen;
        target = IsOpen ? 1f : 0f;
        MazeAudio.At(IsOpen ? MazeAudio.Sfx.CabinetOpen : MazeAudio.Sfx.CabinetClose,
            transform.position + Vector3.up * 1.0f, 0.85f);
    }

    void Update()
    {
        if (Mathf.Abs(open01 - target) < 0.0005f) return;
        open01 = Mathf.MoveTowards(open01, target, Time.deltaTime * 2.6f);
        Apply();
    }

    void Apply()
    {
        float eased = Mathf.SmoothStep(0f, 1f, open01);
        if (hingeL != null) hingeL.localRotation = Quaternion.Euler(0f, -100f * eased, 0f);
        if (hingeR != null) hingeR.localRotation = Quaternion.Euler(0f, 100f * eased, 0f);
        // 门快关上时再把碰撞合上，避免开门过程中夹住玩家
        bool solid = open01 < 0.18f;
        if (doorColL != null) doorColL.enabled = solid;
        if (doorColR != null) doorColR.enabled = solid;
    }

    void Part(string name, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        Object.Destroy(go.GetComponent<Collider>());
        Renderer r = go.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        r.receiveShadows = true;
        r.sharedMaterial = mat;
    }

    static Material MakeMat(Color c, float emission)
    {
        Shader sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Diffuse");
        Material m = new Material(sh);
        m.color = c;
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.2f);
        if (emission > 0f && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emission);
        }
        return m;
    }
}
