using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// P1.2-007: Builds isolated HuluLaren_RiverPreview01.unity (Humanoid v2.1 + EnvironmentPreview02 dressing
/// + Stylized Turquoise River with directional flow, foam collars & visual-only riverbed) and standalone exe.
/// </summary>
public static class P12RiverBuilder
{
    private const string ProdScenePath = "Assets/Raveldis/P1/HuluLarenP1.unity";
    private const string RiverScenePath = "Assets/Raveldis/Experiments/P12River/Scenes/HuluLaren_RiverPreview01.unity";
    private const string CharPrefabPath = "Assets/Raveldis/Experiments/P12Character/Prefabs/CHR_Human_Prototype.prefab";
    private const string RiverMatPath = "Assets/Raveldis/Experiments/P12River/Materials/Keep_ToonRiver.mat";
    private const string FoliageMatPath = "Assets/Raveldis/Experiments/P12Environment/Materials/Keep_ToonFoliageWind.mat";
    private static string OutExePath => Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Releases\P1.2-RiverPreview01\Windows\Raveldis.exe");

    public static void BuildRiverPreview01()
    {
        string srcScene = ProdScenePath;
        if (!File.Exists(srcScene))
        {
            string[] found = AssetDatabase.FindAssets("t:Scene HuluLaren");
            if (found.Length > 0) srcScene = AssetDatabase.GUIDToAssetPath(found[0]);
        }
        if (!File.Exists(srcScene))
        {
            Debug.LogError("[RAVELDIS_RIVER_BUILD] Missing source scene: " + srcScene);
            return;
        }

        // Create/keep ToonRiver material asset so URP compiles & retains the shader in standalone build!
        Directory.CreateDirectory(Path.GetDirectoryName(RiverMatPath));
        var riverShader = Shader.Find("Raveldis/Exp/ToonRiver");
        var riverMat = AssetDatabase.LoadAssetAtPath<Material>(RiverMatPath);
        if (riverMat == null)
        {
            riverMat = new Material(riverShader != null ? riverShader : Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(riverMat, RiverMatPath);
        }
        else if (riverShader != null)
        {
            riverMat.shader = riverShader;
            EditorUtility.SetDirty(riverMat);
        }
        AssetDatabase.SaveAssets();

        var scene = EditorSceneManager.OpenScene(srcScene, OpenSceneMode.Single);
        Directory.CreateDirectory(Path.GetDirectoryName(RiverScenePath));
        EditorSceneManager.SaveScene(scene, RiverScenePath);

        foreach (var old in Object.FindObjectsByType<Raveldis.Experiments.P12Character.P12PreviewCharacterSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);
        foreach (var old in Object.FindObjectsByType<Raveldis.Experiments.P12Environment.HuluLarenEnvironmentDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);
        foreach (var old in Object.FindObjectsByType<Raveldis.Experiments.P12River.HuluLarenRiverDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);

        var charGo = new GameObject("P12CharacterPreviewBootstrap");
        var spawner = charGo.AddComponent<Raveldis.Experiments.P12Character.P12PreviewCharacterSpawner>();
        spawner.humanoidPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharPrefabPath);

        var envGo = new GameObject("P12EnvironmentBootstrap");
        var dressing = envGo.AddComponent<Raveldis.Experiments.P12Environment.HuluLarenEnvironmentDressing>();
        dressing.grassInstanceTarget = 6000;
        dressing.wheatInstanceTarget = 1800;
        dressing.foliageWindMaterial = AssetDatabase.LoadAssetAtPath<Material>(FoliageMatPath);

        var rivGo = new GameObject("P12RiverBootstrap");
        var riv = rivGo.AddComponent<Raveldis.Experiments.P12River.HuluLarenRiverDressing>();
        riv.riverMaterial = riverMat;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, RiverScenePath);

        Directory.CreateDirectory(Path.GetDirectoryName(OutExePath));
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { RiverScenePath },
            locationPathName = OutExePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        Debug.Log($"[RAVELDIS_RIVER_BUILD] result={report.summary.result} | errors={report.summary.totalErrors} | warnings={report.summary.totalWarnings} | exe={OutExePath}");
    }
}
