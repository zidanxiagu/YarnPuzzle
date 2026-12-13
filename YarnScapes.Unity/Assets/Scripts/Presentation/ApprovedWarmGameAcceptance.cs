using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using WeaveKit.Unity;
using YarnScapes.Core;
using YarnScapes.Infrastructure;

namespace YarnScapes.Presentation
{
    public sealed partial class ApprovedWarmCapture
    {
        private const string CameraPiece = "level_90000003";
        private const string OtterPiece = "level_90000002";
        private string TestSaveFile => Path.Combine(SaveDirectory, "progress.json");
        private LocalProgressStore ReadFromDisk() => new LocalProgressStore(TestSaveFile, app.Repository.Config.settings, app.Repository);

        private static bool HasGameHeader(PixelBoardRenderer board)
        {
            var mast = GameObject.Find("WeaveMast");
            var track = mast ? mast.transform.Find("GameProgress") as RectTransform : null;
            var fill = track ? track.Find("Fill")?.GetComponent<Image>() : null;
            var percent = mast ? mast.transform.Find("StitchedPercent")?.GetComponent<Text>() : null;
            if (!board || !fill || !percent || track.rect.width <= 0 ||
                GameObject.Find("WeaveTitle") || GameObject.Find("PatternPreview") || GameObject.Find("StitchCount") ||
                GameObject.Find("StitchProgress") || GameObject.Find("ZoomControls") || GameObject.Find("ZoomAmount") ||
                GameObject.Find("ZoomIn") || GameObject.Find("ZoomOut")) return false;
            var back = mast.transform.Find("BackHome") as RectTransform;
            var gear = mast.transform.Find("GameSettings") as RectTransform;
            if (!back || !gear || !FitsSafeArea(ScreenRect(back)) || !FitsSafeArea(ScreenRect(gear))) return false;
            var bar = ScreenRect(track);
            var label = ScreenRect(percent.rectTransform);
            float expected = (float)board.FilledCount / Mathf.Max(1, board.TotalCount);
            int value = expected<=0 ? 0 : expected>=1 ? 100 : Mathf.Clamp(Mathf.RoundToInt(100*expected),1,99);
            return fill.enabled == (board.FilledCount > 0) && percent.text==value+"%" &&
                Mathf.Abs(fill.rectTransform.rect.width - expected * track.rect.width) < .1f &&
                ScreenRect(back).xMax < bar.xMin && bar.xMax < label.xMin && label.xMax < ScreenRect(gear).xMin &&
                Mathf.Abs(bar.center.y - ScreenRect(gear).center.y)<1 && Mathf.Abs(bar.center.y - ScreenRect(back).center.y)<1;
        }

        private IEnumerator CheckBoardGestures(PixelBoardRenderer board)
        {
            var input=board.GetComponentInParent<BoardViewportInput>();
            var bounds=ScreenRect((RectTransform)input.transform);
            var c=bounds.center;
            var d=Vector2.right*(bounds.width*.1f);
            int filled=board.FilledCount;
            // Use screen-space finger positions through the same path as two live touches.
            input.Pinch(c-2*d,c+2*d,c-d,c+d);
            yield return null;
            yield return new WaitForEndOfFrame();
            Record("pinch-out",Mathf.Approximately(input.Zoom,2) && input.NumbersVisible &&
                NoGridTarget() && board.FilledCount==filled,"zoom="+input.Zoom);
            if (B2Review) yield return Capture("pinch",new Vector2Int(390,844));
            input.Pinch(c-d,c+d,c-2*d,c+2*d);
            yield return null;
            yield return new WaitForEndOfFrame();
            Record("pinch-in",Mathf.Approximately(input.Zoom,1) && !input.NumbersVisible && NoGridTarget() &&
                board.FilledCount==filled && HasGameHeader(board),"zoom="+input.Zoom);
            yield return UseVisible("GameSettings");
            if (B2Review) yield return Capture("game-settings",new Vector2Int(390,844));
            yield return UseVisible("FindStitch");
            Record("find-stitch",input.enabled && input.Zoom>1f && Reachable("GameSettings"),"zoom="+input.Zoom);
            yield return UseVisible("GameSettings");
            yield return UseVisible("FitBoard");
            Record("fit-board",input.enabled && Mathf.Approximately(input.Zoom,1) && !input.NumbersVisible && NoGridTarget() &&
                board.FilledCount==filled && HasGameHeader(board),"zoom="+input.Zoom);
        }

        private IEnumerator RunGameReview()
        {
            yield return Await(() => UnityEngine.Rendering.SplashScreen.isFinished, "startup splash");
            // Re-enter the real Bootstrap scene at each native resolution to capture its half-second branded opening.
            // Keep only this test driver alive; the game reloads normally with its isolated empty save.
            DontDestroyOnLoad(gameObject);
            foreach (var startupSize in Sizes)
            {
                yield return SizeForReview(startupSize);
                yield return SceneManager.LoadSceneAsync("Bootstrap",LoadSceneMode.Single);
                yield return Await(() => GameObject.Find("BrandName"),"brand opening");
                app=FindObjectOfType<YarnScapesApp>();
                yield return Capture("startup", startupSize);
                yield return Await(() => Reachable("TabLibrary"), "opening to library");
            }
            if (app.Progress.Records.Length != 0) throw new InvalidOperationException("Fresh fixture expected.");
            yield return UseVisible("TabMy");
            yield return UseVisible("MyCompleted");
            foreach (var size in Sizes)
            {
                yield return SizeForReview(size);
                if (app.ListedPlayableCount != 0 || app.Progress.Records.Length != 0)
                    throw new InvalidOperationException("Expected an empty completed collection.");
                yield return Capture("collection-empty", size);
            }
            yield return UseVisible("BrowseLibrary");

            foreach (var size in Sizes)
            {
                var levels = new ResourcesLevelRepository();
                Seed(levels.Load(CameraPiece), true);
                Seed(levels.Load(OtterPiece), false);
                Seed(levels.Load(Sunflower), false);
                yield return SizeForReview(size);
                yield return UseVisible("TabDaily");
                yield return UseVisible("TabLibrary");
                reviewPath = Path.Combine(Output, "flow-" + size.x + ".json");
                review = new LibraryRun {scene = SceneManager.GetActiveScene().name, buildGUID = Application.buildGUID,
                    unityVersion = Application.unityVersion, development = Debug.isDebugBuild, localFontPreview = LocalFontPreviewBuild,
                    logicalWidth = size.x, logicalHeight = size.y, rootVisible = GameObject.Find("WarmLibraryViewport"),
                    regularFont = WarmLibraryFonts.HeadingSource(false), boldFont = WarmLibraryFonts.HeadingSource(true)};
                Record("bootstrap", review.rootVisible && app.ScreenState == AppScreen.Home && app.Tab == HomeTab.Library,
                    review.scene + " / " + app.Tab);
                yield return Capture("library", size);
                yield return UseSettingsGear("OpenSettings","gallery-settings-edge");
                Record("settings-entry", app.ScreenState == AppScreen.Settings && Reachable("SettingsBack"), app.ScreenState.ToString());
                yield return Capture("settings", size);
                Record("library-manual-color", !GameObject.Find("Setting_AutoColor"), "Manual spool selection");
                foreach (var control in new[] {"Music","Sound","ShowCompleted"})
                {
                    bool originalPref = Pref(ReadFromDisk(), control);
                    yield return UseVisible("Setting_" + control);
                    bool toggled = Pref(ReadFromDisk(), control);
                    yield return UseVisible("Setting_" + control);
                    Record("persist-" + control, toggled != originalPref && Pref(ReadFromDisk(), control) == originalPref,
                        "disk " + originalPref + " -> " + toggled + " -> " + Pref(ReadFromDisk(), control));
                }
                var availability = ReadFromDisk().Settings.availability;
                yield return UseVisible("Setting_Available");
                var altAvailability = ReadFromDisk().Settings.availability;
                yield return UseVisible("Setting_Available");
                Record("persist-availability", altAvailability != ReadFromDisk().Settings.availability, "disk " + availability + " -> " + altAvailability + " -> " + ReadFromDisk().Settings.availability);
                yield return UseVisible("SettingsBack");
                app.HandleHomeBack();
                yield return null;
                yield return Capture("exit-confirm", size);
                Record("exit-dialog", Reachable("DialogCancel") && Reachable("DialogConfirm"), HitDescription("DialogCancel") + " / " + HitDescription("DialogConfirm") + " / " + app.ScreenState + " " + app.Tab);
                yield return UseVisible("DialogCancel");
                Record("cancel-exit", !GameObject.Find("DialogBody") && app.Tab == HomeTab.Library, app.Tab.ToString());

                app.OpenLevel("unavailable-fixture");
                yield return Capture("unavailable",size);
                yield return UseVisible("DialogCancel");
                Record("unavailable-artwork", app.ScreenState == AppScreen.Home && !GameObject.Find("DialogBody"),"Unknown catalog ID dismissed by normal error action");
                yield return UseVisible("TabDaily");
                Record("daily-empty", app.Tab == HomeTab.Daily && app.ListedPlayableCount == 0 &&
                    Label("DailyStatus") == "No artwork scheduled" && Reachable("NextMonth"),
                    "listed=" + app.ListedPlayableCount);
                yield return Capture("daily", size);
                if(ControlPolishReview) yield return CheckHomeGearRoundTrip("daily-settings");
                string month = Label("CurrentMonth");
                yield return UseVisible("PreviousMonth");
                yield return Capture("calendar", size);
                string prev = Label("CurrentMonth");
                yield return UseVisible("NextMonth");
                Record("calendar-months", month.Length > 0 && prev.Length > 0 && prev != month && Label("CurrentMonth") == month,
                    month + " -> " + prev + " -> " + Label("CurrentMonth"));
                yield return UseVisible("BrowseLibrary");
                Record("daily-browse", app.Tab == HomeTab.Library && Reachable("TabMy"), app.Tab.ToString());
                yield return UseVisible("TabMy");
                yield return UseVisible("MyInProgress");
                Record("collection-in-progress", !app.ShowingCompleted && app.ListedPlayableCount == 2,
                    "listed=" + app.ListedPlayableCount);
                yield return Capture("collection-ongoing", size);
                yield return UseVisible("MyCompleted");
                Record("collection-completed", app.ShowingCompleted && app.ListedPlayableCount == 1,
                    "listed=" + app.ListedPlayableCount);
                yield return Capture("collection", size);
                if(ControlPolishReview) yield return CheckHomeGearRoundTrip("collection-settings");
                yield return UseVisible(CardPrefix + CameraPiece);
                yield return Await(() => app.ScreenState == AppScreen.Complete && GameObject.Find("ReplayArtwork"), "camera detail");
                Record("camera-detail", app.CurrentLevelId == CameraPiece && ReadFromDisk().Get(CameraPiece).completed, app.CurrentLevelId);
                yield return new WaitForSecondsRealtime(.5f);
                Record("camera-category", Label("PieceCategory") == "Objects", Label("PieceCategory"));
                yield return Capture("complete", size);
                yield return UseVisible("ReplayArtwork");
                yield return Capture("replay-confirm", size);
                yield return UseVisible("DialogCancel");
                Record("cancel-replay", app.ScreenState == AppScreen.Complete && ReadFromDisk().Get(CameraPiece).completed,
                    "completed=" + ReadFromDisk().Get(CameraPiece).completed);
                yield return UseVisible("OpenSettings");
                yield return UseVisible("SettingsBack");
                Record("detail-settings-return", app.ScreenState == AppScreen.Complete && app.CurrentLevelId == CameraPiece, app.ScreenState + " / " + app.CurrentLevelId);
                yield return UseVisible("CompleteBack");
                Record("detail-collection-return", app.Tab == HomeTab.My && app.ShowingCompleted && app.ListedPlayableCount == 1, app.Tab + " / " + app.ListedPlayableCount);
                yield return UseVisible(CardPrefix + CameraPiece);
                yield return UseVisible("CompleteHome");
                if (app.Tab != HomeTab.Library) yield return UseVisible("TabLibrary");
                yield return UseVisible("ContinueLast");
                yield return Await(() => FindObjectOfType<PixelBoardRenderer>() && Reachable("Color_4"), "sunflower board");
                var board = FindObjectOfType<PixelBoardRenderer>();
                yield return UseVisible("Color_4");
                Record("restore-sunflower", app.CurrentLevelId == Sunflower && board.FilledCount == 240 && board.TotalCount == 720 &&
                    board.SelectedColor == 3, app.CurrentLevelId + " / " + board.FilledCount + " / " + board.TotalCount + " / " + board.SelectedColor);
                yield return Capture("weave", size);
                yield return UseVisible("Color_2");
                Record("spool-live-label", SelectionMatches(board,2) && HasGameHeader(board) &&
                    NoGridTarget() && !GameObject.Find("StitchTip"),
                    "spool " + (board.SelectedColor + 1) + ", no automatic target");
                yield return CheckBoardGestures(board);
                yield return UseSettingsGear("GameSettings","weave-settings-edge");
                yield return Capture("game-settings", size);
                bool old = ReadFromDisk().Settings.musicEnabled;
                yield return UseVisible("GameMusic");
                bool other = ReadFromDisk().Settings.musicEnabled;
                yield return UseVisible("GameMusic");
                Record("game-manual-color", !GameObject.Find("GameAutoSwitch"), "Manual spool selection");
                bool sound=ReadFromDisk().Settings.soundEnabled;
                yield return UseVisible("GameSound");
                bool changedSound=ReadFromDisk().Settings.soundEnabled;
                yield return UseVisible("GameSound");
                Record("game-persist-Sound", changedSound!=sound && ReadFromDisk().Settings.soundEnabled==sound,
                    "disk "+sound+" -> "+changedSound+" -> "+sound);
                yield return UseVisible("GameSettingsBack");
                Record("game-settings-persist", other != old && ReadFromDisk().Settings.musicEnabled == old &&
                    app.ScreenState == AppScreen.Playing && board.FilledCount == 240, "disk music " + old + " -> " + other + " -> " + old);
                yield return UseVisible("Color_4");
                var before = board.GetFilledIndices();
                int cell = board.FindUnfilled(3);
                TapBoard(board,cell);
                yield return Await(() => !board.IsFilling && board.FilledCount > before.Length, "real stitch tap");
                int[] after = board.GetFilledIndices();
                // The loose strand fades after the last committed cell. Capture the settled error dialog.
                yield return new WaitForSecondsRealtime(.8f);
                // Only the disposable test directory is made temporarily unwritable at the save destination.
                string backup = TestSaveFile + ".test-backup";
                File.Move(TestSaveFile, backup);
                Directory.CreateDirectory(TestSaveFile);
                try
                {
                    yield return UseVisible("BackHome");
                    Record("save-error", Reachable("StayHere") && Reachable("RetrySave") && app.Progress.LastError != null &&
                        board.GetFilledIndices().SequenceEqual(after), "stitches=" + after.Length);
                    yield return Capture("save-error", size);
                }
                finally
                {
                    Directory.Delete(TestSaveFile);
                    File.Move(backup, TestSaveFile);
                }
                yield return UseVisible("RetrySave");
                yield return Await(() => GameObject.Find("WarmLibraryViewport"), "successful save retry");
                var durable = ReadFromDisk().Get(Sunflower);
                Record("stitch-saved-retry", durable.filledIndices.SequenceEqual(after) && app.Progress.LastError == null,
                    "before=" + before.Length + ", after=" + after.Length + ", disk=" + durable.filledCells);

                yield return UseVisible(CardPrefix + CameraPiece);
                yield return UseVisible("ReplayArtwork");
                yield return UseVisible("DialogConfirm");
                yield return Await(() => FindObjectOfType<PixelBoardRenderer>(), "replay board");
                Record("replay-resets-selected-piece", app.CurrentLevelId == CameraPiece && FindObjectOfType<PixelBoardRenderer>().FilledCount == 0 &&
                    ReadFromDisk().Get(Sunflower).filledIndices.SequenceEqual(after), "camera=0 / sunflower=" + after.Length);
                yield return UseVisible("BackHome");
                var camera = levels.Load(CameraPiece);
                int[] valid = Enumerable.Range(0,camera.cells.Length).Where(i => camera.cells[i]>=0 && camera.cells[i]!=camera.emptyCellValue).ToArray();
                int last = valid.First(i => camera.cells[i] == 0);
                int[] nearComplete = valid.Where(i => i != last).ToArray();
                app.Progress.SaveLevel(camera, nearComplete.Length, false, nearComplete);
                yield return UseVisible(CardPrefix + CameraPiece);
                yield return Await(() => Reachable("Color_1"), "last stitch fixture");
                board = FindObjectOfType<PixelBoardRenderer>();
                yield return UseVisible("Color_1");
                TapBoard(board,last);
                yield return Await(() => app.ScreenState == AppScreen.Complete && Reachable("ViewCollection") && Reachable("NextArtwork"), "stitch-to-completion route");
                var finished = ReadFromDisk().Get(CameraPiece);
                Record("last-stitch-completes", finished.completed && finished.filledCells == valid.Length && Reachable("ViewCollection"),
                    "disk=" + finished.filledCells + "/" + finished.totalCells);
                yield return new WaitForSecondsRealtime(.5f);
                yield return Capture("finished-now",size);
                yield return UseVisible("NextArtwork");
                yield return Await(() => app.ScreenState == AppScreen.Playing && Reachable("BackHome"), "next playable artwork");
                Record("next-artwork", app.CurrentLevelId != CameraPiece, app.CurrentLevelId);
                yield return UseVisible("BackHome");
                Record("return-library", app.ScreenState == AppScreen.Home && app.Tab == HomeTab.Library, app.Tab.ToString());
                // Opening a new artwork can create a zero-stitch record; the next fixture starts with exactly three artworks.
                foreach (var record in app.Progress.Records.Where(x => x.levelId!=CameraPiece && x.levelId!=Sunflower && x.levelId!=OtterPiece))
                    app.Progress.DeleteLevel(record.levelId);
            }
        }

        private IEnumerator RunReplayReview()
        {
            var size = new Vector2Int(390,844);
            if (!Application.isEditor) yield return SizeForReview(size);
            var levels = new ResourcesLevelRepository();
            var camera = levels.Load(CameraPiece);
            Seed(camera,true);
            Seed(levels.Load(Sunflower),false);
            int[] original = ReadFromDisk().Get(CameraPiece).filledIndices;
            int[] other = ReadFromDisk().Get(Sunflower).filledIndices;
            string firstError = null;
            int errors = 0;
            void ObserveError(string message,string stack,LogType type)
            {
                if (type!=LogType.Exception && type!=LogType.Error && type!=LogType.Assert) return;
                errors++;
                if (firstError==null) firstError=message+" "+stack;
            }
            Application.logMessageReceived += ObserveError;
            try
            {
                review=new LibraryRun { scene=SceneManager.GetActiveScene().name, buildGUID=Application.buildGUID,
                    unityVersion=Application.unityVersion,logicalWidth=size.x,logicalHeight=size.y };
                reviewPath=Path.Combine(Output,"replay-checks.json");
                yield return UseVisible("TabMy");
                yield return UseVisible("MyCompleted");
                yield return UseVisible(CardPrefix+CameraPiece);
                yield return UseVisible("ReplayArtwork");
                yield return UseVisible("DialogCancel");
                Record("cancel-preserves-all-stitches",ReadFromDisk().Get(CameraPiece).filledIndices.SequenceEqual(original),
                    "previously completed: "+original.Length);
                yield return UseVisible("ReplayArtwork");
                yield return UseVisible("DialogConfirm");
                yield return Await(()=>Reachable("BackHome") && FindObjectOfType<PixelBoardRenderer>(),"replayed board");
                var board=FindObjectOfType<PixelBoardRenderer>();
                Record("confirmed-replay-starts-empty",app.CurrentLevelId==CameraPiece && board.FilledCount==0,
                    "live board: "+board.FilledCount+"/"+board.TotalCount);
                Canvas.ForceUpdateCanvases();
                var numerals=SpoolButtons().Select(button=>button.transform.Find("Number")?.GetComponent<Text>()).ToArray();
                Record("actual-spool-numbers-own-renderers",numerals.Length>0 &&
                    numerals.All(n=>n && n.enabled && n.GetComponent<CanvasRenderer>() && n.GetComponentInParent<RectMask2D>()),
                    "masked number layers: "+numerals.Length);
                int cell=Enumerable.Range(0,camera.cells.Length).First(i=>camera.cells[i]>=0 &&
                    board.ConnectedRoute(i,camera.cells[i]).Count==1);
                yield return UseVisible("Color_"+(camera.cells[cell]+1));
                TapBoard(board,cell);
                yield return Await(()=>board.FilledCount==1 && !board.IsFilling,"one replay stitch");
                yield return UseVisible("BackHome");
                var disk=ReadFromDisk();
                Record("saved-exact-replay-stitch",!disk.Get(CameraPiece).completed &&
                    disk.Get(CameraPiece).filledIndices.SequenceEqual(new[]{cell}) &&
                    disk.Get(Sunflower).filledIndices.SequenceEqual(other),"saved index "+cell+"; other count "+other.Length);
                yield return UseVisible("MyInProgress");
                yield return UseVisible(CardPrefix+CameraPiece);
                yield return Await(()=>Reachable("BackHome") && FindObjectOfType<PixelBoardRenderer>(),"reopen replay");
                board=FindObjectOfType<PixelBoardRenderer>();
                Record("reopen-restores-exact-stitch",board.GetFilledIndices().SequenceEqual(new[]{cell}),"restored "+cell);
                if (!Application.isEditor) yield return Capture("replay-reopened",size);
                yield return UseVisible("BackHome");
                yield return null;
                Record("no-runtime-errors",errors==0,firstError??"No errors, exceptions or assertions during replay and reopening.");
            }
            finally { Application.logMessageReceived-=ObserveError; }
        }

        private static string HitDescription(string id)
        {
            var button = GameObject.Find(id)?.GetComponent<Button>();
            if (!button) return id + " missing";
            var box = ScreenRect(button.GetComponent<RectTransform>());
            var p = new PointerEventData(EventSystem.current){ position=box.center };
            var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(p,hits);
            return id + "=" + box + " hit=" + (hits.Count>0 ? hits[0].gameObject.name : "none") + " enabled=" + button.IsInteractable();
        }

        private static IEnumerator UseVisible(string id)
        {
            yield return ScrollToButton(id);
            yield return UseButton(id);
        }

        private static IEnumerator ScrollToButton(string id)
        {
            yield return Settled();
            var button = GameObject.Find(id)?.GetComponent<Button>();
            if (!button || !button.IsInteractable()) throw new InvalidOperationException("Unavailable button " + id);
            for (int i = 0; !FindHit(button, out _, out _) && i < 8; i++)
            {
                var scroll = button.GetComponentInParent<ScrollRect>();
                if (!scroll || !scroll.vertical) break;
                var rect = ScreenRect(button.GetComponent<RectTransform>());
                var viewport = ScreenRect(scroll.viewport ? scroll.viewport : scroll.GetComponent<RectTransform>());
                float bounds = Mathf.Max(1, scroll.content.rect.height - scroll.viewport.rect.height);
                float delta = (rect.center.y - viewport.center.y) / scroll.GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
                scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + delta / bounds);
                scroll.StopMovement();
                Canvas.ForceUpdateCanvases();
                yield return null;
            }
        }

        private static bool Reachable(string id)
        {
            var button = GameObject.Find(id)?.GetComponent<Button>();
            return button && button.IsInteractable() && FindHit(button,out _,out _);
        }

        private static bool Pref(LocalProgressStore disk, string id)
        {
            switch (id) {
                case "Music": return disk.Settings.musicEnabled;
                case "Sound": return disk.Settings.soundEnabled;
                case "ShowCompleted": return disk.Settings.showCompleted;
                default: throw new ArgumentException(id);
            }
        }


        private static void TapBoard(PixelBoardRenderer board, int index)
        {
            var canvas = board.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, board.CellWorldPosition(index));
            var p = new PointerEventData(EventSystem.current){position=point,pressPosition=point,clickCount=1,button=PointerEventData.InputButton.Left};
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(p,hits);
            if (hits.Count == 0 || !hits[0].gameObject.GetComponentInParent<BoardViewportInput>())
                throw new InvalidOperationException("Stitch is not reachable at " + point + " (index " + index + ")");
            p.pointerPressRaycast = hits[0];
            p.pointerCurrentRaycast = hits[0];
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,p,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,p,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,p,ExecuteEvents.pointerClickHandler);
        }
    }
}
