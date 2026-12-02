using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 流程层：暂停、结算、新手引导。全部挂在 MazeGameManager 的 partial 上，
/// 主文件只管玩法，这里管界面与场景切换。
/// </summary>
public partial class MazeGameManager
{
    const float TutorialStepSeconds = 5.2f;
    const int TutorialSteps = 6;

    static readonly string[] TutorialKeys = { "WASD", "SHIFT", "C", "V", "F", "钥匙x2" };
    static readonly string[] TutorialTitles = { "先学会走", "冲刺会出声", "蹲下来", "手电", "交互", "出口要两把钥匙" };
    static readonly string[] TutorialBodies =
    {
        "WASD 或方向键移动，鼠标转视角。走路声很轻，别急着跑。",
        "按住 Shift 冲刺。速度更快，但脚步声会把它引过来。",
        "按 C 蹲下。脚步更轻，移动更慢。",
        "按 V 开关手电。电量会耗尽，电池能补 35%。",
        "靠近门、陷阱、发电机时，按住 F 交互。",
        "找到两把钥匙，出口才会打开。按 M 看地图。"
    };

    bool flowPaused;
    bool flowResultRecorded;
    bool tutorialActive;
    float tutorialTime;
    int batteryCollected;
    int flowSelected;

    static float FlowScale()
    {
        return Mathf.Clamp(Mathf.Min(Screen.width / 1920f, Screen.height / 1080f), 0.5f, 2f);
    }

    static Vector2 FlowMouse()
    {
        // IMGUI 绘制坐标就是屏幕像素；Input.mousePosition 也是同一套像素（左下原点）。
        // 之前再按 Screen.dpi/96 除一次，150% 缩放下右半屏永远点不到。
        return new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
    }

    static string FlowTime(float seconds)
    {
        int sec = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return string.Format("{0}:{1:00}", sec / 60, sec % 60);
    }

    // ---------------- 生命周期 ----------------

    /// <summary>StartNewGame 末尾调用：把流程状态也归零。</summary>
    void FlowReset()
    {
        flowPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        flowResultRecorded = false;
        flowSelected = 0;
        batteryCollected = 0;
        tutorialTime = 0f;
        tutorialActive = PlayerPrefs.GetInt(GameSettings.KeyTutorialDone, 0) == 0;
        lorePanelOpen = false;
        loreTitle = "";
        loreBody = "";
        loreFoot = "";
    }

    /// <summary>Update 最前面调用。返回 true 表示这一帧不再往下走。</summary>
    bool HandleFlowInput()
    {
        if (lorePanelOpen)
        {
            if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.Escape))
                CloseLorePanel();
            return true;
        }

        if (flowPaused)
        {
            HandlePauseInput();
            return true;
        }

        if (!IsPlaying)
        {
            if (HasWon || HasLost) HandleResultInput();
            return false;
        }

        if (tutorialActive && Input.GetKeyDown(KeyCode.Escape))
        {
            FinishTutorial();
            return true;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            SetFlowPaused(true);
            return true;
        }

#if DEVELOPMENT_BUILD
        // 仅供开发构建自测结算页：F9 直接按“已逃出”结算。
        if (Input.GetKeyDown(KeyCode.F9))
        {
            IsPlaying = false;
            HasWon = true;
            if (player != null) player.controllable = false;
            return true;
        }
#endif

        return false;
    }

    void UpdateTutorial(float dt)
    {
        if (!tutorialActive) return;
        tutorialTime += dt;
        if (tutorialTime >= TutorialStepSeconds * TutorialSteps) FinishTutorial();
    }

    void FinishTutorial()
    {
        tutorialActive = false;
        PlayerPrefs.SetInt(GameSettings.KeyTutorialDone, 1);
        PlayerPrefs.Save();
    }

    // ---------------- 暂停 ----------------

    void SetFlowPaused(bool paused)
    {
        flowPaused = paused;
        flowSelected = 0;
        Time.timeScale = paused ? 0f : 1f;
        AudioListener.pause = paused;
        if (player != null) player.SetPaused(paused);

        if (paused)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void HandlePauseInput()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            SetFlowPaused(false);
            return;
        }

        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
            flowSelected = (flowSelected + 1) % 4;
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
            flowSelected = (flowSelected + 3) % 4;

        Vector2 mouse = FlowMouse();
        for (int i = 0; i < 4; i++)
        {
            if (PauseButtonRect(i).Contains(mouse))
            {
                flowSelected = i;
                if (Input.GetMouseButtonDown(0)) PauseAction(i);
            }
        }

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
            Input.GetKeyDown(KeyCode.Space))
            PauseAction(flowSelected);
    }

    void PauseAction(int index)
    {
        if (index == 0) SetFlowPaused(false);
        else if (index == 1) FlowRestart();
        else if (index == 2) FlowReturnToMenu();
        else FlowQuit();
    }

    void FlowRestart()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        flowPaused = false;
        if (player != null) player.SetPaused(false);
        flowResultRecorded = false;
        StartNewGame();
    }

    void FlowReturnToMenu()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (Application.CanStreamedLevelBeLoaded("MainMenu"))
            SceneManager.LoadScene("MainMenu");
        else
            Debug.LogError("[Flow] 场景 MainMenu 不在 Build Settings 里");
    }

    void FlowQuit()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------------- 结算 ----------------

    void HandleResultInput()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            FlowReturnToMenu();
            return;
        }

        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A) ||
            Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
            flowSelected = 0;
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) ||
            Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
            flowSelected = 1;

        float s = FlowScale();
        Rect panel = ResultPanelRect(s);
        Vector2 mouse = FlowMouse();
        for (int i = 0; i < 2; i++)
        {
            if (ResultButtonRect(i, panel, s).Contains(mouse))
            {
                flowSelected = i;
                if (Input.GetMouseButtonDown(0)) ResultAction(i);
            }
        }

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
            Input.GetKeyDown(KeyCode.Space))
            ResultAction(flowSelected);
    }

    void ResultAction(int index)
    {
        if (index == 0) FlowRestart();
        else FlowReturnToMenu();
    }

    void RecordResult()
    {
        flowResultRecorded = true;
        if (!HasWon) return;
        float best = PlayerPrefs.GetFloat(GameSettings.KeyBestTime, 0f);
        if (best <= 0f || Elapsed < best)
        {
            PlayerPrefs.SetFloat(GameSettings.KeyBestTime, Elapsed);
            PlayerPrefs.Save();
        }
    }

    string FlowRating()
    {
        if (!HasWon) return "C";
        if (Elapsed <= 240f && Hearts >= playerHearts) return "S";
        if (Elapsed <= 360f) return "A";
        if (Elapsed <= 480f) return "B";
        return "C";
    }

    Color FlowRatingColor(string rating)
    {
        if (rating == "S") return new Color(1f, 0.84f, 0.40f);
        if (rating == "A") return new Color(0.42f, 0.96f, 0.78f);
        if (rating == "B") return new Color(0.50f, 0.76f, 1f);
        return new Color(0.62f, 0.66f, 0.70f);
    }

    // ---------------- 布局 ----------------

    Rect PausePanelRect()
    {
        float s = FlowScale();
        float w = 560f * s;
        float h = 470f * s;
        return new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
    }

    Rect PauseButtonRect(int index)
    {
        float s = FlowScale();
        Rect panel = PausePanelRect();
        float w = 340f * s;
        float h = 52f * s;
        return new Rect(panel.x + (panel.width - w) * 0.5f,
            panel.y + 150f * s + index * 68f * s, w, h);
    }

    Rect ResultPanelRect(float s)
    {
        float w = 830f * s;
        float h = 470f * s;
        return new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
    }

    Rect ResultButtonRect(int index, Rect panel, float s)
    {
        float w = 236f * s;
        float h = 54f * s;
        float gap = 26f * s;
        float total = w * 2f + gap;
        float x = panel.x + (panel.width - total) * 0.5f + index * (w + gap);
        return new Rect(x, panel.y + panel.height - 92f * s, w, h);
    }

    // ---------------- 绘制：引导 ----------------

    void DrawTutorialOverlay()
    {
        if (!tutorialActive || !IsPlaying || flowPaused) return;

        float s = FlowScale();
        int step = Mathf.Clamp((int)(tutorialTime / TutorialStepSeconds), 0, TutorialSteps - 1);
        float w = 780f * s;
        float h = 138f * s;
        Rect box = new Rect((Screen.width - w) * 0.5f, 196f * s, w, h);

        HudBox(box, 16f * s, new Color(0.02f, 0.035f, 0.045f, 0.90f),
            new Color(0.42f, 0.96f, 0.78f, 0.42f), Mathf.Max(1f, 1.3f * s), true);

        Rect key = new Rect(box.x + 26f * s, box.y + 28f * s, 72f * s, 72f * s);
        HudBox(key, 10f * s, new Color(0.06f, 0.13f, 0.13f, 0.96f),
            new Color(0.42f, 0.96f, 0.78f, 0.75f), Mathf.Max(1f, 1.4f * s), false);
        HudText(key, TutorialKeys[step],
            HudStyle(Mathf.RoundToInt((step == 0 ? 16f : (step == 5 ? 13f : 18f)) * s), FontStyle.Bold, TextAnchor.MiddleCenter),
            new Color(0.86f, 1f, 0.95f));

        HudText(new Rect(box.x + 122f * s, box.y + 20f * s, box.width - 160f * s, 34f * s),
            TutorialTitles[step],
            HudStyle(Mathf.RoundToInt(25f * s), FontStyle.Bold, TextAnchor.MiddleLeft),
            new Color(0.90f, 0.98f, 0.96f));

        HudText(new Rect(box.x + 122f * s, box.y + 58f * s, box.width - 160f * s, 56f * s),
            TutorialBodies[step],
            HudStyle(Mathf.RoundToInt(19f * s), FontStyle.Normal, TextAnchor.UpperLeft),
            new Color(0.72f, 0.78f, 0.80f));

        // 进度小格
        for (int i = 0; i < TutorialSteps; i++)
        {
            Rect dot = new Rect(box.xMax - 26f * s - (TutorialSteps - i) * 16f * s,
                box.y + 22f * s, 10f * s, 4f * s);
            Color dc = i <= step ? new Color(0.42f, 0.96f, 0.78f, 0.95f)
                                 : new Color(1f, 1f, 1f, 0.16f);
            GUI.color = dc;
            GUI.DrawTexture(dot, white);
            GUI.color = Color.white;
        }

        HudText(new Rect(box.x, box.yMax - 26f * s, box.width - 22f * s, 22f * s),
            "Esc 跳过引导",
            HudStyle(Mathf.RoundToInt(15f * s), FontStyle.Normal, TextAnchor.MiddleRight),
            new Color(0.45f, 0.50f, 0.53f));
    }

    // ---------------- 绘制：暂停 ----------------

    void DrawPausePanel()
    {
        float s = FlowScale();
        GUI.color = new Color(0f, 0f, 0f, 0.68f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
        GUI.color = Color.white;

        Rect panel = PausePanelRect();
        HudBox(panel, 20f * s, new Color(0.02f, 0.035f, 0.045f, 0.96f),
            new Color(0.42f, 0.96f, 0.78f, 0.45f), Mathf.Max(2f, 2f * s), true);

        HudText(new Rect(panel.x, panel.y + 34f * s, panel.width, 60f * s), "已暂停",
            HudStyle(Mathf.RoundToInt(42f * s), FontStyle.Bold, TextAnchor.MiddleCenter),
            new Color(0.90f, 0.98f, 0.96f));
        HudText(new Rect(panel.x, panel.y + 94f * s, panel.width, 32f * s),
            "追猎者也停住了",
            HudStyle(Mathf.RoundToInt(18f * s), FontStyle.Normal, TextAnchor.MiddleCenter),
            new Color(0.55f, 0.61f, 0.64f));

        string[] items = { "继续游戏", "重新开始", "返回主菜单", "退出游戏" };
        for (int i = 0; i < items.Length; i++)
            DrawFlowButton(PauseButtonRect(i), items[i], flowSelected == i, s);

        HudText(new Rect(panel.x, panel.yMax - 36f * s, panel.width, 24f * s),
            "Esc 继续　↑ ↓ 选择　Enter 确认",
            HudStyle(Mathf.RoundToInt(15f * s), FontStyle.Normal, TextAnchor.MiddleCenter),
            new Color(0.45f, 0.50f, 0.53f));
    }

    // ---------------- 绘制：结算 ----------------

    void DrawFlowResultPanel()
    {
        if (!HasLost && !HasWon) return;
        if (!flowResultRecorded) RecordResult();

        float s = FlowScale();
        GUI.color = new Color(0f, 0f, 0f, 0.70f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
        GUI.color = Color.white;

        Rect panel = ResultPanelRect(s);
        Color accent = HasWon ? new Color(0.45f, 1f, 0.62f) : new Color(1f, 0.42f, 0.36f);
        HudBox(panel, 20f * s, new Color(0.02f, 0.035f, 0.045f, 0.96f),
            new Color(accent.r, accent.g, accent.b, 0.55f), Mathf.Max(2f, 2f * s), true);
        GUI.color = new Color(accent.r, accent.g, accent.b, 0.85f);
        GUI.DrawTexture(new Rect(panel.x + 2f * s, panel.y + 2f * s, panel.width - 4f * s, 3f * s), white);
        GUI.color = Color.white;

        string title = HasWon ? "逃出来了" : "被追猎者抓住了";
        HudText(new Rect(panel.x + 40f * s, panel.y + 26f * s, panel.width - 220f * s, 66f * s),
            title,
            HudStyle(Mathf.RoundToInt(46f * s), FontStyle.Bold, TextAnchor.MiddleLeft), accent);

        string sub = HasWon ? "你带着两把钥匙走出了这栋楼" : "生命耗尽 · 它把你拖回了黑暗里";
        HudText(new Rect(panel.x + 42f * s, panel.y + 90f * s, panel.width - 220f * s, 30f * s),
            sub,
            HudStyle(Mathf.RoundToInt(17f * s), FontStyle.Normal, TextAnchor.MiddleLeft),
            new Color(0.60f, 0.66f, 0.69f));

        string rating = FlowRating();
        Color ratingColor = FlowRatingColor(rating);
        Rect badge = new Rect(panel.xMax - 162f * s, panel.y + 46f * s, 112f * s, 112f * s);
        GUI.DrawTexture(badge, HudRoundTex(Mathf.RoundToInt(badge.width), Mathf.RoundToInt(badge.height),
            Mathf.RoundToInt(56f * s), new Color(accent.r, accent.g, accent.b, 0.14f), ratingColor, 2.5f * s));
        HudText(badge, rating,
            HudStyle(Mathf.RoundToInt(54f * s), FontStyle.Bold, TextAnchor.MiddleCenter), ratingColor);
        HudText(new Rect(badge.x - 40f * s, badge.yMax + 2f * s, badge.width + 80f * s, 24f * s),
            "评级",
            HudStyle(Mathf.RoundToInt(14f * s), FontStyle.Normal, TextAnchor.MiddleCenter),
            new Color(0.50f, 0.55f, 0.58f));

        float lx = panel.x + 54f * s;
        float ly = panel.y + 158f * s;
        float lw = panel.width - 108f * s;
        float lh = 34f * s;
        GUIStyle labelStyle = HudStyle(Mathf.RoundToInt(20f * s), FontStyle.Normal, TextAnchor.MiddleLeft);
        GUIStyle valueStyle = HudStyle(Mathf.RoundToInt(21f * s), FontStyle.Bold, TextAnchor.MiddleRight);

        HudText(new Rect(lx, ly, lw * 0.5f, lh), "用时", labelStyle, new Color(0.60f, 0.66f, 0.69f));
        HudText(new Rect(lx, ly, lw, lh), FlowTime(Elapsed), valueStyle, new Color(0.92f, 0.96f, 0.98f));
        ly += 42f * s;

        HudText(new Rect(lx, ly, lw * 0.5f, lh), "钥匙", labelStyle, new Color(0.60f, 0.66f, 0.69f));
        HudText(new Rect(lx, ly, lw, lh), keysCollected + " / " + KeysNeeded, valueStyle,
            new Color(0.42f, 0.96f, 0.78f));
        ly += 42f * s;

        HudText(new Rect(lx, ly, lw * 0.5f, lh), "物资", labelStyle, new Color(0.60f, 0.66f, 0.69f));
        HudText(new Rect(lx, ly, lw, lh),
            "电池 " + batteryCollected + "　·　道具 " + itemsUsed + " 次", valueStyle,
            new Color(0.92f, 0.96f, 0.98f));
        ly += 42f * s;

        HudText(new Rect(lx, ly, lw * 0.5f, lh), "剩余生命", labelStyle, new Color(0.60f, 0.66f, 0.69f));
        HudText(new Rect(lx, ly, lw, lh), Hearts + " / " + playerHearts, valueStyle,
            Hearts > 0 ? new Color(1f, 0.62f, 0.66f) : new Color(0.55f, 0.58f, 0.60f));
        ly += 42f * s;

        float best = PlayerPrefs.GetFloat(GameSettings.KeyBestTime, 0f);
        if (best > 0f)
        {
            HudText(new Rect(lx, ly, lw * 0.5f, lh), "最快纪录", labelStyle, new Color(0.60f, 0.66f, 0.69f));
            HudText(new Rect(lx, ly, lw, lh), FlowTime(best), valueStyle,
                new Color(1f, 0.84f, 0.48f));
        }

        DrawFlowButton(ResultButtonRect(0, panel, s), "再来一局", flowSelected == 0, s);
        DrawFlowButton(ResultButtonRect(1, panel, s), "返回主菜单", flowSelected == 1, s);

        HudText(new Rect(panel.x, panel.yMax - 34f * s, panel.width, 22f * s),
            "Enter 确认　Esc 返回主菜单",
            HudStyle(Mathf.RoundToInt(14f * s), FontStyle.Normal, TextAnchor.MiddleCenter),
            new Color(0.44f, 0.49f, 0.52f));
    }

    void DrawFlowButton(Rect rect, string text, bool selected, float s)
    {
        Color fill = selected ? new Color(0.10f, 0.17f, 0.17f, 0.96f)
                              : new Color(0.035f, 0.05f, 0.06f, 0.92f);
        Color border = selected ? new Color(0.42f, 0.96f, 0.78f, 0.85f)
                                : new Color(1f, 1f, 1f, 0.12f);
        HudBox(rect, 10f * s, fill, border, Mathf.Max(1f, 1.2f * s), true);
        HudText(rect, text,
            HudStyle(Mathf.RoundToInt(23f * s), selected ? FontStyle.Bold : FontStyle.Normal,
                TextAnchor.MiddleCenter),
            selected ? new Color(0.86f, 1f, 0.95f) : new Color(0.76f, 0.82f, 0.85f));
    }
}
