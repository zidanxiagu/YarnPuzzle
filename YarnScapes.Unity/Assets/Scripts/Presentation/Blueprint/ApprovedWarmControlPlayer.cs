#if APPROVED_WARM_CONTROLS_PLAYER
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using YarnScapes.Core;

namespace YarnScapes.Presentation.Blueprint
{
    public sealed class ApprovedWarmControlPlayer : MonoBehaviour
    {
        [Serializable] private sealed class Samples { public Sample[] cases; }
        [Serializable] private sealed class Sample
        {
            public int width, height, density;
            public float left, top, stripWidth, stripHeight;
            public ApprovedWarmCategories.TabGeometry[] tabs;
            public Slot[] buttons;
        }
        [Serializable] private sealed class Slot { public string role; public float[] bounds; }
        [Serializable] private sealed class Frame
        {
            public string source="unity-standalone-controls", page="library", captureMethod="ScreenCapture.CaptureScreenshotAsTexture";
            public string scene, buildGUID, unityVersion, graphicsDevice, sha256, category, nav;
            public int logicalWidth, logicalHeight, dpr, pixelWidth, pixelHeight;
            public Rect safeArea;
            public List<string> categoryClicks=new List<string>(), navClicks=new List<string>();
        }

        private string output;
        private Camera cameraView;
        private EventSystem events;
        private RectTransform viewport;
        private ApprovedWarmCategories categories;
        private ApprovedWarmNavGlyph[] glyphs;
        private RectTransform[] navButtons;
        private int selectedNav;
        private Frame data;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            if (SceneManager.GetActiveScene().name != "ApprovedWarmControlPlayer" || Application.isEditor) return;
            var args=Environment.GetCommandLineArgs();
            int arg=Array.IndexOf(args, "--warm-controls-output");
            if (arg<0 || arg+1>=args.Length) { Debug.LogError("Missing control calibration output"); Application.Quit(2); return; }
            var proof=new GameObject(nameof(ApprovedWarmControlPlayer)).AddComponent<ApprovedWarmControlPlayer>();
            proof.output=Path.GetFullPath(args[arg+1]);
        }

        private IEnumerator Start()
        {
            var routine=Run();
            for (;;)
            {
                object value;
                try { if (!routine.MoveNext()) break; value=routine.Current; }
                catch(Exception error) { Debug.LogException(error); Application.Quit(2); yield break; }
                yield return value;
            }
            Application.Quit(0);
        }

        private IEnumerator Run()
        {
            if (Directory.GetFiles(output,"*.png").Length!=0) throw new IOException("Choose fresh output");
            float splashDeadline=Time.realtimeSinceStartup+30;
            while(!UnityEngine.Rendering.SplashScreen.isFinished)
            {
                if(Time.realtimeSinceStartup>splashDeadline) throw new TimeoutException("Unity startup splash did not finish");
                yield return null;
            }
            yield return new WaitForEndOfFrame();
            var samples=JsonUtility.FromJson<Samples>(File.ReadAllText(Path.Combine(output,"fixture.json")));
            events=new GameObject("ControlsEventSystem",typeof(EventSystem),typeof(StandaloneInputModule)).GetComponent<EventSystem>();
            cameraView=new GameObject("ControlCamera",typeof(Camera)).GetComponent<Camera>();
            cameraView.orthographic=true;
            cameraView.allowHDR=cameraView.allowMSAA=false;
            cameraView.clearFlags=CameraClearFlags.SolidColor;
            cameraView.backgroundColor=Color.white;
            cameraView.transform.position=new Vector3(0,0,-100);
            foreach(var sample in samples.cases)
            {
                int w=sample.width*sample.density,h=sample.height*sample.density;
                Screen.SetResolution(w,h,FullScreenMode.Windowed);
                float deadline=Time.realtimeSinceStartup+20;
                while(Screen.width!=w || Screen.height!=h)
                {
                    if(Time.realtimeSinceStartup>deadline) throw new TimeoutException("Native window size unavailable");
                    yield return null;
                }
                data=new Frame { scene=SceneManager.GetActiveScene().name, buildGUID=Application.buildGUID, unityVersion=Application.unityVersion,
                    graphicsDevice=SystemInfo.graphicsDeviceName, logicalWidth=sample.width,logicalHeight=sample.height,dpr=sample.density,
                    pixelWidth=Screen.width,pixelHeight=Screen.height,safeArea=Screen.safeArea };
                cameraView.orthographicSize=sample.height*.5f;
                cameraView.aspect=(float)sample.width/sample.height;
                BuildControls(sample);
                yield return null;
                Canvas.ForceUpdateCanvases();
                yield return new WaitForEndOfFrame();
                for(int step=1;step<=sample.tabs.Length;step++)
                {
                    int i=step%sample.tabs.Length;
                    Click((RectTransform)categories.transform.Find(sample.tabs[i].caption));
                    if(categories.Selected!=i) throw new InvalidOperationException("Category selection did not change");
                }
                for(int step=1;step<=3;step++)
                {
                    int i=step%3;
                    Click(navButtons[i]);
                    if(selectedNav!=i) throw new InvalidOperationException("Navigation selection did not change");
                }
                data.category=categories.GetCaption(categories.Selected);
                data.nav=sample.buttons[selectedNav].role;
                yield return null;
                Canvas.ForceUpdateCanvases();
                yield return new WaitForEndOfFrame();
                var shot=ScreenCapture.CaptureScreenshotAsTexture();
                try
                {
                    if(shot.width!=w || shot.height!=h) throw new InvalidOperationException("Unexpected screenshot size");
                    var bytes=shot.EncodeToPNG();
                    using(var hash=SHA256.Create()) data.sha256=BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
                    var stem=Path.Combine(output,"library-"+sample.width);
                    File.WriteAllBytes(stem+".png",bytes);
                    File.WriteAllText(stem+".json",JsonUtility.ToJson(data,true));
                }
                finally { Destroy(shot); }
                viewport.gameObject.SetActive(false);
                Destroy(viewport.gameObject);
                yield return null;
            }
        }

        private void BuildControls(Sample sample)
        {
            var root=new GameObject("ControlsViewport",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
            var canvas=root.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace;
            canvas.worldCamera=cameraView;
            viewport=(RectTransform)root.transform;
            viewport.sizeDelta=new Vector2(sample.width,sample.height);
            var frame=root.AddComponent<ApprovedWarmFrame>();
            frame.Configure(true,0);
            var strip=new GameObject("Categories",typeof(RectTransform),typeof(ApprovedWarmCategories));
            Place((RectTransform)strip.transform,frame.Content,sample.left,sample.top,sample.stripWidth,sample.stripHeight);
            categories=strip.GetComponent<ApprovedWarmCategories>();
            categories.Build(sample.tabs,sample.stripWidth,sample.stripHeight,sample.density,true);
            categories.SelectionChanged+=i=>data.categoryClicks.Add(categories.GetCaption(i));

            glyphs=new ApprovedWarmNavGlyph[3]; navButtons=new RectTransform[3];
            var nav=frame.Navigation;
            var edge=viewport.InverseTransformPoint(nav.TransformPoint(new Vector3(nav.rect.xMin,nav.rect.yMax)));
            var navOrigin=new Vector2(edge.x-viewport.rect.xMin,viewport.rect.yMax-edge.y);
            selectedNav=0;
            for(int i=0;i<3;i++)
            {
                var slot=sample.buttons[i]; var b=slot.bounds;
                var go=new GameObject(slot.role,typeof(RectTransform),typeof(Image),typeof(Button),typeof(ApprovedWarmNavGlyph));
                var rect=navButtons[i]=(RectTransform)go.transform;
                Place(rect,nav,b[0]-navOrigin.x,b[1]-navOrigin.y,b[2],b[3]);
                var image=go.GetComponent<Image>(); image.color=Color.clear;
                var button=go.GetComponent<Button>(); button.targetGraphic=image; button.transition=Selectable.Transition.None;
                glyphs[i]=go.GetComponent<ApprovedWarmNavGlyph>();
                glyphs[i].Bind((HomeTab)i,i==0,viewport.sizeDelta,new Vector2(b[0],b[1]));
                int index=i;
                button.onClick.AddListener(()=>{
                    selectedNav=index;
                    for(int j=0;j<3;j++) glyphs[j].SetSelected(index==j);
                    data.navClicks.Add(sample.buttons[index].role);
                });
            }
        }

        private static void Place(RectTransform rect,RectTransform parent,float x,float y,float width,float height)
        {
            rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.up;
            rect.anchoredPosition=new Vector2(x,-y);
            rect.sizeDelta=new Vector2(width,height);
        }

        private void Click(RectTransform control)
        {
            var pointer=new PointerEventData(events){position=cameraView.WorldToScreenPoint(control.TransformPoint(control.rect.center))};
            var hits=new List<RaycastResult>();
            events.RaycastAll(pointer,hits);
            if(hits.Count==0 || hits[0].gameObject!=control.gameObject) throw new InvalidOperationException("Raycast missed "+control.name);
            ExecuteEvents.Execute(control.gameObject,pointer,ExecuteEvents.pointerClickHandler);
        }
    }
}
#endif
