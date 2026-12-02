using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RebuildHelper
{
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        Debug.Log("[RebuildHelper] scene=" + scene.name);

        HospitalMaterials.Wall();
        HospitalMaterials.Floor();
        HospitalMaterials.Ceil();
        HospitalMaterials.Door();
        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
        Debug.Log("[RebuildHelper] materials rebaked");

        System.Type type = null;
        foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            foreach (var t in asm.GetTypes())
            {
                if (t.Name == "HospitalProps") { type = t; break; }
            }
            if (type != null) break;
        }

        if (type == null)
        {
            Debug.LogError("[RebuildHelper] HospitalProps type not found");
            return;
        }

        var method = type.GetMethod("Build",
            System.Reflection.BindingFlags.Static |
            System.Reflection.BindingFlags.Public |
            System.Reflection.BindingFlags.NonPublic);
        if (method == null)
        {
            Debug.LogError("[RebuildHelper] HospitalProps.Build not found");
            return;
        }

        method.Invoke(null, null);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[RebuildHelper] done");
    }
}
