using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEditor.Build.Reporting;

/// <summary>
/// P1.2-005E: Builds an isolated playable Hulu Laren Character Preview (Windows D3D11)
/// WITHOUT modifying the production HuluLaren scene or RC1 build.
/// </summary>
public static class P12CharacterPreviewBuilder
{
    private const string ProdScenePath = "Assets/Raveldis/P1/HuluLarenP1.unity";
    private const string PreviewScenePath = "Assets/Raveldis/Experiments/P12Character/Scenes/HuluLaren_CharacterPreview03.unity";
    private const string CharPrefabPath = "Assets/Raveldis/Experiments/P12Character/Prefabs/CHR_Human_Prototype.prefab";
    private static string OutExePath => Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Releases\P1.2-CharacterPreview03\Windows\Raveldis.exe");

    public static void BuildPreviewSceneAndExe()
    {
        // Locate production HuluLaren scene safely
        string srcScene = ProdScenePath;
        if (!File.Exists(srcScene))
        {
            string[] found = AssetDatabase.FindAssets("t:Scene HuluLaren");
            if (found.Length > 0) srcScene = AssetDatabase.GUIDToAssetPath(found[0]);
        }
        if (!File.Exists(srcScene))
        {
            Debug.LogError("[RAVELDIS_PREVIEW] Source scene not found: " + srcScene);
            return;
        }

        // Save isolated Preview02 copy so production & Preview01 scenes are NEVER modified
        var scene = EditorSceneManager.OpenScene(srcScene, OpenSceneMode.Single);
        Directory.CreateDirectory(Path.GetDirectoryName(PreviewScenePath));
        EditorSceneManager.SaveScene(scene, PreviewScenePath);

        // Idempotent bootstrap: guarantee strictly 1 active P12PreviewCharacterSpawner
        var existing = Object.FindObjectsByType<Raveldis.Experiments.P12Character.P12PreviewCharacterSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = existing.Length - 1; i >= 0; i--)
            Object.DestroyImmediate(existing[i].gameObject);

        var helper = new GameObject("P12CharacterPreviewBootstrap");
        var swap = helper.AddComponent<Raveldis.Experiments.P12Character.P12PreviewCharacterSpawner>();
        swap.humanoidPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharPrefabPath);
        Debug.Log($"[RAVELDIS_PREVIEW] Idempotent bootstrap count=1 (removed {existing.Length} prior)");
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, PreviewScenePath);

        Directory.CreateDirectory(Path.GetDirectoryName(OutExePath));
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { PreviewScenePath },
            locationPathName = OutExePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"[RAVELDIS_PREVIEW] BUILD result={report.summary.result} | errors={report.summary.totalErrors} | warnings={report.summary.totalWarnings} | exe={OutExePath}");
    }
}
