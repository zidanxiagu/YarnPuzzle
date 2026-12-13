using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using WeaveKit.Unity;
using YarnScapes.Core;
using YarnScapes.Infrastructure;
using YarnScapes.Presentation.Blueprint;

namespace YarnScapes.Presentation
{
    public sealed partial class ApprovedWarmCapture
    {
        private static readonly bool B2Review = Array.IndexOf(Environment.GetCommandLineArgs(), "--b2-review") >= 0;

        // Opt-in, standalone-only. Exercise the same hit tests and save path as the player
        // with a fresh store in the capture directory. Never modify the user's save.
        private IEnumerator RunB2Review()
        {
            var size = new Vector2Int(390,844);
            yield return Await(()=>UnityEngine.Rendering.SplashScreen.isFinished, "startup splash");
            yield return SizeForReview(size);
            yield return Settled();
            reviewPath=Path.Combine(Output,"b2.interactions.json");
            review=new LibraryRun { scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,
                buildGUID=Application.buildGUID, unityVersion=Application.unityVersion, development=Debug.isDebugBuild,
                rootVisible=GameObject.Find("WarmLibraryViewport")!=null, logicalWidth=size.x, logicalHeight=size.y,
                regularFont="Rubik Regular",boldFont="Rubik Bold" };
            review.cardsAtStartup=LibraryCards().Select(b=>b.name.Substring(CardPrefix.Length)).ToList();
            Record("navigation",Reachable("TabLibrary") && Reachable("TabDaily") && Reachable("TabMy") &&
                !GameObject.Find("TabMore"),"Library, Daily, Collection");
            yield return Capture("first",size);
            var feed = GameObject.Find("LibraryScroll").GetComponent<ScrollRect>();
            Record("compact-library",!GameObject.Find("LibraryTitle") && feed.viewport.rect.height>=640 &&
                GameObject.Find("PatternChart").GetComponent<CanvasRenderer>(),feed.viewport.rect.size.ToString());
            var featured=GameObject.Find("FeaturedArtwork").GetComponent<RectTransform>();
            Record("featured-size",Mathf.Approximately(featured.rect.height,253) &&
                Label("ColorCount")=="4 colors" && !featured.Find("Spread/Yarn1"),Label("ColorCount"));
            Record("color-grammar",B2UI.ColorCount(1)=="1 color" && B2UI.ColorCount(12)=="12 colors",
                "Singular and double-digit counts");
            foreach (var id in new[]{"level_90000003",Sunflower,"level_90000010"})
            {
                int count=app.Repository.Find(id).paletteCount;
                var card=GameObject.Find(CardPrefix+id).transform;
                string caption=card.Find("PieceStatus").GetComponent<Text>().text;
                Record("palette-"+count,!card.Find("Color0") && !card.Find("MoreColorsHint") &&
                    caption==count+" colors",caption);
            }
            yield return UseVisible("StartFeatured");
            yield return Await(()=>Reachable("Color_1"),"first stitch");
            yield return Capture("kitten",size);
            var kitten=FindObjectOfType<PixelBoardRenderer>();
            Record("new-player",app.CurrentLevelId=="level_90000001" && kitten.FilledCount==0 && HasGameHeader(kitten),
                app.CurrentLevelId);
            var kittenViewport=kitten.GetComponentInParent<BoardViewportInput>();
            kittenViewport.ZoomBy(2.4f);
            yield return Capture("grid-kitten",size);
            Record("knit-guide-on-registered-bed",NoGridTarget() && HasGridDigits(kitten,BatchedBoardGraphic.Layer.SelectedNumbers)
                && HasGridDigits(kitten,BatchedBoardGraphic.Layer.UnselectedNumbers) && kitten.FilledCount==0,"kitten, 2.4x");
            kittenViewport.Fit();
            yield return UseVisible("BackHome");
            Swipe(GameObject.Find("LibraryScroll").GetComponent<ScrollRect>(),true,true);
            yield return null;
            yield return Settled();
            Record("swipe-feed",app.CategoryName=="Animal",app.CategoryName);
            yield return Capture("animals",size);
            yield return UseVisible("Category_Nature");
            Record("category-tap",app.CategoryName=="Nature",app.CategoryName);
            yield return Capture("nature",size);
            var spread=GameObject.Find("FeaturedArtwork").transform.Find("Spread");
            Record("featured-palette",!spread.Find("Yarn1") && !spread.Find("MoreColorsHint") &&
                Label("ColorCount")=="6 colors",Label("ColorCount"));
            yield return UseVisible("Category_Animal");
            for (int i=0; i<2; i++)
            {
                Swipe(GameObject.Find("CategoryScroll").GetComponent<ScrollRect>(),true,true);
                yield return null;
                yield return Settled();
            }
            Record("swipe-categories",app.CategoryName=="New",app.CategoryName);
            yield return Capture("new",size);
            for (int i=0;i<2;i++)
            {
                Swipe(GameObject.Find("CategoryScroll").GetComponent<ScrollRect>(),true,false);
                yield return null;
                yield return Settled();
            }
            yield return UseVisible("Category_All");
            yield return UseVisible("TabDaily");
            yield return Capture("daily",size);
            string month=app.DisplayedDailyMonth;
            yield return UseVisible("PreviousMonth");
            string past=app.DisplayedDailyMonth;
            yield return UseVisible("NextMonth");
            Record("month",month!=past && month==app.DisplayedDailyMonth,month+" / "+past);
            yield return UseVisible("BrowseLibrary");
            Record("empty-daily",app.Tab==HomeTab.Library && Reachable("StartFeatured"),app.Tab.ToString());

            var levels=new ResourcesLevelRepository();
            Seed(levels.Load("level_90000003"),true);
            Seed(levels.Load("level_90000002"),false);
            Seed(levels.Load(Sunflower),false);
            yield return UseVisible("TabMy");
            yield return Capture("collection",size);
            Record("white-collection",!GameObject.Find("ArtworkMat") &&
                GameObject.Find("SetItem_level_90000003").transform.Find("Completed"),"White card and completion check");
            Record("collection-palette",Label("PieceCategory").StartsWith("5 colors",StringComparison.Ordinal),
                Label("PieceCategory"));
            yield return UseVisible("MyInProgress");
            yield return Capture("collection-ongoing",size);
            Record("in-progress",!app.ShowingCompleted && app.ListedPlayableCount==2,app.ListedPlayableCount.ToString());
            yield return UseVisible("MyCompleted");
            Record("completed",app.ShowingCompleted && Reachable("ContinueSet"),app.ListedPlayableCount.ToString());
            yield return UseVisible("TabLibrary");
            yield return Capture("library",size);
            Record("compact-resume",!GameObject.Find("LibraryTitle") && Reachable("ContinueLast") &&
                Label("ColorCount")=="6 colors",Label("ColorCount"));
            foreach (var id in new[]{CameraPiece,OtterPiece})
            {
                var card=GameObject.Find(CardPrefix+id).transform;
                string caption=card.Find("PieceStatus").GetComponent<Text>().text;
                string state=card.Find("PieceProgress").GetComponent<Text>().text;
                Record("progress-"+id,caption==app.Repository.Find(id).paletteCount+" colors" &&
                    state==(id==CameraPiece?"Completed":"33%"),caption+" / "+state);
            }
            yield return UseVisible("ContinueLast");
            yield return Await(()=>Reachable("Color_1"),"spools");
            yield return Capture("weave",size);
            var board=FindObjectOfType<PixelBoardRenderer>();
            var viewport=ScreenRect(GameObject.Find("BoardViewport").GetComponent<RectTransform>());
            var art=ScreenRect(board.Rect);
            var grid=levels.Load(Sunflower);
            bool contained=Enumerable.Range(0,grid.cells.Length)
                .Where(i=>grid.cells[i]>=0 && grid.cells[i]!=grid.emptyCellValue)
                .All(i=>viewport.Contains(RectTransformUtility.WorldToScreenPoint(null,board.CellWorldPosition(i))));
            Record("expanded-board",!GameObject.Find("StitchTip") && !GameObject.Find("YarnColors") &&
                viewport.height>1200 && art.width>900 && contained && HasGameHeader(board),viewport+" / "+art);
            Record("resume",app.CurrentLevelId==Sunflower && board.FilledCount==240 && board.TotalCount==720 &&
                Label("StitchedPercent")=="33%",app.CurrentLevelId+" / "+Label("StitchedPercent"));
            yield return UseVisible("Color_6");
            Record("sixth-spool",board.SelectedColor==5,"All six colors playable");
            yield return UseVisible("Color_4");
            yield return Capture("grid-fit4",size);
            Record("color",SelectionMatches(board,4) && NoGridTarget() && ScreenRect(board.Rect)==art,
                "Spool 4 selected without moving the fitted board");
            yield return UseVisible("Color_1");
            yield return CheckBoardGestures(board);
            yield return CheckLayeredGrid(board,size);
            int filled=board.FilledCount;
            Record("full-patch",filled==273 && HasGameHeader(board) && Label("StitchedPercent")=="38%",
                filled+" / "+Label("StitchedPercent"));
            yield return UseVisible("BackHome");
            yield return UseVisible("TabMy");
            yield return UseVisible("ContinueSet");
            yield return Await(()=>Reachable("Color_1"),"collection resume");
            board=FindObjectOfType<PixelBoardRenderer>();
            Record("stitch-save-reload",app.CurrentLevelId==Sunflower && board.FilledCount==filled &&
                ReadFromDisk().Get(Sunflower).filledCells==filled && HasGameHeader(board),filled.ToString());
            yield return UseVisible("BackHome");
            yield return UseVisible("TabLibrary");
            yield return UseVisible("OpenSettings");
            Record("manual-color-settings",!GameObject.Find("Setting_AutoColor"),"No automatic color choice");
            yield return UseVisible("SettingsBack");
            Record("settings-return",app.Tab==HomeTab.Library && Reachable("ContinueLast"),app.ScreenState.ToString());

            // Exercise the extension point on an isolated off-screen bar. It must not
            // change the destinations on the actual player's page.
            var test=WarmUI.Box(GameObject.Find("WarmLibraryViewport").transform,"FourTabTest",-1000,0,390,72);
            bool invoked=false;
            WarmLibraryControls.Navigation(test,size,HomeTab.Library,null,()=>invoked=true);
            var slots=test.GetComponentsInChildren<Button>();
            slots.Last().onClick.Invoke();
            Record("optional-fourth",slots.Length==4 && slots.All(b=>Mathf.Approximately(((RectTransform)b.transform).rect.width,94))
                && invoked,"4 × 94");
            test.gameObject.SetActive(false);
            Destroy(test.gameObject);

            foreach (var variant in new[] { new Vector2Int(376,668),new Vector2Int(576,768) })
            {
                yield return SizeForReview(variant);
                yield return Capture("library",variant);
                yield return UseVisible("ContinueLast");
                yield return Await(()=>Reachable("GameSettings"),"responsive board");
                yield return Capture("weave",variant);
                board=FindObjectOfType<PixelBoardRenderer>();
                Record("size-"+variant.x,HasGameHeader(board) && NoGridTarget() &&
                    !HasGridDigits(board,BatchedBoardGraphic.Layer.SelectedNumbers) &&
                    !HasGridDigits(board,BatchedBoardGraphic.Layer.UnselectedNumbers) &&
                    Reachable("GameSettings") && Reachable("Color_1") && Reachable("BackHome"),
                    Screen.width+" × "+Screen.height);
                yield return UseVisible("BackHome");
            }
            yield return CheckManualSpools(grid,size);
            yield return CheckFinalFeedback(grid);
        }

        private IEnumerator CheckFinalFeedback(LevelDefinition grid)
        {
            var prefs=app.Progress.Settings;
            var valid=Enumerable.Range(0,grid.cells.Length).Where(i=>grid.cells[i]>=0 && grid.cells[i]!=grid.emptyCellValue);
            const int a=7*40+25, b=4*40+19;
            int[] worked=valid.Where(i=>i!=a && i!=b).ToArray();
            app.Progress.SaveLevel(grid,worked.Length,false,worked);
            app.OpenLevel(grid.levelId);
            yield return Await(()=>Reachable("GameSettings"),"feedback options");
            yield return UseVisible("GameSettings");
            yield return UseVisible("GameHaptics");
            yield return UseVisible("GameSound");
            yield return UseVisible("GameReduceMotion");
            yield return UseVisible("GameSettingsBack");
            var board=FindObjectOfType<PixelBoardRenderer>();
            var touch=board.GetComponentInParent<CompletionFeedback>();
            var reel=SpoolButtons()[0].GetComponentInChildren<WoundSpoolGraphic>();
            var audio=app.Game.GetComponentInChildren<WeavingAudio>();
            TapBoard(board,b);
            yield return new WaitForSecondsRealtime(.06f);
            Record("muted-wrong-area",!board.IsFilling && !audio.IsPlaying,"Muted mismatch");
            TapBoard(board,a);
            yield return new WaitForSecondsRealtime(.13f);
            Record("quiet-pull",board.IsFilling && prefs.hapticsDisabled && !prefs.soundEnabled &&
                reel.ReduceMotion && !audio.IsPlaying && Mathf.Abs(Mathf.DeltaAngle(0,reel.rectTransform.localEulerAngles.z))<.01f,
                "Muted single stitch with reduced motion");
            yield return Await(()=>!board.IsFilling,"quiet spool");
            Record("quiet-color",touch.TouchRequests==0 && board.ArtworkView.IsFinishingRegion &&
                board.Remaining(0)==0 && !audio.IsPlaying,"Tint only, no haptic");
            yield return UseVisible("GameSettings");
            yield return UseVisible("GameHaptics");
            yield return UseVisible("GameSound");
            yield return UseVisible("GameReduceMotion");
            yield return UseVisible("GameSettingsBack");
            yield return UseVisible("Color_4");
            TapBoard(board,b);
            yield return Await(()=>!board.IsFilling,"last color");
            Record("last-color-pulse",touch.TouchRequests==1 && board.ArtworkView.IsFinishingRegion &&
                ReadFromDisk().Get(grid.levelId).completed,"Save and pulse on last stitch");
            yield return Await(()=>Reachable("ViewCollection"),"last stitch result");
            var result=FindObjectOfType<CompletionSequence>();
            Record("no-double-touch",touch.TouchRequests==1 && result.GetComponent<CompletionFeedback>().TouchRequests==0,
                "No duplicate pulse during settlement");
        }

        private IEnumerator CheckManualSpools(LevelDefinition grid,Vector2Int size)
        {
            // Leave one isolated stitch and the top petal on spool 4. Other colors remain playable.
            yield return SizeForReview(size);
            int tip=4*grid.width+19, single=10*grid.width+30;
            var worked=app.Progress.Get(grid.levelId).filledIndices.Union(Enumerable.Range(0,grid.cells.Length)
                .Where(i=>grid.cells[i]==3 && i!=single && !(i/grid.width<10 && i%grid.width>=17 && i%grid.width<=22))).ToArray();
            app.Progress.SaveLevel(grid,worked.Length,false,worked);
            yield return UseVisible("ContinueLast");
            yield return Await(()=>Reachable("Color_4"),"manual spool fixture");
            var board=FindObjectOfType<PixelBoardRenderer>();
            var view=board.GetComponentInParent<BoardViewportInput>();
            yield return UseVisible("Color_4");
            var buttons=SpoolButtons();
            var next=buttons[0];
            int other=board.FindUnfilled(0);
            int left=board.Remaining(3);
            Record("only-four-selected",SelectionMatches(board,4) && board.ConnectedRoute(tip,3).Count==left-1 &&
                board.ConnectedRoute(single,3).Count==1 && other>=0,"4 remaining="+left);
            yield return Capture("grid-spool-selected",size);
            TapBoard(board,tip);
            next.onClick.Invoke(); // Also exercise a queued same-frame click that bypasses Button.interactable.
            TapBoard(board,other);
            Record("lock-on-first-tap",SelectionMatches(board,4) && !next.IsInteractable() &&
                board.ActiveRouteCount==1 && !board.IsReserved(other),"Only spool 4 can weave");
            TapBoard(board,single);
            Record("same-spool-parallel",board.ActiveRouteCount==2 && SelectionMatches(board,4),"Two regions, one spool");
            var touch=board.GetComponentInParent<CompletionFeedback>();
            yield return Await(()=>board.ActiveRouteCount==1,"short region");
            var audio=app.Game.GetComponentInChildren<WeavingAudio>();
            yield return new WaitForSecondsRealtime(.065f);
            Record("short-region-glint",audio.IsSweeping && audio.GetComponents<AudioSource>().Any(s=>!s.loop && s.isPlaying),
                "Short region cue over the continuing sweep");
            Record("short-region-sheen",board.ArtworkView.IsFinishingRegion && touch.TouchRequests==0,
                "Short region finishes while the larger patch keeps weaving");
            Record("last-thread-lock",!next.IsInteractable() && SelectionMatches(board,4),"Main petal still weaving");
            yield return Capture("grid-spool-working",size);
            yield return Await(()=>!board.IsFilling,"spool 4 exhausted");
            Record("color-finished",board.ArtworkView.IsFinishingRegion && touch.TouchRequests==1,
                "Last region gets a sheen and one color haptic");
            yield return new WaitForSecondsRealtime(.235f);
            Record("independent-glint-tail",!audio.IsSweeping && audio.IsPlaying && board.ArtworkView.IsFinishingRegion,
                "Sparkle can finish after yarn stops");
            yield return new WaitForSecondsRealtime(.615f);
            var reel=buttons[3].GetComponentInChildren<WoundSpoolGraphic>();
            Record("empty-reel-rest",Mathf.Abs(Mathf.DeltaAngle(0,reel.rectTransform.localEulerAngles.z))<.06f &&
                !board.ArtworkView.IsFinishingRegion && !board.GetComponentInParent<YarnScapesRuntime>()
                    .GetComponentInChildren<WeavingAudio>().IsPlaying && touch.TouchRequests==1,
                "Reel settled, highlight cleared and audio released");
            board.ArtworkView.Upload();
            Record("manual-spool-wait",board.Remaining(3)==0 && board.FilledCount==worked.Length+left &&
                SelectionMatches(board,0) && next.IsInteractable() && !buttons[3].IsInteractable() &&
                board.ArtworkView.ProgressTexture.GetPixels32().All(p=>p.g==0) &&
                ReadFromDisk().Get(grid.levelId).selectedColor==-1 && Mathf.Approximately(view.Zoom,1),
                "No selected spool or highlighted stitches");
            yield return Capture("grid-spool-waiting",size);
            buttons[3].onClick.Invoke();
            TapBoard(board,other);
            Record("waiting-rejects-fill",!board.IsFilling && SelectionMatches(board,0) &&
                board.FilledCount==worked.Length+left,"Empty reel and a board tap cannot choose a new color");
            yield return UseVisible("GameSettings");
            Record("manual-game-settings",!GameObject.Find("GameAutoSwitch"),"No automatic color choice");
            yield return UseVisible("FindStitch");
            Record("find-does-not-select",SelectionMatches(board,0) && Mathf.Approximately(view.Zoom,1),"No spool chosen");
            yield return UseVisible("BackHome");
            yield return UseVisible("ContinueLast");
            yield return Await(()=>Reachable("Color_1"),"resume with no spool");
            board=FindObjectOfType<PixelBoardRenderer>();
            Record("manual-choice-resumes",SelectionMatches(board,0) && board.FilledCount==worked.Length+left,
                "Remains unselected after reloading");
            yield return UseVisible("Color_1");
            Record("manual-spool-restart",SelectionMatches(board,1),"Player chose spool 1");
            yield return Capture("grid-spool-picked",size);
            TapBoard(board,other);
            Record("manual-fill-restarts",board.IsFilling && board.IsReserved(other),"Manual selection enables weaving");
            yield return UseVisible("BackHome");
        }

        private static bool NoGridTarget() => !GameObject.Find("TargetPatch") && !GameObject.Find("TargetNumber") &&
            !GameObject.Find("StitchOutline");

        private static bool HasGridDigits(PixelBoardRenderer board,BatchedBoardGraphic.Layer layer)
        {
            string prefix=layer+"_";
            foreach (var batch in board.GetComponentsInChildren<BatchedBoardGraphic>())
            {
                if (!batch.isActiveAndEnabled || !batch.name.StartsWith(prefix,StringComparison.Ordinal)) continue;
                var mesh=batch.canvasRenderer.GetMesh();
                if (mesh && mesh.vertexCount>0) return true;
            }
            return false;
        }

        private IEnumerator CheckLayeredGrid(PixelBoardRenderer board,Vector2Int size)
        {
            var input=board.GetComponentInParent<BoardViewportInput>();
            // Use one fixed gesture anchor for the before/after sunflower captures.
            // Finish at 2.4x so the following spool switches and tap share this exact view.
            foreach (int step in new[]{100,115,150,180,320,800,240})
            {
                input.Fit();
                var anchor=RectTransformUtility.WorldToScreenPoint(null,board.Rect.TransformPoint(
                    Rect.NormalizedToPoint(board.Rect.rect,new Vector2(.605f,.797f))));
                input.ZoomAt(step*.01f,anchor);
                yield return Capture("grid-"+step,size);
                float cell=ScreenRect(board.Rect).width/board.Width/board.GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
                bool current=HasGridDigits(board,BatchedBoardGraphic.Layer.SelectedNumbers);
                bool others=HasGridDigits(board,BatchedBoardGraphic.Layer.UnselectedNumbers);
                Record("grid-"+step,board.UsesArtworkReveal && NoGridTarget() && SelectionMatches(board,1) &&
                    board.FilledCount==240 && Mathf.Approximately(input.Zoom,step*.01f) &&
                    current==(input.Zoom>1.1f && cell>16f) && others==(input.Zoom>1.1f && cell>22f),
                    "cell="+cell+", current="+current+", others="+others);
            }

            var pan=input.Pan;
            float zoom=input.Zoom;
            bool SameView() => NoGridTarget() && Mathf.Approximately(input.Zoom,zoom) && (input.Pan-pan).sqrMagnitude<.01f;
            yield return UseVisible("Color_4");
            yield return Capture("grid-color4",size);
            Record("grid-switch",SelectionMatches(board,4) && board.FilledCount==240 && SameView(),"pan="+input.Pan);
            yield return UseVisible("Color_1");
            Record("grid-return",SelectionMatches(board,1) && SameView(),"pan="+input.Pan);

            // The upper right petal in the seeded 40 x 40 chart. Tap the actual board
            // through its event raycast so no hint overlay is needed to trigger a fill.
            int petal=7*board.Width+25;
            var region=board.ConnectedRoute(petal,board.SelectedColor);
            var audio=app.Game.GetComponentInChildren<WeavingAudio>();
            TapBoard(board,4*board.Width+19);
            yield return new WaitForSecondsRealtime(.065f);
            Record("wrong-area-cue",!audio.IsSweeping && audio.IsPlaying && !board.IsFilling && board.FilledCount==240 &&
                SelectionMatches(board,1) && SameView(),"Wrong stitch plays a brief cue without weaving");
            yield return new WaitForSecondsRealtime(.30f);
            Record("wrong-area-released",!audio.IsPlaying,"No sound left over");
            Record("grid-petal",region.Count==33,"stitches="+region.Count);
            TapBoard(board,petal);
            yield return Capture("grid-weaving",size);
            Record("smooth-yarn",audio.IsSweeping && audio.GetComponents<AudioSource>()
                .All(s=>s.loop ? s.clip && s.clip.name=="yarn_sweep" && s.clip.length>9.7f : !s.isPlaying),
                "Continuous yarn across a full route, no tap voice");
            yield return Await(()=>board.FilledCount>240 && !board.IsFilling,"stitch patch");
            Record("patch-sheen-no-haptic",board.ArtworkView.IsFinishingRegion &&
                board.GetComponentInParent<CompletionFeedback>().TouchRequests==0,"One region, spool still available");
            yield return new WaitForSecondsRealtime(.8f);
            yield return Capture("grid-filled",size);
            var filled=board.GetFilledIndices();
            Record("grid-no-refocus",SameView() && SelectionMatches(board,1) && region.All(i=>filled.Contains(i)),
                "zoom="+input.Zoom+", pan="+input.Pan);
        }
    }
}
