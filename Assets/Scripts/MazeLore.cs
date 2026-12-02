using System.Collections.Generic;
using UnityEngine;

// 剧情层：散落的笔记 + 墙上的标语。
// 笔记靠近后按 F 拾取并阅读；标语靠近后按 F 仔细阅读。
// 已读状态写进 PlayerPrefs，跨局保留。
public class MazeNotePickup : MonoBehaviour
{
    public string NoteId;
}

public class MazeSignBoard : MonoBehaviour
{
    public string SignId;
}

public static class MazeLore
{
    public struct NoteDef
    {
        public string id;
        public string title;
        public string body;
        public int layer;
        public float x;
        public float z;
        public NoteDef(string id, string title, string body, int layer, float x, float z)
        {
            this.id = id; this.title = title; this.body = body;
            this.layer = layer; this.x = x; this.z = z;
        }
    }

    public struct SignDef
    {
        public string id;
        public string line1;
        public string line2;
        public string body;
        public int layer;
        public float x;
        public float z;
        public float yaw;
        public SignDef(string id, string line1, string line2, string body, int layer, float x, float z, float yaw)
        {
            this.id = id; this.line1 = line1; this.line2 = line2; this.body = body;
            this.layer = layer; this.x = x; this.z = z; this.yaw = yaw;
        }
    }

    // 12 篇笔记，每层 4 篇。位置取房间空地，Build 时会再探一次地面。
    public static readonly NoteDef[] Notes = new NoteDef[]
    {
        new NoteDef("n01", "值班日志 · 10 月 3 日",
            "22:40　停电。备用灯只亮了走廊的一半。\n" +
            "22:47　3 号床的病人自己走出了病房。\n" +
            "　　　　监控里他走得很慢，像在听什么。\n" +
            "23:10　护士站的门开了。没有人。\n" +
            "　　　　我听见有人在我背后数数。一、二、三。\n" +
            "　　　　可是我回头，只有走廊。",
            0, 44f, 20f),

        new NoteDef("n02", "维修工单 · 未完成",
            "B1 配电柜过载，主断路器烧死。\n" +
            "备件申请被驳回三次，理由是「预算冻结」。\n" +
            "先拉了一根临时线顶着，别开大功率设备。\n" +
            "如果闻到焦味，立刻拉闸，不要用手碰柜体。\n" +
            "—— 维修组 老陈",
            0, 18f, 36f),

        new NoteDef("n03", "广播稿 · 撕下来的一页",
            "……请所有人员留在原地，等待广播通知。\n" +
            "重复，请所有人员留在原地。\n" +
            "（背面用红笔潦草地写着）\n" +
            "别信广播。它不是我们的人。\n" +
            "听到自己的名字被叫到，也不要答应。",
            0, 64f, 47f),

        new NoteDef("n04", "太平间登记表",
            "编号 07　性别 男　年龄 34\n" +
            "入院日期 ……　死亡日期 ……\n" +
            "死因：（空白）\n" +
            "家属签字：（空白）\n" +
            "备注：遗体于凌晨自行移位，已重新归位。\n" +
            "第二次移位后，未再打开 07 号柜。",
            0, 18f, 74f),

        new NoteDef("n05", "S-07 医生手记（一）",
            "第一阶段：感官剥夺，四十分钟。\n" +
            "受试者先后报告「门后有人」「天花板上有脚步」。\n" +
            "第 41 分钟，所有受试者同时转向同一方向。\n" +
            "那里只有一堵墙。\n" +
            "我们记录为「集体幻觉」。\n" +
            "但那天之后，B1 的夜班保安辞职了。",
            1, 8f, 8f),

        new NoteDef("n06", "S-07 医生手记（二）",
            "它在模仿我们说话。\n" +
            "先是走廊尽头的回声，后来是耳机里的白噪音。\n" +
            "昨天它叫了我的名字。语气和我母亲一模一样。\n" +
            "我申请暂停试验，被驳回了。\n" +
            "院长的原话：「样本已经产生，不能浪费。」\n" +
            "我开始锁门睡觉。",
            1, 35f, 18f),

        new NoteDef("n07", "一封没有寄出的信",
            "我妈只是睡不着，你们说她「临床治愈」。\n" +
            "三个月了，她不认得我，也不认得自己。\n" +
            "你们把她的病历改了，说她没有来过。\n" +
            "我在太平间的登记表上看见她的名字了。\n" +
            "明天我会再来。这次我带了钥匙。",
            1, 63f, 74f),

        new NoteDef("n08", "保安巡逻记录 · 最后一页",
            "02:10　B1 有敲击声，三下一停。\n" +
            "02:25　门从里面锁着，我打不开。\n" +
            "02:40　敲击声停了。有人贴着门说话。\n" +
            "　　　　他说：「你数到几了？」\n" +
            "02:41　我跑了。\n" +
            "（后面的页被撕掉了）",
            1, 63f, 8f),

        new NoteDef("n09", "院长备忘录",
            "即日起全院封闭，对外口径为「消防改造」。\n" +
            "所有参与 S-07 的人员签署保密协议。\n" +
            "B1 断电，电梯停运，钥匙分开放置。\n" +
            "任何情况下不得同时打开两道安全门。\n" +
            "如果有人问起 7 号床，就说查无此人。",
            2, 8f, 64f),

        new NoteDef("n10", "护士的最后一班",
            "如果你看到这张纸，说明你也困在这里了。\n" +
            "两把钥匙，一把在护士站，一把在太平间。\n" +
            "别坐电梯。发电机在 B1，加满油能撑一会儿。\n" +
            "还有——它怕光，但光只能让它慢下来。\n" +
            "真正让它停下的，是你不要回头。",
            2, 41f, 74f),

        new NoteDef("n11", "观察记录 · 编号 07",
            "第 7 天：它开始记得每一个离开的人。\n" +
            "第 12 天：它能复述我们三小时前的对话。\n" +
            "第 19 天：它不再需要门。\n" +
            "结论：它不是跟着声音来的。\n" +
            "它是跟着「回头的动作」来的。",
            2, 74f, 64f),

        new NoteDef("n12", "字迹潦草的便条",
            "如果你读到这个，说明你又忘了。\n" +
            "别开那扇门。\n" +
            "别数楼梯的台阶。\n" +
            "别回答叫你的名字的人。\n" +
            "……\n" +
            "你可能已经开了。",
            2, 8f, 8f),
    };

    // 9 条标语，每层 3 条。y 是离地高度。
    public static readonly SignDef[] Signs = new SignDef[]
    {
        new SignDef("s01", "保持安静", "病区需要休息",
            "标语下方有一行小字：夜间请勿在走廊逗留。\n" +
            "「安静」两个字被人用指甲划了很多遍，漆都掉了。",
            0, 36f, 4.06f, 0f),

        new SignDef("s02", "高压危险", "非专业人员禁止操作",
            "配电重地。柜门前的绝缘垫被拖到了一边。\n" +
            "地面有一道焦黑的痕迹，从柜底一直延伸到门口。",
            0, 10f, 32.06f, 0f),

        new SignDef("s03", "放射检查中", "请勿入内",
            "红灯没亮，但机器还在低声运转。\n" +
            "铅门后面传来均匀的、像呼吸一样的声音。",
            0, 66f, 32.06f, 0f),

        new SignDef("s04", "如果你听见脚步声", "请不要回头",
            "这是一张手写的告示，用胶带贴在墙上。\n" +
            "字迹和值班日志上的一样。\n" +
            "下面还有一句更小的字：「它就在你身后的时候，你回头也来不及了。」",
            1, 8f, 4.06f, 0f),

        new SignDef("s05", "太平间", "非请勿入",
            "门把手上缠着封条，封条已经被从里面扯断。\n" +
            "登记表挂在门边，最后一页是空的。",
            1, 66f, 60.06f, 0f),

        new SignDef("s06", "隔离病区", "禁止探视",
            "探视时间表还停在三个月前。\n" +
            "玻璃窗内侧贴满了同一个名字，从里面写的。",
            1, 36f, 60.06f, 0f),

        new SignDef("s07", "手术区", "保持无菌",
            "更衣柜是空的，柜门都开着。\n" +
            "手术灯还亮着一盏，照着没有人的手术台。",
            2, 8f, 60.06f, 0f),

        new SignDef("s08", "设备层", "非授权人员禁入",
            "墙上的配电图被人用红笔圈出了 B1 主控室。\n" +
            "旁边写着：「发电机还能用，但油不够。」",
            2, 36f, 60.06f, 0f),

        new SignDef("s09", "应急照明", "已接入备用电源",
            "指示灯是灭的。\n" +
            "下面的检修口被打开了，里面的线被重新接过，\n" +
            "接法很粗糙，像是有人在停电之后还来过。",
            2, 66f, 60.06f, 0f),
    };

    const string PrefPrefix = "LoreRead_";

    public static bool HasRead(string id)
    {
        return PlayerPrefs.GetInt(PrefPrefix + id, 0) == 1;
    }

    public static void MarkRead(string id)
    {
        PlayerPrefs.SetInt(PrefPrefix + id, 1);
        PlayerPrefs.Save();
    }

    public static int ReadNoteCount()
    {
        int n = 0;
        for (int i = 0; i < Notes.Length; i++)
            if (HasRead(Notes[i].id)) n++;
        return n;
    }

    public static int ReadSignCount()
    {
        int n = 0;
        for (int i = 0; i < Signs.Length; i++)
            if (HasRead(Signs[i].id)) n++;
        return n;
    }

    public static void Build(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
            Object.Destroy(parent.GetChild(i).gameObject);

        Physics.SyncTransforms();

        Material paper = MakeMat(new Color(0.90f, 0.88f, 0.80f), 0.10f);
        Material ink = MakeMat(new Color(0.30f, 0.28f, 0.24f), 0f);
        Material glow = MakeAdditive(new Color(1f, 0.86f, 0.55f, 0.26f));

        for (int i = 0; i < Notes.Length; i++)
        {
            NoteDef d = Notes[i];
            Vector3 p = PlaceOnFloor(d.layer, new Vector3(d.x, 0f, d.z), 1.1f);
            GameObject go = new GameObject("Note_" + d.id);
            go.transform.SetParent(parent, false);
            go.transform.position = p + new Vector3(0f, 0.013f, 0f);
            go.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);

            GameObject paperGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            paperGo.name = "Paper";
            paperGo.transform.SetParent(go.transform, false);
            paperGo.transform.localPosition = Vector3.zero;
            paperGo.transform.localScale = new Vector3(0.30f, 0.42f, 1f);
            Object.Destroy(paperGo.GetComponent<Collider>());
            Renderer pr = paperGo.GetComponent<Renderer>();
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pr.sharedMaterial = paper;

            // 纸面上几道横线，远看更像一页字
            for (int k = 0; k < 5; k++)
            {
                GameObject ln = GameObject.CreatePrimitive(PrimitiveType.Quad);
                ln.name = "Line";
                ln.transform.SetParent(go.transform, false);
                ln.transform.localPosition = new Vector3(0f, 0.12f - k * 0.06f, -0.002f);
                ln.transform.localScale = new Vector3(0.22f - (k % 3) * 0.04f, 0.010f, 1f);
                Object.Destroy(ln.GetComponent<Collider>());
                Renderer lr = ln.GetComponent<Renderer>();
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.sharedMaterial = ink;
            }

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ring.name = "Ring";
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0f, 0.008f);
            ring.transform.localScale = new Vector3(1.0f, 1.0f, 1f);
            Object.Destroy(ring.GetComponent<Collider>());
            Renderer rr = ring.GetComponent<Renderer>();
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rr.receiveShadows = false;
            rr.sharedMaterial = glow;

            MazeNotePickup np = go.AddComponent<MazeNotePickup>();
            np.NoteId = d.id;
        }

        Material frame = MakeMat(new Color(0.16f, 0.18f, 0.19f), 0f);
        Material board = MakeMat(new Color(0.86f, 0.87f, 0.83f), 0f);
        Material band = MakeMat(new Color(0.18f, 0.52f, 0.42f), 0.15f);
        Font font = MakeSignFont();
        ApplySignTextShader(font);

        for (int i = 0; i < Signs.Length; i++)
        {
            SignDef d = Signs[i];
            float ground = MazeChaser.FloorY(d.layer) - MazeChaser.GroundY;
            GameObject go = new GameObject("Sign_" + d.id);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(d.x, ground + 1.55f, d.z);
            go.transform.rotation = Quaternion.Euler(0f, d.yaw, 0f);

            Part(go.transform, "Frame", new Vector3(0f, 0f, 0f), new Vector3(1.52f, 0.84f, 0.06f), frame);
            Part(go.transform, "Board", new Vector3(0f, 0f, 0.032f), new Vector3(1.44f, 0.76f, 0.012f), board);
            Part(go.transform, "Band", new Vector3(0f, 0.28f, 0.040f), new Vector3(1.44f, 0.10f, 0.008f), band);

            // 背面也做成完整牌面：玩家从哪边走过来都能读到正字。
            Part(go.transform, "BoardBack", new Vector3(0f, 0f, -0.032f), new Vector3(1.44f, 0.76f, 0.012f), board);
            Part(go.transform, "BandBack", new Vector3(0f, 0.28f, -0.040f), new Vector3(1.44f, 0.10f, 0.008f), band);

            MakeSignText(go.transform, d.line1, 0.115f, new Vector3(0f, 0.10f, 0.042f), font,
                new Color(0.10f, 0.20f, 0.17f), true);
            MakeSignText(go.transform, d.line2, 0.072f, new Vector3(0f, -0.10f, 0.042f), font,
                new Color(0.26f, 0.30f, 0.28f), true);
            MakeSignText(go.transform, d.line1, 0.115f, new Vector3(0f, 0.10f, -0.044f), font,
                new Color(0.10f, 0.20f, 0.17f), false);
            MakeSignText(go.transform, d.line2, 0.072f, new Vector3(0f, -0.10f, -0.044f), font,
                new Color(0.26f, 0.30f, 0.28f), false);

            MazeSignBoard sb = go.AddComponent<MazeSignBoard>();
            sb.SignId = d.id;
        }
    }

    static Vector3 PlaceOnFloor(int layer, Vector3 p, float radius)
    {
        float ground = MazeChaser.FloorY(layer) - MazeChaser.GroundY;
        Vector3 center = new Vector3(p.x, ground, p.z);
        if (HasClearFloor(center, ground, radius)) return center;

        // 换四个方向再试，尽量别把笔记塞进床或柜子里。
        Vector3[] tries =
        {
            new Vector3(radius, 0f, 0f), new Vector3(-radius, 0f, 0f),
            new Vector3(0f, 0f, radius), new Vector3(0f, 0f, -radius),
            new Vector3(radius, 0f, radius), new Vector3(-radius, 0f, -radius)
        };
        for (int i = 0; i < tries.Length; i++)
        {
            Vector3 c = center + tries[i];
            if (HasClearFloor(c, ground, 0.9f)) return c;
        }
        return center;
    }

    static bool HasClearFloor(Vector3 p, float ground, float radius)
    {
        // 从上方往下探：命中地面附近才算空地；命中家具顶面或探不到地面都算不干净。
        Vector3 origin = new Vector3(p.x, ground + 2.2f, p.z);
        RaycastHit hit;
        if (!Physics.Raycast(origin, Vector3.down, out hit, 2.6f, ~0, QueryTriggerInteraction.Ignore))
            return false;
        if (hit.point.y < ground - 0.05f) return false;
        if (hit.point.y > ground + 0.35f) return false;
        return true;
    }

    static Shader signTextShader;

    /// <summary>标牌文字换成带深度测试的透明 shader：会被墙正确遮挡，同时保持不受光照。</summary>
    static void ApplySignTextShader(Font font)
    {
        if (font == null || font.material == null) return;
        if (signTextShader == null)
        {
            signTextShader = Resources.Load<Shader>("Shaders/SignText");
            if (signTextShader == null) signTextShader = Shader.Find("Maze/SignText");
            if (signTextShader == null) signTextShader = Shader.Find("Sprites/Default");
        }
        if (signTextShader == null || font.material.shader == signTextShader) return;

        // 只换 shader，不换材质：动态字体图集重建时纹理会自动跟上
        font.material.shader = signTextShader;
        if (font.material.HasProperty("_Color")) font.material.SetColor("_Color", Color.white);
    }

    static Font MakeSignFont()
    {
        Font f = null;
        try { f = Font.CreateDynamicFontFromOSFont(new string[] { "Microsoft YaHei", "SimHei", "Arial" }, 48); }
        catch { f = null; }
        if (f == null)
        {
            try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { f = null; }
        }
        return f;
    }

    static void MakeSignText(Transform parent, string text, float size, Vector3 localPos, Font font, Color color, bool facePositive)
    {
        GameObject go = new GameObject(facePositive ? "TextFront" : "TextBack");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        if (facePositive)
        {
            // TextMesh 网格默认面朝 -Z（玩家从 +Z 看到的是镜像背面）；转 180° 让正面朝玩家，正面不镜像。
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }
        TextMesh tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        // 显式给字号（0 会走字体默认 48），字符高度 = fontSize * characterSize * 0.1。
        tm.fontSize = 48;
        tm.characterSize = size * 10f / 48f;
        tm.color = color;
        if (font != null)
        {
            tm.font = font;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = font.material;
        }
    }

    static void Part(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        Object.Destroy(go.GetComponent<Collider>());
        Renderer r = go.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sharedMaterial = mat;
    }

    static Material MakeMat(Color c, float emission)
    {
        Shader sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Diffuse");
        Material m = new Material(sh);
        m.color = c;
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 8f);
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
        if (sh == null) sh = Shader.Find("Hidden/InternalErrorShader");
        Material m = new Material(sh);
        m.color = c;
        if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c);
        return m;
    }
}
