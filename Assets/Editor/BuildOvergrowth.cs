using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Headless WebGL build for the Overgrowth Unity rebuild (portrait, mobile-first).
/// Invoked via: unity build --target WebGL --execute-method BuildOvergrowth.BuildWebGL -o &lt;outdir&gt;
/// The -o path is forwarded as -buildOutput; honored when present.
/// WebGL has no built-in CLI build, so this --execute-method path is required.
/// </summary>
public static class BuildOvergrowth
{
    public static void BuildWebGL()
    {
        string output = "/home/hatch/workspace/overgrowth-unity/build";
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-buildOutput")
                output = args[i + 1];
        }

        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = output,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("Overgrowth WebGL build failed: " + report.summary.result);
            EditorApplication.Exit(1);
            return;
        }
        // game-ci's validateBuild() only passes when the log contains the
        // literal "Build succeeded!" (or a "# Build results #" section, which
        // batchmode never prints for this build method). Unity's own verdict
        // above (result == Succeeded) is authoritative; surface it verbatim.
        Debug.Log("Build succeeded!");
        Debug.Log("Overgrowth WebGL build succeeded: " + report.summary.outputPath +
                  " (" + report.summary.totalSize + " bytes)");
    }
}
