using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using WeaveKit.Core;
using WeaveKit.Unity;
using YarnScapes.Infrastructure;
using YarnScapes.Presentation;

namespace YarnScapes.Editor
{
    public static class ApprovedArtworkVerification
    {
        public const string Output = "Acceptance/2026-11-20/approved-level-artwork";
        [Serializable] private sealed class ArtEntry { public string levelId, sha256; public int width, height; }
        [Serializable] private sealed class ArtManifest { public int count; public ArtEntry[] levels; }
        [Serializable] private sealed class Report
        {
            public int artworkCount, pixelMaxError;
            public string buildResult;
            public List<string> checks = new List<string>();
        }

        [MenuItem("YarnScapes/Verify Approved Artwork and Build Mac")]
        public static void VerifyAndBuild()
        {
            Directory.CreateDirectory(Output);
            var report = new Report();
            var manifest = JsonUtility.FromJson<ArtManifest>(Resources.Load<TextAsset>("LevelArtwork/approved-artwork").text);
            var catalog = new ResourcesLevelRepository().LoadCatalog();
            Require(manifest.count == 103 && manifest.levels.Length == 103 &&
                new HashSet<string>(manifest.levels.Select(x => x.levelId)).SetEquals(catalog.Select(x => x.levelId)), "all_103_catalog_levels_covered", report);
            foreach (var item in manifest.levels)
            {
                var path = "Assets/Resources/LevelArtwork/Approved/" + item.levelId + ".png";
                using (var sha = SHA256.Create())
                    Require(BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant() == item.sha256,
                        item.levelId + "_approved_png_unchanged", report);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (texture == null) Debug.Log("Art debug: root=" + Application.dataPath + "; type=" + AssetDatabase.GetMainAssetTypeAtPath(path) + "; objects=" + string.Join(",", AssetDatabase.LoadAllAssetsAtPath(path).Select(x => x.GetType().FullName + ":" + x.name)));
                Debug.Log($"Artwork import {item.levelId}: {texture?.width}x{texture?.height}, expected {item.width}x{item.height}; sRGB={importer.sRGBTexture}; NPOT={importer.npotScale}; compression={importer.textureCompression}; readable={importer.isReadable}");
                Require(texture != null && texture.width == item.width && texture.height == item.height &&
                    importer.sRGBTexture && importer.npotScale == TextureImporterNPOTScale.None &&
                    importer.textureCompression == TextureImporterCompression.Uncompressed && !importer.isReadable,
                    item.levelId + "_full_resolution_srgb_import", report);
            }
            report.artworkCount = manifest.count;
            VerifyReveal(report);
            FrameworkVerification.Verify();
            WeaveKitVerification.Verify();
            var build = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Bootstrap.unity" },
                locationPathName = "Builds/YarnScapes-ApprovedArtwork.app",
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None
            });
            report.buildResult = build.summary.result.ToString();
            Require(build.summary.result == BuildResult.Succeeded && build.summary.totalErrors == 0, "mac_build_succeeded", report);
            File.WriteAllText(Output + "/asset-and-render-checks.json", JsonUtility.ToJson(report, true));
            Debug.Log("APPROVED_ARTWORK_BUILD_PASSED");
        }

        private static void VerifyReveal(Report report)
        {
            var texture = LevelArtwork.Acquire("level_326863");
            var host = new GameObject("ArtworkRevealCheck", typeof(RectTransform), typeof(PixelBoardRenderer));
            try
            {
                var board = host.GetComponent<PixelBoardRenderer>();
                board.Build(new GridDefinition(3, 2, 2, new[] { 0, -1, 1, 1, 0, 1 }),
                    new BoardViewSettings { Palette = new[] { Color.red, Color.blue }, Font = YarnTheme.Body,
                        FilledTexture = texture, RevealFilledArtwork = true }, _ => { });
                Require(board.UsesArtworkReveal && !board.UsesPlushGeometry && host.GetComponentsInChildren<PixelCellView>().Length == 0,
                    "artwork_mode_uses_one_image_and_batched_numbers", report);
                board.SelectColor(0); board.ArtworkView.Upload();
                var progress = board.ArtworkView.ProgressTexture;
                Require(progress.GetPixel(0, 1).r == 0 && progress.GetPixel(0, 1).g == 1 && progress.GetPixel(1, 1).r == 1,
                    "top_origin_selection_and_nonpaintable_background", report);
                Require(!board.TryFill(0, 1), "wrong_color_still_rejected", report);
                board.RestoreProgress(new[] { 0, 4, 4, 99, -1, 1 }, true); board.ArtworkView.Upload();
                Require(board.FilledCount == 2 && !board.IsRestoringGeometry && progress.GetPixel(0, 1).r == 1 &&
                    progress.GetPixel(1, 0).r == 1 && progress.GetPixel(2, 0).r == 0,
                    "restore_masks_exact_valid_saved_cells", report);
                board.ResetBoard(); board.ArtworkView.Upload();
                Require(board.FilledCount == 0 && progress.GetPixel(0, 1).r == 0 && progress.GetPixel(1, 0).r == 0,
                    "reset_clears_artwork_reveal", report);
                board.RestoreProgress(new[] { 0, 2, 3, 4, 5 }); board.ArtworkView.Upload();
                Require(board.FilledCount == board.TotalCount && progress.GetPixels32().All(p => p.r == 255),
                    "completion_reveals_every_pixel", report);
                var baseline = Render(texture, null);
                var actual = Render(texture, board.ArtworkView.GetComponent<UnityEngine.UI.RawImage>().material);
                try
                {
                    var a = baseline.GetPixels32(); var b = actual.GetPixels32(); var max = 0;
                    for (var i = 0; i < a.Length; i++) max = Math.Max(max, Math.Max(Math.Abs(a[i].r - b[i].r),
                        Math.Max(Math.Abs(a[i].g - b[i].g), Math.Abs(a[i].b - b[i].b))));
                    report.pixelMaxError = max;
                    File.WriteAllBytes(Output + "/completed-artwork-gpu.png", actual.EncodeToPNG());
                    Require(max <= 1, "completed_shader_matches_unmodified_texture_within_one_byte", report);
                }
                finally { UnityEngine.Object.DestroyImmediate(baseline); UnityEngine.Object.DestroyImmediate(actual); }
            }
            finally { UnityEngine.Object.DestroyImmediate(host); LevelArtwork.Release("level_326863"); }
        }
        private static Texture2D Render(Texture2D source, Material material)
        {
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            try
            {
                if (material == null) Graphics.Blit(source, target); else Graphics.Blit(source, target, material);
                RenderTexture.active = target;
                var result = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                result.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0); result.Apply(); return result;
            }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); }
        }
        private static void Require(bool value, string name, Report report)
        { if (!value) throw new Exception("Artwork verification failed: " + name); report.checks.Add(name); }
    }
}
