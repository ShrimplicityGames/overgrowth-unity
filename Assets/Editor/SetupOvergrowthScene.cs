using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// One-time scene setup for the Overgrowth Unity skeleton.
/// Creates Assets/Scenes/Main.unity with a camera and a placeholder cube,
/// plus a hidden quad using the URP Lit shader so the shader is referenced
/// by the built scene and survives shader stripping (runtime
/// Shader.Find("Universal Render Pipeline/Lit") then works in the WebGL
/// player). Also makes Main the only scene in the build settings and
/// deletes the template SampleScene. Run headless:
///   Unity -batchmode -quit -projectPath &lt;proj&gt; -executeMethod SetupOvergrowthScene.Setup
/// </summary>
public static class SetupOvergrowthScene
{
    public static void Setup()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        scene.name = "Main";

        // Camera: portrait 390x844 reference aspect, looking at the cube.
        var camGo = new GameObject("Main Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.transform.position = new Vector3(0f, 1f, -6f);
        cam.transform.LookAt(Vector3.zero);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.35f, 0.35f); // teal water placeholder
        cam.fieldOfView = 60f;

        // Placeholder cube (the game content goes here later).
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "PlaceholderCube";
        cube.transform.position = Vector3.zero;
        cube.transform.localScale = new Vector3(2f, 2f, 2f);

        // Hidden URP Lit shader reference (proven RoomTest pattern).
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Debug.LogError("SetupOvergrowthScene: URP Lit shader not found in Editor");
            EditorApplication.Exit(1);
            return;
        }
        var mat = new Material(shader) { name = "OvergrowthLitRef" };
        AssetDatabase.CreateAsset(mat, "Assets/OvergrowthLitRef.mat");
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "OvergrowthShaderRef";
        quad.transform.position = new Vector3(0f, -10f, 0f); // below view, never seen
        quad.GetComponent<Renderer>().material = mat;

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");

        // Build settings: Main only.
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true)
        };

        // Remove the template scene so Main is the only scene in the project.
        AssetDatabase.DeleteAsset("Assets/Scenes/SampleScene.unity");
        AssetDatabase.SaveAssets();
        Debug.Log("SetupOvergrowthScene: Main.unity created (camera + placeholder cube + Lit shader ref), SampleScene removed");
    }
}
