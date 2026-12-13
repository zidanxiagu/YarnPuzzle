using WeaveKit.Unity;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YarnScapes.Core;
using YarnScapes.Infrastructure;

namespace YarnScapes.Presentation
{
    // Opt-in player acceptance uses the same UGUI raycasts and event handlers as
    // pointer input. It never reads or writes the user's saved progress.
    public sealed class RuntimeAcceptanceCapture : MonoBehaviour
    {
        private string outputDirectory;
        private readonly Report report = new Report();
        private PixelBoardRenderer board;
        private BoardViewportInput viewport;
        private LevelDefinition definition;
        private string progressPath, progressBefore;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] != "--acceptance-output") continue;
                var capture = new GameObject("AcceptanceCapture").AddComponent<RuntimeAcceptanceCapture>();
                capture.outputDirectory = Path.GetFullPath(args[i + 1]);
                return;
            }
        }
        private IEnumerator Start()
        {
            Application.logMessageReceived += OnLog;
            Directory.CreateDirectory(outputDirectory);
            progressPath = Path.Combine(Application.persistentDataPath, "yarnscapes_progress.json");
            progressBefore = File.Exists(progressPath) ? File.ReadAllText(progressPath) : null;
            yield return new WaitForSecondsRealtime(2);
            Canvas.ForceUpdateCanvases();
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--wool-swatch")>=0)
            {
                yield return CaptureWoolSwatch();
                WriteReport();Application.Quit(report.failed==0?0:2);yield break;
            }
            board = FindObjectOfType<PixelBoardRenderer>();
            viewport = FindObjectOfType<BoardViewportInput>();
            Check("runtime_started", board != null && viewport != null);
            var repository = new ResourcesLevelRepository();
            var id = board.UsesArtworkReveal ? board.ArtworkView.Artwork.name : repository.LoadCatalog()[0].levelId;
            definition = repository.Load(id);
            Check("reference_yarn_material_loaded", board.UsesReferenceYarnMaterial);
            var knitted = board.UsesArtworkReveal && board.ArtworkView.GetComponent<RawImage>()
                .materialForRendering.shader.name == "WeaveKit/UI/KnittedArtwork";
            var plushDiagnostic = board.GetComponent<PlushYarnBoard>();
            if (board.UsesArtworkReveal)
                Check("approved_board_knits_its_level_art", knitted && board.ArtworkView.Artwork.name == definition.levelId);
            else
                Check("plush_3d_geometry_active", board.UsesPlushGeometry && plushDiagnostic != null);
            var stageArg=AppearanceStage();
            if(plushDiagnostic!=null)
            {
                plushDiagnostic.SetAppearanceStage(stageArg);
                plushDiagnostic.SetNeutralDiagnostic(Array.IndexOf(Environment.GetCommandLineArgs(),"--neutral-material")>=0);
            }
            report.screenWidth = Screen.width; report.screenHeight = Screen.height;
            report.paintableCells = board.TotalCount;
            var paletteMatches=true;
            var distinctDyes=new HashSet<string>();
            for(var k=0;k<definition.palette.Length;k++)
            {
                var dye=board.GetColor(k);
                report.displayPalette.Add("#"+ColorUtility.ToHtmlStringRGB(dye));
                distinctDyes.Add(ColorUtility.ToHtmlStringRGB(dye));
                var spool = GameObject.Find("Color_" + (k + 1)).GetComponentInChildren<WoundSpoolGraphic>();
                paletteMatches &= spool != null && SameRgb(spool.material.GetColor("_Dye"), dye);
                if (!knitted) paletteMatches &= plushDiagnostic != null && SameRgb(plushDiagnostic.BedDye(k), dye);
            }
            Check(knitted ? "spools_match_knitting_yarn_palette" : "spool_and_bed_use_display_palette", paletteMatches);
            Check("display_dyes_remain_distinct",distinctDyes.Count==definition.palette.Length);
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--material-preview")>=0)
            {
                // Rendering fixture only. This is never counted as a played level.
                report.method="Material rendering fixture via RestoreProgress; no gameplay coverage";
                var indices=new List<int>();
                for(var j=0;j<definition.cells.Length;j++) if(definition.cells[j]>=0) indices.Add(j);
                board.RestoreProgress(indices.ToArray());
                viewport.Fit();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame(); Capture("06_finished_art.png");
                viewport.ZoomAt(3.2f,Center(board.Rect));
                yield return new WaitForEndOfFrame(); Capture("07_yarn_material_closeup.png");
                if (knitted)
                {
                    var stitched = 0;
                    foreach (var pixel in board.ArtworkView.ProgressTexture.GetPixels32())
                        if (pixel.r == 255 && pixel.b == 255) stitched++;
                    Check("preview_restores_all_paintable_stitches", stitched == board.TotalCount);
                }
                else if (plushDiagnostic != null)
                {
                    plushDiagnostic.SaveGeometryProof(Path.Combine(outputDirectory,"08_geometry_oblique.png"));
                    plushDiagnostic.SaveGeometryProof(Path.Combine(outputDirectory,"10_fiber_edge.png"),new Vector2(-18,7),2);
                    plushDiagnostic.SaveGeometryProof(Path.Combine(outputDirectory,"11_outer_edge.png"),new Vector2(-20,5.5f),2);
                    report.plushVertices=plushDiagnostic.VertexCount;
                    report.boundaryFibers=plushDiagnostic.BoundaryFiberCount;
                    report.stitchVariation=plushDiagnostic.MaxStitchVariation;
                    report.stitchesPerCell=plushDiagnostic.StitchesPerCell;
                    RecordGeometryMetrics(plushDiagnostic);
                }
                WriteReport();Application.Quit(report.failed==0?0:2);yield break;
            }
            yield return new WaitForEndOfFrame(); Capture("01_fit.png");
            var center = Center((RectTransform)viewport.transform);
            Check("wheel_zoom_in", ScrollBoard(viewport, 5) && viewport.Zoom > 1 && viewport.NumbersVisible);
            var zoomed = viewport.Zoom;
            Check("wheel_zoom_out", ScrollBoard(viewport, -1) && viewport.Zoom < zoomed);
            var oldPan = viewport.Pan;
            var drag = Pointer(center);
            Dispatch(drag, ExecuteEvents.pointerDownHandler);
            Dispatch(drag, ExecuteEvents.beginDragHandler);
            drag.delta = new Vector2(-45, -55); drag.position += drag.delta;
            Dispatch(drag, ExecuteEvents.dragHandler);
            Dispatch(drag, ExecuteEvents.endDragHandler);
            Dispatch(drag, ExecuteEvents.pointerClickHandler);
            Check("drag_pan", Vector2.Distance(viewport.Pan, oldPan) > 1);
            Check("drag_does_not_fill", board.FilledCount == 0);
            Check("wheel_returns_to_full_artwork", ScrollBoard(viewport, -20) &&
                Mathf.Approximately(viewport.Zoom, 1) && viewport.Pan.sqrMagnitude < .01f);
            Click(center, 2);
            Check("double_tap_zooms_in", viewport.Zoom > 1 && viewport.NumbersVisible);
            Click(center, 2);
            Check("double_tap_restores_overview", Mathf.Approximately(viewport.Zoom, 1) && viewport.Pan.sqrMagnitude < .01f);
            // Reach every spool through its ScrollRect, then raycast its visible centre.
            var palette = GameObject.Find("Palette").GetComponent<ScrollRect>();
            var allSpools = true;
            for (var i = 0; i < definition.palette.Length; i++)
            {
                palette.horizontalNormalizedPosition = i / (float)(definition.palette.Length - 1);
                Canvas.ForceUpdateCanvases();
                var hit = Click(Center(GameObject.Find("Color_" + (i + 1)).GetComponent<RectTransform>()));
                allSpools &= hit && board.SelectedColor == i;
                yield return null;
            }
            Check("all_spools_select_via_raycast", allSpools);
            palette.horizontalNormalizedPosition = 0;
            Canvas.ForceUpdateCanvases();
            var seed = board.FindUnfilled(0);
            viewport.ZoomAt(2.25f, RectTransformUtility.WorldToScreenPoint(null, board.CellWorldPosition(seed)));
            var selectionZoom = viewport.Zoom;
            var selectionPan = viewport.Pan;
            Click(Center(GameObject.Find("Color_1").GetComponent<RectTransform>()));
            yield return new WaitForEndOfFrame();
            Check("spool_selection_preserves_player_view", board.SelectedColor == 0 && Mathf.Approximately(viewport.Zoom, selectionZoom) &&
                Vector2.Distance(viewport.Pan, selectionPan) < .01f);
            Capture("02_selected_zoom.png");
            var expected = Connected(seed, 0);
            Check("wrong_color_rejected", !board.TryFill(seed, 1) && board.FilledCount == 0);
            var correctPoint = RectTransformUtility.WorldToScreenPoint(null, board.CellWorldPosition(seed));
            Check("cell_pointer_hit", Click(correctPoint));
            var selectedDuringFill = board.SelectedColor;
            Click(Center(GameObject.Find("Color_2").GetComponent<RectTransform>()));
            Check("other_spools_locked_during_weaving", board.SelectedColor == selectedDuringFill &&
                board.ActiveRouteCount == 1 && !GameObject.Find("Color_2").GetComponent<Button>().interactable);
            yield return new WaitForSecondsRealtime(.18f);
            var threadGraphic = FindObjectsOfType<YarnThreadGraphic>().FirstOrDefault(t => t.IsVisible);
            Check("thread_visible_during_fill", threadGraphic != null);
            Check("thread_matches_its_originating_spool", threadGraphic != null && SameRgb(threadGraphic.color, board.GetColor(selectedDuringFill)));
            yield return new WaitForEndOfFrame(); Capture("03_thread_in_progress.png");
            var threadRenderer = threadGraphic.GetComponent<CanvasRenderer>();
            var threadMesh = threadRenderer == null ? null : threadRenderer.GetMesh();
            Check("thread_has_uploaded_visible_mesh", threadRenderer != null && !threadRenderer.cull && threadRenderer.GetAlpha() > .05f
                && threadRenderer.materialCount > 0 && threadMesh != null && threadMesh.vertexCount > 0);
            var tipImage = threadGraphic.transform.Find("ThreadTip").GetComponent<Image>();
            if (knitted) Check("knitting_thread_ends_at_a_tapestry_needle", tipImage is StitchNeedleTip);
            var tipRenderer = tipImage.GetComponent<CanvasRenderer>();
            var tipMesh = tipRenderer == null ? null : tipRenderer.GetMesh();
            Check("thread_tip_has_uploaded_visible_mesh", tipImage.isActiveAndEnabled && tipImage.color.a > .05f
                && tipRenderer != null && !tipRenderer.cull && tipRenderer.GetAlpha() > .05f && tipMesh != null && tipMesh.vertexCount > 0);
            while (board.IsFilling) yield return null;
            report.firstRegionExpected = expected; report.firstRegionActual = board.FilledCount;
            Check("connected_region_count", board.FilledCount == expected && expected > 1);
            yield return new WaitForEndOfFrame(); Capture("04_region_filled.png");
            // Complete all remaining regions by raycasting spools and cells, with
            // no direct RestoreProgress or TryFill for successful fill operations.
            viewport.Fit();
            var regionCount = 1;
            float finalZoom = 1f;
            Vector2 finalPan = Vector2.zero;
            var smoke = Array.IndexOf(Environment.GetCommandLineArgs(), "--acceptance-smoke") >= 0;
            for (var color = 0; color < definition.palette.Length && !smoke; color++)
            {
                var safety = definition.cells.Length;
                while (board.Remaining(color) > 0 && safety-- > 0)
                {
                    palette.horizontalNormalizedPosition = color / (float)(definition.palette.Length - 1);
                    Canvas.ForceUpdateCanvases();
                    Click(Center(GameObject.Find("Color_" + (color + 1)).GetComponent<RectTransform>()));
                    var index = board.FindUnfilled(color);
                    var previousCount = board.FilledCount;
                    var componentSize = Connected(index, color);
                    if (previousCount + componentSize == board.TotalCount)
                    {
                        var anchor = RectTransformUtility.WorldToScreenPoint(null, board.CellWorldPosition(index));
                        if (Vector2.Distance(anchor, center) < 8f) anchor += new Vector2(16f, -12f);
                        viewport.ZoomAt(3.2f, anchor);
                        finalZoom = viewport.Zoom;
                        finalPan = viewport.Pan;
                    }
                    var started = Click(RectTransformUtility.WorldToScreenPoint(null, board.CellWorldPosition(index)));
                    if (!started || !board.IsFilling) { Check("region_click_starts_" + regionCount, false); break; }
                    while (board.IsFilling) yield return null;
                    Check("region_count_" + regionCount, board.FilledCount - previousCount == componentSize);
                    regionCount++;
                    if (regionCount % 8 == 0) WriteReport();
                }
            }
            report.regionsPlayed = regionCount;
            report.filledCells = board.FilledCount;
            report.fullPlaythrough = !smoke;
            if (!smoke)
            {
            Check("full_level_completed_by_pointer_events", board.FilledCount == board.TotalCount);
            yield return VerifyCompletionReturn(viewport, finalZoom, finalPan, () => GameObject.Find("CompletionOverlay") != null,
                definition.completionDelaySeconds + 4f, Check);
            yield return new WaitForEndOfFrame(); Capture("05_completion.png");
            var overlay = GameObject.Find("CompletionOverlay");
            if (overlay != null) Click(Center(overlay.GetComponentInChildren<Button>().GetComponent<RectTransform>()));
            yield return new WaitForSecondsRealtime(.8f);
            viewport.Fit();
            yield return new WaitForEndOfFrame(); Capture("06_finished_art.png");
            viewport.ZoomAt(3.2f, Center(board.Rect));
            yield return new WaitForEndOfFrame(); Capture("07_yarn_material_closeup.png");
            var plush = FindObjectOfType<PlushYarnBoard>();
            if (plush != null)
            {
                Check("geometry_contact_shadow_field_active",plush.HasContactShadows);
                Check("soft_fiber_coat_active", plush.HasSoftFiberCoat);
                Check("neighbor_aware_recessed_bed_active",plush.HasRecessedBed);
                report.plushVertices = plush.VertexCount;
                report.boundaryFibers=plush.BoundaryFiberCount;
                report.stitchVariation=plush.MaxStitchVariation;
                report.stitchesPerCell=plush.StitchesPerCell;
                RecordGeometryMetrics(plush);
                Check("geometry_cells_match_progress", plush.CellCount == board.FilledCount);
                plush.SaveGeometryProof(Path.Combine(outputDirectory,"08_geometry_oblique.png"));
                plush.SaveGeometryProof(Path.Combine(outputDirectory,"10_fiber_edge.png"),new Vector2(-18,7),2);
                plush.SaveGeometryProof(Path.Combine(outputDirectory,"11_outer_edge.png"),new Vector2(-20,5.5f),2);
                plush.SaveHeightDiagnostic(Path.Combine(outputDirectory,"13_geometry_height.png"));
            }
            viewport.Fit();
            }
            // Empty-board material fixture, retained for comparison with the initial render.
            // The navigation suite verifies the player's automatic save and resume.
            var threads = FindObjectsOfType<YarnThreadGraphic>();
            var fadeDeadline = Time.realtimeSinceStartup + 2f;
            while (threads.Any(t => t.IsVisible) && Time.realtimeSinceStartup < fadeDeadline) yield return null;
            Check("finished_threads_fade", threads.All(t => !t.IsVisible));
            board.ResetBoard();
            board.SelectColor(0);
            viewport.Fit();
            yield return new WaitForEndOfFrame(); Capture("09_reset.png");
            Check("fixture_clears_board", board.FilledCount == 0 && !board.IsFilling);
            var resetPlush = FindObjectOfType<PlushYarnBoard>();
            Check("reset_clears_geometry", resetPlush == null || resetPlush.CellCount == 0);
            if(!smoke && resetPlush!=null)
            {
                // Saved-load order differs from the pointer-play order. Compare
                // the raw material camera afterwards, without altering storage.
                var restore=new List<int>();
                for(var j=0;j<definition.cells.Length;j++)if(definition.cells[j]>=0)restore.Add(j);
                board.RestoreProgress(restore.ToArray());
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                Check("restored_geometry_matches_count",resetPlush.CellCount==report.filledCells);
                // Match the target resolution used for the first proof.
                viewport.ZoomAt(3.2f,Center(board.Rect));
                yield return new WaitForEndOfFrame();
                resetPlush.SaveGeometryProof(Path.Combine(outputDirectory,"12_restored_geometry.png"));
            }
            Check("progress_file_unchanged", progressBefore == (File.Exists(progressPath) ? File.ReadAllText(progressPath) : null));
            WriteReport();
            Debug.Log("INTERACTION_ACCEPTANCE " + (report.failed == 0 ? "PASS" : "FAIL") + " checks=" + report.checks.Count + " filled=" + report.filledCells);
            Application.Quit(report.failed == 0 ? 0 : 2);
        }
        private static int AppearanceStage()
        {
            var args=Environment.GetCommandLineArgs();
            for(var i=0;i+1<args.Length;i++) if(args[i]=="--appearance-stage" && int.TryParse(args[i+1],out var value)) return Mathf.Clamp(value,0,3);
            return 3;
        }
        private static bool SameRgb(Color a,Color b)
        {return Mathf.Abs(a.r-b.r)<.006f && Mathf.Abs(a.g-b.g)<.006f && Mathf.Abs(a.b-b.b)<.006f;}
        private IEnumerator CaptureWoolSwatch()
        {
            report.method="Deterministic 12x12 neutral wool swatch; appearance diagnostics only, no gameplay coverage";
            var fixture=new LevelDefinition{levelId="wool-swatch",width=12,height=12,
                palette=new[]{new RgbaColor{r=.52f,g=.52f,b=.52f},new RgbaColor{r=.36f,g=.36f,b=.36f}},cells=new int[144]};
            for(var y=0;y<12;y++)for(var x=0;x<12;x++)
                fixture.cells[y*12+x]=(x<2||x>9||y<2||y>9||(x>7&&y<4))?-1:(x>=6&&y>=6?1:0);
            var swatchObject=new GameObject("NeutralWoolSwatch",typeof(RectTransform));
            var swatch=swatchObject.AddComponent<PlushYarnBoard>();
            Check("swatch_initializes",swatch.Initialize(YarnScapesComposition.Grid(fixture), YarnScapesComposition.Palette(fixture), YarnScapesComposition.WoolAssets()));
            swatch.SetNeutralDiagnostic(true);
            for(var j=0;j<fixture.cells.Length;j++)if(fixture.cells[j]>=0)swatch.Fill(j,false);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            for(var step=0;step<=3;step++)
            {
                swatch.SetAppearanceStage(step);
                swatch.SaveFrontProof(Path.Combine(outputDirectory,"stage"+step+"_fit.png"),6,96);
                swatch.SaveFrontProof(Path.Combine(outputDirectory,"stage"+step+"_normal.png"),6,312);
                swatch.SaveFrontProof(Path.Combine(outputDirectory,"stage"+step+"_close.png"),2.4f,960);
                if(step==3)swatch.SaveHeightDiagnostic(Path.Combine(outputDirectory,"geometry_height.png"));
            }
            Check("swatch_contact_field_allocated",swatch.HasContactShadows);
            report.plushVertices=swatch.VertexCount;report.stitchesPerCell=swatch.StitchesPerCell;
            Destroy(swatchObject);
        }
        // Begin on the last committed stitch. The fixture's result may be a game callback or the actual overlay.
        public static IEnumerator VerifyCompletionReturn(BoardViewportInput viewport, float startZoom, Vector2 startPan,
            Func<bool> resultVisible, float timeout, Action<string, bool> check)
        {
            float previousZoom = startZoom, previousPan = startPan.magnitude;
            float firstMidZoom = 0, firstMidPan = 0;
            bool smoothReturn = false, neverReversed = true, fitBeforeResult = false;
            float deadline = Time.realtimeSinceStartup + timeout;
            while (!resultVisible() && viewport != null && Time.realtimeSinceStartup < deadline)
            {
                float zoom = viewport.Zoom, pan = viewport.Pan.magnitude;
                neverReversed &= zoom <= previousZoom + .002f && pan <= previousPan + .1f;
                previousZoom = zoom; previousPan = pan;
                if (zoom > 1.01f && zoom < startZoom - .01f && pan > .1f && pan < startPan.magnitude - .1f)
                {
                    if (firstMidZoom == 0) { firstMidZoom = zoom; firstMidPan = pan; }
                    else if (zoom < firstMidZoom - .01f && pan < firstMidPan - .1f) smoothReturn = true;
                }
                if (Mathf.Abs(zoom - 1f) <= .001f && pan <= .02f) fitBeforeResult = true;
                yield return new WaitForEndOfFrame();
            }
            check("last_stitch_returns_through_intermediate_views", startZoom > 1.1f && startPan.magnitude > 1 && smoothReturn && neverReversed);
            check("completion_presented_after_centered_fit", fitBeforeResult && resultVisible());
        }

        private int Connected(int seed, int color)
        {
            var done = new HashSet<int>(board.GetFilledIndices());
            var found = new HashSet<int> { seed };
            var queue = new Queue<int>(); queue.Enqueue(seed);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    var x = current % definition.width + dx; var y = current / definition.width + dy;
                    if (x < 0 || y < 0 || x >= definition.width || y >= definition.height) continue;
                    var next = y * definition.width + x;
                    if (definition.cells[next] == color && !done.Contains(next) && found.Add(next)) queue.Enqueue(next);
                }
            }
            return found.Count;
        }
        private void RecordGeometryMetrics(PlushYarnBoard plush)
        {
            report.geometryGenerationMilliseconds=plush.GenerationMilliseconds;
            report.meshUploadMilliseconds=plush.UploadMilliseconds;
            report.renderTextureWidth=plush.RenderTargetWidth;
            report.managedHeapBytesBeforeCollection=GC.GetTotalMemory(false);
            // Acceptance-only collection separates live data from the temporary
            // geometry lists freed when a completed chunk is uploaded.
            report.managedHeapBytes=GC.GetTotalMemory(true);
            report.unityAllocatedBytes=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            report.graphicsDevice=SystemInfo.graphicsDeviceName;
            report.graphicsApi=SystemInfo.graphicsDeviceType.ToString();
        }
        private static PointerEventData Pointer(Vector2 point)
        {
            var e = new PointerEventData(EventSystem.current) { position = point, pressPosition = point, button = PointerEventData.InputButton.Left, clickCount = 1 };
            var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(e, hits);
            if (hits.Count > 0) e.pointerCurrentRaycast = e.pointerPressRaycast = hits[0];
            return e;
        }
        public static bool ScrollBoard(BoardViewportInput target, float steps)
        {
            var e = Pointer(Center((RectTransform)target.transform));
            var hit = e.pointerCurrentRaycast.gameObject;
            if (hit == null || ExecuteEvents.GetEventHandler<IScrollHandler>(hit) != target.gameObject) return false;
            e.scrollDelta = Vector2.up * steps;
            return Dispatch(e, ExecuteEvents.scrollHandler);
        }
        private bool Click(Vector2 point, int clickCount = 1)
        {
            var e = Pointer(point);
            e.clickCount = clickCount;
            Dispatch(e, ExecuteEvents.pointerDownHandler);
            Dispatch(e, ExecuteEvents.pointerUpHandler);
            return Dispatch(e, ExecuteEvents.pointerClickHandler);
        }
        private static bool Dispatch<T>(PointerEventData e, ExecuteEvents.EventFunction<T> handler) where T : IEventSystemHandler
        {
            var hit = e.pointerCurrentRaycast.gameObject;
            return hit != null && ExecuteEvents.ExecuteHierarchy(hit, e, handler) != null;
        }
        private static Vector2 Center(RectTransform rect) => RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
        private void Check(string name, bool pass)
        {
            report.checks.Add(new CheckResult { name = name, pass = pass });
            if (!pass) { report.failed++; Debug.LogWarning("Acceptance failed: " + name); }
        }
        private void OnLog(string message, string stack, LogType type)
        { if (type == LogType.Exception || type == LogType.Error) { report.errors.Add(message); report.failed++; WriteReport(); } }
        private void WriteReport() => File.WriteAllText(Path.Combine(outputDirectory, "interaction_report.json"), JsonUtility.ToJson(report, true));
        private void Capture(string fileName)
        {
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            var pixels=texture.GetPixels32();
            var lo=765;var hi=0;
            foreach(var pixel in pixels)
            {var sum=pixel.r+pixel.g+pixel.b;lo=Math.Min(lo,sum);hi=Math.Max(hi,sum);}
            Check("nonblank_capture_"+fileName,hi-lo>30);
            File.WriteAllBytes(Path.Combine(outputDirectory, fileName), texture.EncodeToPNG()); Destroy(texture);
        }
        [Serializable] private sealed class Report
        {
            public string method = "UGUI raycast and pointer event playback in a rendered Unity player";
            public int screenWidth, screenHeight, paintableCells, filledCells, firstRegionExpected, firstRegionActual, regionsPlayed, failed;
            public int plushVertices;
            public int boundaryFibers;
            public int stitchesPerCell;
            public float stitchVariation;
            public double geometryGenerationMilliseconds,meshUploadMilliseconds;
            public long managedHeapBytes,managedHeapBytesBeforeCollection,unityAllocatedBytes;
            public int renderTextureWidth;
            public string graphicsDevice,graphicsApi;
            public bool writesProgress = false;
            public bool fullPlaythrough;
            public bool originalVisualParityVerified = false;
            public bool physicalTouchPinchVerified = false;
            public List<CheckResult> checks = new List<CheckResult>();
            public List<string> errors = new List<string>();
            public List<string> displayPalette = new List<string>();
        }
        [Serializable] private sealed class CheckResult { public string name; public bool pass; }
    }
}
