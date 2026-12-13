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
using WeaveKit.Unity;

namespace YarnScapes.Presentation
{
    // Opt-in executable acceptance. Saves are isolated under the output directory.
    public sealed class FrameworkAcceptanceCapture : MonoBehaviour
    {
        public static string OutputDirectory
        {
            get
            {
                var args=Environment.GetCommandLineArgs();
                for(var i=0;i+1<args.Length;i++) if(args[i]=="--framework-acceptance-output")return Path.GetFullPath(args[i+1]);
                return null;
            }
        }
        private readonly Report report=new Report();
        private string userPath,userBefore;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if(OutputDirectory!=null)new GameObject("FrameworkAcceptance").AddComponent<FrameworkAcceptanceCapture>();
        }
        private IEnumerator Start()
        {
            Directory.CreateDirectory(OutputDirectory);
            userPath=Path.Combine(Application.persistentDataPath,"yarnscapes_progress.json");
            userBefore=File.Exists(userPath)?File.ReadAllText(userPath):null;
            Application.logMessageReceived+=OnLog;
            var routine=Run();
            while(true)
            {
                object current=null; bool more;
                try { more=routine.MoveNext(); if(more)current=routine.Current; }
                catch(Exception ex) { report.failures.Add(ex.ToString()); break; }
                if(!more)break;
                yield return current;
                if (WarmTransitions.Busy) yield return new WaitUntil(() => !WarmTransitions.Busy);
            }
            Check("user_progress_untouched",userBefore==(File.Exists(userPath)?File.ReadAllText(userPath):null));
            var phase=Array.IndexOf(Environment.GetCommandLineArgs(),"--framework-resume")>=0?"resume":"runtime";
            File.WriteAllText(Path.Combine(OutputDirectory,phase+"_checks.json"),JsonUtility.ToJson(report,true));
            Application.Quit(report.failures.Count==0?0:2);
        }
        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(2);
            var app=FindObjectOfType<YarnScapesApp>(); Require("boot_to_library",app!=null&&app.ScreenState==AppScreen.Home&&app.Tab==HomeTab.Library);
            var first = app.Repository.Category("All", true).First().levelId;
            Canvas.ForceUpdateCanvases();
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--framework-resume")>=0)
            {
                Require("settings_survive_process_restart",!app.Progress.Settings.musicEnabled);
                var ongoing=app.Progress.Records.FirstOrDefault(x=>!x.completed&&x.filledCells>0);
                Require("ongoing_survives_process_restart",ongoing!=null);
                app.OpenLevel(ongoing.levelId); yield return new WaitForSecondsRealtime(1);
                Require("cells_restored_after_process_restart",FindObjectOfType<PixelBoardRenderer>().GetFilledIndices().SequenceEqual(ongoing.filledIndices));
                Click("BackHome"); yield return new WaitForEndOfFrame();
                Require("completion_survives_process_restart",app.Progress.Records.Any(x=>x.completed));
                yield break;
            }
            yield return new WaitForEndOfFrame();
            var featuredHeading=GameObject.Find("resume-heading").GetComponent<ReferenceLabel>();
            var featuredAction=GameObject.Find("StartFeatured").GetComponentInChildren<ReferenceLabel>();
            Require("fresh_home_heading_not_truncated",featuredHeading.DisplayText==featuredHeading.text);
            Require("fresh_home_action_not_truncated",featuredAction.DisplayText==featuredAction.text);
            Require("fresh_thumbnail_is_not_started",GameObject.Find("LevelCard_"+first).GetComponentInChildren<ArtworkStatusBadge>().State==ArtworkProgressState.NotStarted);
            Capture("01_library.png");
            SwipeGallery(-1); yield return new WaitForEndOfFrame(); Require("gallery_swipe_changes_items",GameObject.Find("LevelCard_"+first)==null);
            SwipeGallery(1); yield return new WaitForEndOfFrame();Require("gallery_reverse_swipe_restores_items",GameObject.Find("LevelCard_"+first)!=null);
            Click("TabDaily"); yield return new WaitForEndOfFrame(); Require("daily_tab",app.Tab==HomeTab.Daily);
            yield return new WaitForEndOfFrame(); Capture("02_daily.png");
            Click("TabMy"); yield return new WaitForEndOfFrame(); Require("my_tab",app.Tab==HomeTab.My);
            yield return new WaitForEndOfFrame(); Capture("03_before_settings.png");
            Click("OpenSettings"); yield return new WaitForEndOfFrame(); Require("settings_page",app.ScreenState==AppScreen.Settings);
            Click("Setting_Music"); yield return new WaitForEndOfFrame(); Require("music_setting_persisted",!new LocalProgressStore(Path.Combine(OutputDirectory,"progress.json")).Settings.musicEnabled);
            yield return new WaitForEndOfFrame(); Capture("03_settings.png");
            Click("SettingsBack"); yield return new WaitForEndOfFrame();
            Click("TabLibrary"); yield return new WaitForEndOfFrame();
            Click("LevelCard_"+first); yield return new WaitForSecondsRealtime(1);
            Require("card_opens_correct_level",app.CurrentLevelId==first&&app.Game!=null);
            var board=FindObjectOfType<PixelBoardRenderer>(); var viewport=FindObjectOfType<BoardViewportInput>();
            Require("music_setting_applied",!app.Game.GetComponent<AudioSource>().isPlaying);
            yield return VerifyFocusBounds();
            var colors=new ResourcesLevelRepository().Load(app.CurrentLevelId).palette.Length;
            var allSelectedAtFit=true;
            for(var color=0;color<colors;color++)
            {
                if(board.Remaining(color)==0)continue;
                GameObject.Find("Color_"+(color+1)).GetComponent<Button>().onClick.Invoke();
                yield return new WaitForEndOfFrame();
                allSelectedAtFit &= board.SelectedColor==color && Mathf.Approximately(viewport.Zoom,1) && viewport.Pan.sqrMagnitude<.01f;
            }
            Require("all_spools_can_be_selected_at_fit",allSelectedAtFit);
            GameObject.Find("Color_1").GetComponent<Button>().onClick.Invoke();
            yield return new WaitForEndOfFrame();Capture("04a_selected_spool_at_fit.png");
            viewport.Fit(); Canvas.ForceUpdateCanvases();
            var seed=board.FindUnfilled(board.SelectedColor);
            var sawOpenLoop = false;
            Action<int, float> watchFirstStitch = (index, phase) =>
            {
                if (index == seed && phase > 0 && phase < 1 && board.FilledCount == 0)
                    sawOpenLoop = true;
            };
            board.StitchProgressed += watchFirstStitch;
            ClickAt(RectTransformUtility.WorldToScreenPoint(null,board.CellWorldPosition(seed)));
            Require("pointer_starts_weaving",board.IsFilling);
            var stitchDeadline = Time.realtimeSinceStartup + 5f;
            while (!sawOpenLoop && board.IsFilling && Time.realtimeSinceStartup < stitchDeadline) yield return null;
            board.StitchProgressed -= watchFirstStitch;
            Require("first_stitch_forms_before_it_enters_saved_progress", sawOpenLoop);
            var motion=app.Game.GetComponentInChildren<WeavingAudio>();
            Require("weaving_sound_starts_with_region",board.IsFilling&&motion.IsSweeping);
            yield return new WaitForEndOfFrame();Capture("04b_active_weave.png");
            while (board.FilledCount == 0 && board.IsFilling && Time.realtimeSinceStartup < stitchDeadline) yield return null;
            Require("first_stitch_committed", board.GetFilledIndices().Contains(seed));
            var savePath = Path.Combine(OutputDirectory, "progress.json");
            var pausedCells = board.GetFilledIndices();
            app.Game.SendMessage("OnApplicationPause", true);
            var pauseSave = new LocalProgressStore(savePath).Get(app.CurrentLevelId);
            Require("pause_autosaves_committed_stitches",pauseSave!=null && pauseSave.filledIndices.SequenceEqual(pausedCells));
            app.Game.SendMessage("OnApplicationPause", false);
            var soundDeadline=Time.realtimeSinceStartup+90;
            while(board.IsFilling&&Time.realtimeSinceStartup<soundDeadline)yield return null;
            Require("test_region_finishes",!board.IsFilling);
            var regionSave = new LocalProgressStore(savePath).Get(app.CurrentLevelId);
            Require("completed_region_autosaves_exact_stitches",regionSave!=null && regionSave.filledIndices.SequenceEqual(board.GetFilledIndices()));
            yield return new WaitForSecondsRealtime(.4f);
            Require("pull_fades_after_region",!motion.IsSweeping);
            var voices=motion.GetComponents<AudioSource>();
            Require("one_sweep_and_one_cue_source",voices.Length==2 && voices.Count(s=>s.loop)==1);
            // The 700 ms sparkle continues after the pull fades.
            Require("region_cue_rings_out",motion.IsPlaying);
            yield return new WaitForSecondsRealtime(.45f);
            Require("region_cue_decays",!motion.IsPlaying);
            // Exercise mute and cancellation on a fresh real region.
            var remainingColor=Enumerable.Range(0,colors).First(x=>board.Remaining(x)>0);
            GameObject.Find("Color_"+(remainingColor+1)).GetComponent<Button>().onClick.Invoke();
            board.TryFill(board.FindUnfilled(remainingColor),remainingColor);
            yield return null;yield return null;
            Click("GameSettings");yield return new WaitForEndOfFrame();
            Click("GameMusic");yield return new WaitForEndOfFrame();
            Click("GameSound");yield return new WaitForEndOfFrame();
            Require("muting_weave_stops_motion_without_stopping_music",!motion.IsPlaying&&app.Game.GetComponent<AudioSource>().isPlaying);
            Click("GameSound");yield return new WaitForEndOfFrame();
            Require("unmuting_resumes_only_active_motion",motion.IsSweeping==board.IsFilling);
            Click("GameMusic");yield return new WaitForEndOfFrame();
            Click("GameSettingsBack");yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame(); Capture("04_playing.png");
            var departingCells=board.GetFilledIndices(); Click("BackHome"); yield return new WaitForEndOfFrame();
            Require("leaving_level_stops_motion_immediately",motion==null||!motion.IsPlaying);
            var saved = new LocalProgressStore(savePath).Get(first);
            Require("back_saves_partial_and_stops_game",app.ScreenState==AppScreen.Home && app.Game==null && saved!=null &&
                saved.filledIndices.SequenceEqual(departingCells));
            Require("thumbnail_updates_after_first_weaving",GameObject.Find("LevelCard_"+first).GetComponentInChildren<ArtworkStatusBadge>().State==ArtworkProgressState.InProgress);
            Click("ContinueLast"); yield return new WaitForSecondsRealtime(1);
            board=FindObjectOfType<PixelBoardRenderer>(); Require("continue_restores_exact_progress",board.GetFilledIndices().SequenceEqual(departingCells));
            var removedControls = new[] { "ZoomIn", "ZoomOut", "FitBoard", "ResetLevel", "SaveProgress" };
            Require("knitting_omits_manual_zoom_reset_save_controls",app.Game.GetComponentsInChildren<Button>(true).All(button=>!removedControls.Contains(button.name)));
            Require("knitting_omits_zoom_instruction",app.Game.GetComponentsInChildren<Text>(true)
                .All(label=>label.text.IndexOf("zoom in to read", StringComparison.OrdinalIgnoreCase)<0));
            Click("BackHome"); yield return new WaitForEndOfFrame();
            Click("TabMy"); yield return new WaitForEndOfFrame();
            Require("ongoing_gallery_has_saved_work",GameObject.Find("LevelCard_"+first)!=null);
            yield return new WaitForEndOfFrame(); Capture("05_my.png");
            // Complete the smallest recovered artwork using the real color and cell handlers.
            // Color buttons are invoked directly when offscreen; region fills are never injected.
            var smallest=app.Repository.Catalog.levels.Where(x=>x.available && x.levelId != first).OrderBy(x=>x.paintableCells).First();
            app.OpenLevel(smallest.levelId); yield return new WaitForSecondsRealtime(1);
            board=FindObjectOfType<PixelBoardRenderer>();
            foreach (bool zoomed in new[] { false, true })
            {
                int spool = Enumerable.Range(0, smallest.paletteCount).Where(i => i != board.SelectedColor && board.Remaining(i) > 0)
                    .OrderBy(i => board.Remaining(i)).First();
                yield return VerifySpoolViewport(app.Game, spool, zoomed, Require);
            }
            app.Game.GetComponentInChildren<BoardViewportInput>().Fit();
            var deadline=Time.realtimeSinceStartup+180;
            while(app.ScreenState==AppScreen.Playing && board!=null && Time.realtimeSinceStartup<deadline)
            {
                if(board.IsFilling || board.FilledCount==board.TotalCount) {yield return new WaitForEndOfFrame();continue;}
                var color=Enumerable.Range(0,smallest.paletteCount).First(x=>board.Remaining(x)>0);
                GameObject.Find("Color_"+(color+1)).GetComponent<Button>().onClick.Invoke();
                board.ClickScreenPoint(RectTransformUtility.WorldToScreenPoint(null,board.CellWorldPosition(board.FindUnfilled(color))),null);
                yield return new WaitForEndOfFrame();
            }
            yield return new WaitForSecondsRealtime(1);
            if(app.ScreenState!=AppScreen.Complete)
                report.failures.Add("Completion diagnostic: screen="+app.ScreenState+", saved="+(app.Progress.Get(smallest.levelId)?.filledCells??0)+"/"+smallest.paintableCells);
            Require("natural_completion_routes_to_result",app.ScreenState==AppScreen.Complete&&app.Progress.Get(smallest.levelId).completed);
            float resultDeadline=Time.realtimeSinceStartup+8f;
            Button viewCollection=null;
            while (Time.realtimeSinceStartup<resultDeadline)
            {
                viewCollection=GameObject.Find("ViewCollection")?.GetComponent<Button>();
                if (viewCollection && viewCollection.IsInteractable()) break;
                yield return null;
            }
            Require("natural_completion_actions_available",viewCollection && viewCollection.IsInteractable());
            yield return new WaitForEndOfFrame(); Capture("06_complete.png");
            Click("ViewCollection");
            float collectionDeadline=Time.realtimeSinceStartup+5f;
            while (!GameObject.Find("LevelCard_"+smallest.levelId) && Time.realtimeSinceStartup<collectionDeadline) yield return null;
            var finishedCard=GameObject.Find("LevelCard_"+smallest.levelId);
            Require("thumbnail_updates_after_natural_completion",finishedCard && finishedCard.GetComponentInChildren<ArtworkStatusBadge>().State==ArtworkProgressState.Completed);
            Capture("06b_completed_status.png");
            app.OpenLevel(smallest.levelId); yield return new WaitForEndOfFrame();
            Require("completed_art_opens_result_directly",app.ScreenState==AppScreen.Complete&&app.Game==null);
            Click("ReplayArtwork"); yield return new WaitForEndOfFrame(); Click("DialogCancel"); yield return new WaitForEndOfFrame();
            Require("cancel_replay_preserves_completed_work",app.Progress.Get(smallest.levelId).completed);
            Click("CompleteHome"); yield return new WaitForEndOfFrame();
            app.OpenLevel("retired-or-unavailable"); yield return new WaitForEndOfFrame();
            Require("missing_asset_is_explicit_and_does_not_start_game",GameObject.Find("AppDialog")!=null&&app.Game==null);
            Click("DialogCancel"); yield return new WaitForEndOfFrame();
            Check("no_duplicate_sessions",FindObjectsOfType<PixelBoardRenderer>().Length==0);
        }
        // Finish one spool while other colors are still available.
        public static IEnumerator VerifySpoolViewport(YarnScapesRuntime game, int color, bool zoomed, Action<string, bool> check)
        {
            var board = game.GetComponentInChildren<PixelBoardRenderer>();
            var viewport = game.GetComponentInChildren<BoardViewportInput>();
            var rect = (RectTransform)viewport.transform;
            var canvas = game.GetComponentInChildren<Canvas>();
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            string pose = zoomed ? "zoomed_and_panned" : "fit";
            viewport.Fit();
            if (zoomed)
            {
                var offset = rect.rect.center + Vector2.Scale(rect.rect.size, new Vector2(.16f, -.12f));
                var anchor = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(offset));
                viewport.ZoomAt(2.25f, anchor);
                var beforeDrag = viewport.Pan;
                var drag = new PointerEventData(EventSystem.current) {position=anchor, delta=new Vector2(26, -18),
                    pointerPressRaycast=new RaycastResult {module=canvas.GetComponent<GraphicRaycaster>()}};
                viewport.OnBeginDrag(drag); viewport.OnDrag(drag); viewport.OnEndDrag(drag);
                check("drag_sets_player_view_before_spool_switch", Vector2.Distance(viewport.Pan, beforeDrag) > 1);
            }
            float zoom = viewport.Zoom;
            var pan = viewport.Pan;
            check(pose + "_starts_on_another_spool", board.SelectedColor != color && board.Remaining(color) > 0 && (!zoomed || pan.sqrMagnitude > 1));
            game.GetComponentsInChildren<Button>().First(b => b.name == "Color_" + (color + 1)).onClick.Invoke();
            yield return null;
            check("manual_spool_keeps_" + pose, board.SelectedColor == color && HasGuide(board, color) &&
                Mathf.Approximately(viewport.Zoom, zoom) && Vector2.Distance(viewport.Pan, pan) < .01f);

            float deadline = Time.realtimeSinceStartup + 90;
            while (board.Remaining(color) > 0 && Time.realtimeSinceStartup < deadline)
            {
                int seed = board.FindUnfilled(color);
                var point = RectTransformUtility.WorldToScreenPoint(camera, board.CellWorldPosition(seed));
                if (zoomed && !RectTransformUtility.RectangleContainsScreenPoint(rect, point, camera))
                {
                    viewport.Fit();
                    point = RectTransformUtility.WorldToScreenPoint(camera, board.CellWorldPosition(seed));
                    viewport.ZoomAt(zoom, point);
                    pan = viewport.Pan;
                }
                board.ClickScreenPoint(RectTransformUtility.WorldToScreenPoint(camera, board.CellWorldPosition(seed)), camera);
                if (!board.IsFilling && board.FindUnfilled(color) == seed) break;
                while (board.IsFilling && Time.realtimeSinceStartup < deadline) yield return null;
            }
            yield return null;
            board.ArtworkView.Upload();
            check("manual_choice_pending_at_" + pose, board.Remaining(color) == 0 && board.SelectedColor == -1 &&
                board.ArtworkView.ProgressTexture.GetPixels32().All(pixel => pixel.g == 0) &&
                Mathf.Approximately(viewport.Zoom, zoom) && Vector2.Distance(viewport.Pan, pan) < .01f);
        }
        private static bool HasGuide(PixelBoardRenderer board, int color)
        {
            int cell = board.FindUnfilled(color);
            if (cell < 0 || !board.UsesArtworkReveal) return false;
            board.ArtworkView.Upload();
            return board.ArtworkView.ProgressTexture.GetPixel(cell % board.Width, board.Height - 1 - cell / board.Width).g > .99f;
        }
        private IEnumerator VerifyFocusBounds()
        {
            var host=new GameObject("FocusRegressionFixture",typeof(RectTransform),typeof(BoardViewportInput));
            var view=host.GetComponent<RectTransform>();view.sizeDelta=new Vector2(600,800);
            var child=new GameObject("Board",typeof(RectTransform));child.transform.SetParent(view,false);
            var rect=child.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(960,640);
            var target=new FocusTarget(rect);var input=host.GetComponent<BoardViewportInput>();input.Initialize(target);
            var centered=true;
            foreach(var size in new[]{new Vector2(600,800),new Vector2(900,420)})
            {
                view.sizeDelta=size;yield return null;
                for(var corner=0;corner<9;corner++)
                {
                    input.FocusColor(corner);yield return null;
                    centered &= Vector2.Distance(view.InverseTransformPoint(target.CellWorldPosition(corner)),view.rect.center)<.1f;
                }
            }
            // Resize while still focused: LateUpdate must not push the target back to an edge.
            view.sizeDelta=new Vector2(420,1000);yield return null;yield return null;
            centered &= Vector2.Distance(view.InverseTransformPoint(target.CellWorldPosition(8)),view.rect.center)<.1f;
            Require("corner_edge_and_center_focus_survive_resize",centered);
            input.OnDrag(new PointerEventData(EventSystem.current){position=new Vector2(100000,100000),delta=new Vector2(100000,100000)});
            var half=rect.rect.size*(float)rect.localScale.x*.5f;
            Require("manual_pan_keeps_board_reachable",Mathf.Abs(input.Pan.x)<=half.x+.1f&&Mathf.Abs(input.Pan.y)<=half.y+.1f);
            input.Fit();Require("fit_clears_focus_and_restores_full_board",input.Zoom==1&&input.Pan.sqrMagnitude<.01f);
            Destroy(host);yield return null;
        }
        private sealed class FocusTarget : IBoardViewportTarget
        {
            public RectTransform Rect { get; private set; }
            public FocusTarget(RectTransform rect) { Rect=rect; }
            public int FindUnfilled(int color) => color;
            public void SetNumberVisibility(bool visible) { }
            public void ClickScreenPoint(Vector2 point,Camera camera) { }
            public Vector3 CellWorldPosition(int index) => Rect.TransformPoint(new Vector3((index%3-1)*470,(index/3-1)*310));
        }
        private void SwipeGallery(int direction)
        {
            Canvas.ForceUpdateCanvases();var pager=FindObjectOfType<GallerySwipePager>();
            var rect=(RectTransform)pager.transform;var from=new Vector2(direction<0?650:250,1100);
            var start=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(new Vector2(rect.rect.xMin+from.x,rect.rect.yMax-from.y)));
            var end=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(new Vector2(rect.rect.xMin+from.x+direction*240,rect.rect.yMax-from.y)));
            var data=new PointerEventData(EventSystem.current){position=start,pressPosition=start,button=PointerEventData.InputButton.Left};
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(data,hits);
            if(hits.Count==0)throw new Exception("No gallery raycast");
            data.pointerPressRaycast=data.pointerCurrentRaycast=hits[0];
            var target=ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject);
            if(target!=pager.gameObject)throw new Exception("Gallery does not receive card drags");
            ExecuteEvents.Execute(target,data,ExecuteEvents.beginDragHandler);data.position=end;
            ExecuteEvents.Execute(target,data,ExecuteEvents.dragHandler);ExecuteEvents.Execute(target,data,ExecuteEvents.endDragHandler);
        }
        private void Capture(string name)
        {
            // Functional batch runs have no native drawable. Visual evidence
            // is captured separately by ThemeAcceptanceCapture in windowed mode.
            if(Application.isBatchMode)return;
            var texture=ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(OutputDirectory,name),texture.EncodeToPNG()); Destroy(texture);
        }
        private void Click(string name)
        {
            Canvas.ForceUpdateCanvases(); var go=GameObject.Find(name);
            if(go==null)throw new Exception("Missing control: "+name);
            var rect=go.GetComponent<RectTransform>(); ClickAt(RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center)));
        }
        private void ClickAt(Vector2 point)
        {
            var data=new PointerEventData(EventSystem.current){position=point,button=PointerEventData.InputButton.Left};
            var hits=new List<RaycastResult>(); EventSystem.current.RaycastAll(data,hits);
            if(hits.Count==0)throw new Exception("No raycast at "+point);
            Debug.Log("Framework pointer " + point + " -> " + hits[0].gameObject.name);
            data.pointerCurrentRaycast=hits[0]; data.pressPosition=point;
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerClickHandler);
        }
        private void Check(string name,bool pass) { if(pass)report.checks.Add(name);else report.failures.Add(name); }
        private void Require(string name,bool pass) { Check(name,pass); if(!pass)throw new Exception("Failed: "+name); }
        private void OnLog(string message,string trace,LogType type) { if(type==LogType.Error||type==LogType.Exception)report.failures.Add(message); }
        private void OnDestroy() { Application.logMessageReceived-=OnLog; }
        [Serializable] private sealed class Report
        {
            public string method="UGUI raycast navigation, real region playback for one recovered level; isolated progress + separate process resume";
            public List<string> checks=new List<string>(),failures=new List<string>();
        }
    }
}
