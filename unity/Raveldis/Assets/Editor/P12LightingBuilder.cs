using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// P1.2-009: Builds isolated HuluLaren_LightingPreview01.unity (full P1.2 stack:
/// Humanoid v2.1 + 6,000 grass + 612 golden wheat + Stylized Turquoise River + Landmark Windmill
/// + 17-plank Bridge + Props + Procedural Anime Sky & 3 Static Lighting Presets!)
/// </summary>
public static class P12LightingBuilder
{
    private const string ProdScenePath = "Assets/Raveldis/P1/HuluLarenP1.unity";
    private const string LgtScenePath = "Assets/Raveldis/Experiments/P12Lighting/Scenes/HuluLaren_LightingPreview01.unity";
    private const string CharPrefabPath = "Assets/Raveldis/Experiments/P12Character/Prefabs/CHR_Human_Prototype.prefab";
    private const string RiverMatPath = "Assets/Raveldis/Experiments/P12River/Materials/Keep_ToonRiver.mat";
    private const string FoliageMatPath = "Assets/Raveldis/Experiments/P12Environment/Materials/Keep_ToonFoliageWind.mat";
    private const string SkyMatPath = "Assets/Raveldis/Experiments/P12Lighting/Materials/Keep_ToonSky.mat";
    private static string OutExePath => Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Releases\P1.2-LightingPreview01\Windows\Raveldis.exe");

    public static void BuildLightingPreview01()
    {
        string srcScene = ProdScenePath;
        if (!File.Exists(srcScene))
        {
            string[] found = AssetDatabase.FindAssets("t:Scene HuluLaren");
            if (found.Length > 0) srcScene = AssetDatabase.GUIDToAssetPath(found[0]);
        }
        if (!File.Exists(srcScene))
        {
            Debug.LogError("[RAVELDIS_LGT_BUILD] Missing source scene: " + srcScene);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(SkyMatPath));
        var skyShader = Shader.Find("Raveldis/Exp/ToonSky");
        var skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
        if (skyMat == null)
        {
            skyMat = new Material(skyShader != null ? skyShader : Shader.Find("Skybox/Procedural"));
            AssetDatabase.CreateAsset(skyMat, SkyMatPath);
        }
        else if (skyShader != null)
        {
            skyMat.shader = skyShader;
            EditorUtility.SetDirty(skyMat);
        }
        AssetDatabase.SaveAssets();

        var scene = EditorSceneManager.OpenScene(srcScene, OpenSceneMode.Single);
        Directory.CreateDirectory(Path.GetDirectoryName(LgtScenePath));
        EditorSceneManager.SaveScene(scene, LgtScenePath);

        foreach (var o in Object.FindObjectsByType<Raveldis.Experiments.P12Character.P12PreviewCharacterSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<Raveldis.Experiments.P12Environment.HuluLarenEnvironmentDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<Raveldis.Experiments.P12River.HuluLarenRiverDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<Raveldis.Experiments.P12Architecture.HuluLarenArchitectureDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<Raveldis.Experiments.P12Lighting.HuluLarenLightingDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(o.gameObject);

        new GameObject("P12CharacterPreviewBootstrap").AddComponent<Raveldis.Experiments.P12Character.P12PreviewCharacterSpawner>().humanoidPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharPrefabPath);
        var env = new GameObject("P12EnvironmentBootstrap").AddComponent<Raveldis.Experiments.P12Environment.HuluLarenEnvironmentDressing>();
        env.grassInstanceTarget = 6000;
        env.wheatInstanceTarget = 1800;
        env.foliageWindMaterial = AssetDatabase.LoadAssetAtPath<Material>(FoliageMatPath);
        new GameObject("P12RiverBootstrap").AddComponent<Raveldis.Experiments.P12River.HuluLarenRiverDressing>().riverMaterial = AssetDatabase.LoadAssetAtPath<Material>(RiverMatPath);
        new GameObject("P12ArchitectureBootstrap").AddComponent<Raveldis.Experiments.P12Architecture.HuluLarenArchitectureDressing>();
        new GameObject("P12LightingBootstrap").AddComponent<Raveldis.Experiments.P12Lighting.HuluLarenLightingDressing>().skyMaterial = skyMat;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, LgtScenePath);
        AssetDatabase.SaveAssets();

        Directory.CreateDirectory(Path.GetDirectoryName(OutExePath));
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { LgtScenePath },
            locationPathName = OutExePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        Debug.Log($"[RAVELDIS_LGT_BUILD] result={report.summary.result} | errors={report.summary.totalErrors} | warnings={report.summary.totalWarnings} | exe={OutExePath}");
    }
}
