using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// P1.2-012 / RC2 Final Release Candidate Builder:
/// Packages the complete optimized Hulu Laren P1.2-RC (Windows Non-Dev + Android ARM64 IL2CPP)
/// using portable output resolution, explicit source scene + GUID validation, and strict failure propagation.
/// </summary>
public static class P12FinalRC1Builder
{
    private const string ProdScenePath = "Assets/Scenes/HuluLarenP1.unity";
    private const string ExpectedProdSceneGuid = "c2985f8fce3a473488d9e5de17b14d26";
    private const string RcScenePath = "Assets/Raveldis/Experiments/P12Final/HuluLaren_P12_RC1.unity";
    private const string CharPrefabPath = "Assets/Raveldis/Experiments/P12Character/Prefabs/CHR_Human_Prototype.prefab";
    private const string RiverMatPath = "Assets/Raveldis/Experiments/P12River/Materials/Keep_ToonRiver.mat";
    private const string FoliageMatPath = "Assets/Raveldis/Experiments/P12Environment/Materials/Keep_ToonFoliageWind.mat";
    private const string SkyMatPath = "Assets/Raveldis/Experiments/P12Lighting/Materials/Keep_ToonSky.mat";
    private const string PcRpAssetPath = "Assets/Settings/PC_RPAsset.asset";
    private const string MobileRpAssetPath = "Assets/Settings/Mobile_RPAsset.asset";

    public static void BuildRC1WindowsAndAndroid()
    {
        BuildRCWindowsAndAndroid();
    }

    public static void BuildRCWindowsOnly()
    {
        BuildRCInternal(includeWindows: true, includeAndroid: false);
    }

    public static void BuildRCAndroidOnly()
    {
        BuildRCInternal(includeWindows: false, includeAndroid: true);
    }

    public static void BuildRCWindowsAndAndroid()
    {
        BuildRCInternal(includeWindows: true, includeAndroid: true);
    }

    private static void BuildRCInternal(bool includeWindows, bool includeAndroid)
    {
        ValidateSourceInputs(out var charPrefab, out var riverMat, out var foliageMat, out var skyMat);

        var scene = EditorSceneManager.OpenScene(ProdScenePath, OpenSceneMode.Single);
        string rcSceneDir = Path.GetDirectoryName(RcScenePath);
        if (!string.IsNullOrEmpty(rcSceneDir))
            Directory.CreateDirectory(rcSceneDir);
        EditorSceneManager.SaveScene(scene, RcScenePath);

        foreach (var o in UnityEngine.Object.FindObjectsByType<Raveldis.Experiments.P12Character.P12PreviewCharacterSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(o.gameObject);
        foreach (var o in UnityEngine.Object.FindObjectsByType<Raveldis.Experiments.P12Environment.HuluLarenEnvironmentDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(o.gameObject);
        foreach (var o in UnityEngine.Object.FindObjectsByType<Raveldis.Experiments.P12River.HuluLarenRiverDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(o.gameObject);
        foreach (var o in UnityEngine.Object.FindObjectsByType<Raveldis.Experiments.P12Architecture.HuluLarenArchitectureDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(o.gameObject);
        foreach (var o in UnityEngine.Object.FindObjectsByType<Raveldis.Experiments.P12Lighting.HuluLarenLightingDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(o.gameObject);
        foreach (var o in UnityEngine.Object.FindObjectsByType<Raveldis.Experiments.P12Interaction.HuluLarenEnvironmentInteraction>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(o.gameObject);
        foreach (var o in UnityEngine.Object.FindObjectsByType<Raveldis.P2A.HuluLarenP2ACoordinator>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(o.gameObject);

        new GameObject("P12CharacterPreviewBootstrap").AddComponent<Raveldis.Experiments.P12Character.P12PreviewCharacterSpawner>().humanoidPrefab = charPrefab;
        var env = new GameObject("P12EnvironmentBootstrap").AddComponent<Raveldis.Experiments.P12Environment.HuluLarenEnvironmentDressing>();
        env.grassInstanceTarget = 6000;
        env.wheatInstanceTarget = 1800;
        env.foliageWindMaterial = foliageMat;
        new GameObject("P12RiverBootstrap").AddComponent<Raveldis.Experiments.P12River.HuluLarenRiverDressing>().riverMaterial = riverMat;
        new GameObject("P12ArchitectureBootstrap").AddComponent<Raveldis.Experiments.P12Architecture.HuluLarenArchitectureDressing>();
        new GameObject("P12LightingBootstrap").AddComponent<Raveldis.Experiments.P12Lighting.HuluLarenLightingDressing>().skyMaterial = skyMat;
        new GameObject("P12InteractionBootstrap").AddComponent<Raveldis.Experiments.P12Interaction.HuluLarenEnvironmentInteraction>();
        new GameObject("P2ARiverCycleBootstrap").AddComponent<Raveldis.P2A.HuluLarenP2ACoordinator>();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, RcScenePath);
        AssetDatabase.SaveAssets();

        string buildRoot = ResolveBuildRoot();
        string runId = ResolveRunId();

        var originalDefaultRp = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline;
        var pcRp = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>(PcRpAssetPath);
        var mobileRp = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>(MobileRpAssetPath);

        try
        {
            if (includeWindows)
            {
                if (pcRp != null)
                    UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = pcRp;

                string winExePath = ResolveNonOverwriteOutputPath(buildRoot, "Windows", runId, "Raveldis.exe");
                BuildReport winRep = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { RcScenePath },
                    locationPathName = winExePath,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                });
                Debug.Log($"[RAVELDIS_RC_WIN] result={winRep.summary.result} | errors={winRep.summary.totalErrors} | warnings={winRep.summary.totalWarnings} | output={winExePath}");
                EnsureBuildSucceeded("Windows", winRep);
            }

            if (includeAndroid)
            {
                if (mobileRp != null)
                    UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = mobileRp;

                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
                PlayerSettings.allowedAutorotateToPortrait = false;
                PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
                PlayerSettings.allowedAutorotateToLandscapeLeft = true;
                PlayerSettings.allowedAutorotateToLandscapeRight = true;

                string androidApkPath = ResolveNonOverwriteOutputPath(buildRoot, "Android", runId, "Raveldis.apk");
                BuildReport andRep = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { RcScenePath },
                    locationPathName = androidApkPath,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                });
                Debug.Log($"[RAVELDIS_RC_ANDROID] result={andRep.summary.result} | errors={andRep.summary.totalErrors} | warnings={andRep.summary.totalWarnings} | output={androidApkPath}");
                EnsureBuildSucceeded("Android", andRep);
            }
        }
        finally
        {
            UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = originalDefaultRp;
        }
    }

    private static void ValidateSourceInputs(out GameObject charPrefab, out Material riverMat, out Material foliageMat, out Material skyMat)
    {
        if (!File.Exists(ProdScenePath))
            FailValidation($"Explicit source scene not found: {ProdScenePath}");

        string actualGuid = AssetDatabase.AssetPathToGUID(ProdScenePath);
        if (!string.Equals(actualGuid, ExpectedProdSceneGuid, StringComparison.OrdinalIgnoreCase))
            FailValidation($"Source scene GUID mismatch for {ProdScenePath}. Expected={ExpectedProdSceneGuid}, Actual={actualGuid}");

        charPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharPrefabPath);
        if (charPrefab == null)
            FailValidation($"Missing required character prefab: {CharPrefabPath}");

        riverMat = AssetDatabase.LoadAssetAtPath<Material>(RiverMatPath);
        if (riverMat == null)
            FailValidation($"Missing required river material: {RiverMatPath}");

        foliageMat = AssetDatabase.LoadAssetAtPath<Material>(FoliageMatPath);
        if (foliageMat == null)
            FailValidation($"Missing required foliage material: {FoliageMatPath}");

        skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
        if (skyMat == null)
            FailValidation($"Missing required sky material: {SkyMatPath}");

        EnsureKeepMaterial("Assets/Raveldis/P1/Resources/RaveldisLitKeep.mat", "Raveldis/P1/Lit");
        EnsureKeepMaterial("Assets/Raveldis/P1/Resources/RaveldisTransparentKeep.mat", "Raveldis/P1/TransparentUnlit");
    }

    private static void EnsureKeepMaterial(string matAssetPath, string shaderName)
    {
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
            FailValidation($"Missing required custom shader: {shaderName}");

        var mat = AssetDatabase.LoadAssetAtPath<Material>(matAssetPath);
        if (mat == null)
        {
            string dir = Path.GetDirectoryName(matAssetPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matAssetPath);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
        }
        AssetDatabase.SaveAssets();
    }

    private static void FailValidation(string message)
    {
        Debug.LogError($"[RAVELDIS_RC_FAIL] {message}");
        if (Application.isBatchMode)
            EditorApplication.Exit(1);
        throw new InvalidOperationException(message);
    }

    private static void EnsureBuildSucceeded(string platform, BuildReport report)
    {
        if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors > 0)
        {
            string msg = $"{platform} build failed: result={report.summary.result}, errors={report.summary.totalErrors}, warnings={report.summary.totalWarnings}";
            Debug.LogError($"[RAVELDIS_RC_FAIL] {msg}");
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
            throw new BuildFailedException(msg);
        }
    }

    private static string ResolveBuildRoot()
    {
        string cliDir = GetCommandLineArg("-raveldisBuildDir");
        if (!string.IsNullOrWhiteSpace(cliDir))
            return cliDir;

        string envDir = Environment.GetEnvironmentVariable("RAVELDIS_BUILD_DIR");
        if (!string.IsNullOrWhiteSpace(envDir))
            return envDir;

        return Path.Combine(Directory.GetCurrentDirectory(), "Builds");
    }

    private static string ResolveRunId()
    {
        string cliRunId = GetCommandLineArg("-raveldisRunId");
        if (!string.IsNullOrWhiteSpace(cliRunId))
            return cliRunId;

        return $"p12-rc2-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}".Substring(0, 30);
    }

    private static string ResolveNonOverwriteOutputPath(string buildRoot, string platform, string runId, string fileName)
    {
        string dir = Path.Combine(buildRoot, platform, runId);
        string candidate = Path.Combine(dir, fileName);
        if (File.Exists(candidate))
        {
            string suffix = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
            dir = Path.Combine(buildRoot, platform, $"{runId}-{suffix}");
            candidate = Path.Combine(dir, fileName);
        }
        Directory.CreateDirectory(dir);
        return candidate;
    }

    private static string GetCommandLineArg(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(args[i + 1]))
                return args[i + 1];
        }
        return null;
    }
}
