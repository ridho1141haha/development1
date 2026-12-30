using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class P2A6B1Build
{
    private const string RcScenePath = "Assets/Raveldis/Experiments/P12Final/HuluLaren_P12_RC1.unity";

    public static void BuildWindows()
    {
        string outputPath = GetCommandLineArg("-buildOutput");
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            UnityEngine.Debug.LogError("[P2A6B1_BUILD] Missing -buildOutput.");
            EditorApplication.Exit(1);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { RcScenePath },
            locationPathName = outputPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });

        bool succeeded = report.summary.result == BuildResult.Succeeded &&
                         report.summary.totalErrors == 0 &&
                         report.summary.totalWarnings == 0;
        UnityEngine.Debug.Log($"[P2A6B1_BUILD] result={report.summary.result} errors={report.summary.totalErrors} warnings={report.summary.totalWarnings} output={outputPath}");
        EditorApplication.Exit(succeeded ? 0 : 1);
    }

    private static string GetCommandLineArg(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        }
        return null;
    }
}
