using System.Collections;
using UnityEngine;

/// <summary>废弃医院里的四类一次性环境机关。</summary>
public enum HazardKind
{
    Breaker = 0,   // 配电箱：走廊通电 6 秒
    Oxygen = 1,    // 氧气瓶：3 秒后爆炸，半径 6 米
    Ceiling = 2,   // 吊顶钢架：砸落，封住走廊 8 秒
    Sprinkler = 3  // 消毒喷淋：高温蒸汽 5 秒，减速 60%
}

public class MazeHazard : MonoBehaviour
{
    public HazardKind Kind;
    public int Layer;
    public int Index;
    public bool IsUsed;

    public string DisplayName
    {
        get
        {
            switch (Kind)
            {
                case HazardKind.Breaker: return "配电箱";
                case HazardKind.Oxygen: return "氧气瓶";
                case HazardKind.Ceiling: return "吊顶钢架";
                default: return "消毒喷淋";
            }
        }
    }

    public string Verb
    {
        get
        {
            switch (Kind)
            {
                case HazardKind.Breaker: return "拉闸";
                case HazardKind.Oxygen: return "开阀";
                case HazardKind.Ceiling: return "拉绳";
                default: return "扳阀";
            }
        }
    }

    public string PromptText { get { return "按住 F " + Verb + " · " + DisplayName; } }

    static Material MakeMat(Color c, float emission)
    {
        var m = new Material(Shader.Find("Standard"));
        m.color = c;
        if (emission > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emission);
        }
        return m;
    }

    static Transform Box(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        return go.transform;
    }

    static Transform Cyl(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        return go.transform;
    }

    public static MazeHazard Create(HazardKind kind, int layer, int x, int y, int index, Transform parent)
    {
        var go = new GameObject("Hazard_" + kind.ToString().ToLowerInvariant() + "_L" + layer + "_" + index);
        if (parent != null) go.transform.SetParent(parent, false);
        Vector3 c = MazeChaser.CellCenter(layer, x, y);
        float ground = MazeChaser.FloorY(layer) - MazeChaser.GroundY;
        go.transform.position = new Vector3(c.x, ground, c.z);

        var h = go.AddComponent<MazeHazard>();
        h.Kind = kind;
        h.Layer = layer;
        h.Index = index;
        h.BuildVisual();
        return h;
    }

    // 贴墙版本：pos 是地面点（物体原点在地面），yaw 决定正面朝向。
    public static MazeHazard CreateAt(HazardKind kind, int layer, Vector3 groundPos, float yaw, int index, Transform parent)
    {
        GameObject go = new GameObject(kind + "_" + index + "_L" + layer);
        go.transform.SetParent(parent, false);
        go.transform.position = groundPos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        MazeHazard h = go.AddComponent<MazeHazard>();
        h.Kind = kind;
        h.Layer = layer;
        h.Index = index;
        h.BuildVisual();
        return h;
    }

    void BuildVisual()
    {
        var metal = MakeMat(new Color(0.28f, 0.29f, 0.30f), 0f);
        var rust = MakeMat(new Color(0.42f, 0.25f, 0.14f), 0f);
        var yellow = MakeMat(new Color(0.95f, 0.72f, 0.10f), 0.35f);
        var white = MakeMat(new Color(0.86f, 0.88f, 0.86f), 0f);

        switch (Kind)
        {
            case HazardKind.Breaker:
                // 柜体落地：原来中心在 1.05、底面离地 0.42，底下只靠一根引线管撑着，
                // 看起来像一个大箱子浮在走廊里。改成整柜落地，引线三件套一并去掉。
                Box(transform, "Cabinet", new Vector3(0f, 0.625f, 0f), new Vector3(0.95f, 1.25f, 0.55f), rust);
                Box(transform, "Stripe", new Vector3(0f, 1.12f, 0.28f), new Vector3(0.96f, 0.16f, 0.02f), yellow);
                Box(transform, "Handle", new Vector3(0.42f, 0.65f, 0.30f), new Vector3(0.05f, 0.35f, 0.05f), metal);
                Box(transform, "Lamp", new Vector3(-0.30f, 1.20f, 0f), new Vector3(0.16f, 0.16f, 0.16f), yellow);
                break;
            case HazardKind.Oxygen:
                Cyl(transform, "Tank", new Vector3(0.42f, 0.70f, 0f), new Vector3(0.34f, 0.70f, 0.34f), white);
                Cyl(transform, "Collar", new Vector3(0.42f, 1.42f, 0f), new Vector3(0.20f, 0.06f, 0.20f), metal);
                Box(transform, "Valve", new Vector3(0.42f, 1.56f, 0f), new Vector3(0.18f, 0.12f, 0.18f), yellow);
                Box(transform, "Band", new Vector3(0.42f, 0.50f, 0f), new Vector3(0.72f, 0.10f, 0.72f), rust);
                break;
            case HazardKind.Ceiling:
                Box(transform, "Frame", new Vector3(0f, 3.62f, 0f), new Vector3(1.9f, 0.16f, 1.9f), rust);
                Box(transform, "Beam", new Vector3(0f, 3.42f, 0f), new Vector3(2.6f, 0.22f, 0.34f), metal);
                Box(transform, "CableA", new Vector3(-0.7f, 3.82f, 0f), new Vector3(0.04f, 0.45f, 0.04f), metal);
                Box(transform, "CableB", new Vector3(0.7f, 3.82f, 0f), new Vector3(0.04f, 0.45f, 0.04f), metal);
                break;
            default:
                Cyl(transform, "Pipe", new Vector3(0f, 3.52f, 0f), new Vector3(0.10f, 0.55f, 0.10f), metal);
                Cyl(transform, "Head", new Vector3(0f, 3.30f, 0f), new Vector3(0.28f, 0.08f, 0.28f), rust);
                Box(transform, "Collar", new Vector3(0f, 3.62f, 0f), new Vector3(0.34f, 0.10f, 0.34f), yellow);
                break;
        }
    }

    public void Activate()
    {
        if (IsUsed) return;
        IsUsed = true;
        MazeAudio.At(Kind == HazardKind.Breaker ? MazeAudio.Sfx.Breaker : MazeAudio.Sfx.Hazard,
            transform.position + Vector3.up * 0.9f, 0.95f);
        StartCoroutine(RunEffect());
    }

    IEnumerator RunEffect()
    {
        switch (Kind)
        {
            case HazardKind.Breaker: yield return StartCoroutine(BreakerRoutine()); break;
            case HazardKind.Oxygen: yield return StartCoroutine(OxygenRoutine()); break;
            case HazardKind.Ceiling: yield return StartCoroutine(CeilingRoutine()); break;
            default: yield return StartCoroutine(SprinklerRoutine()); break;
        }
    }

    IEnumerator BreakerRoutine()
    {
        var glow = Box(transform, "Arc", new Vector3(0f, 0.04f, 0f), new Vector3(10f, 0.04f, 4.2f), MakeMat(new Color(0.35f, 0.75f, 1f), 1.4f));
        float t = 6f;
        while (t > 0f)
        {
            t -= Time.deltaTime;
            bool on = Mathf.Repeat(t, 0.22f) > 0.09f;
            glow.gameObject.SetActive(on);
            foreach (var c in FindObjectsOfType<MazeChaser>())
            {
                Vector3 d = c.transform.position - transform.position;
                if (Mathf.Abs(d.y) < 2.5f && Mathf.Abs(d.x) < 5.5f && Mathf.Abs(d.z) < 2.4f)
                    c.Stun(4f, (c.transform.position - transform.position).normalized);
            }
            yield return null;
        }
        Destroy(glow.gameObject);
        foreach (var c in FindObjectsOfType<MazeChaser>())
            if (Mathf.Abs(c.transform.position.y - (MazeChaser.FloorY(Layer))) < 2.5f)
                c.HearNoise(transform.position, 1f);
    }

    IEnumerator OxygenRoutine()
    {
        var valve = Box(transform, "Spark", new Vector3(0.42f, 1.62f, 0f), new Vector3(0.10f, 0.10f, 0.10f), MakeMat(new Color(1f, 0.55f, 0.1f), 1.5f));
        yield return new WaitForSeconds(3f);
        Destroy(valve.gameObject);

        var blast = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        blast.name = "OxygenBlast";
        Destroy(blast.GetComponent<Collider>());
        blast.transform.position = transform.position + new Vector3(0.42f, 1.1f, 0f);
        blast.transform.localScale = Vector3.one * 0.4f;
        blast.GetComponent<Renderer>().sharedMaterial = MakeMat(new Color(1f, 0.92f, 0.75f), 1.6f);
        float k = 0f;
        while (k < 1f)
        {
            k += Time.deltaTime / 0.45f;
            blast.transform.localScale = Vector3.one * Mathf.Lerp(0.4f, 12f, k);
            yield return null;
        }
        Destroy(blast);

        foreach (var c in FindObjectsOfType<MazeChaser>())
        {
            Vector3 d = c.transform.position - transform.position;
            if (d.magnitude <= 6f)
                c.Stun(3f, d.normalized);
        }
        Destroy(gameObject, 0.2f);
    }

    IEnumerator CeilingRoutine()
    {
        var beam = Box(transform, "FallingBeam", new Vector3(0f, 3.42f, 0f), new Vector3(0.5f, 0.4f, 6f), MakeMat(new Color(0.32f, 0.30f, 0.28f), 0f));
        yield return new WaitForSeconds(0.35f);
        float k = 0f;
        while (k < 1f)
        {
            k += Time.deltaTime / 0.18f;
            beam.localPosition = new Vector3(0f, Mathf.Lerp(3.42f, 2.30f, k), 0f);
            yield return null;
        }
        foreach (var c in FindObjectsOfType<MazeChaser>())
        {
            Vector3 d = c.transform.position - transform.position;
            if (d.magnitude <= 3f) c.Stun(2f, Vector3.up);
        }
        float t = 8f;
        while (t > 0f)
        {
            t -= Time.deltaTime;
            foreach (var c in FindObjectsOfType<MazeChaser>())
            {
                Vector3 d = c.transform.position - transform.position;
                if (Mathf.Abs(d.y) < 2.5f && Mathf.Abs(d.z) < 3.2f && Mathf.Abs(d.x) < 1.2f)
                    c.Stun(0.3f, Vector3.up);
            }
            yield return null;
        }
        Destroy(beam.gameObject);
        Destroy(gameObject, 0.2f);
    }

    IEnumerator SprinklerRoutine()
    {
        var steam = Cyl(transform, "Steam", new Vector3(0f, 2.0f, 0f), new Vector3(4.6f, 1.4f, 4.6f), MakeMat(new Color(0.92f, 0.95f, 0.94f), 0.5f));
        float t = 5f;
        while (t > 0f)
        {
            t -= Time.deltaTime;
            float s = 0.9f + 0.12f * Mathf.Sin(Time.time * 9f);
            steam.localScale = new Vector3(4.6f * s, 1.4f, 4.6f * s);
            foreach (var c in FindObjectsOfType<MazeChaser>())
            {
                Vector3 d = c.transform.position - transform.position;
                if (Mathf.Abs(d.y) < 3f && d.magnitude <= 5f)
                    c.Slow(0.5f, 0.4f);
            }
            yield return null;
        }
        Destroy(steam.gameObject);
        Destroy(gameObject, 0.2f);
    }
}
