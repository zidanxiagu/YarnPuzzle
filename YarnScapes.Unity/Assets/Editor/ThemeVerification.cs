using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using YarnScapes.Presentation;

namespace YarnScapes.Editor
{
    public static class ThemeVerification
    {
        public const string Output="Acceptance/2026-11-19/bright-yarn-color";
        [MenuItem("YarnScapes/Verify Wound Spool")]
        public static void VerifyWoundSpool()
        {
            var host = new GameObject("Spool supply test", typeof(RectTransform));
            try
            {
                var reel = Round7Surface.Spool((RectTransform)host.transform, new Color(.08f, .50f, 1f));
                Color32[] Render(float left, int total)
                {
                    reel.SetSupply(left, total);
                    return KnitArtworkVerification.ReadPixels(Texture2D.whiteTexture, reel.materialForRendering, 160, 256);
                }
                int BluePixels(Color32[] pixels) => pixels.Count(p => p.b - p.r > 40);
                var full = Render(64, 64);
                Vector2 fullOutlet = reel.Outlet.anchorMax;
                var half = Render(32, 64);
                Vector2 halfOutlet = reel.Outlet.anchorMax;
                var rotated = Render(128, 256); // Same winding geometry, different turns paid out.
                var almostEmpty = Render(2, 64);
                var bare = Render(0, 64);
                if (BluePixels(full) <= BluePixels(half) || BluePixels(half) <= BluePixels(almostEmpty) ||
                    BluePixels(almostEmpty) < 10 || BluePixels(bare) != 0 || !bare.Any(p => p.a > 245 && p.r - p.b > 40))
                    throw new Exception("The winding must shrink to a visible bare wooden spindle.");
                if (halfOutlet.x >= fullOutlet.x || halfOutlet.y >= fullOutlet.y || reel.Outlet.anchorMax.x >= halfOutlet.x)
                    throw new Exception("The yarn outlet did not follow the receding winding.");
                int movedWood = 0, movedYarn = 0;
                for (int i = 0; i < half.Length; i++)
                {
                    if (half[i].r - half[i].b > 40 && Math.Abs(half[i].r - rotated[i].r) > 18) movedWood++;
                    if (half[i].b - half[i].r > 40 && Math.Abs(half[i].b - rotated[i].b) > 12) movedYarn++;
                }
                if (movedWood < 8 || movedYarn < 40)
                    throw new Exception($"Rotation did not move the wood and yarn textures ({movedWood}, {movedYarn} pixels).");
                if (!Render(32, 64).SequenceEqual(half) || !Render(64, 64).SequenceEqual(full))
                    throw new Exception("Restoring or resetting supply did not reproduce the original reel.");
                Debug.Log($"WOUND_SPOOL_PASS blue yarn pixels full/half/low/empty {BluePixels(full)}/{BluePixels(half)}/{BluePixels(almostEmpty)}/0; rotating wood/yarn {movedWood}/{movedYarn}.");
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }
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
