using System.Collections.Generic;
using UnityEngine;

// B1 备用发电机供电系统。
// 只负责状态切换：走廊/房间照明、出口指示牌亮暗、追猎者视野联动。
// 灯与牌子的对象由 MazeGameManager 创建后登记进来。
public class MazePower
{
    readonly List<Light> lamps = new List<Light>();
    readonly List<Renderer> hoods = new List<Renderer>();
    readonly List<Renderer> boards = new List<Renderer>();
    readonly List<Light> signLights = new List<Light>();

    readonly Dictionary<Renderer, Material> boardLit = new Dictionary<Renderer, Material>();
    readonly Dictionary<Renderer, Material> boardDark = new Dictionary<Renderer, Material>();
    readonly Dictionary<Renderer, Material> hoodLit = new Dictionary<Renderer, Material>();

    Material hoodDark;
    bool lit;

    public bool Lit { get { return lit; } }

    public void Reset()
    {
        lamps.Clear();
        hoods.Clear();
        boards.Clear();
        signLights.Clear();
        boardLit.Clear();
        boardDark.Clear();
        hoodLit.Clear();
        hoodDark = null;
        lit = false;
    }

    public void AddLamp(Light lamp, Renderer hood, Material hoodLitMat)
    {
        if (lamp != null) lamps.Add(lamp);
        if (hood != null && hoodLitMat != null)
        {
            hoods.Add(hood);
            hoodLit[hood] = hoodLitMat;
        }
    }

    public void AddBoard(Renderer r)
    {
        if (r == null || r.sharedMaterial == null) return;
        if (boardLit.ContainsKey(r)) return;

        boards.Add(r);
        boardLit[r] = r.sharedMaterial;

        // 断电版：Standard 受光材质，保留牌面纹理，只有手电照到才看得见
        Shader sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Diffuse");
        Material dk = new Material(sh);
        dk.name = "ExitBoardDark";
        dk.mainTexture = r.sharedMaterial.mainTexture;
        Color c = new Color(0.26f, 0.30f, 0.25f);
        dk.color = c;
        if (dk.HasProperty("_Color")) dk.SetColor("_Color", c);
        if (dk.HasProperty("_Glossiness")) dk.SetFloat("_Glossiness", 42f);
        if (dk.HasProperty("_Metallic")) dk.SetFloat("_Metallic", 0.1f);
        boardDark[r] = dk;
    }

    public void AddSignLight(Light l)
    {
        if (l != null && !signLights.Contains(l)) signLights.Add(l);
    }

    public void Apply(bool on)
    {
        lit = on;

        if (!on && hoodDark == null)
        {
            Shader sh = Shader.Find("Standard");
            if (sh == null) sh = Shader.Find("Diffuse");
            hoodDark = new Material(sh);
            hoodDark.name = "LampHoodDark";
            Color c = new Color(0.09f, 0.10f, 0.09f);
            hoodDark.color = c;
            if (hoodDark.HasProperty("_Color")) hoodDark.SetColor("_Color", c);
        }

        for (int i = 0; i < lamps.Count; i++)
            if (lamps[i] != null) lamps[i].enabled = on;

        for (int i = 0; i < signLights.Count; i++)
            if (signLights[i] != null) signLights[i].enabled = on;

        for (int i = 0; i < boards.Count; i++)
        {
            Renderer r = boards[i];
            if (r == null) continue;
            if (on)
            {
                Material m;
                if (boardLit.TryGetValue(r, out m) && m != null) r.sharedMaterial = m;
            }
            else
            {
                Material m;
                if (boardDark.TryGetValue(r, out m) && m != null) r.sharedMaterial = m;
            }
        }

        for (int i = 0; i < hoods.Count; i++)
        {
            Renderer r = hoods[i];
            if (r == null) continue;
            if (on)
            {
                Material m;
                if (hoodLit.TryGetValue(r, out m) && m != null) r.sharedMaterial = m;
            }
            else if (hoodDark != null)
            {
                r.sharedMaterial = hoodDark;
            }
        }
    }
}
