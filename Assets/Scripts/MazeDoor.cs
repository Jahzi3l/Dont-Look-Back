using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 房间与走廊之间的一扇门。门洞宽 2m，门板按开门者所在的一侧、朝远离开门者的方向开启，
/// 打开后贴在门洞侧墙上，不占通道。玩家轻按 F 开关；追猎者靠近关闭的门会自动撞开。
/// 门不参与 MazeChaser 的静态寻路网格（门格中心不在门板扫过的范围里），
/// 所以关门不会把 BFS 场切断。
/// </summary>
[DisallowMultipleComponent]
public class MazeDoor : MonoBehaviour
{
    public static readonly List<MazeDoor> All = new List<MazeDoor>();

    [Header("网格坐标")]
    public int cellX;
    public int cellY;
    public int corridorX;
    public int corridorY;
    public int roomX;
    public int roomY;

    [Header("朝向：从门洞格指向走廊的方向")]
    public Vector3 corridorDir = Vector3.right;

    [Header("门体")]
    public float doorWidth = 1.9f;
    public float doorHeight = 2.48f;
    public bool startOpen = true;
    public float openSeconds = 0.42f;
    // corridorDir 指向走廊。开门时按开门者所站的一侧选方向：站走廊开向房间，站房间开向走廊；
    // 关门沿原路返回。openSign 是本次开启的旋转符号。
    public float openDegrees = 90f;
    float openSign = 1f;

    [Header("运行时生成的可视部件（Builder 会填）")]
    public Transform hinge;
    public Transform panel;
    public Collider panelCollider;
    Collider[] doorColliders;

    bool targetOpen;
    float open01;
    float chaserCooldown;
    float jammedUntil;
    Transform wedgeProp;
    float blockedFeedbackCd;
    static Material wedgeMat;

    public bool IsOpenTarget { get { return targetOpen; } }

    /// <summary>被门楔卡住：玩家和追猎者都开不了，时间到了自动恢复。</summary>
    public bool IsJammed { get { return Time.time < jammedUntil; } }
    public float JamLeft { get { return Mathf.Max(0f, jammedUntil - Time.time); } }

    /// <summary>追猎者撞楔死的门：每 0.9 秒只给一次“撞不动”的反馈。</summary>
    public bool TryBlockedFeedback()
    {
        if (!IsJammed) return false;
        if (Time.time < blockedFeedbackCd) return false;
        blockedFeedbackCd = Time.time + 0.9f;
        return true;
    }

    /// <summary>门板已经基本合上，玩家挤不过去。</summary>
    public bool IsClosed
    {
        get { return !targetOpen && open01 <= 0.05f; }
    }

    public Vector3 FocusPoint
    {
        get { return transform.position + Vector3.up * 1.1f; }
    }

    /// <summary>
    /// 世界坐标包围盒是否压进门洞净空。门根在洞口中心、朝走廊偏 1m，
    /// 所以只比圆心距离会漏——柜子 1.06 宽、床 1.9 宽，圆心离门 1.7m 时边缘照样堵门。
    /// 这里按门洞平面算：横向 = 门宽；进深 = 门根偏移 1m + 整扇门宽（门扇 90° 全开需要
    /// 1.88m 净空，旧的 0.95m 只够站人，柜子在内缩档 1.05m 上能把门顶死）。
    /// </summary>
    public static bool OverlapsOpening(Vector3 center, Vector3 half, float pad)
    {
        for (int i = 0; i < All.Count; i++)
        {
            MazeDoor d = All[i];
            if (d == null) continue;
            Vector3 dp = d.transform.position;
            if (Mathf.Abs(dp.y - center.y) > 2.2f) continue;

            Vector3 dir = new Vector3(d.corridorDir.x, 0f, d.corridorDir.z);
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            dir.Normalize();
            Vector3 along = Vector3.Cross(Vector3.up, dir);   // 门洞平面内、沿门宽的方向
            Vector3 delta = new Vector3(center.x - dp.x, 0f, center.z - dp.z);

            float du = Vector3.Dot(delta, along);
            float dd = Vector3.Dot(delta, dir);
            float ru = Mathf.Abs(along.x) * half.x + Mathf.Abs(along.z) * half.z;
            float rd = Mathf.Abs(dir.x) * half.x + Mathf.Abs(dir.z) * half.z;

            if (Mathf.Abs(du) <= d.doorWidth * 0.5f + ru + pad &&
                Mathf.Abs(dd) <= rd + 1.0f + d.doorWidth) return true;
        }
        return false;
    }

    void Awake()
    {
        Register(this);
        transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, corridorDir).normalized, Vector3.up);
        openDegrees = 90f;
        openSign = 1f;
        if (hinge == null) BuildDoorGeometry(null, null, null);
        if (hinge != null) doorColliders = hinge.GetComponentsInChildren<Collider>(true);
        targetOpen = startOpen;
        open01 = startOpen ? 1f : 0f;
        chaserCooldown = 0f;
        ApplyOpen();
    }

    static void Register(MazeDoor d)
    {
        if (!All.Contains(d)) All.Add(d);
    }

    /// <summary>StartNewGame 前调用：清掉上一场景/上一局留下的空引用，重新收集场景里的门。</summary>
    public static void RefreshRegistry()
    {
        All.RemoveAll(d => d == null);
        MazeDoor[] found = Object.FindObjectsOfType<MazeDoor>(true);
        if (found.Length == 0) return;   // 场景还没加载完时不要把已有注册清空
        All.Clear();
        for (int i = 0; i < found.Length; i++) All.Add(found[i]);
    }

    public void ResetState()
    {
        targetOpen = startOpen;
        open01 = startOpen ? 1f : 0f;
        openSign = 1f;
        chaserCooldown = 0f;
        jammedUntil = 0f;
        blockedFeedbackCd = 0f;
        if (wedgeProp != null) wedgeProp.gameObject.SetActive(false);
        ApplyOpen();
    }

    /// <summary>门楔：把门关上并锁住一段时间，玩家和追猎者都推不开。</summary>
    public void Jam(float seconds)
    {
        if (seconds <= 0f) return;
        jammedUntil = Mathf.Max(jammedUntil, Time.time + seconds);
        SetOpen(false, false);
        EnsureWedgeProp();
        if (wedgeProp != null) wedgeProp.gameObject.SetActive(true);
    }

    /// <summary>玩家按 F：开门前按玩家所站的一侧选方向，关门沿原路返回。</summary>
    public void Toggle(Vector3 openerPos)
    {
        if (!targetOpen) openSign = SwingSign(openerPos);
        SetOpen(!targetOpen, false);
    }

    /// <summary>没有位置信息时的兜底：沿默认/当前方向开关。</summary>
    public void Toggle()
    {
        SetOpen(!targetOpen, false);
    }

    /// <summary>本地 +x 是房间一侧，-x 是走廊一侧：站在哪边，门就往另一边收。</summary>
    float SwingSign(Vector3 openerPos)
    {
        Vector3 local = transform.InverseTransformPoint(openerPos);
        return local.x > 0.01f ? -1f : 1f;
    }

    public void SetOpen(bool open, bool instant)
    {
        if (open && IsJammed) return;
        if (!instant && targetOpen != open)
            MazeAudio.At(open ? MazeAudio.Sfx.DoorOpen : MazeAudio.Sfx.DoorClose, FocusPoint, 0.8f);
        targetOpen = open;
        if (instant)
        {
            open01 = open ? 1f : 0f;
            ApplyOpen();
        }
    }

    /// <summary>追猎者撞门：冷却内只触发一次，返回是否真的把门打开了。</summary>
    public bool OpenForChaser(Vector3 chaserPos)
    {
        if (IsJammed) return false;
        if (chaserCooldown > 0f) return false;
        chaserCooldown = 0.9f;
        if (targetOpen) return false;
        openSign = SwingSign(chaserPos);
        SetOpen(true, false);
        return true;
    }

    void Update()
    {
        if (chaserCooldown > 0f) chaserCooldown -= Time.deltaTime;

        if (wedgeProp != null && wedgeProp.gameObject.activeSelf != IsJammed)
            wedgeProp.gameObject.SetActive(IsJammed);

        float goal = targetOpen ? 1f : 0f;
        if (!Mathf.Approximately(open01, goal))
        {
            open01 = Mathf.MoveTowards(open01, goal, Time.deltaTime / Mathf.Max(0.05f, openSeconds));
            ApplyOpen();
        }
    }

    void ApplyOpen()
    {
        if (hinge == null) return;
        float eased = Mathf.SmoothStep(0f, 1f, open01);
        hinge.localRotation = Quaternion.Euler(0f, openDegrees * openSign * eased, 0f);
        if (doorColliders != null)
        {
            for (int i = 0; i < doorColliders.Length; i++)
                if (doorColliders[i] != null) doorColliders[i].enabled = open01 < 0.86f;
        }
        else if (panelCollider != null)
        {
            panelCollider.enabled = open01 < 0.86f;
        }
    }

    /// <summary>门楔的可见物：门洞两侧各一块斜木，卡住时出现，时间到自动收起。</summary>
    void EnsureWedgeProp()
    {
        if (wedgeProp != null) return;
        GameObject root = new GameObject("WedgeProp");
        root.transform.SetParent(transform, false);
        wedgeProp = root.transform;

        Material mat = WedgeMaterial();
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject wood = CreateBox(wedgeProp, side < 0 ? "Wedge_Corridor" : "Wedge_Room",
                new Vector3(0.15f * side, 0.09f, 0f), new Vector3(0.15f, 0.22f, 0.34f), mat);
            wood.transform.localRotation = Quaternion.Euler(0f, 0f, side < 0 ? 38f : -38f);
            Collider c = wood.GetComponent<Collider>();
            if (c != null) Destroy(c);   // 只是提示物，不能挡路
        }
        wedgeProp.gameObject.SetActive(false);
    }

    static Material WedgeMaterial()
    {
        if (wedgeMat == null) wedgeMat = MakeRuntimeMaterial(new Color(0.46f, 0.31f, 0.16f), 0f, 0.22f);
        return wedgeMat;
    }

    // =====================================================================
    // 几何：门根在门洞中心，本地 +z 沿门板长度，corridorDir 指向走廊，
    // 门板绕铰链转 ±90°，朝远离开门者的一侧收
    // =====================================================================
    public void BuildDoorGeometry(Material wood, Material iron, Material glow, bool buildFrame = true)
    {
        if (hinge != null) return;

        if (wood == null) wood = MakeRuntimeMaterial(new Color(0.20f, 0.12f, 0.07f), 0f, 0.24f);
        if (iron == null) iron = MakeRuntimeMaterial(new Color(0.10f, 0.11f, 0.13f), 0.75f, 0.55f);

        transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, corridorDir).normalized, Vector3.up);

        float w = doorWidth;
        float h = doorHeight;
        float half = w * 0.5f;

        if (buildFrame)
        {
            CreateBox(transform, "Post_L", new Vector3(0f, 1.2f, -half - 0.06f), new Vector3(0.16f, 2.4f, 0.16f), iron);
            CreateBox(transform, "Post_R", new Vector3(0f, 1.2f, half + 0.06f), new Vector3(0.16f, 2.4f, 0.16f), iron);
            CreateBox(transform, "Lintel", new Vector3(0f, 2.3f, 0f), new Vector3(0.18f, 0.18f, w + 0.4f), iron);
            CreateBox(transform, "Threshold", new Vector3(0f, 0.03f, 0f), new Vector3(0.26f, 0.06f, w), iron);
        }

        GameObject hingeGo = new GameObject("Hinge");
        hingeGo.transform.SetParent(transform, false);
        hingeGo.transform.localPosition = new Vector3(0f, 0f, -half);
        hinge = hingeGo.transform;

        GameObject panelGo = CreateBox(hinge, "Panel", new Vector3(0f, h * 0.5f, half), new Vector3(0.1f, h, w - 0.08f), wood);
        panel = panelGo.transform;
        panelCollider = panelGo.GetComponent<BoxCollider>();

        // 铁箍和把手挂在铰链上（铰链无缩放，尺寸就是世界尺寸）
        CreateBox(hinge, "Band_Low", new Vector3(0f, h * 0.22f, half), new Vector3(0.13f, 0.12f, w - 0.12f), iron);
        CreateBox(hinge, "Band_High", new Vector3(0f, h * 0.78f, half), new Vector3(0.13f, 0.12f, w - 0.12f), iron);
        CreateBox(hinge, "Handle", new Vector3(0.09f, 1.05f, half + w * 0.34f), new Vector3(0.06f, 0.2f, 0.06f), iron);

        if (glow != null && buildFrame)
        {
            GameObject strip = CreateBox(transform, "Glow", new Vector3(0f, 2.22f, 0f), new Vector3(0.1f, 0.05f, w * 0.56f), glow);
            MeshRenderer mr = strip.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        doorColliders = hinge.GetComponentsInChildren<Collider>(true);
        targetOpen = startOpen;
        open01 = startOpen ? 1f : 0f;
        ApplyOpen();
    }

    static GameObject CreateBox(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mat != null) mr.sharedMaterial = mat;
        return go;
    }

    static Material MakeRuntimeMaterial(Color color, float metallic, float smoothness)
    {
        Shader sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Diffuse");
        Material m = new Material(sh);
        m.color = color;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smoothness);
        return m;
    }
}
