using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// One-off utility: push the V2 chaser tuning values into SampleScene so the
// serialized MazeGameManager fields stop overriding the script defaults.
public static class ChaserTuningApply
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";

    public static void Run()
    {
        try
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            MazeGameManager gm = null;
            foreach (MazeGameManager g in Resources.FindObjectsOfTypeAll<MazeGameManager>())
            {
                if (g != null && g.gameObject.scene.IsValid() && g.gameObject.scene.isLoaded) { gm = g; break; }
            }
            if (gm == null)
            {
                Debug.LogError("[TUNING] MazeGameManager not found in scene");
                EditorApplication.Exit(2);
                return;
            }

            float oldSpeed = gm.chaserSpeed;
            float oldStun = gm.chaserStunSeconds;
            float oldKnock = gm.knockbackDistance;
            bool oldV2 = gm.chaserBrainV2;

            gm.chaserSpeed = 7.4f;
            gm.chaserStunSeconds = 1f;
            gm.knockbackDistance = 1.6f;
            gm.chaserBrainV2 = true;

            EditorUtility.SetDirty(gm);
            EditorSceneManager.MarkSceneDirty(gm.gameObject.scene);
            bool saved = EditorSceneManager.SaveScene(gm.gameObject.scene, ScenePath);

            Debug.Log(string.Format(
                "[TUNING] speed {0}->{1}, stun {2}->{3}, knockback {4}->{5}, brainV2 {6}->{7}, saved={8}",
                oldSpeed, gm.chaserSpeed, oldStun, gm.chaserStunSeconds,
                oldKnock, gm.knockbackDistance, oldV2, gm.chaserBrainV2, saved));

            EditorApplication.Exit(saved ? 0 : 3);
        }
        catch (Exception e)
        {
            Debug.LogError("[TUNING] failed: " + e);
            EditorApplication.Exit(1);
        }
    }
}
