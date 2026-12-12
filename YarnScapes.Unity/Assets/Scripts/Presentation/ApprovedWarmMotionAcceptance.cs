using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WeaveKit.Unity;
using YarnScapes.Infrastructure;

namespace YarnScapes.Presentation
{
    // Input source only for an explicitly launched, disposable proof. StandaloneInputModule
    // still performs raycast, press ownership, drag cancellation, submit and click dispatch.
    internal sealed class WarmMotionTestInput : BaseInput
    {
        internal Vector2 position;
        internal int down = -1, up = -1, submit = -1;
        internal bool held;
        public override bool mousePresent => true;
        public override bool touchSupported => false;
        public override int touchCount => 0;
        public override Vector2 mousePosition => position;
        public override Vector2 mouseScrollDelta => Vector2.zero;
        public override bool GetMouseButton(int button) => button == 0 && held;
        public override bool GetMouseButtonDown(int button) => button == 0 && Time.frameCount == down;
        public override bool GetMouseButtonUp(int button) => button == 0 && Time.frameCount == up;
        public override bool GetButtonDown(string key) => key=="Submit" && Time.frameCount==submit;
        public override float GetAxisRaw(string axis) => 0;
    }

    public sealed partial class ApprovedWarmCapture
    {
        private static void Photo(string id)
        {
            var tex=ScreenCapture.CaptureScreenshotAsTexture();
            try {File.WriteAllBytes(Path.Combine(Output,id+".png"),tex.EncodeToPNG());}
            finally {Destroy(tex);}
        }

        private static IEnumerator MotionFrame()
        {
            yield return null;
            yield return new WaitForEndOfFrame();
        }

        private static IEnumerator MoveInput(WarmMotionTestInput input,Vector2 point,bool? pressed=null)
        {
            input.position=point;
            if (pressed.HasValue)
            {
                input.held=pressed.Value;
                if (pressed.Value) input.down=Time.frameCount+1;
                else input.up=Time.frameCount+1;
            }
            yield return MotionFrame();
        }

        private static Button MotionButton(string name)=> GameObject.Find(name).GetComponent<Button>();

        private static float MeshWidth(Graphic art)
        {
            Canvas.ForceUpdateCanvases();
            var mesh=art.canvasRenderer.GetMesh();
            if (!mesh || mesh.vertexCount==0) throw new InvalidOperationException("No live mesh "+art.name);
            return mesh.bounds.size.x;
        }

        private void AllButtonsMove(string state)
        {
            var buttons=FindObjectsOfType<Button>().Where(b=>b.IsActive() && b.IsInteractable()).ToArray();
            Record("coverage-"+state,buttons.Length>0 && buttons.All(b=>b.GetComponents<WarmButtonMotion>().Length==1),
                string.Join(",",buttons.Select(b=>b.name).OrderBy(x=>x,StringComparer.Ordinal)));
        }

        private IEnumerator SampleMotion(string id)
        {
            yield return new WaitForSecondsRealtime(.23f);
            yield return MotionFrame();
            var button=MotionButton(id);
            var hitBox=ScreenRect(button.GetComponent<RectTransform>());
            if (!FindHit(button,out var hit,out var point)) throw new InvalidOperationException("Unreachable sample "+id);
            var candidates=button.GetComponentsInChildren<Graphic>().Where(g=>g.enabled && g.color.a>.3f &&
                !g.canvasRenderer.cull && g.GetComponentInParent<Button>()==button && g.canvasRenderer.GetMesh() &&
                g.canvasRenderer.GetMesh().vertexCount>0).ToArray();
            var art=candidates.OrderByDescending(g=>ScreenRect(g.rectTransform).width).First();
            float normal=MeshWidth(art);
            ExecuteEvents.ExecuteHierarchy(hit,point,ExecuteEvents.pointerDownHandler);
            yield return new WaitForSecondsRealtime(.09f);yield return MotionFrame();
            float held=MeshWidth(art);
            ExecuteEvents.ExecuteHierarchy(hit,point,ExecuteEvents.pointerUpHandler);
            yield return new WaitForSecondsRealtime(.23f);yield return MotionFrame();
            float restored=MeshWidth(art);
            Record("mesh-"+id,held<normal*.997f && Mathf.Abs(restored-normal)<.002f &&
                ScreenRect(button.GetComponent<RectTransform>())==hitBox && FindHit(button,out _,out _),
                "graphic="+art.name+", mesh="+normal+" -> "+held+" -> "+restored+", stable hit="+hitBox);
        }

        private IEnumerator RunButtonMotionReview()
        {
            var size=new Vector2Int(390,844);
            yield return SizeForReview(size);
            var levels=new ResourcesLevelRepository();
            Seed(levels.Load(CameraPiece),true);
            Seed(levels.Load(Sunflower),false);
            yield return UseVisible("TabDaily"); yield return UseVisible("TabLibrary");
            yield return new WaitForSecondsRealtime(.4f);yield return MotionFrame();
            review=new LibraryRun{scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,buildGUID=Application.buildGUID,
                unityVersion=Application.unityVersion,logicalWidth=size.x,logicalHeight=size.y};
            reviewPath=Path.Combine(Output,"motion-checks.json");
            AllButtonsMove("library");
            yield return SampleMotion("Category_All");
            yield return SampleMotion("TabLibrary");
            yield return SampleMotion("OpenSettings");
            yield return SampleMotion(CardPrefix+CameraPiece);
            var module=FindObjectOfType<StandaloneInputModule>();
            var input=module.gameObject.AddComponent<WarmMotionTestInput>();
            var saved=module.inputOverride;module.inputOverride=input;
            var scaleBefore=Time.timeScale;
            try
            {
                var card=MotionButton(CardPrefix+CameraPiece);
                var scroll=card.GetComponentInParent<ScrollRect>();
                var cardRect=ScreenRect(card.GetComponent<RectTransform>());
                int cardClicks=0;card.onClick.AddListener(()=>cardClicks++);
                float oldContent=scroll.content.anchoredPosition.y;
                var start=cardRect.center;
                yield return MoveInput(input,start);
                yield return MoveInput(input,start,true);
                yield return new WaitForSecondsRealtime(.09f);
                yield return MoveInput(input,start+Vector2.up*40);
                yield return MoveInput(input,start+Vector2.up*170);
                yield return MoveInput(input,start+Vector2.up*170,false);
                yield return new WaitForSecondsRealtime(.24f);yield return MotionFrame();
                Record("scroll-cancels",cardClicks==0 && app.ScreenState==YarnScapes.Core.AppScreen.Home &&
                    Mathf.Abs(scroll.content.anchoredPosition.y-oldContent)>10,"card clicks="+cardClicks+"; dy="+(scroll.content.anchoredPosition.y-oldContent));
                scroll.StopMovement();scroll.verticalNormalizedPosition=1;yield return MotionFrame();
                var primary=MotionButton("ContinueLast");var face=primary.targetGraphic;
                var originalRect=ScreenRect(primary.GetComponent<RectTransform>());
                float restWidth=MeshWidth(face);var restRoot=primary.transform.localScale;
                int primaryClicks=0;primary.onClick.AddListener(()=>primaryClicks++);
                yield return MoveInput(input,originalRect.center);Photo("primary-rest");
                yield return MoveInput(input,originalRect.center,true);
                yield return new WaitForSecondsRealtime(.09f);yield return MotionFrame();
                float pressed=MeshWidth(face);Photo("primary-held");
                Record("primary-visual-only",pressed<restWidth*.997f && originalRect==ScreenRect(primary.GetComponent<RectTransform>()) &&
                    primary.transform.localScale==restRoot,"rest/held physical mesh units "+restWidth+" / "+pressed+"; hit "+originalRect);
                yield return MoveInput(input,new Vector2(originalRect.xMin-8,originalRect.center.y));
                yield return MoveInput(input,input.position,false);
                yield return new WaitForSecondsRealtime(.24f);yield return MotionFrame();
                Record("exit-cancels",primaryClicks==0 && Mathf.Abs(MeshWidth(face)-restWidth)<.001f,"clicks="+primaryClicks+"; restored mesh="+MeshWidth(face));
                yield return UseVisible("OpenSettings");AllButtonsMove("settings");yield return SampleMotion("Setting_Music");yield return UseVisible("SettingsBack");
                app.HandleHomeBack();yield return MotionFrame();AllButtonsMove("dialog");yield return SampleMotion("DialogConfirm");yield return UseVisible("DialogCancel");
                yield return UseVisible("TabDaily");AllButtonsMove("daily");yield return SampleMotion("BrowseLibrary");
                yield return UseVisible("TabMy");yield return UseVisible("MyCompleted");AllButtonsMove("collection");yield return SampleMotion("MyCompleted");
                yield return UseVisible(CardPrefix+CameraPiece);AllButtonsMove("completed");
                yield return UseVisible("CompleteHome");
                yield return UseVisible("ContinueLast");yield return Await(()=>Reachable("Color_4"),"weave motion");
                yield return UseVisible("Color_4");yield return new WaitForSecondsRealtime(.35f);yield return MotionFrame();
                AllButtonsMove("weave");yield return UseVisible("GameSettings");AllButtonsMove("game-settings");
                yield return UseVisible("GameSettingsBack");yield return new WaitForSecondsRealtime(.35f);
                var spool=MotionButton("Color_4");var digit=spool.transform.Find("Number").GetComponent<Text>();
                var bounds=ScreenRect(spool.GetComponent<RectTransform>());
                int clicks=0;spool.onClick.AddListener(()=>clicks++);
                var board=FindObjectOfType<PixelBoardRenderer>();var initial=board.GetFilledIndices();
                Time.timeScale=0;
                yield return MoveInput(input,bounds.center);
                yield return MotionFrame();
                float neutral=MeshWidth(digit);Photo("spool-rest");
                yield return MoveInput(input,bounds.center,true);
                yield return new WaitForSecondsRealtime(.09f);yield return MotionFrame();
                float down=MeshWidth(digit);Photo("spool-held");
                Record("unscaled-hold",down<neutral*.99f && clicks==0 && Time.timeScale==0,"width "+neutral+" -> "+down);
                yield return MoveInput(input,bounds.center,false);
                float peak=0, t=Time.realtimeSinceStartup;
                while(Time.realtimeSinceStartup-t<.27f)
                {
                    yield return MotionFrame();
                    float w=MeshWidth(digit);
                    if(w>peak){peak=w;if(w>neutral*1.0003f)Photo("spool-rebound");}
                }
                Photo("spool-released");
                Record("release-rebound",clicks==1 && peak>neutral*1.0003f && Mathf.Abs(MeshWidth(digit)-neutral)<.001f &&
                    ScreenRect(spool.GetComponent<RectTransform>())==bounds,"clicks="+clicks+"; neutral, down, peak, final="+neutral+", "+down+", "+peak+", "+MeshWidth(digit));
                for(int i=0;i<3;i++) {yield return MoveInput(input,bounds.center,true);yield return MoveInput(input,bounds.center,false);}
                yield return new WaitForSecondsRealtime(.25f);yield return MotionFrame();
                Record("rapid-taps",clicks==4 && Mathf.Abs(MeshWidth(digit)-neutral)<.001f,"three additional clicks; total="+clicks);
                EventSystem.current.SetSelectedGameObject(spool.gameObject);input.submit=Time.frameCount+1;yield return MotionFrame();
                float keyboardWidth=MeshWidth(digit);
                yield return new WaitForSecondsRealtime(.25f);yield return MotionFrame();
                Record("keyboard-submit",clicks==5 && keyboardWidth<neutral*.998f && Mathf.Abs(MeshWidth(digit)-neutral)<.001f,
                    "submit width="+keyboardWidth+"; clicks="+clicks);
                yield return MoveInput(input,bounds.center,true);
                spool.interactable=false;yield return new WaitForSecondsRealtime(.1f);yield return MotionFrame();
                yield return MoveInput(input,bounds.center,false);
                yield return MoveInput(input,bounds.center,true);yield return MoveInput(input,bounds.center,false);
                Record("disabled-during-hold",clicks==5 && Mathf.Abs(MeshWidth(digit)-neutral)<.001f,"restored while disabled, clicks="+clicks);
                spool.interactable=true;yield return MoveInput(input,bounds.center,true);
                spool.gameObject.SetActive(false);yield return MoveInput(input,bounds.center,false);
                spool.gameObject.SetActive(true);yield return MotionFrame();
                Record("deactivate-reset",Mathf.Abs(MeshWidth(digit)-neutral)<.001f,"reopened control mesh="+MeshWidth(digit));
                Record("board-untouched",initial.SequenceEqual(board.GetFilledIndices()) && board.SelectedColor==3,
                    "unchanged actual board: "+initial.Length+"/"+board.TotalCount+"; selected "+(board.SelectedColor+1));
            }
            finally {Time.timeScale=scaleBefore;module.inputOverride=saved;Destroy(input);}
        }
    }
}
