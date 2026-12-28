using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// P1.2-012 Final Release Candidate Builder:
/// Packages the complete optimized Hulu Laren P1.2-RC1 (Windows Non-Dev + Android ARM64 IL2CPP)
/// keeping production HuluLaren & P1.1-RC1 100% untouched!
/// </summary>
public static class P12FinalRC1Builder
{
    private const string ProdScenePath = "Assets/Raveldis/P1/HuluLarenP1.unity";
    private const string RcScenePath = "Assets/Raveldis/Experiments/P12Final/HuluLaren_P12_RC1.unity";
    private const string CharPrefabPath = "Assets/Raveldis/Experiments/P12Character/Prefabs/CHR_Human_Prototype.prefab";
    private const string RiverMatPath = "Assets/Raveldis/Experiments/P12River/Materials/Keep_ToonRiver.mat";
    private const string SkyMatPath = "Assets/Raveldis/Experiments/P12Lighting/Materials/Keep_ToonSky.mat";
    private const string WinExePath = @"D:\Raveldis-Releases\P1.2-RC1\Windows\Raveldis.exe";
    private const string AndroidApkPath = @"D:\Raveldis-Releases\P1.2-RC1\Android\Raveldis.apk";

    public static void BuildRC1WindowsAndAndroid()
    {
        string srcScene = ProdScenePath;
        if (!File.Exists(srcScene))
        {
            string[] found = AssetDatabase.FindAssets("t:Scene HuluLaren");
            if (found.Length > 0) srcScene = AssetDatabase.GUIDToAssetPath(found[0]);
        }

        var scene = EditorSceneManager.OpenScene(srcScene, OpenSceneMode.Single);
        Directory.CreateDirectory(Path.GetDirectoryName(RcScenePath));
        EditorSceneManager.SaveScene(scene, RcScenePath);

        foreach (var o in Object.FindObjectsByType<Raveldis.Experiments.P12Character.P12PreviewCharacterSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<Raveldis.Experiments.P12Environment.HuluLarenEnvironmentDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<Raveldis.Experiments.P12River.HuluLarenRiverDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<Raveldis.Experiments.P12Architecture.HuluLarenArchitectureDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<Raveldis.Experiments.P12Lighting.HuluLarenLightingDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<Raveldis.Experiments.P12Interaction.HuluLarenEnvironmentInteraction>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(o.gameObject);

        new GameObject("P12CharacterPreviewBootstrap").AddComponent<Raveldis.Experiments.P12Character.P12PreviewCharacterSpawner>().humanoidPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharPrefabPath);
        var env = new GameObject("P12EnvironmentBootstrap").AddComponent<Raveldis.Experiments.P12Environment.HuluLarenEnvironmentDressing>();
        env.grassInstanceTarget = 6000;
        env.wheatInstanceTarget = 1800;
        new GameObject("P12RiverBootstrap").AddComponent<Raveldis.Experiments.P12River.HuluLarenRiverDressing>().riverMaterial = AssetDatabase.LoadAssetAtPath<Material>(RiverMatPath);
        new GameObject("P12ArchitectureBootstrap").AddComponent<Raveldis.Experiments.P12Architecture.HuluLarenArchitectureDressing>();
        new GameObject("P12LightingBootstrap").AddComponent<Raveldis.Experiments.P12Lighting.HuluLarenLightingDressing>().skyMaterial = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
        new GameObject("P12InteractionBootstrap").AddComponent<Raveldis.Experiments.P12Interaction.HuluLarenEnvironmentInteraction>();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, RcScenePath);
        AssetDatabase.SaveAssets();

        Directory.CreateDirectory(Path.GetDirectoryName(WinExePath));
        BuildReport winRep = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { RcScenePath },
            locationPathName = WinExePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        Debug.Log($"[RAVELDIS_RC1_WIN] result={winRep.summary.result} | errors={winRep.summary.totalErrors} | warnings={winRep.summary.totalWarnings}");

        Directory.CreateDirectory(Path.GetDirectoryName(AndroidApkPath));
        BuildReport andRep = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { RcScenePath },
            locationPathName = AndroidApkPath,
            target = BuildTarget.Android,
            options = BuildOptions.None
        });
        Debug.Log($"[RAVELDIS_RC1_ANDROID] result={andRep.summary.result} | errors={andRep.summary.totalErrors} | warnings={andRep.summary.totalWarnings}");
    }
}
