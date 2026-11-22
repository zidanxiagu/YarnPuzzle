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
    // Explicit preview-only fixtures. Normal gameplay never seeds or changes a user's save.
    public sealed class ThemeAcceptanceCapture : MonoBehaviour
    {
        public static string OutputDirectory
        {
            get
            {
                var args=Environment.GetCommandLineArgs();
                for(var i=0;i+1<args.Length;i++)if(args[i]=="--theme-output")return Path.GetFullPath(args[i+1]);
                return null;
            }
        }
        private readonly Report report=new Report();
        private string userBefore,userPath;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Seed()
        {
            var output=OutputDirectory;if(output==null)return;Directory.CreateDirectory(output);
            var path=Path.Combine(output,"progress.json");
            foreach(var suffix in new[]{"",".bak",".tmp"})if(File.Exists(path+suffix))File.Delete(path+suffix);
            var store=new LocalProgressStore(path);var repository=new FrameworkRepository();var levels=new ResourcesLevelRepository();
            foreach(var entry in repository.Catalog.levels.Where(x=>x.available&&x.levelId!="level_326863").Take(6)
                .Concat(repository.Catalog.levels.Where(x=>x.levelId=="level_326861")).GroupBy(x=>x.levelId).Select(x=>x.First()))
            {
                var level=levels.Load(entry.levelId);var cells=Enumerable.Range(0,level.cells.Length).Where(i=>level.cells[i]>=0).ToArray();
                store.SaveLevel(level,cells.Length,true,cells);
            }
            var star=levels.Load("level_326863");var filled=Enumerable.Range(0,star.cells.Length).Where(i=>star.cells[i]>=0).ToArray();
            var partial=filled.Take(Mathf.FloorToInt(filled.Length*.68f)).ToArray();
            store.SaveLevel(star,partial.Length,false,partial);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install(){if(OutputDirectory!=null)new GameObject("ThemeAcceptance").AddComponent<ThemeAcceptanceCapture>();}
        private IEnumerator Start()
        {
            userPath=Path.Combine(Application.persistentDataPath,"yarnscapes_progress.json");userBefore=File.Exists(userPath)?File.ReadAllText(userPath):null;
            Application.logMessageReceived+=OnLog;
            var routine=Run();
            while(true)
            {
                object value=null;bool more;
                try{more=routine.MoveNext();if(more)value=routine.Current;}catch(Exception ex){report.failures.Add(ex.ToString());break;}
                if(!more)break;yield return value;
            }
            Check("normal_user_save_unchanged",userBefore==(File.Exists(userPath)?File.ReadAllText(userPath):null));
            File.WriteAllText(Path.Combine(OutputDirectory,"theme-checks.json"),JsonUtility.ToJson(report,true));
            Application.Quit(report.failures.Count==0?0:2);
        }
        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(2);
            var app=FindObjectOfType<YarnScapesApp>();Require("home_loaded",app!=null&&app.Tab==HomeTab.Library);
            Require("bundled_rounded_font",YarnTheme.Bold.name.Contains("Fredoka"));
            Require("selected_library_is_round7_cyan",GameObject.Find("TabLibrary").GetComponent<ThemeButtonFeedback>().Surface.Face==YarnTheme.Selected);
            Require("selected_library_label_is_white",GameObject.Find("nav-home-label").GetComponent<Text>().color==Color.white);
            var resume=GameObject.Find("ContinueLast").GetComponent<Button>();
            Require("resume_action_is_coral",resume.GetComponent<ThemeButtonFeedback>().Surface.Face==YarnTheme.Coral);
            Require("action_text_is_ivory",resume.GetComponentInChildren<Text>().color==YarnTheme.Ivory);
            yield return new WaitForEndOfFrame();
            Require("production_uses_reference_cta_geometry",Mathf.Abs(resume.GetComponent<RectTransform>().rect.height-122)<.01f);
            Require("reference_coral_surface_loaded",resume.GetComponentInChildren<Round7Surface>()?.mainTexture==Resources.Load<Texture2D>("UIArtV2/Round7/home"));
            Require("reference_logo_loaded",GameObject.Find("YarnScapesBrand").GetComponentInChildren<Round7Surface>()?.mainTexture==Resources.Load<Texture2D>("UIArtV2/Round7/home"));
            Require("home_and_action_glyphs_rendered",Rendered("heading")&&Rendered("resume-title")&&Rendered("nav-home-label")&&resume.GetComponentInChildren<ReferenceLabel>().VisibleGlyphBounds.width>0);
            Require("home_uses_approved_artwork_without_redye",GalleryMaterialsReady());
            Require("home_shows_all_three_saved_progress_states",
                Badge("level_326863").State==ArtworkProgressState.InProgress&&Badge("level_326863").Percentage==68&&
                Badge("level_326861").State==ArtworkProgressState.Completed&&Badge("level_326861").Percentage==100&&
                Badge("level_326859").State==ArtworkProgressState.NotStarted&&Badge("level_326859").Percentage==0);
            Require("every_thumbnail_has_a_nonblocking_status_footer",StatusFootersReady());
            Require("category_buttons_use_reference_surfaces",new[]{"All","Animal","Nature","Food"}.All(id=>GameObject.Find("Category_"+id).GetComponentInChildren<Round7Surface>()!=null));
            Capture("01-home.png");
            Click("Category_Animal");yield return new WaitForEndOfFrame();
            var animalCards=FindObjectsOfType<Button>().Where(x=>x.name.StartsWith("LevelCard_")).ToArray();
            Require("category_filter_keeps_real_items",app.CategoryName=="Animal"&&animalCards.Length>0&&animalCards.All(x=>app.Repository.Category("Animal",true).Any(e=>"LevelCard_"+e.levelId==x.name)));
            Require("visible_category_row_does_not_jump",Mathf.Abs(GameObject.Find("CategoryStrip").GetComponent<ScrollRect>().horizontalNormalizedPosition)<.001f);
            Click("Category_All");yield return new WaitForEndOfFrame();resume=GameObject.Find("ContinueLast").GetComponent<Button>();
            var pointer=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};
            ExecuteEvents.Execute(resume.gameObject,pointer,ExecuteEvents.pointerDownHandler);
            yield return new WaitForEndOfFrame();Require("button_press_feedback",resume.GetComponent<ThemeButtonFeedback>().Surface.Pressed);Capture("02-button-pressed.png");
            ExecuteEvents.Execute(resume.gameObject,pointer,ExecuteEvents.pointerUpHandler);
            Click("ContinueLast");yield return new WaitForSecondsRealtime(20);
            var board=FindObjectOfType<PixelBoardRenderer>();
            report.resumeDiagnostic="screen="+app.ScreenState+"; level="+app.CurrentLevelId+"; actual="+(board!=null?board.FilledCount:-1)+"; expected="+app.Progress.Get("level_326863").filledCells;
            if(board==null||board.FilledCount!=app.Progress.Get("level_326863").filledCells)Capture("failed-resume.png");
            Require("saved_board_restored",board!=null&&board.FilledCount==app.Progress.Get("level_326863").filledCells);
            Require("playable_board_reveals_approved_artwork",board.UsesArtworkReveal&&board.ArtworkView.Artwork.name=="level_326863");
            var color=Enumerable.Range(0,new ResourcesLevelRepository().Load("level_326863").palette.Length).First(i=>board.Remaining(i)>0);
            GameObject.Find("Color_"+(color+1)).GetComponent<Button>().onClick.Invoke();
            yield return new WaitForEndOfFrame();
            var focusedViewport=FindObjectOfType<BoardViewportInput>();
            var focusedTarget=(Vector2)focusedViewport.transform.InverseTransformPoint(board.CellWorldPosition(board.FindUnfilled(color)));
            Require("selected_cell_is_at_viewport_center",Vector2.Distance(focusedTarget,((RectTransform)focusedViewport.transform).rect.center)<.1f);
            Require("spools_use_occluded_continuous_winding",FindObjectsOfType<WoundSpoolGraphic>().Length==new ResourcesLevelRepository().Load("level_326863").palette.Length);
            Capture("03a-focused-cell.png");
            Click("FitBoard");yield return new WaitForEndOfFrame();
            Require("spool_selection_is_round7_coral_ring",GameObject.Find("Color_"+(color+1)).GetComponent<ThemeButtonFeedback>().Surface.Edge==YarnTheme.Coral&&GameObject.Find("Color_"+(color+1)).GetComponent<ThemeButtonFeedback>().Surface.Stroke==6);
            Capture("03-gameplay.png");
            if(GameObject.Find("MoreColors")!=null)
            {
                Click("MoreColors");yield return new WaitForEndOfFrame();
                Require("palette_next_control_scrolls",GameObject.Find("Palette").GetComponent<ScrollRect>().horizontalNormalizedPosition>0);
                GameObject.Find("Color_"+(color+1)).GetComponent<Button>().onClick.Invoke();Click("FitBoard");yield return new WaitForEndOfFrame();
            }
            Click("ZoomIn");Click("ZoomIn");Click("ZoomIn");yield return new WaitForEndOfFrame();Capture("03b-gameplay-detail.png");
            Click("SaveProgress");Require("save_control_persists",app.Progress.LastError==null);
            var savedArtworkCells=board.GetFilledIndices();
            var sourceLevel=new ResourcesLevelRepository().Load("level_326863");
            board.RestoreProgress(Enumerable.Range(0,sourceLevel.cells.Length).Where(i=>sourceLevel.cells[i]>=0).ToArray(),true);
            Click("FitBoard");yield return new WaitForEndOfFrame();
            Require("completed_gameplay_has_no_desaturated_cells",board.ArtworkView.ProgressTexture.GetPixels32().All(p=>p.r==255));
            Capture("03c-gameplay-completed-art.png");
            board.ResetBoard();board.RestoreProgress(savedArtworkCells,true);yield return new WaitForEndOfFrame();
            Require("artwork_fixture_restore_preserves_progress",board.FilledCount==savedArtworkCells.Length);
            Click("GameSettings");yield return new WaitForEndOfFrame();Require("game_settings_open",GameObject.Find("GameSettingsBack")!=null);
            Click("GameSettingsBack");yield return new WaitForEndOfFrame();
            Click("BackHome");yield return new WaitForEndOfFrame();Click("TabMy");yield return new WaitForEndOfFrame();
            Capture("04-in-progress.png");Click("MyCompleted");yield return new WaitForEndOfFrame();
            Require("completed_tab_is_round7_cyan",GameObject.Find("MyCompleted").GetComponent<ThemeButtonFeedback>().Surface.Face==YarnTheme.Selected);
            Require("six_completed_cards",FindObjectsOfType<Button>().Count(x=>x.name.StartsWith("LevelCard_"))==6);
            Require("collection_heading_glyphs_rendered",Rendered("heading"));
            Require("collection_heading_matches_reference",Mathf.Abs(GameObject.Find("heading").GetComponent<RectTransform>().anchoredPosition.y+144)<.01f);
            Require("collection_uses_approved_artwork_without_redye",GalleryMaterialsReady());
            Require("completed_collection_statuses_match_saved_work",FindObjectsOfType<ArtworkStatusBadge>().All(x=>x.State==ArtworkProgressState.Completed));
            Require("collection_status_footers_do_not_cover_the_artwork",StatusFootersReady());
            Capture("05-collection.png");Click("TabDaily");yield return new WaitForEndOfFrame();Capture("06-daily.png");
            Click("OpenSettings");yield return new WaitForEndOfFrame();Capture("07-settings.png");
            Click("SettingsBack");yield return new WaitForEndOfFrame();Require("settings_back_navigation",app.ScreenState==AppScreen.Home);
        }
        private void Click(string name)
        {
            Canvas.ForceUpdateCanvases();var go=GameObject.Find(name);if(go==null)throw new Exception("Missing control "+name);
            var rect=go.GetComponent<RectTransform>();var point=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
            var data=new PointerEventData(EventSystem.current){position=point,button=PointerEventData.InputButton.Left};
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(data,hits);if(hits.Count==0)throw new Exception("No hit for "+name);
            var handler=ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            if(handler!=go)throw new Exception("Click "+name+" hit "+hits[0].gameObject.name+" with handler "+(handler!=null?handler.name:"none")+" at "+point);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerClickHandler);
        }
        private void Capture(string name)
        {
            var texture=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(OutputDirectory,name),texture.EncodeToPNG());Destroy(texture);
            if(ReferenceLayoutEvidence.Enabled)
            {
                var page=name=="01-home.png"?"home":name=="03-gameplay.png"?"gameplay":name=="05-collection.png"?"collection":null;
                if(page!=null){ReferenceLayoutEvidence.Capture(Path.Combine(OutputDirectory,"native"),page);ReferenceLayoutEvidence.ProbeFonts(OutputDirectory,page);}
            }
        }
        private static bool Rendered(string name){var go=GameObject.Find(name);return go!=null&&go.GetComponent<ReferenceLabel>().VisibleGlyphBounds.width>0;}
        private static ArtworkStatusBadge Badge(string levelId)=>GameObject.Find("LevelCard_"+levelId).GetComponentInChildren<ArtworkStatusBadge>();
        private static bool StatusFootersReady()
        {
            return FindObjectsOfType<KnitGalleryPreview>().All(card=>
            {
                var footer=card.transform.parent.GetComponentInChildren<ArtworkStatusBadge>();
                if(footer==null||footer.LevelId!=card.LevelId)return false;
                var label=footer.GetComponentInChildren<Text>();
                return card.GetComponent<RectTransform>().offsetMin.y>=ArtworkStatusBadge.Height&&
                    label.text==footer.Caption&&label.preferredWidth<=label.rectTransform.rect.width+.1f&&
                    footer.GetComponentsInChildren<Graphic>().All(x=>!x.raycastTarget);
            });
        }
        private static bool GalleryMaterialsReady()
        {
            var cards=FindObjectsOfType<KnitGalleryPreview>();
            return cards.Length>0&&cards.All(card=>
            {
                var image=card.ArtworkImage;
                var viewport=card.GetComponent<RectTransform>().rect;
                if(image==null)return false;
                var fit=image.material.GetVector("_ArtFit");
                return card.UsesApprovedArtwork&&image!=null&&image.texture.name==card.LevelId&&
                    image.texture.width==1254&&image.texture.height==1254&&image.color==Color.white&&
                    image.material.shader.name=="YarnScapes/UI/ArtworkThumbnail"&&image.texture.filterMode==FilterMode.Bilinear&&
                    card.FillsViewport&&Vector2.Distance(image.rectTransform.rect.size,viewport.size)<.01f&&
                    image.uvRect==new Rect(0,0,1,1)&&fit.x>0&&fit.y>0&&fit.x<=.941f&&fit.y<=.941f&&
                    Mathf.Abs(viewport.width*fit.x-viewport.height*fit.y)<.01f;
            });
        }

        private void Require(string name,bool ok){Check(name,ok);if(!ok)throw new Exception("Failed: "+name);}
        private void Check(string name,bool ok){if(ok)report.checks.Add(name);else report.failures.Add(name);}
        private void OnLog(string message,string trace,LogType type){if(type==LogType.Error||type==LogType.Exception)report.failures.Add(message);}
        private void OnDestroy(){Application.logMessageReceived-=OnLog;}
        [Serializable] private sealed class Report
        {
            public string method="Isolated visual fixtures + actual UGUI raycast controls; separate framework test covers natural weaving and restart.";
            public string resumeDiagnostic;
            public List<string> checks=new List<string>(),failures=new List<string>();
        }
    }
}
