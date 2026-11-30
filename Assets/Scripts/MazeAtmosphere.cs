using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 全图夜间氛围：极低环境光 + 浓雾 + 关掉平行光，让手电成为主要光源。
/// 场景里也按这套值存了一份；这里在开局再兜一次底，防止重建场景/换场景后亮度回弹。
/// 目标亮度：比纯黑能看出轮廓，但离开手电基本走不了路。
/// </summary>
public static class MazeAtmosphere
{
    // 冷灰蓝的极低环境光：只够看清 2~3 米内的轮廓。
    public static readonly Color Ambient = new Color(0.062f, 0.070f, 0.084f);
    public static readonly Color FogColor = new Color(0.010f, 0.012f, 0.016f);
    public static readonly Color Background = new Color(0.007f, 0.008f, 0.011f);
    public const float FogDensity = 0.022f;
    public const float ShadowDistance = 28f;

    public static void Apply()
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Ambient;
        RenderSettings.ambientIntensity = 1f;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = FogDensity;
        RenderSettings.fogColor = FogColor;

        RenderSettings.reflectionIntensity = 0.12f;

        // 平行光是"白天"的来源，全部关掉；手电、应急灯这类点光/聚光保留。
        Light[] lights = Object.FindObjectsOfType<Light>(true);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].type == LightType.Directional)
                lights[i].enabled = false;
        }

        // 阴影只覆盖手电照得到的那段距离，阴影贴图分辨率才够。
        QualitySettings.shadowDistance = ShadowDistance;

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
        }
    }
}
