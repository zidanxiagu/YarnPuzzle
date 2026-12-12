using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using YarnScapes.Core;
using YarnScapes.Infrastructure;

namespace YarnScapes.Presentation
{
    // An independent save and input driver. LogicalScale follows the ordinary platform branch.
    public sealed class LibraryTabReturnProbe : MonoBehaviour
    {
        internal static readonly string Output=Arg("--library-tab-proof");
        internal static readonly string SaveDirectory=Output==null?null:Path.Combine(Output,".fresh-"+Guid.NewGuid().ToString("N"));
        public static Action<int,int> SetGameViewSize;
        public static Action<int> FinishEditor;
        private static readonly Vector2Int[] Profiles = {
            new Vector2Int(1080,2340), new Vector2Int(1290,2796), new Vector2Int(1272,2812),
            new Vector2Int(720,1600), new Vector2Int(752,1336), new Vector2Int(780,1688),
            new Vector2Int(1152,1536), new Vector2Int(1400,1480)
        };
        private YarnScapesApp app;

        private static string Arg(string flag)
        {
            string[] args=Environment.GetCommandLineArgs();
            int idx=Array.IndexOf(args,flag);
            return idx>=0 && idx+1<args.Length ? args[idx+1] : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Seed()
        {
            if(Output==null)return;
            Directory.CreateDirectory(Output);
            if(ApprovedWarmCapture.SaveDirectory!=null || ThemeAcceptanceCapture.OutputDirectory!=null || FrameworkAcceptanceCapture.OutputDirectory!=null)
                throw new InvalidOperationException("Specify only --library-tab-proof; production density must remain active.");
            var levels=new ResourcesLevelRepository();
            var store=new LocalProgressStore(Path.Combine(SaveDirectory,"progress.json"));
            foreach(var id in new[]{"level_90000001","level_90000003"})
            {
                var level=levels.Load(id);
                var cells=Enumerable.Range(0,level.cells.Length).Where(i=>level.cells[i]>=0 && level.cells[i]!=level.emptyCellValue).ToArray();
                store.SaveLevel(level,cells.Length,true,cells);
                if(store.LastError!=null) throw new IOException(store.LastError);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            if(Output!=null) new GameObject(nameof(LibraryTabReturnProbe)).AddComponent<LibraryTabReturnProbe>();
        }

        [Serializable] private sealed class Sample
        {
            public string route, capture, sha256, featured, tab;
            public Rect paperPixels, firstCardPixels, footerPixels;
            public float canvasScale, contentWidthFraction, firstCardWidthFraction, scrollContentHeight, scrollViewportHeight;
            public int visibleCards, fullyVisibleCards, totalCards, rootInstanceId;
            public bool sameRootAcrossSettledFrames;
            public Vector2 logicalViewport;
        }

        [Serializable] private sealed class Result
        {
            public string source, unityVersion, buildGUID, scene, device, platform, captureMethod="ScreenCapture.CaptureScreenshotAsTexture";
            public bool approvedDprOverride, windowAvailable, firstCardMovedOnDrag, lastCardVisibleAtStart, lastCardHitAfterDrag;
            public int dragCount;
            public string lastCardId;
            public int width,height,actualWidth,actualHeight;
            public float displayDpi, scrollBefore,scrollAfter;
            public Rect safeArea;
            public List<Sample> visits=new List<Sample>();
            public List<string> pointerTargets=new List<string>();
            public List<string> matchingSecondaryFrames=new List<string>();
        }

        private IEnumerator Start()
        {
            var steps=new Stack<IEnumerator>();
            steps.Push(Run());
            while(steps.Count>0)
            {
                object next;
                try
                {
                    var step=steps.Peek();
                    if(!step.MoveNext()){steps.Pop();continue;}
                    next=step.Current;
                }
                catch(Exception error)
                {
                    Debug.LogException(error); File.WriteAllText(Path.Combine(Output,"failure.log"),error.ToString());
                    Finish(2); yield break;
                }
                if(next is IEnumerator nested)steps.Push(nested); else yield return next;
            }
            Finish(0);
        }

        private static void Finish(int code)
        {
            if(Application.isEditor && FinishEditor!=null)FinishEditor(code);
            else Application.Quit(code);
        }

        private IEnumerator Run()
        {
            if(Directory.GetFiles(Output,"*.png").Length>0 || Directory.GetFiles(Output,"*.json").Length>0)
                throw new IOException("Choose new output");
            float deadline=Time.realtimeSinceStartup+30;
            while(!GameObject.Find("WarmLibraryViewport") || !Application.isEditor && !UnityEngine.Rendering.SplashScreen.isFinished)
            {
                if(Time.realtimeSinceStartup>deadline)throw new TimeoutException("Real Bootstrap did not load the library");
                yield return null;
            }
            app=FindObjectOfType<YarnScapesApp>();
            if(SceneManager.GetActiveScene().name!="Bootstrap" || !app)throw new InvalidOperationException("Expected active Bootstrap");
            string requested=Arg("--tab-proof-sizes");
            var sizes=requested==null?Profiles:requested.Split(',').Select(s=>{
                var n=s.Split('x'); return new Vector2Int(int.Parse(n[0]),int.Parse(n[1]));}).ToArray();
            foreach(var size in sizes)
            {
                if(Application.isEditor)
                {
                    if(SetGameViewSize==null)throw new InvalidOperationException("Launch the Game View runner");
                    SetGameViewSize(size.x,size.y);
                }
                else Screen.SetResolution(size.x,size.y,FullScreenMode.Windowed);
                deadline=Time.realtimeSinceStartup+5;
                while((Screen.width!=size.x || Screen.height!=size.y) && Time.realtimeSinceStartup<deadline)yield return null;
                yield return null;yield return null;
                var result=new Result { source=Application.isEditor?"unity-editor-game-view":"unity-standalone-bootstrap",
                    unityVersion=Application.unityVersion, buildGUID=Application.buildGUID,scene=SceneManager.GetActiveScene().name,
                    device=SystemInfo.graphicsDeviceName,platform=Application.platform.ToString(),
                    width=size.x,height=size.y,actualWidth=Screen.width,actualHeight=Screen.height,displayDpi=Screen.dpi,safeArea=Screen.safeArea,
                    approvedDprOverride=ApprovedWarmCapture.SaveDirectory!=null,windowAvailable=Screen.width==size.x&&Screen.height==size.y };
                string stem=Path.Combine(Output,size.x+"x"+size.y);
                if(result.windowAvailable)
                {
                    for(int r=0;r<5;r++)
                    {
                        string route="entry";
                        if(r>0)
                        {
                            bool daily=r%2==1;
                            route=(daily?"daily-":"collection-")+(r+1)/2;
                            string target=daily?"TabDaily":"TabMy";
                            Click(target);result.pointerTargets.Add(target);
                            yield return null;yield return null;
                            yield return new WaitUntil(() => !WarmTransitions.Busy);
                            if(app.Tab!=(daily?HomeTab.Daily:HomeTab.My))throw new InvalidOperationException("Navigation callback missed");
                            var liveCanvas=GameObject.Find("WarmPageCanvas").GetComponent<Canvas>();
                            var navbar=RectOf(GameObject.Find("TabLibrary").transform.parent.gameObject);
                            var entry=result.visits[0];
                            if (!Mathf.Approximately(liveCanvas.scaleFactor,entry.canvasScale) ||
                                Vector2.Distance(navbar.min,entry.footerPixels.min)>.5f ||
                                Vector2.Distance(navbar.max,entry.footerPixels.max)>.5f)
                                throw new InvalidOperationException("Footer or layout scale changed on "+app.Tab);
                            result.matchingSecondaryFrames.Add(app.Tab.ToString());
                            Click("TabLibrary");result.pointerTargets.Add("TabLibrary");
                            yield return null;yield return null;
                            yield return new WaitUntil(() => !WarmTransitions.Busy);
                        }
                        Canvas.ForceUpdateCanvases();
                        var settledRoot=GameObject.Find("WarmLibraryCanvas");
                        yield return new WaitForSecondsRealtime(.12f);
                        yield return new WaitForEndOfFrame();
                        var sample=Measure();
                        sample.route=route;
                        sample.sameRootAcrossSettledFrames=settledRoot && settledRoot.GetInstanceID()==sample.rootInstanceId;
                        var t=ScreenCapture.CaptureScreenshotAsTexture();
                        try
                        {
                            if(t.width!=size.x || t.height!=size.y)throw new InvalidDataException("Capture did not preserve window size");
                            byte[] png=t.EncodeToPNG();
                            using(var hash=SHA256.Create())sample.sha256=BitConverter.ToString(hash.ComputeHash(png)).Replace("-","").ToLowerInvariant();
                            var same=result.visits.FirstOrDefault(old=>old.sha256==sample.sha256);
                            sample.capture=same!=null?same.capture:Path.GetFileName(stem)+"-"+route+".png";
                            if(same==null)File.WriteAllBytes(Path.Combine(Output,sample.capture),png);
                        }finally{Destroy(t);}
                        result.visits.Add(sample);
                    }
                    var scroll=GameObject.Find("LibraryScroll").GetComponent<ScrollRect>();
                    result.scrollBefore=scroll.verticalNormalizedPosition;
                    var first=RectOf(GameObject.Find("LevelCard_level_90000001"));
                    const string lastName="LevelCard_level_90000014";
                    var last=GameObject.Find(lastName);
                    result.lastCardId=lastName;
                    result.lastCardVisibleAtStart=CanHit(last);
                    do
                    {
                        Drag(scroll);
                        result.dragCount++;
                        yield return null;yield return new WaitForEndOfFrame();
                    } while(!CanHit(last) && result.dragCount<20);
                    result.lastCardHitAfterDrag=CanHit(last);
                    result.scrollAfter=scroll.verticalNormalizedPosition;
                    result.firstCardMovedOnDrag=Mathf.Abs(RectOf(GameObject.Find("LevelCard_level_90000001")).y-first.y)>2;
                    // Restore the real top-of-library navigation entry before the next window size.
                    Click("TabDaily");yield return null;
                    yield return new WaitUntil(() => !WarmTransitions.Busy);
                    Click("TabLibrary");yield return null;
                    yield return new WaitUntil(() => !WarmTransitions.Busy);
                }
                File.WriteAllText(stem+".json",JsonUtility.ToJson(result,true));
                Debug.Log("TAB_RETURN "+size+" actual "+Screen.width+"x"+Screen.height+" completed visits="+result.visits.Count);
            }
        }

        private Sample Measure()
        {
            var root=GameObject.Find("WarmLibraryCanvas");
            var scroll=GameObject.Find("LibraryScroll").GetComponent<ScrollRect>();
            var view=RectOf(scroll.viewport.gameObject);
            var cards=root.GetComponentsInChildren<Button>().Where(b=>b.name.StartsWith("LevelCard_",StringComparison.Ordinal)).ToArray();
            var first=RectOf(cards[0].gameObject);
            var boxes=cards.Select(b=>RectOf(b.gameObject)).ToArray();
            int fully=boxes.Count(r=>r.yMin>=view.yMin-1 && r.yMax<=view.yMax+1);
            var nav=GameObject.Find("TabLibrary").transform.parent.gameObject;
            var title=GameObject.Find("resume-title")?.GetComponent<Text>();
            return new Sample { rootInstanceId=root.GetInstanceID(),logicalViewport=GameObject.Find("WarmLibraryViewport").GetComponent<RectTransform>().rect.size,
                tab=app.Tab.ToString(), featured=title?title.text:"",canvasScale=root.GetComponent<Canvas>().scaleFactor,
                paperPixels=view,firstCardPixels=first,footerPixels=RectOf(nav),totalCards=cards.Length,fullyVisibleCards=fully,
                visibleCards=boxes.Count(r=>r.yMax>view.yMin+1 && r.yMin<view.yMax-1),contentWidthFraction=view.width/Screen.safeArea.width,
                firstCardWidthFraction=first.width/Screen.safeArea.width,scrollContentHeight=scroll.content.rect.height,scrollViewportHeight=scroll.viewport.rect.height };
        }

        private static Rect RectOf(GameObject obj)
        {
            var t=(RectTransform)obj.transform;
            var canvas=obj.GetComponentInParent<Canvas>().rootCanvas;
            var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            var c=new Vector3[4];t.GetWorldCorners(c);
            var lo=RectTransformUtility.WorldToScreenPoint(camera,c[0]);var hi=RectTransformUtility.WorldToScreenPoint(camera,c[2]);
            return Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y);
        }

        private static bool CanHit(GameObject obj)
        {
            if(!obj)return false;
            var b=obj.GetComponent<Button>();
            var pos=RectOf(obj).center;
            if(!Screen.safeArea.Contains(pos))return false;
            var p=new PointerEventData(EventSystem.current){position=pos};
            var h=new List<RaycastResult>();EventSystem.current.RaycastAll(p,h);
            return h.Count>0 && h[0].gameObject.GetComponentInParent<Button>()==b;
        }

        private static void Click(string name)
        {
            var obj=GameObject.Find(name);
            var b=obj?obj.GetComponent<Button>():null;
            if(!b||!b.IsInteractable())throw new InvalidOperationException("Missing "+name);
            var p=new PointerEventData(EventSystem.current){position=RectOf(obj).center,button=PointerEventData.InputButton.Left};
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(p,hits);
            if(hits.Count==0||hits[0].gameObject.GetComponentInParent<Button>()!=b)throw new InvalidOperationException("Ray missed "+name);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,p,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,p,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,p,ExecuteEvents.pointerClickHandler);
        }

        private static void Drag(ScrollRect scroll)
        {
            var r=RectOf(scroll.viewport.gameObject);
            var from=new Vector2(r.center.x,Mathf.Lerp(r.yMin,r.yMax,.22f));
            var to=new Vector2(r.center.x,Mathf.Lerp(r.yMin,r.yMax,.72f));
            var p=new PointerEventData(EventSystem.current){position=from,pressPosition=from,button=PointerEventData.InputButton.Left};
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(p,hits);
            if(hits.Count==0||hits[0].gameObject.GetComponentInParent<ScrollRect>()!=scroll)throw new InvalidOperationException("Missed gallery scroll surface");
            p.pointerPressRaycast=hits[0];
            ExecuteEvents.Execute(scroll.gameObject,p,ExecuteEvents.initializePotentialDrag);
            ExecuteEvents.Execute(scroll.gameObject,p,ExecuteEvents.beginDragHandler);
            p.delta=to-from;p.position=to;
            ExecuteEvents.Execute(scroll.gameObject,p,ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(scroll.gameObject,p,ExecuteEvents.endDragHandler);
        }
    }
}
