using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 主菜单：场景本身只是布景，界面全部 IMGUI 绘制。
/// 菜单 / 设置 / 操作说明 / 制作名单 / 退出。
/// </summary>
public class MainMenuController : MonoBehaviour
{
    const string GameSceneName = "SampleScene";
    const string MenuSceneName = "MainMenu";

    enum Page { Main, Settings, Controls, Credits }

    struct CreditLine
    {
        public string text;
        public int size;
        public Color color;
        public float before;

        public CreditLine(string t, int s, Color c, float b)
        {
            text = t; size = s; color = c; before = b;
        }
    }

    static readonly Color Ink = new Color(0.93f, 0.96f, 0.97f, 1f);
    static readonly Color Dim = new Color(0.55f, 0.60f, 0.64f, 1f);
    static readonly Color Faint = new Color(0.36f, 0.40f, 0.43f, 1f);
    static readonly Color Teal = new Color(0.37f, 0.94f, 0.78f, 1f);
    static readonly Color Red = new Color(1f, 0.38f, 0.33f, 1f);
    static readonly Color Gold = new Color(1f, 0.83f, 0.42f, 1f);

    static readonly string[] MenuItems = { "开始游戏", "设置", "操作说明", "制作名单", "退出游戏" };

    static readonly string[] KeyRows =
    {
        "W A S D / 方向键", "移动",
        "鼠标", "转动视角",
        "Shift", "冲刺 · 消耗体力",
        "C", "蹲行 · 脚步更轻，移动更慢",
        "V", "手电开关",
        "F", "交互 / 长按启动机关",
        "Q / E / R", "技能：满体力 / 护盾 / 无声",
        "M", "打开地图",
        "Esc", "暂停 / 返回",
    };

    Page page = Page.Main;
    int selected;
    int settingsRow;
    float pageTime;
    float fade = 1f;
    bool loading;
    float loadTimer;

    float creditsY;
    float creditsEndTimer;
    float creditsTotalHeight;
    readonly List<CreditLine> creditLines = new List<CreditLine>();

    Font font;
    Light corridorLight;
    float lightSeed;

    float styleScale = -1f;
    GUIStyle titleStyle;
    GUIStyle subtitleStyle;
    GUIStyle itemStyle;
    GUIStyle smallStyle;
    GUIStyle tinyStyle;
    GUIStyle pageTitleStyle;
    GUIStyle bodyStyle;
    GUIStyle roleStyle;
    GUIStyle nameStyle;
    readonly Dictionary<int, GUIStyle> creditStyles = new Dictionary<int, GUIStyle>();

    Texture2D topFade;
    Texture2D bottomFade;
    Texture2D leftFade;

    int frameChecks;

    AudioSource uiSrc;
    AudioClip sfxHover;
    AudioClip sfxClick;
    AudioClip sfxBack;
    AudioClip sfxStart;

    float S
    {
        get { return Mathf.Clamp(Screen.height / 1080f, 0.55f, 2.4f); }
    }

    // Windows 高 DPI 下 Screen.height 是物理像素，但 IMGUI 坐标会再乘一次缩放，
    // 直接用 Screen.height 布局会把底部切掉。这里换算成实际可用的 GUI 高度。
    float VisibleHeight
    {
        get
        {
            float dpi = Screen.dpi > 0f ? Screen.dpi : 96f;
            float k = Mathf.Max(1f, dpi / 96f);
            return Screen.height / k;
        }
    }

    void Awake()
    {
        GameSettings.Apply();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Debug.Log($"[Menu] screen={Screen.width}x{Screen.height} sys={Display.main.systemWidth}x{Display.main.systemHeight} cur={Screen.currentResolution.width}x{Screen.currentResolution.height} dpi={Screen.dpi} mode={Screen.fullScreenMode} vh={VisibleHeight}");

        font = Font.CreateDynamicFontFromOSFont(
            new string[] { "Microsoft YaHei", "SimHei", "Arial" }, 32);
        if (font == null)
        {
            try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { font = null; }
        }

        GameObject lightGo = GameObject.Find("CorridorLight");
        if (lightGo != null) corridorLight = lightGo.GetComponent<Light>();
        lightSeed = Random.value * 10f;

        BuildCredits();
        BuildFadeTextures();
        BuildMenuAudio();
    }

    void BuildFadeTextures()
    {
        topFade = MakeVerticalFade(false);
        bottomFade = MakeVerticalFade(true);
        leftFade = MakeHorizontalFade();
    }

    static Texture2D MakeVerticalFade(bool fromBottom)
    {
        const int H = 128;
        Texture2D tex = new Texture2D(1, H, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < H; y++)
        {
            float t = fromBottom ? (float)y / (H - 1) : 1f - (float)y / (H - 1);
            float a = Mathf.Pow(t, 2.1f) * 0.82f;
            tex.SetPixel(0, y, new Color(0f, 0f, 0f, a));
        }
        tex.Apply();
        return tex;
    }

    static Texture2D MakeHorizontalFade()
    {
        const int W = 128;
        Texture2D tex = new Texture2D(W, 1, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        for (int x = 0; x < W; x++)
        {
            float t = 1f - (float)x / (W - 1);
            float a = Mathf.Pow(t, 2.0f) * 0.80f;
            tex.SetPixel(x, 0, new Color(0f, 0f, 0f, a));
        }
        tex.Apply();
        return tex;
    }

    void BuildCredits()
    {
        creditLines.Clear();
        AddCredit("别回头", 74, Ink, 0f);
        AddCredit("D O N ' T   L O O K   B A C K", 20, Dim, 10f);
        AddCredit("", 10, Ink, 34f);
        AddCredit("制 作 名 单", 26, Teal, 6f);
        AddCredit("", 10, Ink, 26f);

        AddCredit("组长 · 策划 / 程序 / 答辩", 20, Dim, 0f);
        AddCredit("黄力然", 36, Ink, 6f);
        AddCredit("测试与体验", 20, Dim, 30f);
        AddCredit("黄泽霖", 36, Ink, 6f);
        AddCredit("文案", 20, Dim, 30f);
        AddCredit("张国伟", 36, Ink, 6f);
        AddCredit("美术与素材", 20, Dim, 30f);
        AddCredit("纪骏昂", 36, Ink, 6f);
        AddCredit("音频", 20, Dim, 30f);
        AddCredit("米泽东", 36, Ink, 6f);

        AddCredit("", 10, Ink, 36f);
        AddCredit("制 作 信 息", 24, Teal, 0f);
        AddCredit("Unity 2021.3.10f1c2", 19, Dim, 18f);
        AddCredit("程序化材质与贴图 · 实时合成音频", 19, Dim, 8f);
        AddCredit("关卡与引导设计", 19, Dim, 8f);

        AddCredit("", 10, Ink, 36f);
        AddCredit("指导老师", 20, Dim, 0f);
        AddCredit("李晋芳", 32, Ink, 6f);
        AddCredit("课程", 20, Dim, 26f);
        AddCredit("虚拟现实技术", 32, Ink, 6f);
        AddCredit("班级", 20, Dim, 26f);
        AddCredit("机械电子工程 23(6)", 32, Ink, 6f);

        AddCredit("", 10, Ink, 56f);
        AddCredit("感谢游玩", 30, Ink, 0f);
        AddCredit("别回头。", 26, Teal, 16f);
        AddCredit("", 10, Ink, 120f);

        creditsTotalHeight = 0f;
        for (int i = 0; i < creditLines.Count; i++)
            creditsTotalHeight += creditLines[i].before + creditLines[i].size * 1.55f;
    }

    void AddCredit(string text, int size, Color color, float before)
    {
        creditLines.Add(new CreditLine(text, size, color, before));
    }

    void Start()
    {
        Debug.Log($"[Menu] applied screen={Screen.width}x{Screen.height} mode={Screen.fullScreenMode}");
        fade = 1f;
        creditsY = VisibleHeight + 60f * S;
    }

    void Update()
    {
        if (frameChecks < 60)
        {
            frameChecks++;
            if (frameChecks == 30)
                Debug.Log($"[Menu] frame30 screen={Screen.width}x{Screen.height} mode={Screen.fullScreenMode}");
        }

        float dt = Time.unscaledDeltaTime;
        pageTime += dt;

        UpdateLight(dt);

        if (fade > 0f) fade = Mathf.Max(0f, fade - dt * 1.9f);

        if (loading)
        {
            loadTimer += dt;
            if (loadTimer >= 0.55f)
            {
                loadTimer = 0.55f;
                if (Application.CanStreamedLevelBeLoaded(GameSceneName))
                    SceneManager.LoadScene(GameSceneName);
                else
                    Debug.LogError("[Menu] 场景 " + GameSceneName + " 不在 Build Settings 里");
            }
            return;
        }

        switch (page)
        {
            case Page.Main: UpdateMain(); break;
            case Page.Settings: UpdateSettings(); break;
            case Page.Controls: UpdateSimplePage(); break;
            case Page.Credits: UpdateCredits(dt); break;
        }
    }

    void UpdateLight(float dt)
    {
        if (corridorLight == null) return;
        float t = Time.unscaledTime;
        float n = Mathf.PerlinNoise(t * 6.2f, lightSeed);
        float slow = Mathf.PerlinNoise(t * 0.55f, lightSeed + 5.3f);
        float target = 1.55f + n * 0.55f;
        // 偶尔压暗一下，像接触不良
        if (slow > 0.70f) target *= Mathf.Lerp(0.22f, 0.85f, n);
        corridorLight.intensity = Mathf.Lerp(corridorLight.intensity, target, 16f * dt);
    }

    // ---------------- 主菜单 ----------------

    void UpdateMain()
    {
        int prev = selected;
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
            selected = (selected + 1) % MenuItems.Length;
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
            selected = (selected + MenuItems.Length - 1) % MenuItems.Length;
        if (selected != prev) PlayHover();

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
            Input.GetKeyDown(KeyCode.Space))
            ActivateMain(selected);
    }

    void ActivateMain(int index)
    {
        pageTime = 0f;
        PlaySfx(sfxClick, 0.72f);
        switch (index)
        {
            case 0:
                loading = true;
                loadTimer = 0f;
                PlaySfx(sfxStart, 0.85f);
                break;
            case 1:
                page = Page.Settings;
                settingsRow = 0;
                break;
            case 2:
                page = Page.Controls;
                break;
            case 3:
                page = Page.Credits;
                creditsY = VisibleHeight + 60f * S;
                creditsEndTimer = 0f;
                break;
            case 4:
                QuitGame();
                break;
        }
    }

    // ---------------- 设置 ----------------

    void UpdateSettings()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            BackToMain();
            return;
        }

        int prevRow = settingsRow;
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
            settingsRow = (settingsRow + 1) % 5;
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
            settingsRow = (settingsRow + 4) % 5;
        if (settingsRow != prevRow) PlayHover();

        bool left = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
        bool right = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
        bool confirm = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
                       Input.GetKeyDown(KeyCode.Space);

        if (settingsRow == 0)
        {
            if (left) { GameSettings.SetVolume(GameSettings.Volume - 0.05f); PlayHover(); }
            if (right) { GameSettings.SetVolume(GameSettings.Volume + 0.05f); PlayHover(); }
        }
        else if (settingsRow == 1)
        {
            if (left) { GameSettings.SetSensitivity(GameSettings.Sensitivity - 0.2f); PlayHover(); }
            if (right) { GameSettings.SetSensitivity(GameSettings.Sensitivity + 0.2f); PlayHover(); }
        }
        else if (settingsRow == 2 && confirm)
        {
            GameSettings.SetFullscreen(!GameSettings.Fullscreen);
            PlaySfx(sfxClick, 0.65f);
        }
        else if (settingsRow == 3 && confirm)
        {
            GameSettings.SetInvertY(!GameSettings.InvertY);
            PlaySfx(sfxClick, 0.65f);
        }
        else if (settingsRow == 4 && confirm)
        {
            BackToMain();
            return;
        }

    }

    static float SliderValue(Rect track, float mouseX, float min, float max)
    {
        float t = Mathf.Clamp01((mouseX - track.x) / Mathf.Max(1f, track.width));
        return Mathf.Lerp(min, max, t);
    }

    // ---------------- 说明 / 名单 ----------------

    void UpdateSimplePage()
    {
        if (pageTime < 0.15f) return;
        if (Input.GetKeyDown(KeyCode.Escape))
            BackToMain();
    }

    void UpdateCredits(float dt)
    {
        if (pageTime < 0.25f) return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            BackToMain();
            return;
        }

        creditsY -= 58f * S * dt;
        if (creditsY < -creditsTotalHeight - 40f * S)
        {
            creditsEndTimer += dt;
            if (creditsEndTimer > 1.2f)
            {
                page = Page.Main;
                pageTime = 0f;
            }
        }
    }

    void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------------- 菜单音效 ----------------

    void BackToMain()
    {
        page = Page.Main;
        pageTime = 0f;
        PlaySfx(sfxBack, 0.7f);
    }

    void PlayHover()
    {
        PlaySfx(sfxHover, 0.5f);
    }

    void PlaySfx(AudioClip clip, float volume)
    {
        if (uiSrc == null || clip == null) return;
        uiSrc.PlayOneShot(clip, volume);
    }

    // 菜单音也现场合成，和游戏内保持同一套听感：短、干、不抢戏。
    void BuildMenuAudio()
    {
        uiSrc = gameObject.AddComponent<AudioSource>();
        uiSrc.playOnAwake = false;
        uiSrc.spatialBlend = 0f;
        sfxHover = BuildUiTone("ui_hover", 0.055f, 2050f, 1520f, 0.10f, 0.5f);
        sfxClick = BuildUiTone("ui_click", 0.095f, 880f, 300f, 0.45f, 0.8f);
        sfxBack = BuildUiTone("ui_back", 0.15f, 520f, 208f, 0.35f, 0.75f);
        sfxStart = BuildUiStart();
    }

    static AudioClip BuildUiTone(string name, float seconds, float f0, float f1, float noiseMix, float gain)
    {
        int n = Mathf.RoundToInt(44100f * seconds);
        float[] data = new float[n];
        System.Random rnd = new System.Random(name.GetHashCode());
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / 44100f;
            float u = t / seconds;
            phase += 2f * Mathf.PI * Mathf.Lerp(f0, f1, u) / 44100f;
            float attack = Mathf.Clamp01(t * 900f);
            float body = Mathf.Exp(-t * (7.5f / seconds));
            float noise = ((float)rnd.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 55f) * noiseMix;
            data[i] = (Mathf.Sin(phase) * 0.85f + noise) * attack * body * gain;
        }
        return MakeUiClip(name, data);
    }

    static AudioClip BuildUiStart()
    {
        int n = Mathf.RoundToInt(44100f * 1.10f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(42);
        float p1 = 0f, p2 = 0f;
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / 44100f;
            p1 += 2f * Mathf.PI * 36f / 44100f;
            p2 += 2f * Mathf.PI * 54f / 44100f;
            float noise = (float)rnd.NextDouble() * 2f - 1f;
            lp += (noise - lp) * 0.045f;
            float env = Mathf.Clamp01(t * 2.4f) * Mathf.Clamp01((1.10f - t) * 2.0f);
            data[i] = (Mathf.Sin(p1) * 0.42f + Mathf.Sin(p2) * 0.20f + lp * 0.55f) * env * 0.85f;
        }
        return MakeUiClip("ui_start", data);
    }

    static AudioClip MakeUiClip(string name, float[] data)
    {
        AudioClip c = AudioClip.Create(name, data.Length, 1, 44100, false);
        c.SetData(data, 0);
        return c;
    }

    // ---------------- 绘制 ----------------

    void EnsureStyles()
    {
        float s = S;
        if (Mathf.Abs(styleScale - s) < 0.01f && titleStyle != null) return;
        styleScale = s;

        titleStyle = MakeStyle(Mathf.RoundToInt(104f * s), FontStyle.Bold);
        subtitleStyle = MakeStyle(Mathf.RoundToInt(19f * s), FontStyle.Normal);
        itemStyle = MakeStyle(Mathf.RoundToInt(37f * s), FontStyle.Normal);
        smallStyle = MakeStyle(Mathf.RoundToInt(21f * s), FontStyle.Normal);
        tinyStyle = MakeStyle(Mathf.RoundToInt(17f * s), FontStyle.Normal);
        pageTitleStyle = MakeStyle(Mathf.RoundToInt(40f * s), FontStyle.Bold);
        bodyStyle = MakeStyle(Mathf.RoundToInt(23f * s), FontStyle.Normal);
        roleStyle = MakeStyle(Mathf.RoundToInt(20f * s), FontStyle.Normal);
        nameStyle = MakeStyle(Mathf.RoundToInt(35f * s), FontStyle.Normal);
        creditStyles.Clear();
    }

    GUIStyle MakeStyle(int size, FontStyle weight)
    {
        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.font = font;
        style.fontSize = size;
        style.fontStyle = weight;
        style.alignment = TextAnchor.MiddleLeft;
        style.wordWrap = false;
        style.normal.textColor = Color.white;
        style.hover.textColor = Color.white;
        style.active.textColor = Color.white;
        return style;
    }

    void OnGUI()
    {
        HandlePointerEvent(Event.current);
        if (Event.current.type != EventType.Repaint) return;
        EnsureStyles();

        float s = S;
        float w = Screen.width;
        float h = Screen.height;
        float vh = VisibleHeight;

        // 压暗 + 左侧渐变，保证字压得住背景
        Fill(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, 0.26f));
        if (leftFade != null) DrawTex(new Rect(0f, 0f, w * 0.58f, h), leftFade);
        if (topFade != null) DrawTex(new Rect(0f, 0f, w, 210f * s), topFade);
        if (bottomFade != null) DrawTex(new Rect(0f, vh - 230f * s, w, 230f * s), bottomFade);

        switch (page)
        {
            case Page.Main: DrawMain(s, w, h); break;
            case Page.Settings: DrawSettings(s, w, h); break;
            case Page.Controls: DrawControls(s, w, h); break;
            case Page.Credits: DrawCredits(s, w, h); break;
        }

        // 顶部右侧的课程信息
        GUIStyle topRight = tinyStyle;
        topRight.alignment = TextAnchor.MiddleRight;
        Label(new Rect(w - 620f * s, 34f * s, 580f * s, 30f * s),
            "虚拟现实技术 · 课程设计", topRight, Faint);

        // 底部提示
        GUIStyle bottom = tinyStyle;
        bottom.alignment = TextAnchor.MiddleLeft;
        string hint = page == Page.Main
            ? "↑ ↓ 选择　Enter 确认　鼠标可点"
            : "Esc / 点击 返回";
        Label(new Rect(w * 0.075f, vh - 50f * s, 900f * s, 30f * s), hint, bottom, Faint);

        GUIStyle bottomRight = tinyStyle;
        bottomRight.alignment = TextAnchor.MiddleRight;
        Label(new Rect(w - 420f * s, vh - 50f * s, 380f * s, 30f * s),
            "v10.0", bottomRight, Faint);

        // 淡入 / 加载黑场
        if (fade > 0.001f)
            Fill(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, fade));
        if (loading)
            Fill(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, Mathf.Clamp01(loadTimer / 0.55f)));
    }

    /// <summary>
    /// 鼠标命中一律用 IMGUI 自己的事件坐标：它和 OnGUI 绘制共用同一套像素坐标，
    /// 不受系统缩放、Screen.dpi 或全屏拉伸影响。键盘操作仍留在 Update 里。
    /// </summary>
    void HandlePointerEvent(Event e)
    {
        if (e == null || loading) return;
        switch (e.type)
        {
            case EventType.Repaint:
            case EventType.MouseMove:
            case EventType.MouseDown:
            case EventType.MouseDrag:
                break;
            default:
                return;
        }

        if (page == Page.Main) HandleMainPointer(e);
        else if (page == Page.Settings) HandleSettingsPointer(e);
        else if (e.type == EventType.MouseDown && e.button == 0)
        {
            float delay = page == Page.Credits ? 0.25f : 0.15f;
            if (pageTime < delay) return;
            BackToMain();
            e.Use();
        }
    }

    void HandleMainPointer(Event e)
    {
        Vector2 mouse = e.mousePosition;
        for (int i = 0; i < MenuItems.Length; i++)
        {
            if (!MenuItemRect(i).Contains(mouse)) continue;
            if (selected != i) { selected = i; PlayHover(); }
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                ActivateMain(i);
                e.Use();
            }
            return;
        }
    }

    void HandleSettingsPointer(Event e)
    {
        Vector2 mouse = e.mousePosition;
        for (int i = 0; i < 5; i++)
        {
            Rect row = SettingsRowRect(i);
            if (!row.Contains(mouse)) continue;
            if (settingsRow != i) { settingsRow = i; PlayHover(); }

            bool down = e.type == EventType.MouseDown && e.button == 0;
            bool drag = e.type == EventType.MouseDrag && e.button == 0;
            if (!down && !drag) return;

            if (i == 0 || i == 1)
            {
                Rect track = SettingsSliderRect(i);
                // 只有点在滑条那一段才改值；点标签不会把音量一下拉到 0
                Rect hit = new Rect(track.x, row.y, track.width, row.height);
                if (!hit.Contains(mouse)) return;
                if (down) PlaySfx(sfxClick, 0.45f);
                if (i == 0) GameSettings.SetVolume(SliderValue(track, mouse.x, 0f, 1f));
                else GameSettings.SetSensitivity(SliderValue(track, mouse.x, 0.8f, 6f));
            }
            else
            {
                if (!down) return;
                if (i == 2) { GameSettings.SetFullscreen(!GameSettings.Fullscreen); PlaySfx(sfxClick, 0.65f); }
                else if (i == 3) { GameSettings.SetInvertY(!GameSettings.InvertY); PlaySfx(sfxClick, 0.65f); }
                else BackToMain();
            }

            if (down) e.Use();
            return;
        }
    }

    void DrawMain(float s, float w, float h)
    {
        float left = w * 0.075f;
        float titleY = VisibleHeight * 0.26f;

        LabelShadow(new Rect(left, titleY, 800f * s, 130f * s), "别回头", titleStyle, Ink);
        Label(new Rect(left + 4f * s, titleY + 132f * s, 800f * s, 34f * s),
            "D O N ' T   L O O K   B A C K", subtitleStyle, Dim);

        // 一条细横线
        Fill(new Rect(left + 2f * s, titleY + 176f * s, 360f * s, 1.5f * s),
            new Color(0.37f, 0.94f, 0.78f, 0.35f));

        for (int i = 0; i < MenuItems.Length; i++)
        {
            Rect r = MenuItemRect(i);
            bool on = i == selected;
            if (on)
            {
                Fill(new Rect(r.x - 26f * s, r.y + 6f * s, 3f * s, r.height - 12f * s), Teal);
                Label(new Rect(r.x - 62f * s, r.y, 30f * s, r.height), "›", itemStyle, Teal);
            }
            Label(new Rect(r.x, r.y, r.width, r.height), MenuItems[i], itemStyle,
                on ? Ink : Faint);
        }
    }

    Rect MenuItemRect(int index)
    {
        float s = S;
        float x = Screen.width * 0.075f + 12f * s;
        float y = VisibleHeight * 0.555f + index * 62f * s;
        return new Rect(x, y, 460f * s, 54f * s);
    }

    void DrawSettings(float s, float w, float h)
    {
        Rect panel = PanelRect(920f, 560f);
        DrawPanel(panel, Teal);

        Label(new Rect(panel.x + 46f * s, panel.y + 26f * s, 500f * s, 56f * s),
            "设置", pageTitleStyle, Ink);
        Fill(new Rect(panel.x + 46f * s, panel.y + 88f * s, panel.width - 92f * s, 1f),
            new Color(1f, 1f, 1f, 0.10f));

        string[] labels = { "主音量", "鼠标灵敏度", "全屏", "反转纵向", "返回" };
        for (int i = 0; i < 5; i++)
        {
            Rect row = SettingsRowRect(i);
            bool on = i == settingsRow;
            if (on) Fill(row, new Color(1f, 1f, 1f, 0.045f));
            if (on) Fill(new Rect(row.x - 12f * s, row.y + 8f * s, 3f * s, row.height - 16f * s), Teal);

            Label(new Rect(row.x + 24f * s, row.y, 230f * s, row.height), labels[i], bodyStyle,
                on ? Ink : Dim);

            if (i == 0 || i == 1)
            {
                Rect track = SettingsSliderRect(i);
                float t = i == 0 ? GameSettings.Volume
                                 : Mathf.InverseLerp(0.8f, 6f, GameSettings.Sensitivity);
                Fill(track, new Color(1f, 1f, 1f, 0.10f));
                Fill(new Rect(track.x, track.y, track.width * t, track.height), Teal);
                float kx = track.x + track.width * t;
                Fill(new Rect(kx - 2.5f * s, track.y - 6f * s, 5f * s, track.height + 12f * s), Ink);

                string value = i == 0
                    ? Mathf.RoundToInt(GameSettings.Volume * 100f) + "%"
                    : GameSettings.Sensitivity.ToString("0.0");
                GUIStyle vs = smallStyle;
                vs.alignment = TextAnchor.MiddleRight;
                Label(new Rect(row.xMax - 150f * s, row.y, 130f * s, row.height), value, vs, Ink);
                vs.alignment = TextAnchor.MiddleLeft;
            }
            else if (i == 2 || i == 3)
            {
                bool flag = i == 2 ? GameSettings.Fullscreen : GameSettings.InvertY;
                GUIStyle vs = bodyStyle;
                vs.alignment = TextAnchor.MiddleRight;
                Label(new Rect(row.xMax - 170f * s, row.y, 150f * s, row.height),
                    flag ? "开" : "关", vs, flag ? Teal : Dim);
                ResetAlignment(vs);
            }
            else
            {
                Label(new Rect(row.x + 24f * s, row.y, row.width, row.height),
                    "返回主菜单  ›", bodyStyle, on ? Teal : Dim);
            }
        }

        Label(new Rect(panel.x, panel.y + panel.height - 46f * s, panel.width, 30f * s),
            "← → 调整　Enter 切换", tinyStyle, Faint);
    }

    Rect SettingsRowRect(int index)
    {
        float s = S;
        Rect panel = PanelRect(920f, 560f);
        float top = panel.y + 112f * s;
        return new Rect(panel.x + 40f * s, top + index * 82f * s, panel.width - 80f * s, 70f * s);
    }

    Rect SettingsSliderRect(int index)
    {
        float s = S;
        Rect row = SettingsRowRect(index);
        return new Rect(row.x + 280f * s, row.y + 31f * s, 330f * s, 8f * s);
    }

    void DrawControls(float s, float w, float h)
    {
        Rect panel = PanelRect(980f, 620f);
        DrawPanel(panel, Teal);

        Label(new Rect(panel.x + 46f * s, panel.y + 26f * s, 700f * s, 56f * s),
            "操作说明", pageTitleStyle, Ink);
        Fill(new Rect(panel.x + 46f * s, panel.y + 88f * s, panel.width - 92f * s, 1f),
            new Color(1f, 1f, 1f, 0.10f));

        float top = panel.y + 112f * s;
        for (int i = 0; i < KeyRows.Length / 2; i++)
        {
            float y = top + i * 48f * s;
            Label(new Rect(panel.x + 60f * s, y, 270f * s, 42f * s),
                KeyRows[i * 2], roleStyle, Teal);
            Label(new Rect(panel.x + 340f * s, y, 560f * s, 42f * s),
                KeyRows[i * 2 + 1], roleStyle, Ink);
        }

        Label(new Rect(panel.x, panel.y + panel.height - 52f * s, panel.width, 32f * s),
            "走路声很轻；冲刺会把它引过来。", tinyStyle, Faint);
    }

    void DrawCredits(float s, float w, float h)
    {
        float y = creditsY;
        for (int i = 0; i < creditLines.Count; i++)
        {
            CreditLine line = creditLines[i];
            y += line.before;
            if (line.text.Length > 0)
            {
                GUIStyle style = CreditStyle(line.size, s);
                float height = line.size * 1.55f * s;
                if (y > -height && y < h + height)
                    Label(new Rect(0f, y, w, height), line.text, style, line.color);
            }
            y += line.size * 1.55f * s;
        }
    }

    GUIStyle CreditStyle(int size, float s)
    {
        GUIStyle style;
        if (creditStyles.TryGetValue(size, out style)) return style;
        style = MakeStyle(Mathf.RoundToInt(size * s), size >= 60 ? FontStyle.Bold : FontStyle.Normal);
        style.alignment = TextAnchor.MiddleCenter;
        creditStyles[size] = style;
        return style;
    }

    // ---------------- 小工具 ----------------

    Rect PanelRect(float designW, float designH)
    {
        float s = S;
        float w = designW * s;
        float h = designH * s;
        return new Rect((Screen.width - w) * 0.5f, (VisibleHeight - h) * 0.5f, w, h);
    }

    void DrawPanel(Rect r, Color accent)
    {
        Fill(r, new Color(0.015f, 0.022f, 0.028f, 0.88f));
        Fill(new Rect(r.x, r.y, r.width, 2f * S), new Color(accent.r, accent.g, accent.b, 0.55f));
        Border(r, new Color(1f, 1f, 1f, 0.09f), 1f);
    }

    void Border(Rect r, Color color, float thickness)
    {
        Fill(new Rect(r.x, r.y, r.width, thickness), color);
        Fill(new Rect(r.x, r.yMax - thickness, r.width, thickness), color);
        Fill(new Rect(r.x, r.y, thickness, r.height), color);
        Fill(new Rect(r.xMax - thickness, r.y, thickness, r.height), color);
    }

    void Label(Rect rect, string text, GUIStyle style, Color color)
    {
        Color old = GUI.color;
        GUI.color = color;
        GUI.Label(rect, text, style);
        GUI.color = old;
    }

    void LabelShadow(Rect rect, string text, GUIStyle style, Color color)
    {
        Label(new Rect(rect.x + 2f, rect.y + 3f, rect.width, rect.height), text, style,
            new Color(0f, 0f, 0f, 0.55f));
        Label(rect, text, style, color);
    }

    static void Fill(Rect rect, Color color)
    {
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }

    static void DrawTex(Rect rect, Texture2D tex)
    {
        Color old = GUI.color;
        GUI.color = Color.white;
        GUI.DrawTexture(rect, tex);
        GUI.color = old;
    }

    static void ResetAlignment(GUIStyle style)
    {
        style.alignment = TextAnchor.MiddleLeft;
    }
}
