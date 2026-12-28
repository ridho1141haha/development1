using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds standalone Batch C crowd benchmark (Windows D3D11) and Batch A Android ARM64 verification APK.
/// </summary>
public static class P12ValidationBatchBuilder
{
    private const string CharPrefabPath = "Assets/Raveldis/Experiments/P12Character/Prefabs/CHR_Human_Prototype.prefab";
    private const string CrowdScenePath = "Assets/Raveldis/Experiments/P12Character/Scenes/P12CrowdBench.unity";
    private static string CrowdExePath => Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Builds\P1.2-005-CrowdBench\Windows\P12CrowdBench.exe");
    private static string AndroidApkPath => Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Builds\P1.2-005-AndroidCheck\Raveldis.apk");
    private const string PreviewScenePath = "Assets/Raveldis/Experiments/P12Character/Scenes/HuluLaren_CharacterPreview03.unity";

    public static void BuildCrowdBenchWindows()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = new Vector3(6f, 1f, 6f);
        var gMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        gMat.SetColor("_BaseColor", new Color(0.42f, 0.52f, 0.34f));
        ground.GetComponent<Renderer>().sharedMaterial = gMat;

        var cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(0f, 7.5f, -11.5f);
            cam.transform.LookAt(new Vector3(0f, 1.0f, 3.5f));
            cam.farClipPlane = 120f;
        }

        var runnerGo = new GameObject("P12CrowdBenchmark");
        var runner = runnerGo.AddComponent<Raveldis.Experiments.P12Character.P12CrowdBenchmark>();
        runner.characterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharPrefabPath);

        EditorSceneManager.SaveScene(scene, CrowdScenePath);
        Directory.CreateDirectory(Path.GetDirectoryName(CrowdExePath));
        BuildReport r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { CrowdScenePath },
            locationPathName = CrowdExePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        Debug.Log($"[RAVELDIS_CROWD_BUILD] result={r.summary.result} | errors={r.summary.totalErrors} | warnings={r.summary.totalWarnings}");
    }

    public static void BuildAndroidVerificationApk()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(AndroidApkPath));
        string scene = File.Exists(PreviewScenePath) ? PreviewScenePath : "Assets/Raveldis/P1/HuluLarenP1.unity";
        BuildReport r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { scene },
            locationPathName = AndroidApkPath,
            target = BuildTarget.Android,
            options = BuildOptions.None
        });
        Debug.Log($"[RAVELDIS_ANDROID_CHECK] result={r.summary.result} | errors={r.summary.totalErrors} | warnings={r.summary.totalWarnings} | apk={AndroidApkPath}");
    }
}
