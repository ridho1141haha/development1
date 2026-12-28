using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// P1.2-008: Builds isolated HuluLaren_ArchitecturePreview01.unity (Humanoid v2.1 + EnvironmentPreview02
/// + Polished RiverPreview01 + Landmark Windmill, Open Wooden Plank Bridge & Rural Props) and standalone exe.
/// </summary>
public static class P12ArchitectureBuilder
{
    private const string ProdScenePath = "Assets/Raveldis/P1/HuluLarenP1.unity";
    private const string ArchScenePath = "Assets/Raveldis/Experiments/P12Architecture/Scenes/HuluLaren_ArchitecturePreview01.unity";
    private const string CharPrefabPath = "Assets/Raveldis/Experiments/P12Character/Prefabs/CHR_Human_Prototype.prefab";
    private const string RiverMatPath = "Assets/Raveldis/Experiments/P12River/Materials/Keep_ToonRiver.mat";
    private const string FoliageMatPath = "Assets/Raveldis/Experiments/P12Environment/Materials/Keep_ToonFoliageWind.mat";
    private static string OutExePath => Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Releases\P1.2-ArchitecturePreview01\Windows\Raveldis.exe");

    public static void BuildArchitecturePreview01()
    {
        string srcScene = ProdScenePath;
        if (!File.Exists(srcScene))
        {
            string[] found = AssetDatabase.FindAssets("t:Scene HuluLaren");
            if (found.Length > 0) srcScene = AssetDatabase.GUIDToAssetPath(found[0]);
        }
        if (!File.Exists(srcScene))
        {
            Debug.LogError("[RAVELDIS_ARCH_BUILD] Missing source scene: " + srcScene);
            return;
        }

        var scene = EditorSceneManager.OpenScene(srcScene, OpenSceneMode.Single);
        Directory.CreateDirectory(Path.GetDirectoryName(ArchScenePath));
        EditorSceneManager.SaveScene(scene, ArchScenePath);

        foreach (var old in Object.FindObjectsByType<Raveldis.Experiments.P12Character.P12PreviewCharacterSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);
        foreach (var old in Object.FindObjectsByType<Raveldis.Experiments.P12Environment.HuluLarenEnvironmentDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);
        foreach (var old in Object.FindObjectsByType<Raveldis.Experiments.P12River.HuluLarenRiverDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);
        foreach (var old in Object.FindObjectsByType<Raveldis.Experiments.P12Architecture.HuluLarenArchitectureDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);

        var charGo = new GameObject("P12CharacterPreviewBootstrap");
        charGo.AddComponent<Raveldis.Experiments.P12Character.P12PreviewCharacterSpawner>().humanoidPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharPrefabPath);

        var envGo = new GameObject("P12EnvironmentBootstrap");
        var env = envGo.AddComponent<Raveldis.Experiments.P12Environment.HuluLarenEnvironmentDressing>();
        env.grassInstanceTarget = 6000;
        env.wheatInstanceTarget = 1800;
        env.foliageWindMaterial = AssetDatabase.LoadAssetAtPath<Material>(FoliageMatPath);

        var rivGo = new GameObject("P12RiverBootstrap");
        rivGo.AddComponent<Raveldis.Experiments.P12River.HuluLarenRiverDressing>().riverMaterial = AssetDatabase.LoadAssetAtPath<Material>(RiverMatPath);

        var archGo = new GameObject("P12ArchitectureBootstrap");
        archGo.AddComponent<Raveldis.Experiments.P12Architecture.HuluLarenArchitectureDressing>();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ArchScenePath);
        AssetDatabase.SaveAssets();

        Directory.CreateDirectory(Path.GetDirectoryName(OutExePath));
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ArchScenePath },
            locationPathName = OutExePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        Debug.Log($"[RAVELDIS_ARCH_BUILD] result={report.summary.result} | errors={report.summary.totalErrors} | warnings={report.summary.totalWarnings} | exe={OutExePath}");
    }
}
