using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WeaveKit.Unity;
using YarnScapes.Core;
using YarnScapes.Infrastructure;
using YarnScapes.Presentation.Blueprint;

namespace YarnScapes.Presentation
{
    public sealed partial class ApprovedWarmCapture
    {
#if YARNSCAPES_LOCAL_FONT_PREVIEW
        private const bool LocalFontPreviewBuild = true;
#else
        private const bool LocalFontPreviewBuild = false;
#endif
        private const string CardPrefix="LevelCard_";
        [Serializable] private sealed class Interaction
        {
            public string id, detail;
            public bool passed;
        }
        [Serializable] private sealed class LibraryRun
        {
            public string scene,buildGUID,unityVersion;
            public bool development,localFontPreview,rootVisible;
            public int logicalWidth,logicalHeight;
            public List<Interaction> checks=new List<Interaction>();
            public List<string> cardsAtStartup=new List<string>();
            public string regularFont,boldFont;
        }
        private LibraryRun review;
        private string reviewPath;
        private void Record(string id, bool pass, string detail)
        {
            review.checks.Add(new Interaction { id=id, passed=pass, detail=detail });
            File.WriteAllText(reviewPath, JsonUtility.ToJson(review,true));
            if (!pass) throw new InvalidOperationException(id+": "+detail);
        }

        private IEnumerator RunLibraryReview()
        {
            yield return Await(()=>UnityEngine.Rendering.SplashScreen.isFinished, "startup splash");
            // Refresh the seeded resume fixture by navigating through the live Bootstrap tabs.
            yield return UseButton("TabDaily");
            yield return UseButton("TabLibrary");
            foreach(var size in Sizes)
            {
                yield return SizeForReview(size);
                yield return Capture("library",size);
            }
            // Capture the same initial fixture everywhere before interaction tests can change the last-played record.
            foreach(var size in Sizes)
            {
                yield return SizeForReview(size);
                Seed(new ResourcesLevelRepository().Load(Sunflower),false);
                yield return UseButton("TabDaily");
                yield return UseButton("TabLibrary");
                yield return TestLibrary(size);
            }
        }

        private IEnumerator SizeForReview(Vector2Int size)
        {
            int w=size.x*2,h=size.y*2;
            Screen.SetResolution(w,h,FullScreenMode.Windowed);
            yield return Await(()=>Screen.width==w && Screen.height==h,"window "+w+"x"+h);
            // Let the native responsive layout, ScrollRect bounds and the window swap chain settle.
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return new WaitForEndOfFrame();
        }

        private static Button[] LibraryCards() => GameObject.Find("WarmLibraryCanvas")
            .GetComponentsInChildren<Button>().Where(b=>b.name.StartsWith(CardPrefix,StringComparison.Ordinal)).ToArray();

        private IEnumerator TestLibrary(Vector2Int size)
        {
            reviewPath=Path.Combine(Output,"library-"+size.x+".interactions.json");
            review=new LibraryRun { scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,
                buildGUID=Application.buildGUID,unityVersion=Application.unityVersion,development=Debug.isDebugBuild,localFontPreview=LocalFontPreviewBuild,
                rootVisible=GameObject.Find("WarmLibraryViewport")!=null,logicalWidth=size.x,logicalHeight=size.y };
            Record("bootstrap",review.scene=="Bootstrap" && review.rootVisible && app.Tab==HomeTab.Library,
                "Bootstrap / "+app.ScreenState+" / "+app.Tab);
            review.regularFont="Rubik Regular";
            review.boldFont="Rubik Bold";
            review.cardsAtStartup=LibraryCards().Select(b=>b.name.Substring(CardPrefix.Length)).ToList();
            Record("catalog-order",review.cardsAtStartup.Take(4).SequenceEqual(new[]{"level_90000001","level_90000003","level_90000002","level_90000008"}),
                string.Join(", ",review.cardsAtStartup.Take(4)));
            // A featured piece (or both pieces in a two-item category) is shown in
            // the large card layout instead of being duplicated in the grid.
            foreach (string name in new[]{"Animal","Nature","Objects","Mandala","All"})
            {
                yield return SelectLibraryCategory(name);
                CheckLibraryCategory(name);
            }
            if (size.y==668)
            {
                yield return SelectLibraryCategory("Food");
                CheckLibraryCategory("Food");
                yield return SelectLibraryCategory("All");
            }
            if(size.y==668)
            {
                app.HandleHomeBack();
                yield return null;
                yield return new WaitForEndOfFrame();
                var cancel=GameObject.Find("DialogCancel").GetComponent<Button>();
                var leave=GameObject.Find("DialogConfirm").GetComponent<Button>();
                var body=ScreenRect(GameObject.Find("DialogBody").GetComponent<RectTransform>());
                var cancelRect=ScreenRect((RectTransform)cancel.transform);
                var leaveRect=ScreenRect((RectTransform)leave.transform);
                Record("exit-dialog",FitsSafeArea(body) && FitsSafeArea(cancelRect) && FitsSafeArea(leaveRect) &&
                    FindHit(cancel,out _,out _) && FindHit(leave,out _,out _),
                    "dialog="+body+", cancel="+cancelRect+", leave="+leaveRect);
                yield return UseButton(cancel);
                Record("exit-cancel",!GameObject.Find("DialogBody") && GameObject.Find("WarmLibraryViewport"),app.Tab.ToString());

                const string cameraId="level_90000003";
                yield return UseButton(CardPrefix+cameraId);
                Record("completed-card",app.ScreenState==AppScreen.Complete && app.CurrentLevelId==cameraId && GameObject.Find("CompleteHome"),
                    app.ScreenState+" / "+app.CurrentLevelId);
                yield return UseButton("CompleteHome");
                Record("completed-return",app.Tab==HomeTab.Library && GameObject.Find("WarmLibraryViewport"),app.Tab.ToString());
            }
            yield return UseButton("OpenSettings");
            Record("settings-open", app.ScreenState==AppScreen.Settings, app.ScreenState.ToString());
            if(size.y==668)
            {
                yield return UseButton("Setting_ShowCompleted");
                yield return UseButton("SettingsBack");
                Record("hide-completed",!app.Progress.Settings.showCompleted && !GameObject.Find(CardPrefix+"level_90000003") &&
                    LibraryCards().Length==review.cardsAtStartup.Count-1,"visible cards="+LibraryCards().Length);
                yield return UseButton("OpenSettings");
                yield return UseButton("Setting_ShowCompleted");
            }
            yield return UseButton("SettingsBack");
            if(size.y==668)
                Record("restore-completed",app.Progress.Settings.showCompleted && GameObject.Find(CardPrefix+"level_90000003") &&
                    LibraryCards().Length==review.cardsAtStartup.Count,"visible cards="+LibraryCards().Length);
            Record("settings-return", app.Tab==HomeTab.Library && GameObject.Find("WarmLibraryCanvas"),app.Tab.ToString());
            yield return UseButton("TabDaily");
            Record("daily",app.Tab==HomeTab.Daily && GameObject.Find("DailyStatus"),Label("DailyStatus"));
            yield return UseButton("TabMy");
            Record("collection",app.Tab==HomeTab.My && GameObject.Find("MyCompleted"),Label("summary"));
            yield return UseButton("TabLibrary");
            yield return UseButton("ContinueLast");
            yield return Await(()=>FindObjectOfType<PixelBoardRenderer>()!=null,"restored board");
            var board=FindObjectOfType<PixelBoardRenderer>();
            Record("resume",app.CurrentLevelId==Sunflower && board.FilledCount==240 && board.TotalCount==720,
                app.CurrentLevelId+" | "+board.FilledCount+"/"+board.TotalCount);
            yield return UseButton("BackHome");
            yield return Await(()=>GameObject.Find("WarmLibraryViewport"),"return to library");
            var initialCard=LibraryCards().First();
            string firstId=initialCard.name.Substring(CardPrefix.Length);
            yield return UseButton(initialCard);
            yield return Await(()=>app.ScreenState==AppScreen.Playing && FindObjectOfType<PixelBoardRenderer>()!=null,"first artwork");
            Record("card-open",app.CurrentLevelId==firstId,app.CurrentLevelId);
            yield return UseButton("BackHome");

            if(size.y==668)
            {
                var scroll=GameObject.Find("WarmLibraryCanvas").GetComponentsInChildren<ScrollRect>().First(s=>s.vertical);
                var last=LibraryCards().Last();
                string lastId=last.name.Substring(CardPrefix.Length);
                bool visibleBefore=FindHit(last,out _,out _);
                float start=scroll.verticalNormalizedPosition;
                int gestures=0;
                while(!FindHit(last,out _,out _) && gestures<40)
                {
                    Swipe(scroll,false,true);
                    gestures++;
                    yield return null;
                    yield return new WaitForEndOfFrame();
                }
                bool visibleAfter=FindHit(last,out _,out _);
                Record("short-scroll",!visibleBefore && visibleAfter && gestures>0 && scroll.verticalNormalizedPosition<start,
                    "gestures="+gestures+", normalized="+start+" to "+scroll.verticalNormalizedPosition+", last="+lastId);
                yield return UseButton(last);
                yield return Await(()=>app.ScreenState==AppScreen.Playing || app.ScreenState==AppScreen.Complete,"last artwork");
                Record("last-card-open",app.CurrentLevelId==lastId,app.CurrentLevelId);
                yield return UseButton(app.ScreenState==AppScreen.Complete?"CompleteHome":"BackHome");
                var restoredLast=GameObject.Find(CardPrefix+lastId).GetComponent<Button>();
                Record("restore-scroll",FindHit(restoredLast,out _,out _),"last card remains reachable: "+lastId);
            }
            Record("returned-to-library",app.ScreenState==AppScreen.Home && app.Tab==HomeTab.Library && GameObject.Find("WarmLibraryViewport"),
                app.ScreenState+" / "+app.Tab);
        }

        private IEnumerator SelectLibraryCategory(string name)
        {
            for (int i=0; i<24; i++)
            {
                var target = GameObject.Find("Category_"+name).GetComponent<Button>();
                if (Reachable(target.name))
                {
                    if (app.CategoryName!=name) yield return UseButton(target);
                    yield break;
                }
                var scroll = target.GetComponentInParent<ScrollRect>();
                bool ahead = ScreenRect((RectTransform)target.transform).center.x > Screen.width/2f;
                Swipe(scroll,true,ahead);
                yield return null;
                yield return Settled();
            }
            throw new InvalidOperationException("Unreachable category "+name);
        }

        private void CheckLibraryCategory(string name)
        {
            var expected=app.Repository.Category(name,true)
                .Where(x=>app.Progress.Settings.showCompleted || app.Progress.Get(x.levelId)?.completed!=true)
                .Select(YarnScapesApp.ArtworkTitle).OrderBy(s=>s).ToArray();
            var root=GameObject.Find("LibraryBody");
            var featured=root.GetComponentsInChildren<Text>().Where(t=>t.name=="resume-title").Select(t=>t.text);
            var cards=LibraryCards().Where(b=>b.IsInteractable()).Select(b=>
                YarnScapesApp.ArtworkTitle(app.Repository.Find(b.name.Substring(CardPrefix.Length))));
            var actual=cards.Concat(featured).OrderBy(s=>s).ToArray();
            Record("category-"+name,app.CategoryName==name && expected.Length>0 && actual.SequenceEqual(expected),
                app.CategoryName+" | "+string.Join(",",actual));
        }

        private static IEnumerator UseButton(string name)
        {
            yield return Settled();
            yield return UseButton(GameObject.Find(name)?.GetComponent<Button>());
        }

        private static IEnumerator UseButton(Button button)
        {
            if(!button || !button.IsInteractable()) throw new InvalidOperationException("Missing or disabled "+(button?button.name:"Button"));
            Canvas.ForceUpdateCanvases();
            if(!FindHit(button,out var hit,out var pointer)) throw new InvalidOperationException("Unreachable button "+button.name);
            ExecuteEvents.ExecuteHierarchy(hit,pointer,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hit,pointer,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(hit,pointer,ExecuteEvents.pointerClickHandler);
            yield return null;
            yield return Settled();
            yield return new WaitForEndOfFrame();
        }

        private static Rect ScreenRect(RectTransform rect)
        {
            var canvas=rect.GetComponentInParent<Canvas>().rootCanvas;
            var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            var corners=new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 lo=RectTransformUtility.WorldToScreenPoint(camera,corners[0]),hi=RectTransformUtility.WorldToScreenPoint(camera,corners[2]);
            return Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y);
        }

        private static bool FitsSafeArea(Rect rect)
        {
            var safe=Screen.safeArea;
            return rect.width>0 && rect.height>0 && rect.xMin>=safe.xMin-.01f && rect.yMin>=safe.yMin-.01f &&
                rect.xMax<=safe.xMax+.01f && rect.yMax<=safe.yMax+.01f;
        }

        private static bool FindHit(Button button,out GameObject hit,out PointerEventData pointer)
        {
            var rect=(RectTransform)button.transform;
            var screen=ScreenRect(rect);
            var lo=screen.min; var hi=screen.max;
            foreach(float y in new[]{.5f,.15f,.85f})
            foreach(float x in new[]{.5f,.20f,.80f})
            {
                Vector2 pos=new Vector2(Mathf.Lerp(lo.x,hi.x,x),Mathf.Lerp(lo.y,hi.y,y));
                if(!Screen.safeArea.Contains(pos)) continue;
                pointer=new PointerEventData(EventSystem.current){position=pos,button=PointerEventData.InputButton.Left};
                var hits=new List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer,hits);
                if(hits.Count>0 && hits[0].gameObject.GetComponentInParent<Button>()==button)
                { hit=hits[0].gameObject; return true; }
            }
            pointer=null;hit=null;return false;
        }

        private static void Swipe(ScrollRect scroll,bool horizontal,bool forward)
        {
            var rect=scroll.viewport?scroll.viewport:(RectTransform)scroll.transform;
            var canvas=rect.GetComponentInParent<Canvas>().rootCanvas;
            var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            var bounds=rect.rect;
            float begin=horizontal?.8f:.25f, end=horizontal?.25f:.8f;
            if(!forward) { float temp=begin;begin=end;end=temp; }
            Vector2 localFrom=horizontal?new Vector2(Mathf.Lerp(bounds.xMin,bounds.xMax,begin),bounds.center.y):
                new Vector2(bounds.center.x,Mathf.Lerp(bounds.yMin,bounds.yMax,begin));
            Vector2 localTo=horizontal?new Vector2(Mathf.Lerp(bounds.xMin,bounds.xMax,end),bounds.center.y):
                new Vector2(bounds.center.x,Mathf.Lerp(bounds.yMin,bounds.yMax,end));
            Vector2 from=RectTransformUtility.WorldToScreenPoint(camera,rect.TransformPoint(localFrom));
            Vector2 to=RectTransformUtility.WorldToScreenPoint(camera,rect.TransformPoint(localTo));
            var p=new PointerEventData(EventSystem.current){position=from,pressPosition=from,button=PointerEventData.InputButton.Left};
            var hits=new List<RaycastResult>();
            EventSystem.current.RaycastAll(p,hits);
            if(hits.Count==0 || hits[0].gameObject.GetComponentInParent<ScrollRect>()!=scroll) throw new InvalidOperationException("Scroll gesture missed the library");
            p.pointerPressRaycast=hits[0];
            ExecuteEvents.Execute(scroll.gameObject,p,ExecuteEvents.initializePotentialDrag);
            // The EventSystem begins dragging after the pointer crosses its drag threshold.
            p.delta = (to-from).normalized * (EventSystem.current.pixelDragThreshold+1);
            p.position = from + p.delta;
            ExecuteEvents.Execute(scroll.gameObject,p,ExecuteEvents.beginDragHandler);
            p.position=to;p.delta=to-from;
            ExecuteEvents.Execute(scroll.gameObject,p,ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(scroll.gameObject,p,ExecuteEvents.endDragHandler);
        }
    }
}
