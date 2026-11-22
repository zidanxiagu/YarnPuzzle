using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace YarnScapes.Editor
{
    public static class ThemeVerification
    {
        public const string Output="Acceptance/2026-11-19/bright-yarn-color";
        [MenuItem("YarnScapes/Build T1 C1 Mac Preview")]
        public static void BuildMac()
        {
            Directory.CreateDirectory(Output);
            if(Resources.Load<Texture2D>("UIArtV2/rounded-chenille-v1")==null)
                throw new Exception("The reference chenille material is missing.");
            if(Resources.Load<Font>("Fonts/Fredoka-Bold")==null || Resources.Load<Font>("Fonts/Fredoka-Medium")==null)
                throw new Exception("The bundled rounded fonts are missing.");
            foreach(var path in Directory.GetFiles("Assets/Resources/UIArtV2","*.png"))
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes=new[]{"Assets/Scenes/Bootstrap.unity"},
                locationPathName="Builds/YarnScapes-T1C1.app",
                target=BuildTarget.StandaloneOSX,
                options=BuildOptions.None
            });
            File.WriteAllText(Output+"/build.json",JsonUtility.ToJson(new Result
            {
                result=report.summary.result.ToString(),errors=report.summary.totalErrors,
                warnings=report.summary.totalWarnings,bytes=report.summary.totalSize
            },true));
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Mac preview build failed: "+report.summary.result);
            Debug.Log("THEME_BUILD_PASSED");
        }
        [Serializable] private sealed class Result {public string result;public int errors,warnings;public ulong bytes;}
    }
}
