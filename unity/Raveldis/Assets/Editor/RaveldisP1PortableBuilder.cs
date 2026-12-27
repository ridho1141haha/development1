using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public static class RaveldisP1PortableBuilder
{
    private const string ScenePath = "Assets/Scenes/HuluLarenP1.unity";

    private static string ResolveBuildRoot()
    {
        // 1. Prioritas 1: Command-line argument (-raveldisBuildDir <path>)
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "-raveldisBuildDir", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(args[i + 1]))
            {
                return args[i + 1];
            }
        }

        // 2. Prioritas 2: Environment variable RAVELDIS_BUILD_DIR
        string envDir = Environment.GetEnvironmentVariable("RAVELDIS_BUILD_DIR");
        if (!string.IsNullOrWhiteSpace(envDir))
        {
            return envDir;
        }

        // 3. Prioritas 3: Fallback direktori Builds relatif terhadap root proyek
        return Path.Combine(Directory.GetCurrentDirectory(), "Builds");
    }

    private static string CreateUniqueRunDir(string platformSubdir)
    {
        string runId = "run-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
        string dir = Path.Combine(ResolveBuildRoot(), platformSubdir, runId);
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void VerifyPrerequisites()
    {
        var mat = Resources.Load<Material>("URPLitKeep");
        Debug.Log($"[RAVELDIS_PORTABLE] URPLitKeep material in Resources: {mat != null}");
        if (mat == null)
        {
            Debug.LogError("[RAVELDIS_PORTABLE] Missing Assets/Raveldis/P1/Resources/URPLitKeep.mat!");
            EditorApplication.Exit(1);
        }
        if (!File.Exists(ScenePath))
        {
            Debug.LogError("[RAVELDIS_PORTABLE] Missing scene: " + ScenePath);
            EditorApplication.Exit(1);
        }
    }

    public static void BuildWindowsPortable()
    {
        VerifyPrerequisites();
        string outDir = CreateUniqueRunDir("Windows");
        string exePath = Path.Combine(outDir, "RaveldisP1.exe");

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development
        };

        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"[RAVELDIS_PORTABLE] Windows x64 Result: {report.summary.result} | Errors: {report.summary.totalErrors} | Warnings: {report.summary.totalWarnings} | Output: {exePath}");
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            EditorApplication.Exit(1);
        }
    }

    public static void BuildAndroidPortable()
    {
        VerifyPrerequisites();
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;

        string outDir = CreateUniqueRunDir("Android");
        string apkPath = Path.Combine(outDir, "RaveldisP1.apk");

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = apkPath,
            target = BuildTarget.Android,
            options = BuildOptions.Development
        };

        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"[RAVELDIS_PORTABLE] Android ARM64 Result: {report.summary.result} | Errors: {report.summary.totalErrors} | Warnings: {report.summary.totalWarnings} | Output: {apkPath}");
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            EditorApplication.Exit(1);
        }
    }

    public static void BuildAndroidQAPortable()
    {
        VerifyPrerequisites();

        string origAppId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        string origProductName = PlayerSettings.productName;

        try
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.raveldis.hulularen.qa");
            PlayerSettings.productName = "Raveldis P1 QA";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            string outDir = CreateUniqueRunDir("AndroidQA");
            string apkPath = Path.Combine(outDir, "RaveldisP1QA.apk");

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.Development
            };

            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[RAVELDIS_PORTABLE] Android QA ARM64 (com.raveldis.hulularen.qa) Result: {report.summary.result} | Errors: {report.summary.totalErrors} | Warnings: {report.summary.totalWarnings} | Output: {apkPath}");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                EditorApplication.Exit(1);
            }
        }
        finally
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, origAppId);
            PlayerSettings.productName = origProductName;
        }
    }

    public static void BuildWindowsRC1()
    {
        VerifyPrerequisites();
        string outDir = ResolveBuildRoot();
        Directory.CreateDirectory(outDir);
        string exePath = Path.Combine(outDir, "Raveldis.exe");

        string origProductName = PlayerSettings.productName;
        try
        {
            PlayerSettings.productName = "Raveldis";
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[RAVELDIS_PORTABLE] Windows RC1 (Non-Dev) Result: {report.summary.result} | Errors: {report.summary.totalErrors} | Warnings: {report.summary.totalWarnings} | Output: {exePath}");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }
        finally
        {
            PlayerSettings.productName = origProductName;
        }
    }

    public static void BuildAndroidRC1()
    {
        VerifyPrerequisites();
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;

        string outDir = ResolveBuildRoot();
        Directory.CreateDirectory(outDir);
        string apkPath = Path.Combine(outDir, "Raveldis.apk");

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = apkPath,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"[RAVELDIS_PORTABLE] Android RC1 (Non-Dev) Result: {report.summary.result} | Errors: {report.summary.totalErrors} | Warnings: {report.summary.totalWarnings} | Output: {apkPath}");
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
