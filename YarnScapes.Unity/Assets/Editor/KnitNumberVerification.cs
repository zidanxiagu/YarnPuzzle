using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using WeaveKit.Core;
using WeaveKit.Unity;
using YarnScapes.Infrastructure;
using YarnScapes.Presentation;
using Object = UnityEngine.Object;

namespace YarnScapes.Editor
{
    public static class KnitNumberVerification
    {
        private const string Menu = "YarnScapes/Verify Knit Number Lifetime";
        private static string Report => Path.Combine(KnitArtworkVerification.OutputPath, "number-verification.txt");

        [MenuItem(Menu, true)]
        private static bool CanVerify() => Application.isPlaying;

        [MenuItem(Menu)]
        public static void Verify()
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Knit number verification runs in Play Mode.");
            Directory.CreateDirectory(KnitArtworkVerification.OutputPath);
            File.WriteAllText(Report, "Running");
            var canvas = new GameObject("Knit number verification", typeof(RectTransform), typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            canvas.transform.position = new Vector3(10000, 10000, 10000);
            var host = new GameObject("Stitches", typeof(RectTransform), typeof(PixelBoardRenderer));
            host.transform.SetParent(canvas.transform, false);
            var board = host.GetComponent<PixelBoardRenderer>();
            board.StartCoroutine(Run(board, canvas));
        }

        private static IEnumerator Run(PixelBoardRenderer board, GameObject canvas)
        {
            var source = LevelArtwork.Acquire(FrameworkVerification.GingerKittenId);
            var checks = CheckPlayback(board, source);
            try
            {
                while (true)
                {
                    try { if (!checks.MoveNext()) break; }
                    catch (Exception failure)
                    {
                        File.WriteAllText(Report, failure.ToString());
                        Debug.LogException(failure);
                        yield break;
                    }
                    yield return checks.Current;
                }
                const string passed = "PASS. Fit hides numbers; at 1.15x and after zooming in all unworked stitches have numbers. " +
                    "Switching spools exchanges white and outlined charcoal glyphs. Playback, cancellation, reset and restore preserve all labels, including four-digit numbers inside their stitch.";
                File.WriteAllText(Report, passed);
                Debug.Log(passed);
            }
            finally
            {
                (checks as IDisposable)?.Dispose();
                Object.Destroy(canvas);
                LevelArtwork.Release(FrameworkVerification.GingerKittenId);
            }
        }

        private static IEnumerator CheckPlayback(PixelBoardRenderer board, Texture2D source)
        {
            // Number 10 separates the two regions of number 1; the fifth cell is unpaintable.
            var grid = new GridDefinition(8, 1, 1000, new[] { 0, 0, 0, 9, -1, 0, 99, 999 });
            var level = new ResourcesLevelRepository().Load(FrameworkVerification.GingerKittenId);
            var settings = YarnScapesComposition.BoardSettings(level, null, source);
            settings.Width = 160;
            settings.RouteStepSeconds = .12f;
            settings.Palette = Enumerable.Repeat(Color.white, grid.ColorCount).ToArray();
            board.Build(grid, settings, null);
            var layers = board.GetComponentsInChildren<BatchedBoardGraphic>(true);
            var viewport = board.transform.parent.gameObject.AddComponent<BoardViewportInput>();
            viewport.Initialize(board);
            void CheckNumbers(bool visible = true) => ExpectDigits(board, grid, layers, visible);

            board.SelectColor(0);
            CheckNumbers(false);
            viewport.ZoomAt(1.14f, Vector2.zero);
            CheckNumbers(false);
            viewport.ZoomAt(1.15f, Vector2.zero);
            CheckNumbers();
            viewport.Fit();
            viewport.ZoomBy(1.3f);
            CheckNumbers();
            board.SelectColor(9);
            CheckNumbers();
            board.SelectColor(999);
            CheckNumbers();
            var quiet = layers.Single(layer => layer.name.StartsWith("UnselectedNumbers_"));
            var bright = layers.Single(layer => layer != quiet);
            foreach (float zoom in new[] { 2.25f, 3.5f, 8f, 1.15f })
            {
                viewport.ZoomAt(zoom, Vector2.zero);
                if (!Mathf.Approximately(1, quiet.canvasRenderer.GetAlpha()) || !Mathf.Approximately(1, bright.canvasRenderer.GetAlpha()))
                    throw new InvalidOperationException("A stitch label lost opacity at zoom " + zoom);
                CheckNumbers();
            }
            board.SelectColor(0);
            CheckNumbers();

            int active = -1;
            board.StitchProgressed += (i,p) => { if (p > 0 && p < 1) active = i; };
            if (!board.TryFill(0, 0)) throw new InvalidOperationException("Could not start first region.");
            double deadline = Time.realtimeSinceStartupAsDouble + 10;
            while (active != 0 && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            if (active != 0 || board.FilledCount != 0) throw new InvalidOperationException("Expected the first uncommitted pull.");
            CheckNumbers();
            viewport.Fit();
            CheckNumbers(false);
            viewport.ZoomAt(1.15f, Vector2.zero);
            CheckNumbers();

            while (active != 1 && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            if (active != 1 || board.FilledCount != 1) throw new InvalidOperationException("Expected the second uncommitted pull.");
            CheckNumbers();
            board.GetComponent<RegionPlayback>().Cancel();
            CheckNumbers();

            if (!board.TryFill(1, 0)) throw new InvalidOperationException("Could not continue the cancelled region.");
            while (board.IsFilling && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            if (board.FilledCount != 3) throw new InvalidOperationException("First region did not finish.");
            CheckNumbers();
            var saved = board.GetFilledIndices();
            board.SelectColor(9);
            CheckNumbers();
            board.SelectColor(0);
            board.ResetBoard();
            CheckNumbers();
            board.RestoreProgress(saved);
            CheckNumbers();
            board.SelectColor(9);
            if (!board.TryFill(3, 9)) throw new InvalidOperationException("Could not start the two-digit stitch.");
            while (board.IsFilling && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            if (board.FilledCount != 4) throw new InvalidOperationException("The two-digit stitch did not commit.");
            CheckNumbers();

            board.ResetBoard();
            board.SelectColor(0);
            if (!board.TryFill(0, 0) || board.TryFill(1, 0) || !board.TryFill(5, 0))
                throw new InvalidOperationException("Parallel needles must claim separate regions of the same yarn.");
            board.SelectColor(9);
            if (board.SelectedColor != 9 || !board.TryFill(3, 9) || board.ActiveRouteCount != 3)
                throw new InvalidOperationException("Selecting another yarn interrupted the active routes.");
            var properties = new[] { "_ActiveStitch", "_ActiveStitch1", "_ActiveStitch2" };
            var seeds = new[] { 0, 5, 3 };
            var material = board.ArtworkView.GetComponent<UnityEngine.UI.RawImage>().materialForRendering;
            deadline = Time.realtimeSinceStartupAsDouble + 5;
            while (properties.Any(id => material.GetVector(id).z <= 0) && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            for (int i = 0; i < properties.Length; i++)
            {
                var pull = material.GetVector(properties[i]);
                if (pull.x != seeds[i] || pull.w != 1 || pull.z <= 0 || pull.z >= 1)
                    throw new InvalidOperationException($"Needle {i} lost its own in-flight stitch ({pull}).");
            }
            CheckNumbers();
            board.CancelFills();
            if (board.FilledCount != 0 || board.IsFilling || properties.Any(id => material.GetVector(id).w != 0) ||
                board.AvailableCount(0) != 4 || board.AvailableCount(9) != 1)
                throw new InvalidOperationException("Cancelling parallel needles must release the regions and their partial loops.");
        }

        private static void ExpectDigits(PixelBoardRenderer board, GridDefinition grid, BatchedBoardGraphic[] layers, bool visible)
        {
            Canvas.ForceUpdateCanvases();
            var filled = board.GetFilledIndices();
            var glyphCounts = new int[grid.Cells.Count];
            var keylineCounts = new int[grid.Cells.Count];
            foreach (var labels in layers)
            {
                var mesh = labels.isActiveAndEnabled ? labels.canvasRenderer.GetMesh() : null;
                if (mesh == null) continue;
                var vertices = mesh.vertices;
                var colors = mesh.colors32;
                var rect = labels.rectTransform.rect;
                for (int i = 0; i < vertices.Length; i += 4)
                {
                    float center = .5f * (vertices[i].x + vertices[i + 2].x);
                    int cell = Mathf.FloorToInt((center - rect.xMin) / rect.width * grid.Width);
                    float cellWidth = rect.width / grid.Width;
                    float left = rect.xMin + cell * cellWidth;
                    if (vertices[i].x < left - .01f || vertices[i + 2].x > left + cellWidth + .01f)
                        throw new InvalidOperationException($"A digit or its keyline crosses the edge of stitch {cell}.");
                    var color = colors[i];
                    bool selected = grid.Cells[cell] == board.SelectedColor;
                    int min = Math.Min(color.r, Math.Min(color.g, color.b));
                    int max = Math.Max(color.r, Math.Max(color.g, color.b));
                    if (!selected && min == 255 && color.a == 255) { keylineCounts[cell]++; continue; }
                    if (max - min > 2 || color.a != 255 || (selected ? min < 220 : max > 32))
                        throw new InvalidOperationException($"Wrong digit contrast at cell {cell}: selected={selected}, color={color}.");
                    glyphCounts[cell]++;
                }
            }
            for (int i = 0; i < grid.Cells.Count; i++)
            {
                int expected = visible && grid.IsPaintable(i) && Array.IndexOf(filled, i) < 0 ? (grid.Cells[i] + 1).ToString().Length : 0;
                int expectedOutline = grid.Cells[i] == board.SelectedColor ? 0 : 4 * expected;
                if (glyphCounts[i] != expected || keylineCounts[i] != expectedOutline)
                    throw new InvalidOperationException($"Cell {i}: expected {expected} visible digits and {expectedOutline} keyline quads, rendered {glyphCounts[i]} and {keylineCounts[i]}.");
            }
        }
    }
}
