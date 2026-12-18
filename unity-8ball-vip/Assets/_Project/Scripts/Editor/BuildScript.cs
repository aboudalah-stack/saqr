using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PoolVip.EditorTools
{
    /// <summary>
    /// Command-line builds, used by the GitHub Actions workflow and also from the menu.
    ///   Unity -batchmode -quit -projectPath . -executeMethod PoolVip.EditorTools.BuildScript.BuildAndroid
    /// </summary>
    public static class BuildScript
    {
        [MenuItem("8 Ball Pool VIP/Build Android APK")]
        public static void BuildAndroid()
        {
            ProjectSetup.EnsureScene();
            ProjectSetup.ApplyPlayerSettings();
            EditorUserBuildSettings.buildAppBundle = false;

            string output = GetArg("-customBuildPath") ?? "Builds/Android/8BallPoolVIP.apk";
            if (!output.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) output = Path.Combine(output, "8BallPoolVIP.apk");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = output,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };
            Report(BuildPipeline.BuildPlayer(options));
        }

        [MenuItem("8 Ball Pool VIP/Build iOS Xcode Project")]
        public static void BuildIOS()
        {
            ProjectSetup.EnsureScene();
            ProjectSetup.ApplyPlayerSettings();
            string output = GetArg("-customBuildPath") ?? "Builds/iOS";
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = output,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = BuildOptions.None
            };
            Report(BuildPipeline.BuildPlayer(options));
        }

        private static void Report(BuildReport report)
        {
            var s = report.summary;
            Debug.Log($"Build {s.result}: {s.outputPath} ({s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors)");
            if (Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }

        private static string GetArg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
