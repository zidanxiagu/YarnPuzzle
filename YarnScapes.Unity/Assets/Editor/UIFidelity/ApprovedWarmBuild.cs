using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace YarnScapes.Editor
{
    public static class ApprovedWarmBuild
    {
        // Build the actual first scene without running setup commands that regenerate it.
        public static void Build()
        {
            var args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "-approvedWarmBuildPath");
            if (flag < 0 || flag + 1 == args.Length) throw new ArgumentException("Supply -approvedWarmBuildPath <output.app>.");
            bool localFontPreview = Array.IndexOf(args, "-approvedWarmLocalFontPreview") >= 0;
            bool development = Array.IndexOf(args, "-approvedWarmDevelopment") >= 0;
            if (development && localFontPreview) throw new ArgumentException("Choose one preview mode.");
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { "Assets/Scenes/Bootstrap.unity" },
                locationPathName = Path.GetFullPath(args[flag + 1]), target = BuildTarget.StandaloneOSX,
                options = development ? BuildOptions.Development : BuildOptions.None,
                extraScriptingDefines = localFontPreview ? new[] { "YARNSCAPES_LOCAL_FONT_PREVIEW" } : Array.Empty<string>()
            });
            if (result.summary.result != BuildResult.Succeeded)
                throw new Exception("Bootstrap build failed with " + result.summary.totalErrors + " errors.");
        }
    }
}
