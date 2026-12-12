using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace YarnScapes.Editor
{
    public static class ApprovedWarmControlPlayerBuild
    {
        public static void Build()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run the isolated scene builder in batch mode.");
            var output = Environment.GetEnvironmentVariable("YARN_WARM_CONTROL_APP");
            if (string.IsNullOrEmpty(output) || !output.EndsWith(".app", StringComparison.Ordinal) ||
                File.Exists(output) || Directory.Exists(output))
                throw new ArgumentException("Choose a new .app path in YARN_WARM_CONTROL_APP.");
            // Build a new calibration-only scene. Bootstrap and the project's normal scene list stay intact.
            var folder = "WarmControlsBuild" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", folder);
            string parent = "Assets/" + folder, path = parent + "/ApprovedWarmControlPlayer.unity";
            try
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (!EditorSceneManager.SaveScene(scene, path)) throw new IOException("Cannot save calibration scene");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    target=BuildTarget.StandaloneOSX, scenes=new[] {path}, locationPathName=Path.GetFullPath(output),
                    extraScriptingDefines=new[] {"APPROVED_WARM_CONTROLS_PLAYER"}, options=BuildOptions.None
                });
                if (result.summary.result != BuildResult.Succeeded) throw new Exception("Calibration player build failed");
            }
            finally { AssetDatabase.DeleteAsset(parent); }
        }
    }
}
