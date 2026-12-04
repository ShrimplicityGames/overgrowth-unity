using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Visuals setup for Overgrowth (visuals phase).
/// - Copies the painted asset PNGs from the HTML overhaul assets dir into
///   Assets/Resources/Overgrowth/ (if missing) so the game can load them at
///   runtime with Resources.Load.
/// - Marks those textures readable (required by SpriteTint's CPU hue-shift)
///   with no mipmaps and clamp wrap.
///
/// Run headless:
///   unity -batchmode -nographics -quit -projectPath &lt;proj&gt;
///         -executeMethod SetupOvergrowthVisuals.Setup
/// </summary>
public static class SetupOvergrowthVisuals
{
    private static readonly string[] AssetFiles =
    {
        "painted-rock.png", "moss-tuft.png", "moss-carpet.png",
        "moss-carpet-drape.png", "moss-strands.png", "clover-sprig.png",
        "tall-plant.png",
    };

    public static void Setup()
    {
        string projRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string srcDir = Path.Combine(projRoot, "..", "goals", "overgrowth", "hidden_files",
            "overgrowth-overhaul", "assets");
        string dstDir = Path.Combine(Application.dataPath, "Resources", "Overgrowth");
        Directory.CreateDirectory(dstDir);

        foreach (string f in AssetFiles)
        {
            string dst = Path.Combine(dstDir, f);
            if (!File.Exists(dst))
            {
                string src = Path.Combine(srcDir, f);
                if (File.Exists(src))
                {
                    File.Copy(src, dst);
                    Debug.Log("SetupOvergrowthVisuals: copied " + f);
                }
                else
                {
                    Debug.LogError("SetupOvergrowthVisuals: missing source asset " + src);
                }
            }
        }

        AssetDatabase.Refresh();

        foreach (string f in AssetFiles)
        {
            string assetPath = "Assets/Resources/Overgrowth/" + f;
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError("SetupOvergrowthVisuals: no importer for " + assetPath);
                continue;
            }
            importer.textureType = TextureImporterType.Default;
            importer.isReadable = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        AssetDatabase.SaveAssets();
        Debug.Log("SetupOvergrowthVisuals: done — 7 painted assets readable in Resources/Overgrowth");
    }
}
