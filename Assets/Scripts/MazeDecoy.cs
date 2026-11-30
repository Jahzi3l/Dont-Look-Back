using UnityEngine;

/// <summary>诱饵的可见声源：亮一下、闪两下，然后消失。</summary>
public class MazeDecoy : MonoBehaviour
{
    float life = 2.2f;
    float t;
    Light glow;
    Material mat;

    public static void Spawn(Vector3 pos)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Decoy_Noise";
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * 0.22f;

        Collider c = go.GetComponent<Collider>();
        if (c != null) { c.enabled = false; Object.Destroy(c); }

        MazeDecoy d = go.AddComponent<MazeDecoy>();
        d.Setup();
    }

    void Setup()
    {
        Renderer r = GetComponent<Renderer>();
        Shader sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Diffuse");
        if (sh != null)
        {
            mat = new Material(sh);
            mat.color = new Color(0.3f, 0.9f, 1f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.2f, 0.8f, 1f) * 2f);
            }
            if (r != null) r.sharedMaterial = mat;
        }

        GameObject l = new GameObject("Glow");
        l.transform.SetParent(transform, false);
        glow = l.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(0.35f, 0.9f, 1f);
        glow.range = 4f;
        glow.intensity = 1.4f;
    }

    void Update()
    {
        t += Time.deltaTime;
        float k = Mathf.Clamp01(1f - t / life);
        if (glow != null) glow.intensity = 1.4f * k * (0.7f + 0.3f * Mathf.Sin(Time.time * 18f));
        transform.localScale = Vector3.one * (0.22f + 0.06f * Mathf.Sin(Time.time * 10f)) * (0.5f + 0.5f * k);
        if (t >= life) Object.Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (mat != null) Object.Destroy(mat);
    }
}
