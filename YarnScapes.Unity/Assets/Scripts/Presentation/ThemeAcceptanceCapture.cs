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
            var fixtures = repository.Category("All", true).Take(3).ToArray();
            // Keep the third visible card fresh and seed enough completed pieces to exercise the collection.
            foreach(var entry in repository.Category("All", true).Where(x=>x.levelId!=fixtures[0].levelId && x.levelId!=fixtures[2].levelId).Take(7))
            {
                var level=levels.Load(entry.levelId);var cells=Enumerable.Range(0,level.cells.Length).Where(i=>level.cells[i]>=0).ToArray();
                store.SaveLevel(level,cells.Length,true,cells);
            }
            var first=levels.Load(fixtures[0].levelId);var filled=Enumerable.Range(0,first.cells.Length).Where(i=>first.cells[i]>=0).ToArray();
            var partial=filled.Take(Mathf.FloorToInt(filled.Length*.68f)).ToArray();
            store.SaveLevel(first,partial.Length,false,partial);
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
                if (WarmTransitions.Busy) yield return new WaitUntil(() => !WarmTransitions.Busy);
            }
            Check("normal_user_save_unchanged",userBefore==(File.Exists(userPath)?File.ReadAllText(userPath):null));
            File.WriteAllText(Path.Combine(OutputDirectory,"theme-checks.json"),JsonUtility.ToJson(report,true));
            Application.Quit(report.failures.Count==0?0:2);
        }
        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(2);
            var app=FindObjectOfType<YarnScapesApp>();Require("home_loaded",app!=null&&app.Tab==HomeTab.Library);
            var fixtures = app.Repository.Category("All", true).Select(entry=>entry.levelId).Take(3).ToArray();
            // Fredoka is a round-7 leftover kept only for the design-reference scene, which
            // addresses it by GUID. What ships in the warm UI is Rubik; assert that instead.
            Require("bundled_rounded_font",WarmLibraryFonts.Rubik(500)!=null &&
                WarmLibraryFonts.Rubik(500).name.Contains("Rubik"));
            Require("selected_library_is_round7_cyan",GameObject.Find("TabLibrary").GetComponent<ThemeButtonFeedback>().Surface.Face==YarnTheme.Selected);
            Require("selected_library_uses_ink_text_and_icon",GameObject.Find("nav-home-label").GetComponent<Text>().color==YarnTheme.Ink &&
                GameObject.Find("TabLibrary").GetComponentInChildren<YarnIcon>().color==YarnTheme.Ink);
            var resume=GameObject.Find("ContinueLast").GetComponent<Button>();
            Require("resume_action_is_coral",resume.GetComponent<ThemeButtonFeedback>().Surface.Face==YarnTheme.Coral);
            Require("coral_action_text_is_ink",resume.GetComponentInChildren<Text>().color==YarnTheme.Ink);
            yield return new WaitForEndOfFrame();
            Require("home_action_has_phone_touch_target",resume.GetComponent<RectTransform>().rect.height>=125);
            Require("home_action_uses_clean_coral_skin",resume.GetComponentInChildren<ToySurface>().Skin==UIArtV2.Coral);
            Require("transparent_brand_loaded",GameObject.Find("YarnScapesBrand").GetComponent<Image>().sprite==UIArtV2.Logo);
            Require("home_and_action_glyphs_rendered",Rendered("heading")&&Rendered("resume-title")&&Rendered("nav-home-label")&&resume.GetComponentInChildren<ReferenceLabel>().VisibleGlyphBounds.width>0);
            Require("home_material_matches_saved_stitch_positions",GalleryMaterialsReady());
            Require("home_shows_all_three_saved_progress_states",
                Badge(fixtures[0]).State==ArtworkProgressState.InProgress&&Badge(fixtures[0]).Percentage==68&&
                Badge(fixtures[1]).State==ArtworkProgressState.Completed&&Badge(fixtures[1]).Percentage==100&&
                Badge(fixtures[2]).State==ArtworkProgressState.NotStarted&&Badge(fixtures[2]).Percentage==0);
            Require("every_thumbnail_has_a_nonblocking_status_footer",StatusFootersReady());
            Require("retained_kitten_is_in_library", app.Repository.Category("All",true).Any(e=>e.levelId=="level_90000001"));
            Require("categories_use_live_labels_and_large_targets",new[]{"All","Animal","Nature","Food"}.All(id=>
            {
                var button=GameObject.Find("Category_"+id);
                return button.GetComponent<RectTransform>().rect.height>=125&&button.GetComponentInChildren<Text>().fontSize>=38;
            }));
            Require("not_started_badge_uses_slate_text",Badge(fixtures[2]).GetComponentInChildren<Text>().color==YarnTheme.Hex(0x515E6C));
            Capture("01-home.png",GameObject.Find("ResumeProgress").GetComponent<RectTransform>());
            Click("Category_Animal");yield return new WaitForEndOfFrame();
            var animalCards=FindObjectsOfType<Button>().Where(x=>x.name.StartsWith("LevelCard_")).ToArray();
            Require("category_filter_keeps_real_items",app.CategoryName=="Animal"&&animalCards.Length>0&&animalCards.All(x=>app.Repository.Category("Animal",true).Any(e=>"LevelCard_"+e.levelId==x.name)));
            Require("selected_category_indicator_follows_filter",GameObject.Find("Category_Animal").transform.Find("Surface/SelectionUnderline")!=null &&
                GameObject.Find("Category_All").transform.Find("Surface/SelectionUnderline")==null);
            Require("retained_kitten_visible_in_animal", animalCards.Any(b=>b.name=="LevelCard_level_90000001"));
            Require("visible_category_row_does_not_jump",Mathf.Abs(GameObject.Find("CategoryStrip").GetComponent<ScrollRect>().horizontalNormalizedPosition)<.001f);
            Click("Category_All");yield return new WaitForEndOfFrame();resume=GameObject.Find("ContinueLast").GetComponent<Button>();
            var pointer=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};
            ExecuteEvents.Execute(resume.gameObject,pointer,ExecuteEvents.pointerDownHandler);
            yield return new WaitForEndOfFrame();Require("button_press_feedback",resume.GetComponent<ThemeButtonFeedback>().Surface.Pressed);Capture("02-button-pressed.png");
            ExecuteEvents.Execute(resume.gameObject,pointer,ExecuteEvents.pointerUpHandler);
            Click("ContinueLast");yield return new WaitForSecondsRealtime(20);
            var board=FindObjectOfType<PixelBoardRenderer>();
            report.resumeDiagnostic="screen="+app.ScreenState+"; level="+app.CurrentLevelId+"; actual="+(board!=null?board.FilledCount:-1)+"; expected="+app.Progress.Get(fixtures[0]).filledCells;
            if(board==null||board.FilledCount!=app.Progress.Get(fixtures[0]).filledCells)Capture("failed-resume.png");
            Require("saved_board_restored",board!=null&&board.FilledCount==app.Progress.Get(fixtures[0]).filledCells);
            Require("playable_board_knits_from_approved_artwork",board.UsesArtworkReveal&&board.ArtworkView.Artwork.name==fixtures[0]&&
                board.ArtworkView.GetComponent<RawImage>().materialForRendering.shader.name=="WeaveKit/UI/KnittedArtwork");
            var color=Enumerable.Range(0,new ResourcesLevelRepository().Load(fixtures[0]).palette.Length).First(i=>board.Remaining(i)>0);
            var viewport=FindObjectOfType<BoardViewportInput>();
            var zoomBeforeSelection=viewport.Zoom;
            var panBeforeSelection=viewport.Pan;
            GameObject.Find("Color_"+(color+1)).GetComponent<Button>().onClick.Invoke();
            yield return new WaitForEndOfFrame();
            Require("selected_spool_preserves_board_view",board.SelectedColor==color && Mathf.Approximately(viewport.Zoom,zoomBeforeSelection) &&
                Vector2.Distance(viewport.Pan,panBeforeSelection)<.01f);
            Require("spools_use_occluded_continuous_winding",FindObjectsOfType<WoundSpoolGraphic>().Length==new ResourcesLevelRepository().Load(fixtures[0]).palette.Length);
            Capture("03a-selected-spool.png");
            Require("knitting_opens_with_full_artwork", Mathf.Approximately(viewport.Zoom, 1));
            var selectedSpool=GameObject.Find("Color_"+(color+1));
            var ring=selectedSpool.transform.Find("Material/SelectionRing").GetComponent<Image>();
            var number=selectedSpool.transform.Find("Number").GetComponent<Text>();
            Require("selected_spool_has_ring_and_plain_ink_number",ring.gameObject.activeInHierarchy &&
                number.text==(color+1).ToString() && number.font==WarmLibraryFonts.PageRubik(500) &&
                number.color==(Color)WarmUI.Ink && number.GetComponent<Image>()==null);
            Capture("03-gameplay.png");
            if(GameObject.Find("MoreColors")!=null)
            {
                Click("MoreColors");yield return new WaitForEndOfFrame();
                Require("palette_next_control_scrolls",GameObject.Find("Palette").GetComponent<ScrollRect>().horizontalNormalizedPosition>0);
                GameObject.Find("Color_"+(color+1)).GetComponent<Button>().onClick.Invoke();yield return new WaitForEndOfFrame();
            }
            Require("wheel_zoom_reveals_stitch_numbers",RuntimeAcceptanceCapture.ScrollBoard(viewport,7) && viewport.NumbersVisible);
            yield return new WaitForEndOfFrame();Capture("03b-gameplay-detail.png");
            var savedArtworkCells=board.GetFilledIndices();
            var sourceLevel=new ResourcesLevelRepository().Load(fixtures[0]);
            board.RestoreProgress(Enumerable.Range(0,sourceLevel.cells.Length).Where(i=>sourceLevel.cells[i]>=0).ToArray(),true);
            Require("wheel_zoom_restores_overview",RuntimeAcceptanceCapture.ScrollBoard(viewport,-7) && Mathf.Approximately(viewport.Zoom,1));
            yield return new WaitForEndOfFrame();
            var progressPixels = board.ArtworkView.ProgressTexture.GetPixels32();
            Require("completed_chart_has_all_stitches_and_plain_background", Enumerable.Range(0, sourceLevel.cells.Length).All(i =>
            {
                var pixel = progressPixels[(sourceLevel.height - 1 - i / sourceLevel.width) * sourceLevel.width + i % sourceLevel.width];
                return pixel.g == 0 && (sourceLevel.cells[i] >= 0 ? pixel.b == 255 && pixel.r == 255 : pixel.b == 0);
            }));
            Capture("03c-gameplay-completed-art.png");
            board.ResetBoard();board.RestoreProgress(savedArtworkCells,true);yield return new WaitForEndOfFrame();
            Require("artwork_fixture_restore_preserves_progress",board.FilledCount==savedArtworkCells.Length);
            Click("GameSettings");yield return new WaitForEndOfFrame();Require("game_settings_open",GameObject.Find("GameSettingsBack")!=null);
            for(int i=0;i<2;i++)
            {
                var state=GameObject.Find("GameMusic").transform.Find("Switch").GetComponent<Image>();
                bool on=app.Progress.Settings.musicEnabled;
                var label=state.GetComponentInChildren<Text>();
                Require("game_music_"+(on?"on":"off")+"_colors",label.text==(on?"ON":"OFF") && label.color==YarnTheme.Ink &&
                    state.color==(on?YarnTheme.Selected:YarnTheme.Paper));
                Click("GameMusic");yield return new WaitForEndOfFrame();
            }
            Click("GameSettingsBack");yield return new WaitForEndOfFrame();
            Click("BackHome");yield return new WaitForEndOfFrame();
            var persisted = new LocalProgressStore(Path.Combine(OutputDirectory,"progress.json")).Get(sourceLevel.levelId);
            Require("leaving_persists_exact_stitches",app.ScreenState==AppScreen.Home && app.Progress.LastError==null &&
                persisted!=null && persisted.filledIndices.SequenceEqual(savedArtworkCells));
            Click("TabMy");yield return new WaitForEndOfFrame();
            Capture("04-in-progress.png");Click("MyCompleted");yield return new WaitForEndOfFrame();
            Require("completed_tab_is_round7_cyan",GameObject.Find("MyCompleted").GetComponent<ThemeButtonFeedback>().Surface.Face==YarnTheme.Selected);
            var albumCards=FindObjectsOfType<Button>().Where(x=>x.name.StartsWith("LevelCard_")).ToArray();
            var completedCount=app.Progress.Records.Count(x=>x.completed);
            Require("completed_album_exposes_all_pages",albumCards.Length>0&&
                (albumCards.Length==completedCount || GameObject.Find("NextArtworkPage")?.GetComponent<Button>().interactable==true));
            Require("collection_heading_glyphs_rendered",Rendered("heading"));
            var heading=GameObject.Find("heading").GetComponent<RectTransform>();
            var filters=GameObject.Find("CollectionFilters").GetComponent<RectTransform>();
            Require("collection_heading_is_above_filters",-heading.anchoredPosition.y+heading.rect.height<=-filters.anchoredPosition.y);
            Require("collection_material_matches_saved_stitch_positions",GalleryMaterialsReady());
            Require("completed_collection_statuses_match_saved_work",FindObjectsOfType<ArtworkStatusBadge>().All(x=>x.State==ArtworkProgressState.Completed));
            Require("collection_status_footers_do_not_cover_the_artwork",StatusFootersReady());
            Capture("05-collection.png");Click("TabDaily");yield return new WaitForEndOfFrame();Capture("06-daily.png");
            Click("OpenSettings");yield return new WaitForEndOfFrame();Capture("07-settings.png");
            Click("SettingsBack");yield return new WaitForEndOfFrame();Require("settings_back_navigation",app.ScreenState==AppScreen.Home);
            app.OpenLevel(fixtures[1]);yield return new WaitForEndOfFrame();
            Click("ReplayArtwork");yield return new WaitForEndOfFrame();
            var restart=GameObject.Find("DialogConfirm").GetComponent<Button>();
            Require("replay_confirmation_has_destructive_surface_and_warning",restart.GetComponent<ThemeButtonFeedback>().Surface.Face==YarnTheme.Destructive &&
                restart.GetComponentInChildren<Text>().color==YarnTheme.Ivory && restart.GetComponentInChildren<YarnIcon>().Kind==YarnIconKind.Warning);
            Click("DialogCancel");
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
        private void Capture(string name,RectTransform progressTrack=null)
        {
            var texture=ScreenCapture.CaptureScreenshotAsTexture();
            if(progressTrack!=null)
            {
                // The seeded artwork is 68% complete. Read both sides of its bar away from the rounded caps.
                float LuminanceAt(float x)
                {
                    var local=Rect.NormalizedToPoint(progressTrack.rect,new Vector2(x,.5f));
                    var point=RectTransformUtility.WorldToScreenPoint(null,progressTrack.TransformPoint(local));
                    var rgb=texture.GetPixel(Mathf.FloorToInt(point.x*texture.width/Screen.width),Mathf.FloorToInt(point.y*texture.height/Screen.height)).linear;
                    return .2126f*rgb.r+.7152f*rgb.g+.0722f*rgb.b;
                }
                float fill=LuminanceAt(.30f),track=LuminanceAt(.85f);
                Check("rendered_progress_fill_contrasts_with_track",(track+.05f)/(fill+.05f)>=3f);
            }
            File.WriteAllBytes(Path.Combine(OutputDirectory,name),texture.EncodeToPNG());Destroy(texture);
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
            var app=FindObjectOfType<YarnScapesApp>();
            return cards.Length>0 && cards.All(card=>
            {
                var image=card.ArtworkImage;
                var entry=app.Repository.Find(card.LevelId);
                if(!card.UsesApprovedArtwork || image==null || entry==null) return false;
                var source=Resources.Load<Texture2D>(entry.sourceResource);
                var size=image.rectTransform.rect.size;
                var host=((RectTransform)card.transform).rect.size;
                return source!=null && image.texture==source && image.color==Color.white &&
                    MatchesSavedStitches(image.material, entry, app.Progress.Get(entry.levelId)) && image.uvRect==new Rect(0,0,1,1) &&
                    size.x>0 && size.y>0 && size.x<=host.x+.1f && size.y<=host.y+.1f &&
                    Mathf.Abs(size.x/size.y-(float)source.width/source.height)<.01f;
            });
        }

        private static bool MatchesSavedStitches(Material material, CatalogLevel entry, LevelProgressRecord record)
        {
            if (record?.completed == true) return material == Graphic.defaultGraphicMaterial;
            if (material == null || !material.IsKeywordEnabled("GALLERY_STITCHES")) return false;
            var mask = material.GetTexture("_ProgressTex");
            if (mask == null) return false;
            var filled = new System.Collections.Generic.HashSet<int>(record?.filledIndices ?? Array.Empty<int>());
            if (filled.Count > 0 && (mask.width != entry.width || mask.height != entry.height)) return false;
            var target = RenderTexture.GetTemporary(entry.width, entry.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var capture = new Texture2D(entry.width, entry.height, TextureFormat.RGBA32, false, true);
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(mask, target);
                RenderTexture.active = target;
                capture.ReadPixels(new Rect(0, 0, entry.width, entry.height), 0, 0);
                var pixels = capture.GetPixels32();
                for (int y = 0; y < entry.height; y++)
                for (int x = 0; x < entry.width; x++)
                {
                    int expected = filled.Contains(y * entry.width + x) ? 255 : 0;
                    if (pixels[(entry.height - 1 - y) * entry.width + x].r != expected) return false;
                }
                return true;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Destroy(capture);
            }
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
