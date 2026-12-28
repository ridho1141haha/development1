using System.IO;
using Raveldis.Experiments.P12Budget;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P12BudgetBuilder
{
    private const string ArenaScenePath = "Assets/Raveldis/Experiments/P12Budget/P12BudgetArena.unity";

    public static void BuildWindowsBenchmark()
    {
        // Create isolated benchmark scene (never modifies HuluLarenP1.unity)
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var host = new GameObject("P12BudgetHost");
        host.AddComponent<P12BudgetBenchmark>();
        EditorSceneManager.SaveScene(scene, ArenaScenePath);

        string outDir = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Builds\P1.2-002-Bench\Windows");
        Directory.CreateDirectory(outDir);
        string exePath = Path.Combine(outDir, "P12BudgetBench.exe");

        // Ensure shaders are included via always-included Resources materials
        string resDir = "Assets/Raveldis/Experiments/P12Budget/Resources";
        Directory.CreateDirectory(resDir);
        EnsureKeepMat(resDir, "Keep_ToonTwoTone", "Raveldis/Exp/ToonTwoTone");
        EnsureKeepMat(resDir, "Keep_ToonThreeTone", "Raveldis/Exp/ToonThreeTone");
        EnsureKeepMat(resDir, "Keep_ToonHybridBE", "Raveldis/Exp/ToonHybridBE");
        EnsureKeepMat(resDir, "Keep_OutlinePass", "Raveldis/Exp/OutlinePass");
        AssetDatabase.Refresh();

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ArenaScenePath },
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development
        };

        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"[RAVELDIS_P12] Build Result: {report.summary.result} | Errors: {report.summary.totalErrors} | Output: {exePath}");
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    private static void EnsureKeepMat(string dir, string name, string shaderName)
    {
        string path = Path.Combine(dir, name + ".mat").Replace("\\", "/");
        if (File.Exists(path)) return;
        Shader sh = Shader.Find(shaderName);
        if (sh == null)
        {
            Debug.LogWarning("[RAVELDIS_P12] Missing shader: " + shaderName);
            return;
        }
        var mat = new Material(sh);
        AssetDatabase.CreateAsset(mat, path);
    }
}
