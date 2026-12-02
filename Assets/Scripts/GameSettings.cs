using UnityEngine;

/// <summary>
/// 菜单与游戏共用的设置。全部落在 PlayerPrefs，菜单改、进游戏读。
/// </summary>
public static class GameSettings
{
    public const string KeyVolume = "dlb_volume";
    public const string KeySensitivity = "dlb_sensitivity";
    public const string KeyInvertY = "dlb_invert_y";
    public const string KeyFullscreen = "dlb_fullscreen";
    public const string KeyTutorialDone = "dlb_tutorial_done";
    public const string KeyBestTime = "dlb_best_time";

    public static float Volume
    {
        get { return Mathf.Clamp01(PlayerPrefs.GetFloat(KeyVolume, 0.8f)); }
    }

    public static float Sensitivity
    {
        get { return Mathf.Clamp(PlayerPrefs.GetFloat(KeySensitivity, 2.6f), 0.8f, 6f); }
    }

    public static bool InvertY
    {
        get { return PlayerPrefs.GetInt(KeyInvertY, 0) != 0; }
    }

    public static bool Fullscreen
    {
        get { return PlayerPrefs.GetInt(KeyFullscreen, 1) != 0; }
    }

    public static void SetVolume(float value)
    {
        PlayerPrefs.SetFloat(KeyVolume, Mathf.Clamp01(value));
        PlayerPrefs.Save();
        AudioListener.volume = Mathf.Clamp01(value);
    }

    public static void SetSensitivity(float value)
    {
        PlayerPrefs.SetFloat(KeySensitivity, Mathf.Clamp(value, 0.8f, 6f));
        PlayerPrefs.Save();
    }

    public static void SetInvertY(bool value)
    {
        PlayerPrefs.SetInt(KeyInvertY, value ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static void SetFullscreen(bool value)
    {
        PlayerPrefs.SetInt(KeyFullscreen, value ? 1 : 0);
        PlayerPrefs.Save();
#if !UNITY_EDITOR
        int w = Display.main.systemWidth > 0 ? Display.main.systemWidth : Screen.currentResolution.width;
        int h = Display.main.systemHeight > 0 ? Display.main.systemHeight : Screen.currentResolution.height;
        Screen.SetResolution(w, h, value ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
#endif
    }

    public static void Apply()
    {
        AudioListener.volume = Volume;
#if !UNITY_EDITOR
        ApplyResolution();
#endif
    }

    /// <summary>
    /// Windows 高 DPI 下 Screen.fullScreen 会把交换链缩成逻辑分辨率
    /// （1920×1080 显示器实测 Screen 只有 800×450，画面糊、IMGUI 错位）。
    /// 这里显式按物理分辨率重建，再决定全屏/窗口。
    /// </summary>
    static void ApplyResolution()
    {
        int w = Display.main.systemWidth;
        int h = Display.main.systemHeight;
        if (Screen.currentResolution.width > w) w = Screen.currentResolution.width;
        if (Screen.currentResolution.height > h) h = Screen.currentResolution.height;
        if (Screen.width > w) w = Screen.width;
        if (Screen.height > h) h = Screen.height;
        if (w < 1280 || h < 720) { w = 1920; h = 1080; }
        Screen.SetResolution(w, h, Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
    }

    public static void ResetAll()
    {
        SetVolume(0.8f);
        SetSensitivity(2.6f);
        SetInvertY(false);
        SetFullscreen(true);
    }
}
