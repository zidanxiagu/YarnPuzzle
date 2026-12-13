using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using WeaveKit.Core;
using WeaveKit.Unity;
using YarnScapes.Infrastructure;
using YarnScapes.Presentation;
using Object = UnityEngine.Object;

namespace YarnScapes.Editor
{
    public static class KnitArtworkVerification
    {
        public static string OutputPath => Path.Combine(Path.GetTempPath(), "yarnscapes-knit-fidelity");

        [MenuItem("YarnScapes/Verify Knit Artwork Fidelity")]
        public static void Verify()
        {
            Directory.CreateDirectory(OutputPath);
            var report = Path.Combine(OutputPath, "verification.txt");
            try
            {
                var charts = FrameworkVerification.VerifyPlayableBackgrounds();
                var kitten = VerifyKitten();
                var subject = VerifySubjectChart();
                var rectangular = VerifyRectangular();
                var result = $"PASS on {SystemInfo.graphicsDeviceType}\n{charts}\n{kitten}\n{subject}\n{rectangular}\n";
                File.WriteAllText(report, result);
                Debug.Log(result + OutputPath);
            }
            catch (Exception error)
            {
                File.WriteAllText(report, error.ToString());
                throw;
            }
        }

        private static string VerifyKitten()
        {
            const string id = FrameworkVerification.GingerKittenId;
            var level = new ResourcesLevelRepository().Load(id);
            var source = LevelArtwork.Acquire(id);
            var host = new GameObject("Verify Ginger Kitten", typeof(RectTransform), typeof(ArtworkReveal));
            try
            {
                var grid = YarnScapesComposition.Grid(level);
                var state = new BoardState(grid);
                Require(grid.Width == 32 && grid.Height == 32 && grid.TotalCount == 1024 &&
                    grid.ColorCount == 4 && state.Remaining(3) == 489, "Ginger Kitten must expose all 489 background stitches on spool 4.");
                var reveal = host.GetComponent<ArtworkReveal>();
                reveal.Initialize(grid, state, YarnScapesComposition.BoardSettings(level, null, source));
                var mat = host.GetComponent<RawImage>().material;
                Require(mat.shader.isSupported && !ShaderUtil.ShaderHasError(mat.shader), "Knit shader failed to compile.");
                int width = source.width, height = source.height;
                var reference = ReadPixels(source, null, width, height);
                Refresh(reveal);
                const int x = 26, y = 6;
                int cell = y * grid.Width + x;
                int selected = grid.Cells[cell];
                Require(state.CanFill(cell, selected), "Expected unworked orange ear stitch.");
                var bed = mat.GetTexture("_UnworkedTex") as Texture2D;
                Require(mat.GetFloat("_HasUnworkedTex") > .5f && bed != null &&
                    bed.width == width && bed.height == height, "Kitten has no registered underlay at source resolution.");
                var unselected = ReadPixels(source, mat, width, height);
                Require(unselected.All(p => Chroma(p) <= 2), "An unworked pixel in the full chart is already colored.");
                var bedReference = ReadPixels(bed, null, width, height);
                var grades = VerifyGrayGuides(grid, unselected, bedReference, width, height);
                var selection = VerifySelection(grid, reveal, source, mat, unselected, width, height);
                // Exhausting a spool returns the board to its unselected appearance.
                Refresh(reveal, 2);
                for (int i = 0; i < grid.Cells.Count; i++)
                {
                    if (grid.Cells[i] == 2 && state.TryFill(i)) reveal.RevealCell(i);
                }
                reveal.Upload();
                var exhausted = ReadPixels(source, mat, width, height);
                Refresh(reveal);
                Require(MaxError(exhausted, ReadPixels(source, mat, width, height)) == 0,
                    "Finishing the last dark stitch left the other unworked gray grades lightened.");
                state.Reset();
                // The face is complete and the stitches in the right ear reach the test needle.
                for (var i = 0; i < grid.Cells.Count; i++)
                {
                    int column = i % grid.Width, row = i / grid.Width;
                    if (column < grid.Width / 2 || row > 6 || (row == 6 && column < 26))
                        state.TryFill(i);
                }
                Refresh(reveal);
                var partial = ReadPixels(source, mat, width, height);
                VerifyLooseFibers(grid, reference, unselected, partial, width, height);
                Refresh(reveal, selected);
                var idle = ReadPixels(source, mat, width, height);
                int settled = Pixel(width, height, grid, 8.5f, 17.5f);
                int background = Pixel(width, height, grid, 1.5f, 1.5f);
                Require(Error(idle[settled], reference[settled]) <= 1, "Settled face lost source detail.");
                Require(Error(unselected[background], reference[background]) > 8, "Unworked cream was already displayed in its finished color.");
                Require(Error(idle[background], reference[background]) <= 1, "Woven background lost source detail.");
                var halo = VerifyGuideHalo(grid, state, selected, source, mat, idle, width, height);
                VerifyZoomFade(grid, source, mat);

                mat.SetVector("_ActiveStitch", new Vector4(x, y, 0, 1));
                var start = ReadPixels(source, mat, width, height);
                int entry = MaxError(idle, start);
                Require(entry <= 1, $"The stitch jumps on entry (maximum RGBA difference {entry}).");
                mat.SetVector("_ActiveStitch", new Vector4(x, y, .54f, 1));
                var halfway = ReadPixels(source, mat, width, height);
                mat.SetVector("_ActiveStitch", new Vector4(x, y, 1, 1));
                var end = ReadPixels(source, mat, width, height);
                Require(!state.IsFilled(cell), "Rendering a pull modified progress.");

                state.TryFill(cell);
                mat.SetVector("_ActiveStitch", Vector4.zero);
                Refresh(reveal, selected);
                var committed = ReadPixels(source, mat, width, height);
                int handoff = MaxError(committed, end);
                Require(handoff <= 1, $"The stitch jumps on commit (maximum RGBA difference {handoff}).");
                // Count only pixels that belong unambiguously to this stitch and visibly change.
                int formed = 0, waiting = 0, changed = 0;
                for (var i = 0; i < reference.Length; i++)
                {
                    if (Error(idle[i], committed[i]) < 16 || Error(committed[i], reference[i]) > 1) continue;
                    changed++;
                    if (Error(halfway[i], reference[i]) <= 1) formed++;
                    if (Error(halfway[i], idle[i]) <= 1) waiting++;
                }
                Require(changed >= 64 && formed > changed / 10 && waiting > changed / 10,
                    $"Half pull must contain both original fibers and unworked cloth ({formed}/{waiting}/{changed}).");

                // Finish every foreground cell before touching the background.
                state.Reset();
                for (var i = 0; i < grid.Cells.Count; i++)
                    if (grid.Cells[i] != 3) state.TryFill(i);
                Require(state.FilledCount == 535 && !state.IsComplete && state.Remaining(3) == 489,
                    "Finishing the foreground unexpectedly completed the level.");
                Refresh(reveal);
                var foreground = ReadPixels(source, mat, width, height);
                Require(Error(foreground[background], unselected[background]) <= 1,
                    "Filling the foreground also revealed the distant background.");
                var session = new FillSession(state, new KnitRegionRoutePlanner());
                int seed = grid.Width + 1;
                Require(!session.TryStart(seed, 0) && session.TryStart(seed, 3),
                    "The cream background must accept its own spool.");
                do
                {
                    while (session.Advance(out _)) { }
                    seed = state.FindUnfilled(3);
                } while (seed >= 0 && session.TryStart(seed, 3));
                Require(state.IsComplete && state.FilledCount == 1024, "Some background stitches could not be reached.");
                Refresh(reveal, 3);
                var complete = ReadPixels(source, mat, width, height);
                WriteEarComparison(reference, halfway, complete, width, height, grid);
                var full = MaxError(reference, complete);
                Require(full == 0, $"Completed kitten differs from the source (maximum RGBA difference {full}).");
                return $"Ginger Kitten {width}x{height}: 535 foreground + 489 background = {state.FilledCount} stitches; maximum RGBA difference {full}, phase 0/commit differences {entry}/{handoff}. {grades} {selection} {halo} " +
                    $"Of {changed} changed stitch pixels, {formed} already match the source and {waiting} still match unworked cloth at phase 0.54.";
            }
            finally { Object.DestroyImmediate(host); LevelArtwork.Release(id); }
        }

        private static void VerifyLooseFibers(GridDefinition grid, Color32[] reference, Color32[] unworked,
            Color32[] partial, int width, int height)
        {
            // Side of face, iris highlights and right ear: dyed fibers crossing into cells assigned to the cream spool.
            // The points use the source PNG's top-left origin.
            var points = new[] { new Vector2Int(114, 663), new Vector2Int(117, 837), new Vector2Int(399, 740),
                new Vector2Int(828, 741), new Vector2Int(1107, 191) };
            foreach (var point in points)
            {
                int cell = (point.y * grid.Height / height) * grid.Width + point.x * grid.Width / width;
                int i = (height - point.y - 1) * width + point.x;
                Require(grid.Cells[cell] == 3 && reference[i].r - reference[i].b >= 90,
                    $"Expected a dyed fiber crossing into a background cell at {point}.");
                Require(Chroma(unworked[i]) <= 8, $"Fiber at {point} was already colored on the empty board: {unworked[i]}.");
                if (point.y > height / 2)
                    Require(Error(partial[i], reference[i]) <= 1, $"Settled face did not restore the neighboring fiber at {point}.");
                else
                    Require(Chroma(partial[i]) <= 8, $"Weaving the face colored the unfinished right ear at {point}.");
            }
        }

        private static int Chroma(Color32 p) => Math.Max(p.r, Math.Max(p.g, p.b)) - Math.Min(p.r, Math.Min(p.g, p.b));

        private static string VerifyGrayGuides(GridDefinition grid, Color32[] pixels, Color32[] underlay, int width, int height)
        {
            // Compare yarns at locations with similar underlay luminance.
            var cells = new[] { new Vector2Int(26, 6), new Vector2Int(10, 23), new Vector2Int(21, 20), new Vector2Int(19, 1) };
            var shades = new double[cells.Length];
            for (int color = 0; color < cells.Length; color++)
            {
                var cell = cells[color];
                Require(grid.Cells[cell.y * grid.Width + cell.x] == color, "The gray guide test swatch changed dye.");
                double gray = 0, wool = 0, gray2 = 0, wool2 = 0, cross = 0;
                const int samples = 64;
                for (int i = 0; i < samples; i++)
                {
                    int index = Pixel(width, height, grid, cell.x + .33f + (i % 8) * .048f, cell.y + .28f + (i / 8) * .048f);
                    var p = pixels[index];
                    Require(Chroma(p) <= 2,
                        $"Unworked dye {color + 1} has a color cast ({p}).");
                    var bed = underlay[index];
                    double luminance = .2126 * bed.r + .7152 * bed.g + .0722 * bed.b;
                    gray += p.r; wool += luminance;
                    gray2 += p.r * p.r; wool2 += luminance * luminance; cross += p.r * luminance;
                }
                shades[color] = gray / samples;
                double grayVariance = gray2 / samples - shades[color] * shades[color];
                double woolVariance = wool2 / samples - wool / samples * (wool / samples);
                double covariance = cross / samples - shades[color] * wool / samples;
                double correlation = covariance / Math.Sqrt(grayVariance * woolVariance);
                Require(grayVariance > 1 && correlation > .55,
                    $"Unworked dye {color + 1} lost the registered fiber texture (variance {grayVariance:F2}, correlation {correlation:F2}).");
            }
            Require(shades[0] - shades[2] >= 32 && shades[1] - shades[0] >= 32 && shades[3] - shades[1] >= 32 &&
                shades[3] - shades[2] >= 145,
                $"The four gray guides are too close or out of order: {shades[2]:F1}, {shades[0]:F1}, {shades[1]:F1}, {shades[3]:F1}.");
            Require(shades[3] <= 215, $"Unworked cream is too bright ({shades[3]:F1}/255).");
            return $"Gray wool sample means (brown/orange/apricot/cream) {shades[2]:F0}/{shades[0]:F0}/{shades[1]:F0}/{shades[3]:F0}.";
        }

        private static string VerifySelection(GridDefinition grid, ArtworkReveal reveal, Texture2D source, Material material,
            Color32[] neutral, int width, int height)
        {
            // Seven pixels per stitch exercises the overview even with the number layer hidden.
            const int fit = 224;
            var fitNeutral = ReadPixels(source, material, fit, fit);
            var readings = new List<(double gap, double targetGray)>();
            foreach (var selected in new[] { 3, 2, 0, 1 })
            {
                Refresh(reveal, selected);
                int expected = grid.Cells.Count(color => color == selected);
                Require(reveal.ProgressTexture.GetPixels32().Count(p => p.g == 255) == expected,
                    $"Selecting spool {selected + 1} must flag its {expected} unworked stitches.");
                var detailed = ReadPixels(source, material, width, height);
                var overview = ReadPixels(source, material, fit, fit);
                readings.Add(VerifySelectedCenters(grid, selected, neutral, detailed, width, height));
                readings.Add(VerifySelectedCenters(grid, selected, fitNeutral, overview, fit, fit));
            }
            Refresh(reveal);
            Require(MaxError(neutral, ReadPixels(source, material, width, height)) == 0, "Clearing selection left a guide on the cloth.");
            return $"All four guides are neutral gray at source size and overview, with mean target grays {readings.Min(r => r.targetGray):F0}–{readings.Max(r => r.targetGray):F0}/255. " +
                $"Minimum contrast to the darkest other spool: {readings.Min(r => r.gap):F0} gray levels.";
        }

        private static (double gap, double targetGray) VerifySelectedCenters(GridDefinition grid, int selected, Color32[] neutral,
            Color32[] highlighted, int width, int height)
        {
            Require(highlighted.All(p => Chroma(p) <= 1), $"Spool {selected + 1} tinted the unworked board at {width}px.");
            var totals = new double[grid.ColorCount];
            var baselineTotals = new double[grid.ColorCount];
            var counts = new int[grid.ColorCount];
            for (int i = 0; i < grid.Cells.Count; i++)
            {
                // The photographed loop can cross its logical border. Sample the middle of the V.
                int sample = Pixel(width, height, grid, i % grid.Width + .5f, i / grid.Width + .44f);
                int spool = grid.Cells[i];
                totals[spool] += highlighted[sample].r;
                baselineTotals[spool] += neutral[sample].r;
                counts[spool]++;
            }
            double targetGray = totals[selected] / counts[selected];
            Require(targetGray >= 64 && targetGray <= 82, $"Spool {selected + 1} has the wrong gray at {width}px: {targetGray:F1}/255.");
            var otherSpools = Enumerable.Range(0, counts.Length).Where(c => c != selected)
                .OrderBy(c => baselineTotals[c] / counts[c]).ToArray();
            double previous = targetGray;
            foreach (int spool in otherSpools)
            {
                double gray = totals[spool] / counts[spool];
                double baseline = baselineTotals[spool] / counts[spool];
                Require(gray >= baseline - 4 && gray <= baseline + 125 && gray - previous >= 14,
                    $"Spool {spool + 1} lost its gray grade while spool {selected + 1} was selected at {width}px ({baseline:F0} to {gray:F0}).");
                previous = gray;
            }
            Require(previous <= 220, $"The lightest unselected yarn is too bright on the {width}px board ({previous:F1}/255).");
            double minGap = totals[otherSpools[0]] / counts[otherSpools[0]] - targetGray;
            Require(minGap >= 24, $"Spool {selected + 1} blends into other unworked stitches at {width}px: only {minGap:F1} gray levels apart.");
            return (minGap, targetGray);
        }

        private static void VerifyZoomFade(GridDefinition grid, Texture2D source, Material material)
        {
            const int size = 448;
            int quiet = Pixel(size, size, grid, 24.5f, 5.44f);
            int target = Pixel(size, size, grid, 26.5f, 6.44f);
            int woven = Pixel(size, size, grid, 8.5f, 17.44f);
            var original = ReadPixels(source, material, size, size);
            try
            {
                int previous = original[quiet].r;
                foreach (float transparency in new[] { .225f, .45f })
                {
                    material.SetFloat("_UnselectedFade", transparency);
                    var frame = ReadPixels(source, material, size, size);
                    Require(Chroma(frame[quiet]) <= 1 && frame[quiet].r > previous + 1 &&
                        Error(original[target], frame[target]) <= 1 && Error(original[woven], frame[woven]) == 0,
                        $"Zoom fade must gradually lighten only the unselected stitch: {previous} -> {frame[quiet].r}.");
                    previous = frame[quiet].r;
                }
            }
            finally { material.SetFloat("_UnselectedFade", 0); }
        }

        private static string VerifyGuideHalo(GridDefinition grid, BoardState state, int selected, Texture2D source,
            Material material, Color32[] withHalo, int width, int height)
        {
            Require(material.HasProperty("_GuideHalo"), "The knit shader has no guide halo.");
            float strength = material.GetFloat("_GuideHalo");
            Color32[] withoutHalo;
            try
            {
                material.SetFloat("_GuideHalo", 0);
                withoutHalo = ReadPixels(source, material, width, height);
            }
            finally { material.SetFloat("_GuideHalo", strength); }

            var nearTarget = new bool[grid.Cells.Count];
            for (int i = 0; i < nearTarget.Length; i++)
            {
                int x = i % grid.Width, y = i / grid.Width;
                int center = Pixel(width, height, grid, x + .5f, y + .44f);
                Require(Error(withHalo[center], withoutHalo[center]) <= 1, $"The guide halo washed over the center of stitch {i}.");
                if (!state.CanFill(i, selected)) continue;
                // Fibers can bend across the chart border into any immediate neighbor.
                for (int row = Math.Max(0, y - 1); row <= Math.Min(grid.Height - 1, y + 1); row++)
                    for (int col = Math.Max(0, x - 1); col <= Math.Min(grid.Width - 1, x + 1); col++)
                        nearTarget[row * grid.Width + col] = true;
            }
            int changed = 0, peak = 0;
            for (int p = 0; p < withHalo.Length; p++)
            {
                var on = withHalo[p]; var off = withoutHalo[p];
                int delta = on.r - off.r;
                if (Error(on, off) <= 1) continue;
                int x = (p % width) * grid.Width / width, y = (height - 1 - p / width) * grid.Height / height;
                Require(nearTarget[y * grid.Width + x] && delta > 0 && on.a == off.a &&
                    Math.Abs(on.g - off.g - delta) <= 1 && Math.Abs(on.b - off.b - delta) <= 1,
                    $"Halo comparison changed the wrong area or added color at pixel {p}.");
                peak = Math.Max(peak, delta);
                changed++;
            }
            Require(changed >= 64 && peak >= 22 && peak <= 29,
                $"Expected a subtle gray edge halo; {changed} affected pixels, peak lift {peak}/255.");
            return $"Guide halo gently lifts {changed} edge pixels (peak +{peak}/255); stitch centers are unchanged.";
        }

        private static string VerifySubjectChart()
        {
            var asset = new ResourcesLevelRepository().LoadCatalog().First(entry => entry.levelId != FrameworkVerification.GingerKittenId);
            var level = new ResourcesLevelRepository().Load(asset.levelId);
            var grid = YarnScapesComposition.Grid(level);
            var state = new BoardState(grid);
            var source = LevelArtwork.Acquire(asset.levelId);
            var host = new GameObject("Verify subject chart", typeof(RectTransform), typeof(ArtworkReveal));
            try
            {
                var reveal = host.GetComponent<ArtworkReveal>();
                reveal.Initialize(grid, state, YarnScapesComposition.BoardSettings(level, null, source));
                var background = Enumerable.Range(0, level.cells.Length).First(i => level.cells[i] == level.emptyCellValue);
                Require(!state.TryFill(background), "The plain backdrop must not consume yarn.");
                for (var i = 0; i < level.cells.Length; i++)
                    if (level.cells[i] >= 0) Require(state.TryFill(i), "An artwork stitch could not be woven.");
                Refresh(reveal);
                Require(state.IsComplete && state.FilledCount == grid.TotalCount, "Weaving the subject did not complete its chart.");
                var material = host.GetComponent<RawImage>().material;
                var reference = ReadPixels(source, Graphic.defaultGraphicMaterial, 377, 377);
                var complete = ReadPixels(source, material, 377, 377);
                // Compare the composited visible color. UI/Default and the knitting shader use
                // different alpha blend factors for the destination alpha channel.
                Require(reference.Zip(complete, (a, b) => Math.Max(Math.Abs(a.r-b.r), Math.Max(Math.Abs(a.g-b.g), Math.Abs(a.b-b.b)))).Max() <= 1,
                    "The completed subject changed its artwork or backdrop.");
                return $"{asset.levelId}: {grid.TotalCount} subject stitches; backdrop skipped.";
            }
            finally { Object.DestroyImmediate(host); LevelArtwork.Release(asset.levelId); }
        }

        private static string VerifyRectangular()
        {
            const string id = FrameworkVerification.GingerKittenId;
            var source = LevelArtwork.Acquire(id);
            var host = new GameObject("Verify rectangular knit chart", typeof(RectTransform), typeof(ArtworkReveal));
            try
            {
                // The reusable renderer also supports intentionally sparse custom charts.
                var grid = new GridDefinition(3, 2, 1, new[] { -1, 0, 0, 0, 0, -1 });
                var state = new BoardState(grid);
                var reveal = host.GetComponent<ArtworkReveal>();
                var level = new ResourcesLevelRepository().Load(id);
                var options = YarnScapesComposition.BoardSettings(level, null, source);
                options.UnworkedArtwork = null;
                reveal.Initialize(grid, state, options);
                const int width = 377, height = 213;
                var material = host.GetComponent<RawImage>().material;
                var reference = ReadPixels(source, null, width, height);
                var unworked = ReadPixels(source, material, width, height);
                int stitch = Pixel(width, height, grid, 1.5f, .40f);
                int background = Pixel(width, height, grid, .10f, .10f);
                Require(Chroma(unworked[stitch]) <= 2, "Unregistered fallback fabric is not neutral gray.");
                Require(Error(unworked[background], reference[background]) <= 1, "Sparse custom board changed a deliberately unpaintable cell.");
                for (var i = 0; i < grid.Cells.Count; i++) state.TryFill(i);
                Refresh(reveal);
                var actual = ReadPixels(source, material, width, height);
                var difference = MaxError(reference, actual);
                Require(difference == 0, $"Completed rectangular custom board differs from source ({difference}).");
                return $"Ginger Kitten on 3x2 chart, 377x213 framebuffer: maximum RGBA difference {difference}.";
            }
            finally { Object.DestroyImmediate(host); LevelArtwork.Release(id); }
        }

        private static void Refresh(ArtworkReveal reveal, int selected = -1) { reveal.Refresh(selected); reveal.Upload(); }

        internal static Color32[] ReadPixels(Texture2D source, Material material, int width, int height)
        {
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = target;
                GL.Clear(true, true, Color.clear);
                if (material == null) Graphics.Blit(source, target);
                else Graphics.Blit(source, target, material);
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                return image.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(image);
            }
        }

        private static int Pixel(int width, int height, GridDefinition grid, float x, float y)
            => (height - 1 - (int)(y * height / grid.Height)) * width + (int)(x * width / grid.Width);

        private static int Error(Color32 a, Color32 b) => Math.Max(Math.Max(Math.Abs(a.r - b.r), Math.Abs(a.g - b.g)),
            Math.Max(Math.Abs(a.b - b.b), Math.Abs(a.a - b.a)));

        private static int MaxError(Color32[] a, Color32[] b)
        {
            var maximum = 0;
            for (int i = 0; i < a.Length; i++) maximum = Math.Max(maximum, Error(a[i], b[i]));
            return maximum;
        }

        private static void WriteEarComparison(Color32[] original, Color32[] working, Color32[] complete,
            int width, int height, GridDefinition grid)
        {
            int x = 22 * width / grid.Width, y = height - 13 * height / grid.Height;
            int w = 8 * width / grid.Width, h = 10 * height / grid.Height;
            var comparison = new Texture2D(w * 3, h, TextureFormat.RGBA32, false);
            var pixels = new Color32[w * 3 * h];
            var panels = new[] { original, working, complete };
            try
            {
                for (int panel = 0; panel < panels.Length; panel++)
                    for (int row = 0; row < h; row++)
                        Array.Copy(panels[panel], (row + y) * width + x, pixels, row * w * 3 + panel * w, w);
                comparison.SetPixels32(pixels);
                comparison.Apply();
                File.WriteAllBytes(Path.Combine(OutputPath, "ear-reference-working-complete.png"), comparison.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(comparison); }
        }

        private static void Require(bool condition, string failure)
        {
            if (!condition) throw new InvalidOperationException(failure);
        }
    }
}
