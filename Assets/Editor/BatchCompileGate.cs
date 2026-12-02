using UnityEditor;
using UnityEngine;

// 只做一件事：batchmode 下强制走一遍脚本编译，然后报一声「到这儿了」。
// 编译有错时 Unity 不会调用这个方法，日志里会留下 error CS。
public static class BatchCompileGate
{
    public static void Run()
    {
        Debug.Log("[BATCH] compile gate reached · scripts compiled ok");
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }
}
