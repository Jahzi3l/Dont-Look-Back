using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;

// 把 33x33 迷宫重做成「封闭房子」双层结构。
// 一层：外墙 + 十字内墙（9 宫格）+ 各区域再分隔 + 中央大厅。
// 二层：回字形楼板（中央挑空）+ 护栏 + 南侧一座楼梯。
public class HouseBuilder
{
    const int N = 33;
    const float CELL = 2f;
    const float H1 = 3f;
    const float SLAB = 0.3f;
    const float H2 = 3f;
    const float RAIL = 1.1f;

    [MenuItem("Tools/House/1 生成封闭房子双层")]
    public static void Build()
    {
        var mazeRoot = GameObject.Find("MazeRoot");
        if (mazeRoot == null) { Debug.LogError("[House] 找不到 MazeRoot"); return; }

        var wallsT = mazeRoot.transform.Find("Walls");
        if (wallsT == null) { Debug.LogError("[House] 找不到 MazeRoot/Walls"); return; }

        Material wallMat = null;
        if (wallsT.childCount > 0)
        {
            var mr = wallsT.GetChild(0).GetComponent<MeshRenderer>();
            if (mr != null) wallMat = mr.sharedMaterial;
        }

        var olds = new List<GameObject>();
        foreach (Transform t in wallsT) olds.Add(t.gameObject);
        foreach (var go in olds) Object.DestroyImmediate(go);

        var oldUpper = mazeRoot.transform.Find("UpperFloor");
        if (oldUpper != null) Object.DestroyImmediate(oldUpper.gameObject);

        bool[,] solid = BuildPlan();

        int n = 0;
        for (int x = 0; x < N; x++)
        {
            for (int y = 0; y < N; y++)
            {
                if (!solid[x, y]) continue;
                bool border = (x == 0 || y == 0 || x == N - 1 || y == N - 1);
                float h = border ? (H1 + H2) : H1;

                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "W_" + x + "_" + y;
                go.transform.SetParent(wallsT, false);
                go.transform.position = new Vector3(x * CELL + CELL * 0.5f, h * 0.5f, y * CELL + CELL * 0.5f);
                go.transform.localScale = new Vector3(CELL, h, CELL);
                if (wallMat != null) go.GetComponent<MeshRenderer>().sharedMaterial = wallMat;
                n++;
            }
        }
        Debug.Log("[House] 一层墙 " + n + " 块");

        var upper = new GameObject("UpperFloor");
        upper.transform.SetParent(mazeRoot.transform, false);
        BuildUpper(upper.transform, wallMat);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[House] 生成完成");
    }

    static void HWall(bool[,] s, int x0, int x1, int wy, int doorX)
    {
        for (int x = x0; x <= x1; x++)
        {
            if (x == doorX) continue;
            s[x, wy] = true;
        }
    }

    static void VWall(bool[,] s, int y0, int y1, int wx, int doorY)
    {
        for (int y = y0; y <= y1; y++)
        {
            if (y == doorY) continue;
            s[wx, y] = true;
        }
    }

    static bool[,] BuildPlan()
    {
        var s = new bool[N, N];

        for (int i = 0; i < N; i++)
        {
            s[i, 0] = true; s[i, N - 1] = true;
            s[0, i] = true; s[N - 1, i] = true;
        }

        for (int y = 1; y <= N - 2; y++)
        {
            if (y == 2 || y == 14 || y == 28) continue;
            s[8, y] = true;
            s[24, y] = true;
        }
        for (int x = 1; x <= N - 2; x++)
        {
            if (x == 2 || x == 14 || x == 28) continue;
            s[x, 8] = true;
            s[x, 24] = true;
        }

        HWall(s, 1, 7, 4, 4);
        HWall(s, 25, 31, 4, 28);
        HWall(s, 1, 7, 28, 4);
        HWall(s, 25, 31, 28, 28);

        VWall(s, 1, 7, 16, 4);
        VWall(s, 25, 31, 16, 28);

        HWall(s, 1, 7, 16, 4);
        HWall(s, 25, 31, 16, 28);

        return s;
    }

    static void BuildUpper(Transform parent, Material mat)
    {
        MakeBox(parent, mat, "Slab_S", new Vector3(33f, H1 - SLAB * 0.5f, 9f), new Vector3(66f, SLAB, 18f));
        MakeBox(parent, mat, "Slab_N", new Vector3(33f, H1 - SLAB * 0.5f, 57f), new Vector3(66f, SLAB, 18f));
        MakeBox(parent, mat, "Slab_W", new Vector3(9f, H1 - SLAB * 0.5f, 33f), new Vector3(18f, SLAB, 30f));
        MakeBox(parent, mat, "Slab_E", new Vector3(57f, H1 - SLAB * 0.5f, 33f), new Vector3(18f, SLAB, 30f));

        MakeBox(parent, mat, "Rail_S1", new Vector3(24f, H1 + RAIL * 0.5f, 17.925f), new Vector3(12f, RAIL, 0.15f));
        MakeBox(parent, mat, "Rail_S2", new Vector3(41f, H1 + RAIL * 0.5f, 17.925f), new Vector3(14f, RAIL, 0.15f));
        MakeBox(parent, mat, "Rail_N", new Vector3(33f, H1 + RAIL * 0.5f, 48.075f), new Vector3(30f, RAIL, 0.15f));
        MakeBox(parent, mat, "Rail_W", new Vector3(17.925f, H1 + RAIL * 0.5f, 33f), new Vector3(0.15f, RAIL, 30f));
        MakeBox(parent, mat, "Rail_E", new Vector3(48.075f, H1 + RAIL * 0.5f, 33f), new Vector3(0.15f, RAIL, 30f));

        var stairs = new GameObject("Stairs_S");
        stairs.transform.SetParent(parent, false);
        int steps = 12;
        float rise = H1 / steps;
        float run = 0.4f;
        float width = 1.7f;
        const float z0 = 22.8f;
        for (int i = 0; i < steps; i++)
        {
            float top = (i + 1) * rise;
            float zc = z0 - (i + 0.5f) * run;
            MakeBox(stairs.transform, mat, "Step" + (i + 1),
                new Vector3(32f, top * 0.5f, zc),
                new Vector3(width, top, run));
        }
        MakeBox(stairs.transform, mat, "Rail_L", new Vector3(31.05f, H1 * 0.5f + RAIL * 0.5f, 20.4f), new Vector3(0.12f, RAIL, 4.8f));
        MakeBox(stairs.transform, mat, "Rail_R", new Vector3(32.95f, H1 * 0.5f + RAIL * 0.5f, 20.4f), new Vector3(0.12f, RAIL, 4.8f));
    }

    [MenuItem("Tools/House/2 Setup Interior Lighting")]
    public static void SetupLighting()
    {
        var mazeRoot = GameObject.Find("MazeRoot");
        if (mazeRoot == null) { Debug.LogError("[House] MazeRoot not found"); return; }

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.145f, 0.160f, 0.155f);
        RenderSettings.ambientIntensity = 1f;

        var old = mazeRoot.transform.Find("InteriorLights");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var root = new GameObject("InteriorLights");
        root.transform.SetParent(mazeRoot.transform, false);

        Vector2[] spots = {
            new Vector2(7.5f, 7.5f), new Vector2(33f, 7.5f), new Vector2(58.5f, 7.5f),
            new Vector2(7.5f, 33f), new Vector2(33f, 33f), new Vector2(58.5f, 33f),
            new Vector2(7.5f, 58.5f), new Vector2(33f, 58.5f), new Vector2(58.5f, 58.5f)
        };
        for (int i = 0; i < spots.Length; i++)
        {
            var go = new GameObject("L" + i);
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(spots[i].x, 2.55f, spots[i].y);
            var l = go.AddComponent<Light>();
            // 向下照的 Spot：光锥不朝上，二层楼板下面不会再被这 9 盏灯打亮。
            l.type = LightType.Spot;
            l.spotAngle = 160f;
            l.range = 13f;
            l.intensity = 1.75f;
            l.color = new Color(0.78f, 0.90f, 1.00f);
            l.shadows = LightShadows.None;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log("[House] interior lighting set");
    }

    static void MakeBox(Transform parent, Material mat, string name, Vector3 pos, Vector3 scale)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }
}
