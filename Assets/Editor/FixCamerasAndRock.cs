using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// One-time scene fix (Nov 30, 2026). The URP template left a second,
/// perspective Main Camera (depth 0) in Main.unity alongside the game's
/// orthographic camera (depth -1). The perspective camera renders LAST and
/// clears the color buffer, so the game was showing its perspective view
/// instead of the designed orthographic view (and wiping the first camera's
/// output). This disables the perspective camera, keeping only the
/// orthographic game camera (tagged MainCamera, referenced by SceneView).
/// Run: Unity -batchmode -nographics -quit -projectPath <proj>
///      -executeMethod FixCamerasAndRock.Fix
/// </summary>
public static class FixCamerasAndRock
{
    public static void Fix()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        int disabled = 0;
        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            if (!cam.orthographic)
            {
                Debug.Log("FixCamerasAndRock: disabling perspective camera on '" +
                          cam.gameObject.name + "' (depth " + cam.depth + ")");
                cam.gameObject.SetActive(false);
                disabled++;
            }
        }
        if (disabled == 0)
        {
            Debug.LogError("FixCamerasAndRock: no perspective camera found!");
            EditorApplication.Exit(1);
            return;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
        AssetDatabase.SaveAssets();
        Debug.Log("FixCamerasAndRock: disabled " + disabled + " perspective camera(s); scene saved.");
    }
}
