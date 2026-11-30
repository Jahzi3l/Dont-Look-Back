using System.Collections.Generic;
using UnityEngine;

public static class MazeProps
{
    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

    static Material Mat(string name, Color c, float smooth = 0.3f, float metal = 0f, Color? em = null)
    {
        if (cache.ContainsKey(name)) return cache[name];
        var m = new Material(Shader.Find("Standard"));
        m.name = "Prop_" + name;
        m.color = c;
        m.SetFloat("_Glossiness", smooth);
        m.SetFloat("_Metallic", metal);
        if (em.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", em.Value); }
        cache[name] = m;
        return m;
    }

    static Material Steel() { return Mat("steel", new Color(0.36f, 0.38f, 0.4f), 0.72f, 0.7f); }
    static Material Wood() { return Mat("wood", new Color(0.42f, 0.28f, 0.18f), 0.25f); }
    static Material Mint() { return Mat("mint", new Color(0.62f, 0.72f, 0.65f), 0.2f); }
    static Material White() { return Mat("white", new Color(0.86f, 0.86f, 0.84f), 0.15f); }
    static Material Dark() { return Mat("dark", new Color(0.16f, 0.17f, 0.18f), 0.2f); }
    static Material Cloth() { return Mat("cloth", new Color(0.55f, 0.62f, 0.58f), 0.05f); }
    static Material Red() { return Mat("red", new Color(0.55f, 0.12f, 0.1f), 0.2f, 0f, new Color(0.25f, 0.02f, 0.02f)); }
    static Material Blue() { return Mat("blue", new Color(0.16f, 0.32f, 0.5f), 0.2f); }
    static Material GlassM() { return Mat("glass", new Color(0.3f, 0.38f, 0.4f), 0.9f, 0.1f, new Color(0.05f, 0.08f, 0.09f)); }

    static Transform Root(Transform parent, string name, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        return go.transform;
    }

    static void Strip(GameObject go)
    {
        var c = go.GetComponent<Collider>();
        if (c == null) return;
        if (Application.isPlaying) Object.Destroy(c);
        else Object.DestroyImmediate(c);
    }

    static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool solid)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        var bc = go.GetComponent<BoxCollider>();
        if (!solid) Strip(go);
        else if (bc == null) go.AddComponent<BoxCollider>();
        return go;
    }

    static void Cyl(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool solid)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        var c = go.GetComponent<Collider>();
        if (Application.isPlaying) Object.Destroy(c); else Object.DestroyImmediate(c);
    }

    public static int Build(Transform parent, int layer)
    {
        foreach (Transform t in parent) { if (t.name.EndsWith("_L" + layer)) Object.Destroy(t.gameObject); }
        var mk = parent.gameObject;
        if (!Application.isPlaying) { }
        var L = "L" + layer;
        float fy = MazeChaser.FloorY(layer) - MazeChaser.GroundY;
        int n = 0;

        // 住院病房 NW (1..11)
        { var r = Root(parent, "Props_NW_" + L, V(mk, 11, 6, fy));
          for (int i = 0; i < 4; i++) {
            float z = -6f + i * 3.4f;
            Box(r, "BedBase", new Vector3(-3.6f, 0.22f, z), new Vector3(0.9f, 0.44f, 2.0f), Steel(), true);
            Box(r, "BedMattress", new Vector3(-3.6f, 0.5f, z), new Vector3(0.84f, 0.12f, 1.9f), White(), false);
            Box(r, "BedHead", new Vector3(-3.6f, 0.75f, z-0.95f), new Vector3(0.9f, 1.1f, 0.08f), Steel(), false);
            Box(r, "Nightstand", new Vector3(-2.9f, 0.28f, z-0.7f), new Vector3(0.5f, 0.56f, 0.45f), Wood(), true);
            if (i % 2 == 0) { Box(r, "IVPole", new Vector3(-4.4f, 0.85f, z+0.6f), new Vector3(0.04f, 1.7f, 0.04f), Steel(), true);
                              Box(r, "IVBag", new Vector3(-4.4f, 1.7f, z+0.6f), new Vector3(0.18f, 0.3f, 0.08f), Cloth(), false); }
            if (i == 1 || i == 3) Box(r, "Curtain", new Vector3(-3.6f, 1.15f, z+1.55f), new Vector3(1.7f, 2.1f, 0.04f), Mat("curtain", new Color(0.58f, 0.66f, 0.63f), 0.05f), true);
          }
          n += 16;
        }

        // 门诊 N (15..25)
        { var r = Root(parent, "Props_N_" + L, V(mk, 20, 6, fy));
          Box(r, "DeskTop", new Vector3(0f, 0.74f, 0f), new Vector3(1.7f, 0.06f, 0.8f), Wood(), true);
          Box(r, "DeskPanel", new Vector3(0f, 0.37f, 0f), new Vector3(1.6f, 0.72f, 0.7f), Wood(), true);
          for (int i = 0; i < 3; i++) { Box(r, "ChairSeat", new Vector3(-2.2f + i * 1.4f, 0.44f, 1.2f), new Vector3(0.5f, 0.08f, 0.5f), Dark(), true);
                                       Box(r, "ChairBack", new Vector3(-2.2f + i * 1.4f, 0.72f, 1.42f), new Vector3(0.5f, 0.55f, 0.07f), Dark(), false); }
          Box(r, "ExamBedBase", new Vector3(2.6f, 0.3f, -0.6f), new Vector3(0.8f, 0.6f, 1.9f), Steel(), true);
          Box(r, "ExamBedTop", new Vector3(2.6f, 0.64f, -0.6f), new Vector3(0.78f, 0.12f, 1.85f), Cloth(), false);
          Box(r, "Screen", new Vector3(-0.9f, 1.0f, -1.2f), new Vector3(1.5f, 1.8f, 0.05f), Blue(), true);
          n += 9;
        }

        // 药房 NE (29..39)
        { var r = Root(parent, "Props_NE_" + L, V(mk, 34, 6, fy));
          for (int i = 0; i < 3; i++) {
            float x = -2.6f + i * 2.6f;
            Box(r, "ShelfFrame", new Vector3(x, 0.95f, -1.2f), new Vector3(1.8f, 1.9f, 0.4f), Steel(), true);
            Box(r, "ShelfMid", new Vector3(x, 0.75f, -1.2f), new Vector3(1.7f, 0.04f, 0.38f), Wood(), false);
            Box(r, "ShelfTop", new Vector3(x, 1.45f, -1.2f), new Vector3(1.7f, 0.04f, 0.38f), Wood(), false);
          }
          Box(r, "Counter", new Vector3(0f, 0.52f, 1.2f), new Vector3(2.6f, 1.04f, 0.9f), Wood(), true);
          Box(r, "CounterTop", new Vector3(0f, 1.06f, 1.2f), new Vector3(2.7f, 0.06f, 0.95f), Steel(), false);
          Box(r, "GlassCabinet", new Vector3(3.4f, 1.0f, 1.4f), new Vector3(0.9f, 2.0f, 0.5f), GlassM(), true);
          n += 12;
        }

        // 检验科 W (1..11,15..25)
        { var r = Root(parent, "Props_W_" + L, V(mk, 6, 20, fy));
          for (int i = 0; i < 3; i++) {
            Box(r, "LabBench", new Vector3(-2.6f, 0.42f, -2.4f + i * 2.4f), new Vector3(1.8f, 0.84f, 0.75f), White(), true);
            Box(r, "Stool", new Vector3(-2.6f, 0.32f, -1.4f + i * 2.4f), new Vector3(0.36f, 0.64f, 0.36f), Dark(), true);
          }
          Box(r, "Fridge", new Vector3(2.2f, 0.9f, -1.6f), new Vector3(0.8f, 1.8f, 0.7f), White(), true);
          Box(r, "Fridge2", new Vector3(2.2f, 0.9f, 1.4f), new Vector3(0.8f, 1.8f, 0.7f), White(), true);
          n += 8;
        }

        // 影像科 E (29..39,15..25)
        { var r = Root(parent, "Props_E_" + L, V(mk, 34, 20, fy));
          Box(r, "CTBody", new Vector3(-2.2f, 0.9f, -1.4f), new Vector3(1.3f, 1.8f, 1.1f), White(), true);
          Box(r, "CTRing", new Vector3(-2.2f, 1.05f, -1.4f), new Vector3(0.55f, 1.9f, 1.2f), Dark(), true);
          Box(r, "XRail", new Vector3(2.0f, 1.6f, -1.4f), new Vector3(0.2f, 3.2f, 0.2f), Steel(), true);
          Box(r, "XHead", new Vector3(2.0f, 2.4f, -1.4f), new Vector3(0.9f, 0.9f, 0.5f), Steel(), true);
          Box(r, "Gurney", new Vector3(0f, 0.42f, 1.8f), new Vector3(0.8f, 0.84f, 1.9f), Steel(), true);
          Box(r, "LeadScreen", new Vector3(-4.0f, 1.0f, 0.8f), new Vector3(0.05f, 2.0f, 1.4f), Blue(), true);
          n += 6;
        }

        // 手术室 SW
        { var r = Root(parent, "Props_SW_" + L, V(mk, 6, 34, fy));
          Box(r, "ORTable", new Vector3(-1.8f, 0.45f, 0f), new Vector3(2.2f, 0.9f, 0.9f), Steel(), true);
          Box(r, "ORLampArm", new Vector3(-1.8f, 2.3f, 0f), new Vector3(0.06f, 1.2f, 0.06f), Steel(), false);
          var lamp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
          lamp.name = "ORLamp"; lamp.transform.SetParent(r, false); lamp.transform.localPosition = new Vector3(-1.8f, 2.95f, 0f);
          lamp.transform.localScale = new Vector3(0.9f, 0.08f, 0.9f); lamp.GetComponent<Renderer>().sharedMaterial = White(); Strip(lamp);
          Box(r, "ORCarts", new Vector3(1.6f, 0.5f, -1.4f), new Vector3(0.7f, 1.0f, 0.5f), Steel(), true);
          Box(r, "ORBin", new Vector3(1.6f, 0.35f, 1.4f), new Vector3(0.5f, 0.7f, 0.5f), Red(), true);
          Box(r, "ORSink", new Vector3(3.2f, 0.5f, 0f), new Vector3(0.9f, 1.0f, 0.6f), White(), true);
          n += 7;
        }

        // ICU S
        { var r = Root(parent, "Props_S_" + L, V(mk, 20, 34, fy));
          for (int i = 0; i < 3; i++) {
            float z = -3f + i * 3f;
            Box(r, "ICUBed", new Vector3(-3f, 0.28f, z), new Vector3(0.9f, 0.56f, 2.0f), Steel(), true);
            Box(r, "ICUMat", new Vector3(-3f, 0.58f, z), new Vector3(0.84f, 0.1f, 1.9f), White(), false);
            Box(r, "MonitorPole", new Vector3(-1.6f, 0.75f, z-0.6f), new Vector3(0.05f, 1.5f, 0.05f), Steel(), true);
            Box(r, "Monitor", new Vector3(-1.6f, 1.5f, z-0.6f), new Vector3(0.55f, 0.42f, 0.3f), Dark(), false);
          }
          n += 12;
        }

        // 太平间 SE
        { var r = Root(parent, "Props_SE_" + L, V(mk, 34, 34, fy));
          for (int i = 0; i < 4; i++) {
            Box(r, "Drawer", new Vector3(-3.2f, 0.95f, -3.6f + i * 2.4f), new Vector3(0.7f, 1.9f, 1.8f), Steel(), true);
            Box(r, "DrawerFace", new Vector3(-2.84f, 0.95f, -3.6f + i * 2.4f), new Vector3(0.02f, 1.7f, 1.6f), Dark(), false);
          }
          Box(r, "MorgueTable", new Vector3(0.6f, 0.42f, 0f), new Vector3(0.8f, 0.84f, 2.0f), Steel(), true);
          Box(r, "Sink", new Vector3(2.4f, 0.5f, -2.4f), new Vector3(1.2f, 1.0f, 0.6f), White(), true);
          n += 10;
        }

        // 护士站 N 走廊
        { var r = Root(parent, "Props_Nurse_" + L, V(mk, 20, 8, fy));
          Box(r, "NurseDesk", new Vector3(0f, 0.55f, 0f), new Vector3(4.2f, 1.1f, 0.9f), Mint(), true);
          Box(r, "NurseTop", new Vector3(0f, 1.12f, 0f), new Vector3(4.3f, 0.06f, 1.0f), White(), false);
          Box(r, "NurseCab", new Vector3(3.2f, 0.95f, -0.3f), new Vector3(1.0f, 1.9f, 0.6f), Wood(), true);
          Box(r, "NurseChair", new Vector3(-1.2f, 0.44f, -1.0f), new Vector3(0.5f, 0.08f, 0.5f), Dark(), true);
          n += 4;
        }

        // 中庭
        if (layer == 2) { var r = Root(parent, "Props_Atrium_" + L, V(mk, 20, 20, fy));
          Box(r, "Reception", new Vector3(-2f, 0.55f, -2f), new Vector3(3.0f, 1.1f, 0.8f), Wood(), true);
          Box(r, "ReceptionTop", new Vector3(-2f, 1.12f, -2f), new Vector3(3.1f, 0.06f, 0.9f), White(), false);
          Box(r, "InfoBoard", new Vector3(2.6f, 1.2f, -2.2f), new Vector3(1.8f, 1.2f, 0.08f), Blue(), true);
          Box(r, "InfoPole", new Vector3(2.6f, 0.5f, -2.2f), new Vector3(0.08f, 1.0f, 0.08f), Steel(), true);
          for (int i = 0; i < 2; i++) {
            Box(r, "Bench", new Vector3(3.2f, 0.24f, 0.5f + i * 3.0f), new Vector3(0.6f, 0.48f, 2.2f), Wood(), true);
            Box(r, "BenchBack", new Vector3(3.5f, 0.6f, 0.5f + i * 3.0f), new Vector3(0.08f, 0.6f, 2.2f), Wood(), false);
          }
          for (int i = 0; i < 4; i++) {
            float x = -3f + i * 2f;
            Box(r, "Planter", new Vector3(x, 0.25f, 3.4f), new Vector3(0.6f, 0.5f, 0.6f), Dark(), true);
            Box(r, "Shrub", new Vector3(x, 0.75f, 3.4f), new Vector3(0.8f, 0.6f, 0.8f), Mat("green", new Color(0.2f, 0.4f, 0.2f), 0.1f), false);
          }
          Box(r, "ElevatorDoor", new Vector3(-0.6f, 1.1f, 3.44f), new Vector3(1.2f, 2.2f, 0.06f), Steel(), true);
          Box(r, "ElevatorDoor2", new Vector3(0.6f, 1.1f, 3.44f), new Vector3(1.2f, 2.2f, 0.06f), Steel(), true);
          Box(r, "WarnSign", new Vector3(-3.4f, 1.1f, -3.0f), new Vector3(0.6f, 0.9f, 0.05f), Red(), true);
          n += 14;
        }

        return n;
    }

    static Vector3 V(GameObject mk, int cx, int cz, float fy)
    {
        var p = MazeChaser.CellCenter(0, cx, cz);
        return new Vector3(p.x, fy, p.z);
    }
}


