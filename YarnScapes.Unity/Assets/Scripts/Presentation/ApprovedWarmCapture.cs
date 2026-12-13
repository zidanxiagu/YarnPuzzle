using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using WeaveKit.Unity;
using YarnScapes.Core;
using YarnScapes.Infrastructure;
using YarnScapes.Presentation.Blueprint;

namespace YarnScapes.Presentation
{
    // Opt-in capture of Bootstrap's real controls and board, using a separate save per launch.
    public sealed partial class ApprovedWarmCapture : MonoBehaviour
    {
        private const string Sunflower = "level_90000006";
        private static readonly string Output = ReadOutput();
        internal static readonly string SaveDirectory = Output == null ? null :
            Path.Combine(Output, ".fixture-" + Guid.NewGuid().ToString("N"));
        internal static DateTime Today => Output == null ? DateTime.Today : new DateTime(2026, 12, B2Review ? 13 : 12);
        private static readonly Vector2Int[] Sizes = {
            new Vector2Int(360,800), new Vector2Int(376,668), new Vector2Int(390,844),
            new Vector2Int(576,768), new Vector2Int(700,740)
        };
        private YarnScapesApp app;

        private static string ReadOutput()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "--approved-warm-output");
            return index >= 0 && index + 1 < args.Length ? Path.GetFullPath(args[index + 1]) : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            if (Output != null) new GameObject(nameof(ApprovedWarmCapture)).AddComponent<ApprovedWarmCapture>();
        }

        private IEnumerator Start()
        {
            var steps = new Stack<IEnumerator>();
            steps.Push(Run());
            while (steps.Count > 0)
            {
                object current;
                try
                {
                    var step = steps.Peek();
                    if (!step.MoveNext()) { steps.Pop(); continue; }
                    current = step.Current;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    Application.Quit(2);
                    yield break;
                }
                if (current is IEnumerator nested) steps.Push(nested);
                else yield return current;
            }
            Debug.Log("Approved warm capture completed.");
            Application.Quit(0);
        }

        private IEnumerator Run()
        {
            if (SceneManager.GetActiveScene().name != "Bootstrap" || Application.isEditor ||
                FrameworkAcceptanceCapture.OutputDirectory != null || ThemeAcceptanceCapture.OutputDirectory != null)
                throw new InvalidOperationException("Run in a standalone Bootstrap player with only --approved-warm-output.");
            Directory.CreateDirectory(Output);
            if (Directory.EnumerateFiles(Output, "*.png").Any() || Directory.EnumerateFiles(Output, "*.json").Any())
                throw new IOException("Use a fresh capture output directory.");
            yield return Await(() => GameObject.Find("TabLibrary") != null, "library startup");
            app = FindObjectOfType<YarnScapesApp>();
#if UNITY_STANDALONE
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--b2-feedback") >= 0)
            {
                yield return RunFeedbackFilm();
                yield break;
            }
#endif
            if (B2Review)
            {
                yield return RunB2Review();
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--warm-interaction-film") >= 0)
            {
                yield return RunMotionReview();
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--warm-motion-review")>=0)
            {
                yield return RunButtonMotionReview();
                yield break;
            }
            if (SpoolReview)
            {
                yield return RunSpoolReview();
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--warm-replay-review") >= 0)
            {
                yield return RunReplayReview();
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--warm-game-review") >= 0)
            {
                yield return RunGameReview();
                yield break;
            }
            var levels = new ResourcesLevelRepository();
            Seed(levels.Load("level_90000003"), true);
            Seed(levels.Load("level_90000002"), false);
            Seed(levels.Load(Sunflower), false);

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--warm-library-review") >= 0)
            {
                yield return RunLibraryReview();
                yield break;
            }

            foreach (var size in Sizes)
            {
                int width = size.x * 2, height = size.y * 2;
                Screen.SetResolution(width, height, FullScreenMode.Windowed);
                yield return Await(() => Screen.width == width && Screen.height == height, "resolution " + width + "x" + height);
                app.ShowHome(HomeTab.Library);
                yield return Capture("library", size);
                yield return UseVisible("TabDaily");
                yield return Capture("daily", size);
                yield return UseVisible("TabMy");
                yield return UseVisible("MyCompleted");
                yield return Capture("collection", size);
                yield return UseVisible("TabLibrary");
                yield return UseVisible("ContinueLast");
                yield return Await(() => GameObject.Find("Color_4") != null, "playable board");
                yield return UseVisible("Color_4");
                yield return Capture("weave", size);
                yield return UseVisible("BackHome");
                yield return null;
            }
        }

        private static IEnumerator Await(Func<bool> ready, string operation)
        {
            float end = Time.realtimeSinceStartup + 20;
            while (!ready())
            {
                if (Time.realtimeSinceStartup > end)
                    throw new TimeoutException(operation + " timed out at " + Screen.width + "x" + Screen.height);
                yield return null;
            }
        }

        private void Seed(LevelDefinition level, bool complete)
        {
            var valid = Enumerable.Range(0, level.cells.Length).Where(i => level.cells[i] >= 0 && level.cells[i] != level.emptyCellValue).ToArray();
            int[] filled = valid;
            if (!complete)
            {
                var foreground = valid.Where(i => level.cells[i] != level.backgroundColorIndex).ToArray();
                filled = foreground.OrderBy(i => PatternDistance(i, level.width, level.height)).Take(foreground.Length / 3).OrderBy(i => i).ToArray();
            }
            app.Progress.SaveLevel(level, filled.Length, complete, filled);
            if (app.Progress.LastError != null || !app.Progress.Get(level.levelId).filledIndices.SequenceEqual(filled))
                throw new IOException("Could not seed isolated progress for " + level.levelId);
        }

        private static float PatternDistance(int index, int width, int height)
        {
            var uv = new Vector2((index % width + .5f) / width, (index / width + .5f) / height);
            float distance = Mathf.Min(Vector2.Distance(uv, new Vector2(.3f,.32f)), 1.3f * Vector2.Distance(uv, new Vector2(.72f,.71f)));
            return distance + (index % 19 == 7 ? -.4f : 0);
        }

        private static IEnumerator Settled() => Await(() => !WarmTransitions.Busy, "native transition to finish");

        private static string Label(string name) => GameObject.Find(name)?.GetComponent<Text>()?.text ?? "";

        private State Observe(string page)
        {
            var state = new State {
                screen = app.ScreenState.ToString(), tab = app.Tab.ToString(),
                currentLevel = app.CurrentLevelId, listed = app.ListedPlayableCount,
                controls = GameObject.FindObjectsOfType<Button>().Where(b => b.IsInteractable())
                    .Select(b => b.name).OrderBy(id => id, StringComparer.Ordinal).ToArray(),
                savedLevels = app.Progress.Records.Length, musicEnabled = app.Progress.Settings.musicEnabled,
                soundEnabled = app.Progress.Settings.soundEnabled, noticesSaveError = app.Progress.LastError != null
            };
            switch (page.StartsWith("grid-", StringComparison.Ordinal) ? "weave" : page)
            {
                case "startup":
                    state.title=Label("BrandName");
                    break;
                case "complete":
                case "finished-now":
                case "replay-confirm":
                    var record = app.Progress.Get(app.CurrentLevelId);
                    state.title = YarnScapesApp.ArtworkTitle(app.Repository.Find(app.CurrentLevelId));
                    state.category = Label("PieceCategory");
                    state.filled = record?.filledCells ?? 0;
                    state.total = record?.totalCells ?? 0;
                    break;
                case "first":
                case "nature":
                case "animals":
                case "new":
                case "library":
                    state.category = app.CategoryName;
                    var libraryCanvas = GameObject.Find("WarmLibraryCanvas");
                    if (libraryCanvas)
                    {
                        state.libraryRoot = libraryCanvas.name;
                        state.regularHeading = "Rubik Regular";
                        state.semiboldHeading = "Rubik Bold";
                        state.nativeHeadingLayers = libraryCanvas.GetComponentsInChildren<RawImage>()
                            .Count(layer => layer.GetType().Name == "WarmPreviewHeadingInk" && layer.enabled && layer.texture);
                    }
                    state.resumeTitle = Label("resume-title");
                    state.progressPercent = ParseInt(Label("resume-percent").TrimEnd('%'));
                    break;
                case "calendar":
                case "daily":
                    state.status = Label("DailyStatus");
                    state.month = app.DisplayedDailyMonth;
                    state.empty = app.ScreenState == AppScreen.Home && app.Tab == HomeTab.Daily &&
                        app.ListedPlayableCount == 0;
                    break;
                case "collection-empty":
                case "collection-ongoing":
                case "collection":
                    state.group = app.ShowingCompleted ? "completed" : "in-progress";
                    state.summary = Label("summary");
                    state.completedCount = app.ShowingCompleted ? app.ListedPlayableCount : 0;
                    break;
                case "game-settings":
                case "save-error":
                case "spools":
                case "dense-spools":
                case "long-title-weave":
                case "pinch":
                case "kitten":
                case "weave":
                    var board = FindObjectOfType<PixelBoardRenderer>();
                    state.levelId = app.CurrentLevelId;
                    string title = YarnScapesApp.ArtworkTitle(app.Repository.Find(state.levelId));
                    state.title = FindObjectsOfType<Text>().FirstOrDefault(label => label.text == title)?.text ?? "";
                    state.progressPercent = ParseInt(Label("StitchedPercent").TrimEnd('%'));
                    state.filled = board.FilledCount;
                    state.total = board.TotalCount;
                    state.selectedSpool = board.SelectedColor + 1;
                    state.filledIndicesSha256 = Sha256(System.Text.Encoding.UTF8.GetBytes(string.Join(",", board.GetFilledIndices())));
                    break;
            }
            return state;
        }

        private static int ParseInt(string input) =>
            int.TryParse(input, NumberStyles.None, CultureInfo.InvariantCulture, out int count) ? count : -1;

        private static void VerifyFooterCaptions(HomeTab selected)
        {
            foreach (HomeTab tab in Enum.GetValues(typeof(HomeTab)))
            {
                var button = GameObject.Find("Tab" + tab)?.GetComponent<Button>();
                var label = button ? button.GetComponentInChildren<Text>() : null;
                var mesh = label ? label.canvasRenderer.GetMesh() : null;
                Color32 expectedColor = B2UI.C(tab == selected ? "#216C48" : "#516358");
                var face = WarmLibraryFonts.PageRubik(tab == selected ? 700 : 500);
                if (!face || !label || !mesh || label.font != face || label.fontStyle != FontStyle.Normal ||
                    !Mathf.Approximately(label.fontSize * label.rectTransform.localScale.x, 13.5f) ||
                    !((Color32)label.color).Equals(expectedColor) || mesh.vertexCount != 4 * label.text.Length)
                    throw new InvalidOperationException("Navigation font, color or glyph count for " + tab);
                var rect = label.rectTransform.rect;
                var ink = mesh.bounds;
                if (ink.min.x < rect.xMin - .01f || ink.max.x > rect.xMax + .01f ||
                    ink.min.y < rect.yMin - .01f || ink.max.y > rect.yMax + .01f)
                    throw new InvalidOperationException("Navigation caption exceeds its bounds for " + tab);
            }
        }

        private IEnumerator Capture(string page, Vector2Int size)
        {
            yield return null;
            yield return Settled();
            if (page != "startup") yield return new WaitForSecondsRealtime(.25f);
            Canvas.ForceUpdateCanvases();
            yield return new WaitForEndOfFrame();
            if (page == "library" || page == "daily" || page == "collection" || page == "collection-ongoing")
                VerifyFooterCaptions(app.Tab);
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            byte[] png;
            try
            {
                if (tex.width != size.x * 2 || tex.height != size.y * 2)
                    throw new InvalidOperationException("Unexpected frame size " + tex.width + "x" + tex.height);
                png = tex.EncodeToPNG();
            }
            finally { Destroy(tex); }
            var metadata = new Frame {
                fixtureId = B2Review ? "b2-" + page : page == "dense-spools" || page.StartsWith("long-title-",StringComparison.Ordinal) ? "isolated-12-color-sunflower" :
                    page == "spools" ? "empty-sunflower-spool-audit" :
                    page == "collection-empty" || page == "startup" ? "warm-empty-store-v1" :
                    page == "save-error" ? "warm-stitch-and-save-failure-v1" :
                    page == "finished-now" ? "warm-last-camera-stitch-v1" : "warm-sunflower-240-v1",
                page = page, logicalWidth = size.x, logicalHeight = size.y,
                pixelWidth = Screen.width, pixelHeight = Screen.height, sha256 = Sha256(png),
                referenceOverlayVisible = FindObjectOfType<UIBlueprintView>() != null,
                state = Observe(page), scene = SceneManager.GetActiveScene().name,
                unityVersion = Application.unityVersion, buildGUID = Application.buildGUID,
                safeArea = Screen.safeArea, graphicsDevice = SystemInfo.graphicsDeviceName, developmentBuild=Debug.isDebugBuild, localFontPreviewBuild=LocalFontPreviewBuild
            };
            if (metadata.referenceOverlayVisible) throw new InvalidOperationException("Blueprint is active.");
            string stem = Path.Combine(Output, page + "-" + size.x);
            File.WriteAllBytes(stem + ".png", png);
            File.WriteAllText(stem + ".json", JsonUtility.ToJson(metadata, true));
            if(ControlPolishReview) SaveControlBounds(stem,metadata);
            if (TypeReview || SpoolReview) SaveTypeObservations(stem,metadata);
            Debug.Log("Captured " + stem);
        }

        private static string Sha256(byte[] bytes)
        {
            using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        [Serializable] private sealed class Frame
        {
            public string source = "unity-bootstrap", fixtureId = "warm-sunflower-240-v1";
            public string captureMethod = "ScreenCapture.CaptureScreenshotAsTexture";
            public string page, sha256, unityVersion, buildGUID, scene, graphicsDevice;
            public int dpr = 2, logicalWidth, logicalHeight, pixelWidth, pixelHeight;
            public bool referenceOverlayVisible, developmentBuild, localFontPreviewBuild;
            public Rect safeArea;
            public State state;
        }

        [Serializable] private sealed class State
        {
            public string category, resumeTitle, status, month, group, summary, title, levelId, filledIndicesSha256;
            public int progressPercent, completedCount, filled, total, selectedSpool;
            public bool empty;
            public string libraryRoot, regularHeading, semiboldHeading, screen, tab, currentLevel;
            public string[] controls;
            public int listed, savedLevels;
            public bool musicEnabled, soundEnabled, noticesSaveError;
            public int nativeHeadingLayers;
        }
    }
}
