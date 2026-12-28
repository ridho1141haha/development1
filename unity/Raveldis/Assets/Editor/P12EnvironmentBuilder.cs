using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// P1.2-006: Builds isolated HuluLaren_EnvironmentPreview01.unity (with Humanoid v2.1 + GPU-instanced
/// grass, golden wheat, cart ruts, riverbanks, trees, rocks, fences, distant hills) and standalone exe.
/// Production HuluLaren scene & P1.1 RC1 remain 100% untouched.
/// </summary>
public static class P12EnvironmentBuilder
{
    private const string ProdScenePath = "Assets/Raveldis/P1/HuluLarenP1.unity";
    private const string EnvScenePath = "Assets/Raveldis/Experiments/P12Environment/Scenes/HuluLaren_EnvironmentPreview02.unity";
    private const string CharPrefabPath = "Assets/Raveldis/Experiments/P12Character/Prefabs/CHR_Human_Prototype.prefab";
    private static string OutExePath => Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Releases\P1.2-EnvironmentPreview02\Windows\Raveldis.exe");

    public static void BuildEnvironmentPreview01()
    {
        string srcScene = ProdScenePath;
        if (!File.Exists(srcScene))
        {
            string[] found = AssetDatabase.FindAssets("t:Scene HuluLaren");
            if (found.Length > 0) srcScene = AssetDatabase.GUIDToAssetPath(found[0]);
        }
        if (!File.Exists(srcScene))
        {
            Debug.LogError("[RAVELDIS_ENV_BUILD] Source scene missing: " + srcScene);
            return;
        }

        var scene = EditorSceneManager.OpenScene(srcScene, OpenSceneMode.Single);
        Directory.CreateDirectory(Path.GetDirectoryName(EnvScenePath));
        EditorSceneManager.SaveScene(scene, EnvScenePath);

        // Idempotent character + environment bootstraps
        foreach (var old in Object.FindObjectsByType<Raveldis.Experiments.P12Character.P12PreviewCharacterSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);
        foreach (var old in Object.FindObjectsByType<Raveldis.Experiments.P12Environment.HuluLarenEnvironmentDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);

        var charGo = new GameObject("P12CharacterPreviewBootstrap");
        var spawner = charGo.AddComponent<Raveldis.Experiments.P12Character.P12PreviewCharacterSpawner>();
        spawner.humanoidPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharPrefabPath);

        var envGo = new GameObject("P12EnvironmentBootstrap");
        var dressing = envGo.AddComponent<Raveldis.Experiments.P12Environment.HuluLarenEnvironmentDressing>();
        dressing.grassInstanceTarget = 6000;
        dressing.wheatInstanceTarget = 1800;

        // Include custom wind shader so URP keeps it in standalone player
        var ws = Shader.Find("Raveldis/Exp/ToonFoliageWind");
        if (ws != null)
        {
            var mPath = "Assets/Raveldis/Experiments/P12Environment/Materials/Keep_ToonFoliageWind.mat";
            Directory.CreateDirectory(Path.GetDirectoryName(mPath));
            if (AssetDatabase.LoadAssetAtPath<Material>(mPath) == null)
                AssetDatabase.CreateAsset(new Material(ws), mPath);
            dressing.foliageWindMaterial = AssetDatabase.LoadAssetAtPath<Material>(mPath);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, EnvScenePath);
        AssetDatabase.SaveAssets();

        Directory.CreateDirectory(Path.GetDirectoryName(OutExePath));
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { EnvScenePath },
            locationPathName = OutExePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        Debug.Log($"[RAVELDIS_ENV_BUILD] result={report.summary.result} | errors={report.summary.totalErrors} | warnings={report.summary.totalWarnings} | exe={OutExePath}");
    }
}
