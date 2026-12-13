using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YarnScapes.Core;
using YarnScapes.Infrastructure;
using U = YarnScapes.Presentation.FrameworkUI;

namespace YarnScapes.Presentation
{
    // Home state survives gameplay; only one gameplay session can exist at a time.
    public sealed partial class YarnScapesApp : MonoBehaviour
    {
        public FrameworkRepository Repository { get; private set; }
        public LocalProgressStore Progress { get; private set; }
        public AppScreen ScreenState { get; private set; }
        public HomeTab Tab { get; private set; }
        internal bool ShowingCompleted => Tab == HomeTab.My && myCompleted;
        internal int ListedPlayableCount => browseSequence.Length;
        public string CategoryName { get; private set; }
        public string CurrentLevelId { get; private set; }
        public YarnScapesRuntime Game { get; private set; }
        private GameObject canvas, modal;
        private WarmTransitions transitions;
        private bool myCompleted = true;
        private bool OnlyAvailable => Progress.Settings.availability == ArtworkAvailability.CatalogDefault
            ? Repository.Config.hideUnavailableByDefault : Progress.Settings.availability == ArtworkAvailability.Playable;
        private DateTime month;
        private string message;
        private bool homeReady;
        private AppScreen settingsOrigin;
        private YarnScapesRuntime completedSession;
        internal bool OpenCollectionOnStart { private get; set; }

        private System.Collections.IEnumerator Start()
        {
            // Resolve the device language before anything draws a caption. A build with no
            // translation table still runs: WarmText falls back to its English source.
            WarmText.Apply(Application.systemLanguage);
            Repository=new FrameworkRepository();
            var testPath=FrameworkAcceptanceCapture.OutputDirectory ?? ThemeAcceptanceCapture.OutputDirectory ?? ApprovedWarmCapture.SaveDirectory ?? LibraryTabReturnProbe.SaveDirectory;
            Progress=new LocalProgressStore(testPath==null?null:System.IO.Path.Combine(testPath,"progress.json"),Repository.Config.settings,Repository);
            // Press feedback must honour the saved preference before the first tap, not only
            // after the player opens settings once.
            WarmHaptics.SetEnabled(!Progress.Settings.hapticsDisabled);
            CategoryName="All";
            var today=ApprovedWarmCapture.Today;
            month=new DateTime(today.Year,today.Month,1);
            canvas = new GameObject("AppCanvas");
            canvas.transform.SetParent(transform,false);
            if (!FindObjectOfType<EventSystem>()) new GameObject("EventSystem",typeof(EventSystem),typeof(StandaloneInputModule));
            transitions=WarmTransitions.Create(transform);
            var splash = CreateWarmPage(false,out _).Content;
            transitions.Reveal();
            float centerX=splash.rect.width*.5f, centerY=splash.rect.height*.5f;
            WarmUI.BrandMark(splash,centerX-32,centerY-66,64);
            WarmUI.Label(splash,"BrandName",WarmText.Get("brand"),0,centerY+6,splash.rect.width,45,35,
                WarmUI.Ink,true,600,TextAnchor.MiddleCenter,WarmLibraryFonts.BrandTracking(35));
            yield return new WaitForSecondsRealtime(.5f);
            homeReady = true;
            ShowHome(OpenCollectionOnStart ? HomeTab.My : HomeTab.Library);
        }

        private void LateUpdate()
        {
            if (!homeReady || !pageCanvas || modal || transitions.HasPending) return;
            if (layoutPixels.x == Screen.width && layoutPixels.y == Screen.height &&
                layoutSafeArea == Screen.safeArea && Mathf.Approximately(pageCanvas.scaleFactor,layoutScale) &&
                (pageViewport.rect.size-layoutSize).sqrMagnitude <= .01f) return;
            float position=pageScroll ? pageScroll.verticalNormalizedPosition : 1;
            switch (ScreenState)
            {
                case AppScreen.Home: BuildHome(Tab); break;
                case AppScreen.Settings: BuildSettings(); break;
                case AppScreen.Complete: ClearPage(); BuildCompletedPage(Repository.Find(CurrentLevelId)); break;
            }
            if (pageScroll) pageScroll.verticalNormalizedPosition=position;
        }

        private void ClearPage()
        {
            CloseModal();
            CloseWarmPage();
        }

        private static KnitGalleryPreview CreateArtwork(Transform parent)
        {
            var art = new GameObject("Art", typeof(RectTransform), typeof(RawImage), typeof(KnitGalleryPreview));
            art.transform.SetParent(parent, false);
            U.Place((RectTransform)art.transform, 0, 0, 1, 1);
            return art.GetComponent<KnitGalleryPreview>();
        }
        public static string ArtworkTitle(LevelCatalogEntry entry)=>entry==null?WarmText.Get("detail.untitled"):FriendlyTitle(entry.levelId,entry.displayName);
        public static string FriendlyTitle(string id,string fallback)
        {
            // Artwork names are content, not chrome, but they are read aloud and shipped on
            // every card. A translation table may override them by id without touching code.
            if (WarmText.TryGet("artwork."+id, out var translated)) return translated;
            switch(id)
            {
                case "level_326863":return "Rainbow Star";case "level_326861":return "Cozy Cat";
                case "level_326859":return "Berry Scoop";case "level_326844":return "Purple Bloom";
                case "level_332201":return "Autumn Harvest";case "level_374985":return "Toy Basket";
                case "level_325102":return "Wild Spirit";case "level_338372":return "Little Garden";
                case "level_305683":return "Candy Circle";case "level_374992":return "Pop Party";
                default:return string.IsNullOrWhiteSpace(fallback)?WarmText.Get("detail.untitled"):fallback;
            }
        }
        public void OpenLevel(string id)
        {
            if(ScreenState==AppScreen.Playing) return;
            var entry=Repository.Find(id);
            if(entry==null || !entry.available) { Notice("This artwork is not available on this device yet."); return; }
            if (ScreenState != AppScreen.Complete || Array.IndexOf(playSequence, id) < 0)
            {
                bool fromList = ScreenState == AppScreen.Home && Array.IndexOf(browseSequence, id) >= 0;
                // A completed collection contains no work left to start. Offer a new piece from the library.
                playSequence = fromList && !(Tab == HomeTab.My && myCompleted) ? browseSequence : PlayableLibrary();
            }
            if(Progress.Get(id)?.completed==true) { ShowComplete(id); return; }
            StartGame(id);
        }

        // Freeze the source order before play. A finished piece can immediately
        // disappear from an in-progress collection or a filtered library.
        private string[] browseSequence = Array.Empty<string>();
        private string[] playSequence = Array.Empty<string>();

        private string[] PlayableLibrary()
        {
            return Repository.Category("All", true).Select(level => level.levelId).ToArray();
        }

        private string NextUnfinished(string id)
        {
            int current = Array.IndexOf(playSequence, id);
            if (current < 0)
            {
                playSequence = PlayableLibrary();
                current = Array.IndexOf(playSequence, id);
            }
            for (int step = 1; current >= 0 && step < playSequence.Length; step++)
            {
                string candidate = playSequence[(current + step) % playSequence.Length];
                if (Progress.Get(candidate)?.completed != true) return candidate;
            }
            return null;
        }
        private void StartGame(string id)
        {
            if(new ResourcesLevelRepository().Load(id)==null) { Notice("This artwork could not be opened. Please try another piece."); return; }
            transitions.Navigate(()=>BuildGame(id));
        }

        private void BuildGame(string id)
        {
            float libraryPosition = pageScroll ? pageScroll.verticalNormalizedPosition : 1;
            CurrentLevelId=id; ScreenState=AppScreen.Playing; CloseWarmPage(); canvas.SetActive(false);
            var obj=new GameObject("ActiveGameSession"); obj.transform.SetParent(transform,false);
            Game=obj.AddComponent<YarnScapesRuntime>(); Game.LaunchLevelId=id; Game.SharedProgress=Progress;
            Game.HomeRequested = () => transitions.Navigate(() =>
            {
                BuildHome(Tab);
                if (pageScroll) pageScroll.verticalNormalizedPosition = libraryPosition;
            });
            Game.LevelCompleted=ShowFreshCompletion;
        }

        private void ShowFreshCompletion(string id)
        {
            if (!Game || ScreenState!=AppScreen.Playing || CurrentLevelId!=id) return;
            var entry=Repository.Find(id);
            if (entry==null) return;
            completedSession=Game;
            Game=null;
            ScreenState=AppScreen.Complete;
            var next=NextUnfinished(id);
            Action openNext=null;
            if(next!=null) openNext=()=>OpenLevel(next);
            completedSession.PresentCompletion(entry.sourceResource,true,openNext,()=>
            {
                myCompleted=true;
                ShowHome(HomeTab.My);
            });
        }
        public void ShowComplete(string id)
        {
            if (Repository.Find(id)?.available==true) transitions.Navigate(()=>BuildComplete(id));
        }

        private void BuildComplete(string id)
        {
            var entry = Repository.Find(id);
            if (entry == null || !entry.available) return;
            if(Game!=null) { Game.gameObject.SetActive(false); Destroy(Game.gameObject); Game=null; }
            canvas.SetActive(true);
            CurrentLevelId=id;
            ScreenState=AppScreen.Complete;
            ClearPage();
            BuildCompletedPage(entry);
        }

        private static Camera CanvasCamera(RectTransform rect)
        {
            var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
            return canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        }

        private static Rect ScreenBounds(RectTransform rect)
        {
            var camera = CanvasCamera(rect);
            var min = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.min));
            var max = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.max));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private void Notice(string text)
        {
            if (modal != null) return;
            CancelNavigation();
            modal = ArtworkDialog.Show(pageViewport,"AppDialog",WarmText.Get("dialog.unavailable.title"),text,
                "DialogCancel",WarmText.Get("dialog.gotIt"),CloseModal);
        }

        private void ConfirmReplay(string id)
        {
            if (modal != null) return;
            CancelNavigation();
            modal = ArtworkDialog.Show(pageViewport,"AppDialog",WarmText.Get("dialog.replay.title"),
                WarmText.Get("dialog.replay.body"),
                "DialogCancel",WarmText.Get("dialog.cancel"),CloseModal,
                "DialogConfirm",WarmText.Get("dialog.replay.confirm"),()=>RestartArtwork(id),destructive:true);
        }

        private void RestartArtwork(string id)
        {
            CloseModal();
            if (new ResourcesLevelRepository().Load(id)==null) { Notice(WarmText.Get("dialog.unavailable.body")); return; }
            transitions.Navigate(()=>
            {
                Progress.DeleteLevel(id);
                if (Progress.LastError==null) { BuildGame(id); return; }
                modal=ArtworkDialog.Show(pageViewport,"AppDialog",WarmText.Get("dialog.saveChanges.title"),
                    WarmText.Get("dialog.saveChanges.body"),"DialogCancel",WarmText.Get("dialog.cancel"),CloseModal,
                    "DialogConfirm",WarmText.Get("dialog.retry"),()=>RestartArtwork(id));
            });
        }

        private void Confirm(string text,Action confirm)
        {
            if (modal != null) return;
            CancelNavigation();
            modal = ArtworkDialog.Show(pageViewport,"AppDialog",WarmText.Get("dialog.leave.title"),text,
                "DialogCancel",WarmText.Get("dialog.cancel"),CloseModal,
                "DialogConfirm",WarmText.Get("dialog.leave.confirm"),()=>{CloseModal();transitions.Navigate(confirm);});
        }
        private void CloseModal()
        {
            WarmOverlayFade.Dismiss(modal);
            modal=null;
            // The dialog's controls died with it. Re-register the page underneath, or navigation
            // has no live control left to start from and the ring stays hidden until a rebuild.
            if (pageViewport) WarmFocus.Begin(pageViewport);
        }
        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) HandleHomeBack();
        }
        internal void HandleHomeBack()
        {
            if (ScreenState == AppScreen.Playing) return;
            if (completedSession)
            {
                if (!transitions.HasPending && !completedSession.TrySkipCompletion()) ShowHome(Tab);
                return;
            }
            if(modal!=null) CloseModal();
            else if (CancelNavigation()) return;
            else if (ScreenState==AppScreen.Settings) ReturnFromSettings();
            else if (ScreenState==AppScreen.Complete) ShowHome(Tab);
            else if (Tab!=HomeTab.Library) ShowHome(HomeTab.Library);
            else Confirm(WarmText.Get("dialog.leave.body"),Application.Quit);
        }
    }
}
