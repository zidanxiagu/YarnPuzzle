using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WeaveKit.Core;
using WeaveKit.Unity;
using YarnScapes.Infrastructure;
using YarnScapes.Presentation;

namespace YarnScapes.Editor
{
    public sealed class LevelLoadingVerificationRunner : MonoBehaviour { }

    /// <summary>Measures real board construction in Play Mode without reading or writing player progress.</summary>
    [InitializeOnLoad]
    public static class LevelLoadingVerification
    {
        private const string Pending = "YarnScapes.LoadingVerification";
        private static IEnumerator running;
        private static GameObject fixture;
        private static LevelLoadingVerificationRunner driver;
        [Serializable] private sealed class Sample
        {
            public string level;
            public double resourcesMs, buildMs, firstFrameMs, restoreMs;
            public int cellObjects, sprites, restoredCells, batchedGraphics;
        }
        [Serializable] private sealed class Report
        {
            public List<Sample> samples = new List<Sample>();
            public List<string> checks = new List<string>();
            public double runtimeReadyMs;
            public bool passed;
        }
        private static readonly string Output = Path.Combine(Path.GetTempPath(), "yarn-level-loading.json");

        static LevelLoadingVerification()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
                {
                    SessionState.SetBool(Pending, false);
                    EditorApplication.delayCall += Start;
                }
                if (state == PlayModeStateChange.ExitingPlayMode) Stop();
            };
        }

        [MenuItem("YarnScapes/Verify Level Loading")]
        public static void Run()
        {
            if (running != null) return;
            if (EditorApplication.isPlaying) Start();
            else { SessionState.SetBool(Pending, true); EditorApplication.isPlaying = true; }
        }

        private static void Start()
        {
            running = Measure();
            driver = new GameObject("LoadingVerificationRunner").AddComponent<LevelLoadingVerificationRunner>();
            driver.StartCoroutine(Drive());
        }
        private static IEnumerator Drive()
        {
            // Screen dimensions and UI raycasts must be evaluated in the Player loop,
            // not EditorApplication.update (where Screen can refer to the Editor window).
            yield return null;
            while (running != null)
            {
                object current;
                try { if (!running.MoveNext()) break; current = running.Current; }
                catch (Exception ex) { Debug.LogException(ex); break; }
                yield return current;
            }
            Stop();
        }
        private static void Stop()
        {
            (running as IDisposable)?.Dispose(); running = null;
            if (fixture != null) UnityEngine.Object.Destroy(fixture);
            if (driver != null) UnityEngine.Object.Destroy(driver.gameObject);
        }

        private static IEnumerator Measure()
        {
            var report = new Report();
            foreach (var id in new ResourcesLevelRepository().LoadCatalog().Take(3).Select(entry=>entry.levelId))
            {
                var sample = new Sample { level = id };
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var level = new ResourcesLevelRepository().Load(id);
                // Exercise the procedural fallback independently of the current gallery renderer.
                var settings = YarnScapesComposition.BoardSettings(level, null, null);
                sample.resourcesMs = clock.Elapsed.TotalMilliseconds;
                fixture = new GameObject("LoadingVerification", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                fixture.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = fixture.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1080, 1920);
                var obj = new GameObject("ProbeBoard", typeof(RectTransform), typeof(PixelBoardRenderer));
                obj.transform.SetParent(fixture.transform, false);
                var board = obj.GetComponent<PixelBoardRenderer>();
                clock.Restart();
                board.Build(YarnScapesComposition.Grid(level), settings, _ => { });
                board.SelectColor(0);
                sample.buildMs = clock.Elapsed.TotalMilliseconds;
                yield return null;
                Canvas.ForceUpdateCanvases();
                sample.firstFrameMs = clock.Elapsed.TotalMilliseconds;
                sample.cellObjects = obj.GetComponentsInChildren<PixelCellView>(true).Length;
                sample.sprites = obj.GetComponentsInChildren<Image>(true).Select(x => x.sprite).Where(x => x != null).Distinct().Count();
                sample.batchedGraphics = obj.GetComponentsInChildren<BatchedBoardGraphic>(true).Length;
                Check(report, id + " uses bounded UI batches", board.UsesPlushGeometry && sample.cellObjects == 0 &&
                    sample.batchedGraphics == 3 * ((level.cells.Length + BatchedBoardGraphic.CellsPerBatch - 1) / BatchedBoardGraphic.CellsPerBatch));
                Check(report, id + " draws every unfilled cell", VertexCount(board, "Unfilled_") == board.TotalCount * 4);
                board.SetNumberVisibility(true); Canvas.ForceUpdateCanvases();
                var digitCount = level.cells.Where(x => x >= 0).Sum(x => (x + 1).ToString().Length);
                Check(report, id + " draws every number", VertexCount(board, "Numbers_") == digitCount * 4);
                board.SetNumberVisibility(false);
                if (id == FrameworkVerification.GingerKittenId)
                {
                    var indices = Enumerable.Range(0, level.cells.Length).Where(i => level.cells[i] >= 0).ToArray();
                    clock.Restart(); board.RestoreProgress(indices, true);
                    sample.restoreMs = clock.Elapsed.TotalMilliseconds;
                    sample.restoredCells = board.FilledCount;
                    Check(report, "restored progress is immediately complete and saveable", board.FilledCount == indices.Length && board.GetFilledIndices().SequenceEqual(indices));
                    Canvas.ForceUpdateCanvases();
                    Check(report, "restored artwork is visible before wool generation", board.IsRestoringGeometry && VertexCount(board, "Restored_") == indices.Length * 4);
                    board.ResetBoard();
                    Check(report, "reset cancels queued geometry", !board.IsRestoringGeometry && board.FilledCount == 0);
                }
                report.samples.Add(sample);
                File.WriteAllText(Output, JsonUtility.ToJson(report, true));
                Debug.Log("LEVEL_LOADING_SAMPLE " + JsonUtility.ToJson(sample));
                fixture.SetActive(false); UnityEngine.Object.Destroy(fixture); fixture = null;
                yield return null;
                yield return null;
            }
            var small = VerifySmallBoards(report);
            while (small.MoveNext()) yield return small.Current;
            var runtime = VerifyRuntime(report);
            while (runtime.MoveNext()) yield return runtime.Current;
            report.passed = true;
            File.WriteAllText(Output, JsonUtility.ToJson(report, true));
            Debug.Log("LEVEL_LOADING_VERIFICATION_PASSED");
        }

        private static IEnumerator VerifySmallBoards(Report report)
        {
            foreach (var wool in new[] { false, true })
            {
                fixture = new GameObject("LoadingContractFixture", typeof(RectTransform), typeof(Canvas));
                fixture.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var obj = new GameObject("Board", typeof(RectTransform), typeof(PixelBoardRenderer));
                obj.transform.SetParent(fixture.transform, false);
                var board = obj.GetComponent<PixelBoardRenderer>();
                var grid = new GridDefinition(3, 2, 2, new[] { 0, -1, 1, 0, 1, -1 });
                var clicked = -1;
                board.Build(grid, new BoardViewSettings { Width = 96, Palette = new[] { Color.red, Color.blue },
                    Font = Resources.Load<Font>("Fonts/Rubik-Medium"), Wool = wool ? WeaveKitResources.LoadWool() : null }, i => clicked = i);
                board.Rect.localScale = Vector3.one * .6f;
                board.Rect.anchoredPosition = new Vector2(17, 23);
                yield return null;
                foreach (var i in Enumerable.Range(0, 6))
                {
                    board.ClickScreenPoint(RectTransformUtility.WorldToScreenPoint(null, board.CellWorldPosition(i)), null);
                    Check(report, wool + " click coordinate " + i, clicked == i);
                }
                Check(report, wool + " rejects empty and wrong-color input", !board.TryFill(1, 0) && !board.TryFill(2, 0));
                board.RestoreProgress(new[] { 0, 0, 1, -1, 100, 4 }, true);
                Check(report, wool + " normalizes restored progress", board.GetFilledIndices().SequenceEqual(new[] { 0, 4 }));
                if (wool)
                {
                    obj.SetActive(false); yield return null; obj.SetActive(true);
                    var until = EditorApplication.timeSinceStartup + 10;
                    while (board.IsRestoringGeometry && EditorApplication.timeSinceStartup < until) yield return null;
                    Check(report, "deferred wool resumes and completes", !board.IsRestoringGeometry && obj.GetComponent<PlushYarnBoard>().CellCount == 2);
                    Canvas.ForceUpdateCanvases();
                    Check(report, "restored fallback disappears after wool generation", VertexCount(board, "Restored_") == 0 && VertexCount(board, "Unfilled_") == 8);
                }
                board.ResetBoard(); board.SelectColor(1); board.SetNumberVisibility(true);
                Check(report, wool + " reset preserves palette and clears progress", board.FilledCount == 0 && board.Remaining(0) == 2 && board.SelectedColor == 1);
                Check(report, wool + " filling starts after reset", board.TryFill(2, 1));
                var deadline = EditorApplication.timeSinceStartup + 10;
                while (board.IsFilling && EditorApplication.timeSinceStartup < deadline) yield return null;
                Check(report, wool + " fill completes through normal playback", !board.IsFilling && board.FilledCount == 2);
                board.RestoreProgress(new[] { 0, 3 });
                Check(report, wool + " synchronous restore remains available", board.FilledCount == 4 && (!wool || obj.GetComponent<PlushYarnBoard>().CellCount == 4));
                UnityEngine.Object.Destroy(board);
                yield return null; yield return null;
                Check(report, wool + " removing the component releases its UI", obj.transform.childCount == 0);
                fixture.SetActive(false); UnityEngine.Object.Destroy(fixture); fixture = null;
                yield return null;
            }
        }

        private static int VertexCount(PixelBoardRenderer board, string prefix)
        {
            var count = 0;
            foreach (var graphic in board.GetComponentsInChildren<BatchedBoardGraphic>())
                if (graphic.name.StartsWith(prefix, StringComparison.Ordinal))
                { var mesh = graphic.canvasRenderer.GetMesh(); if (mesh != null) count += mesh.vertexCount; }
            return count;
        }

        private static IEnumerator VerifyRuntime(Report report)
        {
            var path = Path.Combine(Path.GetTempPath(), "yarn-loading-progress-" + Guid.NewGuid().ToString("N") + ".json");
            var level = new ResourcesLevelRepository().Load(FrameworkVerification.GingerKittenId);
            var indices = Enumerable.Range(0, level.cells.Length).Where(i => level.cells[i] >= 0 && i % 3 == 0).ToArray();
            var progress = new LocalProgressStore(path);
            progress.SaveLevel(level, indices.Length, false, indices);
            progress.Settings.musicEnabled = progress.Settings.soundEnabled = false;
            fixture = new GameObject("LoadingRuntimeFixture");
            var runtime = fixture.AddComponent<YarnScapesRuntime>();
            runtime.LaunchLevelId = level.levelId; runtime.SharedProgress = progress;
            var left = false; runtime.HomeRequested = () => left = true;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            PixelBoardRenderer board;
            while ((board = fixture.GetComponentInChildren<PixelBoardRenderer>()) == null) yield return null;
            report.runtimeReadyMs = clock.Elapsed.TotalMilliseconds;
            Check(report, "real runtime restores saved progress before interaction", board.FilledCount == indices.Length);
            var captureFolder = Path.Combine(Path.GetTempPath(), "yarn-loading-captures");
            Directory.CreateDirectory(captureFolder);
            var captured = false;
            board.StartCoroutine(CaptureFrame(Path.Combine(captureFolder, "restored-fit.png"), () => captured = true));
            while (!captured) yield return null;
            var viewport = fixture.GetComponentInChildren<BoardViewportInput>();
            viewport.FocusColor(0);
            Canvas.ForceUpdateCanvases();
            Check(report, "zoom displays batched numbers", viewport.Zoom > 1 && viewport.NumbersVisible);
            captured = false;
            board.StartCoroutine(CaptureFrame(Path.Combine(captureFolder, "zoom-numbers.png"), () => captured = true));
            while (!captured) yield return null;
            var seed = board.FindUnfilled(0);
            Click(RectTransformUtility.WorldToScreenPoint(null, board.CellWorldPosition(seed)));
            Check(report, "UI raycast starts weaving", board.IsFilling);
            var before = board.FilledCount;
            var deadline = EditorApplication.timeSinceStartup + 5;
            while (board.FilledCount == before && EditorApplication.timeSinceStartup < deadline) yield return null;
            Check(report, "weaving works during background restore", board.FilledCount > before);
            deadline = EditorApplication.timeSinceStartup + 30;
            while (board.IsRestoringGeometry && EditorApplication.timeSinceStartup < deadline) yield return null;
            Check(report, "real saved wool finishes without losing new stitches", !board.IsRestoringGeometry &&
                board.UsesArtworkReveal && board.GetFilledIndices().Length == board.FilledCount);
            viewport.Fit();
            captured = false;
            board.StartCoroutine(CaptureFrame(Path.Combine(captureFolder, "restored-wool.png"), () => captured = true));
            while (!captured) yield return null;
            var back = fixture.GetComponentsInChildren<Button>().First(x => x.name == "BackHome");
            Click(RectTransformUtility.WorldToScreenPoint(null, back.transform.position));
            Check(report, "return saves complete logical progress", left && new LocalProgressStore(path).Get(level.levelId).filledCells == board.FilledCount);
            fixture.SetActive(false); UnityEngine.Object.Destroy(fixture); fixture = null;
            yield return null;
            foreach (var suffix in new[] { "", ".tmp", ".bak" }) if (File.Exists(path + suffix)) File.Delete(path + suffix);
        }

        private static IEnumerator CaptureFrame(string path, Action complete)
        {
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(path, texture.EncodeToPNG()); UnityEngine.Object.Destroy(texture);
            complete();
        }

        private static void Click(Vector2 point)
        {
            Canvas.ForceUpdateCanvases();
            var data = new PointerEventData(EventSystem.current) { position = point, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(data, hits);
            if (hits.Count == 0) throw new Exception("No UI raycast at " + point);
            data.pointerCurrentRaycast = hits[0]; data.pressPosition = point;
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, ExecuteEvents.pointerClickHandler);
        }
        private static void Check(Report report, string name, bool passed)
        {
            if (!passed) throw new Exception("Level loading check failed: " + name);
            report.checks.Add(name);
        }
    }
}
