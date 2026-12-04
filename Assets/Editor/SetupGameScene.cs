using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Overgrowth;

/// <summary>
/// Builds the Overgrowth scene (Assets/Scenes/Main.unity) for the systems+UI
/// phase: replaces the PlaceholderCube with a clearly-marked placeholder
/// scene, creates the GameManager + UI + SFX + SceneView objects, and wires
/// all serialized fields. The visuals agent later replaces the placeholder
/// art under SceneRoot (RockPlaceholder / MossLayer / WaterVolume) and can
/// rewire SceneView's serialized fields. KEEPS the hidden OvergrowthShaderRef
/// quad (URP Lit shader reference — never delete it).
///
/// Run headless:
///   unity -batchmode -nographics -quit -projectPath &lt;proj&gt;
///         -executeMethod SetupGameScene.Build
/// </summary>
public static class SetupGameScene
{
    public static void Build()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");

        // --- remove the old placeholder cube ---
        var oldCube = GameObject.Find("PlaceholderCube");
        if (oldCube != null) Object.DestroyImmediate(oldCube);

        // --- camera: portrait orthographic, 390x844 reference (100 px = 1 u) ---
        var camGo = GameObject.Find("Main Camera");
        if (camGo == null)
        {
            camGo = new GameObject("Main Camera");
            camGo.AddComponent<Camera>();
        }
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 4.22f; // 844 / 2 / 100
        cam.transform.position = new Vector3(0f, 0f, -10f);
        cam.transform.rotation = Quaternion.identity;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.08f, 0.38f, 0.31f); // teal water placeholder
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 50f;

        // --- materials (assets, so their shaders survive stripping) ---
        var waterMat = GetOrCreateMaterial("Assets/WaterVolumeMat.mat",
            "Universal Render Pipeline/Unlit", new Color(0.18f, 0.64f, 0.49f, 0.45f), transparent: true);
        var rockMat = GetOrCreateMaterial("Assets/RockPlaceholderMat.mat",
            "Universal Render Pipeline/Lit", new Color(0.54f, 0.44f, 0.32f), transparent: false);

        // --- SceneRoot ---
        var root = new GameObject("SceneRoot");
        root.tag = "Untagged";

        // RockPlaceholder: wide dome, base just above the bottom deck.
        // World mapping: rock base y = -1.66 (px 588), rock 3.78w x 2.72h.
        var rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        rock.name = "RockPlaceholder";
        rock.transform.SetParent(root.transform, false);
        rock.transform.position = new Vector3(0f, -0.35f, 0f);
        rock.transform.localScale = new Vector3(3.78f, 2.72f, 1.5f);
        rock.GetComponent<Renderer>().material = rockMat;

        // MossLayer: empty parent the visuals agent populates. SceneView adds
        // one blob view per moss node here at runtime (placeholder tier).
        var mossLayer = new GameObject("MossLayer");
        mossLayer.transform.SetParent(root.transform, false);

        // WaterVolume: large teal transparent box behind the rock.
        var water = GameObject.CreatePrimitive(PrimitiveType.Cube);
        water.name = "WaterVolume";
        water.transform.SetParent(root.transform, false);
        water.transform.position = new Vector3(0f, 0f, 1.5f);
        water.transform.localScale = new Vector3(3.9f, 8.44f, 0.3f);
        water.GetComponent<Renderer>().material = waterMat;
        water.GetComponent<Collider>().enabled = false;

        // Warm directional light.
        var lightGo = new GameObject("Directional Light");
        lightGo.transform.SetParent(root.transform, false);
        var dl = lightGo.AddComponent<Light>();
        dl.type = LightType.Directional;
        dl.color = new Color(1f, 0.93f, 0.78f);
        dl.intensity = 1.1f;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // Succession placeholders (inactive until earned; SceneView toggles).
        var stone = MakeSuccessionPiece(root, "SuccessionStone_S1", PrimitiveType.Sphere,
            new Vector3(-1.45f, -1.85f, -0.3f), new Vector3(0.72f, 0.34f, 0.4f), rockMat);
        var branch = MakeSuccessionPiece(root, "SuccessionBranch_S2", PrimitiveType.Cube,
            new Vector3(1.35f, -1.55f, -0.3f), new Vector3(0.9f, 0.08f, 0.08f), rockMat);
        branch.transform.rotation = Quaternion.Euler(0f, 0f, 38f);
        var plants = new GameObject("SuccessionPlants_S3");
        plants.transform.SetParent(root.transform, false);
        plants.transform.position = new Vector3(1.45f, -1.6f, -0.3f);
        for (int i = 0; i < 5; i++)
        {
            var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blade.name = "PlantBlade_" + i;
            blade.transform.SetParent(plants.transform, false);
            blade.transform.localPosition = new Vector3(-0.24f + i * 0.12f, 0.25f + (i % 2) * 0.08f, 0f);
            blade.transform.localScale = new Vector3(0.04f, 0.55f + (i % 3) * 0.1f, 0.04f);
            blade.transform.rotation = Quaternion.Euler(0f, 0f, (i - 2) * 6f);
            blade.GetComponent<Renderer>().material = rockMat;
            blade.GetComponent<Collider>().enabled = false;
        }
        var flowers = new GameObject("SuccessionFlowers_S4");
        flowers.transform.SetParent(root.transform, false);
        flowers.transform.position = new Vector3(1.3f, -1.35f, -0.4f);
        for (int i = 0; i < 5; i++)
        {
            var f = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            f.name = "Flower_" + i;
            f.transform.SetParent(flowers.transform, false);
            f.transform.localPosition = new Vector3(-0.2f + i * 0.1f, (i % 2) * 0.08f, 0f);
            f.transform.localScale = new Vector3(0.06f, 0.06f, 0.06f);
            f.GetComponent<Collider>().enabled = false;
        }
        stone.SetActive(false); branch.SetActive(false);
        plants.SetActive(false); flowers.SetActive(false);

        // --- GameManager + UI + SFX + SceneView ---
        var gmGo = new GameObject("GameManager");
        var gm = gmGo.AddComponent<GameManager>();
        var ui = gmGo.AddComponent<UIManager>();
        var sfx = gmGo.AddComponent<SfxSynth>();
        var sv = gmGo.AddComponent<Overgrowth.SceneView>();

        // Wire GameManager
        var gmSO = new SerializedObject(gm);
        gmSO.FindProperty("sceneView").objectReferenceValue = sv;
        gmSO.FindProperty("ui").objectReferenceValue = ui;
        gmSO.FindProperty("sfx").objectReferenceValue = sfx;
        gmSO.ApplyModifiedProperties();

        // Wire UIManager
        var uiSO = new SerializedObject(ui);
        uiSO.FindProperty("gameManager").objectReferenceValue = gm;
        uiSO.ApplyModifiedProperties();

        // Wire SceneView
        var svSO = new SerializedObject(sv);
        svSO.FindProperty("sceneRoot").objectReferenceValue = root.transform;
        svSO.FindProperty("rockPlaceholder").objectReferenceValue = rock.transform;
        svSO.FindProperty("mossLayer").objectReferenceValue = mossLayer.transform;
        svSO.FindProperty("waterVolume").objectReferenceValue = water.GetComponent<Renderer>();
        svSO.FindProperty("directionalLight").objectReferenceValue = dl;
        svSO.FindProperty("mainCamera").objectReferenceValue = cam;
        svSO.FindProperty("waterMaterial").objectReferenceValue = waterMat;
        svSO.FindProperty("rockMaterial").objectReferenceValue = rockMat;
        svSO.FindProperty("successionStone").objectReferenceValue = stone;
        svSO.FindProperty("successionBranch").objectReferenceValue = branch;
        svSO.FindProperty("successionPlants").objectReferenceValue = plants;
        svSO.FindProperty("successionFlowers").objectReferenceValue = flowers;
        svSO.FindProperty("gameManager").objectReferenceValue = gm;
        svSO.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
        AssetDatabase.SaveAssets();
        Debug.Log("SetupGameScene: Main.unity rebuilt — SceneRoot (RockPlaceholder/MossLayer/WaterVolume), GameManager wired, OvergrowthShaderRef kept");
    }

    private static GameObject MakeSuccessionPiece(GameObject root, string name, PrimitiveType type,
        Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(root.transform, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().material = mat;
        go.GetComponent<Collider>().enabled = false;
        return go;
    }

    private static Material GetOrCreateMaterial(string path, string shaderName, Color color, bool transparent)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        var shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogError("SetupGameScene: shader not found: " + shaderName);
            EditorApplication.Exit(1);
            return null;
        }
        mat = new Material(shader) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
        mat.color = color;
        if (transparent)
        {
            // URP transparent setup
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
