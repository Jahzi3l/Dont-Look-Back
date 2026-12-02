using UnityEditor;
using UnityEditor.SceneManagement;

// 临时批处理入口：batchmode 打开工程时不会自动加载场景，先开 SampleScene 再走正式 Build()。
public static class BatchRebuild
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        HospitalShellBuilder.Build();
        // 家具/血迹/污渍是另一套生成器，骨架重建后必须跟着重来，否则场景里留的还是旧贴图旧方块。
        HospitalProps.Build();
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }
}
