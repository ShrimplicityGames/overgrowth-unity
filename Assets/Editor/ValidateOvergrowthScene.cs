using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Overgrowth;

/// <summary>Headless wiring validation (no playmode, no build).
/// Opens Main.unity and asserts the GameManager/SceneView/UIManager objects
/// and serialized references exist. Exits 1 on any failure.</summary>
public static class ValidateOvergrowthScene
{
    public static void Validate()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        int fails = 0;
        void Check(bool ok, string what)
        {
            Debug.Log((ok ? "VALIDATE OK: " : "VALIDATE FAIL: ") + what);
            if (!ok) fails++;
        }

        var gmGo = GameObject.Find("GameManager");
        Check(gmGo != null, "GameManager GameObject exists");
        var gm = gmGo != null ? gmGo.GetComponent<GameManager>() : null;
        Check(gm != null, "GameManager component exists");
        if (gm != null)
        {
            var so = new SerializedObject(gm);
            Check(so.FindProperty("sceneView").objectReferenceValue != null, "GameManager.sceneView wired");
            Check(so.FindProperty("ui").objectReferenceValue != null, "GameManager.ui wired");
            Check(so.FindProperty("sfx").objectReferenceValue != null, "GameManager.sfx wired");
        }
        var sv = gmGo != null ? gmGo.GetComponent<Overgrowth.SceneView>() : null;
        Check(sv != null, "SceneView component exists");
        if (sv != null)
        {
            var so = new SerializedObject(sv);
            string[] fields = { "sceneRoot", "rockPlaceholder", "mossLayer", "waterVolume", "directionalLight", "mainCamera", "waterMaterial", "rockMaterial", "successionStone", "successionBranch", "successionPlants", "successionFlowers", "gameManager" };
            foreach (var f in fields)
                Check(so.FindProperty(f).objectReferenceValue != null, "SceneView." + f + " wired");
        }
        var ui = gmGo != null ? gmGo.GetComponent<UIManager>() : null;
        Check(ui != null, "UIManager component exists");
        Check(GameObject.Find("SceneRoot") != null, "SceneRoot exists");
        Check(GameObject.Find("SceneRoot/RockPlaceholder") != null, "RockPlaceholder exists");
        Check(GameObject.Find("SceneRoot/MossLayer") != null, "MossLayer exists");
        Check(GameObject.Find("SceneRoot/WaterVolume") != null, "WaterVolume exists");
        Check(GameObject.Find("PlaceholderCube") == null, "PlaceholderCube removed");
        Check(GameObject.Find("OvergrowthShaderRef") != null, "OvergrowthShaderRef quad kept");
        Check(GameObject.Find("Main Camera") != null, "Main Camera exists");
        var cam = GameObject.Find("Main Camera")?.GetComponent<Camera>();
        Check(cam != null && cam.orthographic && Mathf.Approximately(cam.orthographicSize, 4.22f), "Camera orthographic 4.22");

        // Data-table sanity (pure C#, no scene needed)
        Check(Data.Strains.Length == 19, "19 strains");
        Check(Data.Visitors.Length == 10, "10 visitors");
        Check(Data.Organisms.Length == 10, "10 organisms");
        Check(Data.Tools.Length == 6, "6 tools");
        Check(Data.Goals.Length == 10, "10 goals");
        Check(Data.Achievements.Length == 51, "51 achievements");
        Check(ShrimpFactory.BuildTexture("red") != null, "Shrimp texture builds");
        Check(ShrimpFactory.BuildTexture("blue") != null && ShrimpFactory.BuildTexture("purple") != null, "Shrimp textures all types");

        if (fails > 0)
        {
            Debug.LogError("ValidateOvergrowthScene: " + fails + " failures");
            EditorApplication.Exit(1);
            return;
        }
        Debug.Log("ValidateOvergrowthScene: ALL CHECKS PASSED");
    }

    /// <summary>Headless logic smoke test: drives the real GameManager methods
    /// (no scene, no UI — all UI/SFX references are null and guarded).</summary>
    public static void LogicSmoke()
    {
        int fails = 0;
        void Check(bool ok, string what)
        {
            Debug.Log((ok ? "LOGIC OK: " : "LOGIC FAIL: ") + what);
            if (!ok) fails++;
        }

        var go = new GameObject("TempGM");
        var gm = go.AddComponent<GameManager>();
        gm.FreshState();
        gm.SeedInitialNodes();
        Check(gm.MossNodes.Count == 5, "seed 5 nodes (got " + gm.MossNodes.Count + ")");
        Check(gm.DiscoveredMoss.Count >= 1, "seed discovers >=1 strain");
        Check(gm.Money == 20 && gm.Nutrients == 35, "fresh defaults money=20 nutrients=35");

        gm.Money = 1000;
        int flowCost = gm.FlowCost();
        gm.Buy("flow");
        Check(gm.Flow == 1 && gm.Money == 1000 - flowCost, "buy flow: level 1, cost " + flowCost);
        gm.Light = 8;
        gm.Buy("light");
        Check(gm.Light == 8, "buy light at MAX is a silent no-op");

        gm.QaGrowAll();
        Check(gm.MatureNodeCount() == 5, "growAll matures all 5");
        Check(gm.CanTrim(), "trim available at 5 mature");
        gm.PerformTrim(false);
        Check(gm.TrimCount == 1, "trimCount 1 after light trim");
        Check(gm.MossNodes.Count == 4, "light trim removed 1 of 5 (got " + gm.MossNodes.Count + ")");
        Check(gm.LooseClippings.Count == 1 && gm.TrimCrew.Count == 3, "1 clipping, 3 crew");

        gm.Clippings = 10;
        int before = gm.Money;
        gm.SellAllTrimmings();
        Check(gm.Clippings == 0 && gm.Money == before + 30, "sell 10 trimmings = $30");

        Check(gm.CultivateCost() == gm.DiscoveredMoss.Count, "cultivate cost = discovered strains");
        gm.Clippings = 50;
        int strainsBefore = gm.DiscoveredMoss.Count;
        gm.CultivateStrain();
        Check(gm.DiscoveredMoss.Count == strainsBefore + 1, "cultivate discovers a new strain");
        Check(gm.MossNodes.Count == 5, "cultivate adds 1 node");

        gm.QaForceVisitor();
        Check(gm.DiscoveredVisitors.Count >= 1 && gm.Observations >= 1, "visitor recorded, +1 observation");

        gm.Light = 6; gm.Nutrients = 80; gm.TrimCount = 3;
        gm.QaForceOrganism();
        Check(gm.InspectionTarget != null, "organism roll sets a dot (got " + (gm.InspectionTarget == null ? "null" : gm.InspectionTarget.id) + ")");
        gm.Tools["magnifier"] = true;
        int obsBefore = gm.Observations;
        gm.InspectTargetNow();
        Check(gm.DiscoveredOrganisms.Count == 1 && gm.Observations == obsBefore + 1, "inspect records organism +1 obs");

        gm.EvaluateAchievements();
        Check(gm.Achievements.ContainsKey("firstBloom"), "firstBloom achievement unlocks");
        Check(gm.Achievements.ContainsKey("firstTrim"), "firstTrim achievement unlocks");
        Check(gm.Achievements.ContainsKey("gentleCurrent"), "gentleCurrent achievement unlocks");

        // Succession gate: 5 strains + 3 trims + biodiversity >= 10
        gm.QaDiscoverStrain("gold"); gm.QaDiscoverStrain("emerald"); gm.QaDiscoverStrain("teal");
        gm.QaDiscoverOrganism("copepods"); gm.QaDiscoverOrganism("limpet"); gm.QaDiscoverOrganism("worm"); gm.QaDiscoverOrganism("seedling");
        Check(gm.Biodiversity() >= 10, "biodiversity >= 10 (got " + gm.Biodiversity() + ")");
        Check(gm.SuccessionReady(), "succession ready");
        int moneyBefore = gm.Money;
        gm.BeginSuccession();
        Check(gm.Succession == 1 && gm.MossNodes.Count == 0, "succession wipes nodes, level 1");
        Check(gm.Money == moneyBefore && gm.Nutrients == 35, "succession keeps money, resets nutrients");
        Check(gm.CompletedGoals.Contains("succession"), "succession goal completes (+5 obs)");

        // Save / load round trip
        gm.Save();
        var go2 = new GameObject("TempGM2");
        var gm2 = go2.AddComponent<GameManager>();
        bool loaded = gm2.Load();
        Check(loaded && gm2.Money == gm.Money && gm2.Succession == 1 && gm2.TrimCount == gm.TrimCount,
            "save/load round trip preserves money/succession/trims");
        Check(gm2.DiscoveredMoss.Count == gm.DiscoveredMoss.Count, "save/load preserves discoveries");

        // Cost formulas vs SPEC §5 table
        var probe = new GameObject("TempGM3").AddComponent<GameManager>();
        probe.FreshState();
        Check(probe.FlowCost() == 8 && probe.AnchorCost() == 16 && probe.LightCost() == 22, "level-0 costs 8/16/22");
        probe.Flow = 5; probe.Anchor = 5; probe.Light = 5;
        Check(probe.FlowCost() == 15 && probe.AnchorCost() == 36 && probe.LightCost() == 48, "level-5 costs 15/36/48");
        Check(Mathf.Approximately(probe.GetRate(), (0.8f + 5 * 0.22f) * (1f + 5 * 0.14f) * 1f), "getRate formula");
        Check(probe.MaxNodeCap() == 44, "node cap 44 at 0 trims");
        probe.TrimCount = 5;
        Check(probe.MaxNodeCap() == 62, "node cap 62 at 5 trims");

        Object.DestroyImmediate(go); Object.DestroyImmediate(go2);
        Object.DestroyImmediate(probe.gameObject);
        UnityEngine.PlayerPrefs.DeleteKey(GameManager.SaveKey);

        if (fails > 0)
        {
            Debug.LogError("LogicSmoke: " + fails + " failures");
            EditorApplication.Exit(1);
            return;
        }
        Debug.Log("LogicSmoke: ALL CHECKS PASSED");
    }
}
