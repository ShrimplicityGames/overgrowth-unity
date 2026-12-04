using UnityEditor;
using UnityEngine;

/// <summary>
/// One-time fix for the WebGL shader-variant explosion (Nov 30, 2026).
/// The URP Lit shader was in GraphicsSettings.m_AlwaysIncludedShaders, which
/// forces ALL ~884k Lit variants to compile (build would take days).
/// Lit is already kept in the build by the OvergrowthShaderRef quad in
/// Main.unity (MeshRenderer -> OvergrowthLitRef.mat), so the
/// AlwaysIncludedShaders entry was redundant and has been removed from
/// ProjectSettings/GraphicsSettings.asset (sed).
/// The only Lit variant the runtime needs beyond the base one is
/// _ALPHATEST_ON (rock relief, SpriteTint.MakeLitCutout). This script enables
/// it on the guard material so the stripper keeps that variant.
/// Run: Unity -batchmode -nographics -quit -projectPath <proj>
///      -executeMethod FixShaderVariants.Fix
/// </summary>
public static class FixShaderVariants
{
    public static void Fix()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/OvergrowthLitRef.mat");
        if (mat == null)
        {
            Debug.LogError("FixShaderVariants: OvergrowthLitRef.mat not found");
            EditorApplication.Exit(1);
            return;
        }
        mat.SetFloat("_AlphaClip", 1f);
        mat.SetFloat("_Cutoff", 0.4f);
        mat.EnableKeyword("_ALPHATEST_ON");
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        Debug.Log("FixShaderVariants: OvergrowthLitRef _AlphaClip=1, _ALPHATEST_ON enabled. " +
                  "Keywords now: " + string.Join(",", mat.shaderKeywords));
    }
}
