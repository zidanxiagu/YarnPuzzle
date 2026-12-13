using System;
using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Core;

namespace YarnScapes.Presentation
{
    // Owns the clock for the artwork, music, touch, ribbons and result controls.
    public sealed class CompletionSequence : MonoBehaviour
    {
        public const float Duration = 4.60f;
        public const float SettledAt = 3.55f;
        public const float ActionsAt = SettledAt + .18f;
        public float Elapsed { get; private set; }
        public bool IsPlaying { get; private set; }

        private AppSettings settings;
        private CompletionFeedback feedback;
        private CompletionRibbons ribbons;
        private CompletionArtworkGraphic picture;
        private RectTransform root, viewport, artMask, furniture, skip;
        private CanvasGroup saved, actions, surround;
        private Image curtain;
        private Action next, collection;
        private string title;
        private bool reduced, navigating;
        private int slowFrames;
        private Vector2 size;
        private float startTime, appearance;

        internal void Begin(RectTransform mat, string nameOfPiece, string resource, Vector2? lastStitch,
            AppSettings preferences, bool animate, Action openNext, Action openCollection)
        {
            root = (RectTransform)transform;
            viewport = mat;
            title = nameOfPiece;
            settings = preferences;
            next = openNext;
            collection = openCollection;
            reduced = settings.reduceMotion || CompletionFeedback.SystemReducedMotion;
            // All old controls stay behind one full-page raycast target, including during the reveal.
            var shield = root.gameObject.AddComponent<Image>();
            shield.color = Color.clear;
            curtain = WarmUI.Surface(Full(root,"ResultPaper"),WarmUI.Paper);
            furniture = Full(root,"ResultLayout");
            artMask = WarmUI.Box(root,"ResultArtViewport",0,0,1,1);
            artMask.gameObject.AddComponent<RectMask2D>();
            var art = Full(artMask,"CompletionArtwork");
            picture = art.gameObject.AddComponent<CompletionArtworkGraphic>();
            picture.raycastTarget = false;
            picture.Configure(resource,lastStitch);
            ribbons = CompletionRibbons.Create(root);
            skip = WarmUI.Box(root,"SkipCompletion",0,0,64,40);
            WarmUI.Surface(skip,WarmUI.Paper,WarmLibraryFonts.RadiusMedium);
            WarmUI.Label(skip,"Caption",WarmText.Get("complete.skip"),0,0,64,40,WarmLibraryFonts.SegmentSize,WarmUI.Green,weight:500,align:TextAnchor.MiddleCenter);
            WarmUI.Hit(skip,Skip);
            feedback = gameObject.AddComponent<CompletionFeedback>();
            Layout();
            Elapsed = animate ? 0 : Duration;
            IsPlaying = animate;
            appearance = animate ? 0 : 1;
            Paint();
            if (animate) feedback.Begin(settings.soundEnabled,reduced);
            startTime = Time.unscaledTime;
        }

        private static RectTransform Full(RectTransform parent,string name)
        {
            var layer = WarmUI.Box(parent,name,0,0,0,0);
            layer.anchorMin = Vector2.zero; layer.anchorMax = Vector2.one;
            layer.offsetMin = layer.offsetMax = Vector2.zero;
            return layer;
        }

        private void Layout()
        {
            size = root.rect.size;
            var w = size.x; var h = size.y;
            if (saved) { var old = saved.transform.parent.gameObject; old.SetActive(false); Destroy(old); }
            var layout = Full(furniture,"CompletionResult");
            surround = Full(layout,"CompletionFrame").gameObject.AddComponent<CanvasGroup>();
            float margin=Mathf.Clamp(w*.046f,14,30);
            float cardTop=h*.207f, cardBottom=h*.703f;
            var rim=WarmUI.Box((RectTransform)surround.transform,"Frame",margin,cardTop,w-2*margin,cardBottom-cardTop);
            WarmUI.Surface(rim,WarmUI.Line,WarmLibraryFonts.RadiusMedium);
            WarmUI.Surface(WarmUI.Box(rim,"Paper",1,1,w-2*margin-2,cardBottom-cardTop-2),WarmUI.Paper,WarmLibraryFonts.RadiusMedium-1);
            var heading=WarmUI.Label((RectTransform)surround.transform,"ResultTitle",title,margin,h*.085f,w-2*margin,h*.115f,
                Mathf.Clamp(w*.101f,28,44),WarmUI.Ink,true,align:TextAnchor.MiddleCenter,fitTitle:true);
            heading.resizeTextForBestFit=true;
            heading.resizeTextMaxSize=heading.fontSize;
            heading.resizeTextMinSize=Mathf.Max(1,Mathf.RoundToInt(heading.fontSize*.62f));

            saved=Full(layout,"SavedToCollection").gameObject.AddComponent<CanvasGroup>();
            float labelTop=cardBottom-Mathf.Clamp(h*.060f,32,52);
            var center=WarmUI.Box((RectTransform)saved.transform,"Status",w*.5f-89,labelTop,178,30);
            WarmLibraryPrimitives.Paint(WarmUI.Box(center,"Check",2,7,16,16),WarmLibraryPrimitives.Kind.Complete);
            WarmUI.Label(center,"Label",WarmText.Get("complete.saved"),23,0,155,30,WarmLibraryFonts.BodySize,WarmUI.Green,weight:500);
            actions=Full(layout,"CompletionActions").gameObject.AddComponent<CanvasGroup>();
            float btnX=margin+4, btnWidth=w-2*btnX;
            float buttonY=Mathf.Max(cardBottom+12,h- Mathf.Clamp(h*.179f,106,151));
            var primary=WarmUI.Button((RectTransform)actions.transform,"NextArtwork",
                WarmText.Get(next!=null?"detail.next":"detail.listComplete"),
                btnX,buttonY,btnWidth,()=>Navigate(next),true,true);
            primary.interactable=next!=null;
            WarmUI.Button((RectTransform)actions.transform,"ViewCollection",WarmText.Get("complete.viewCollection"),
                btnX,buttonY+54,btnWidth,()=>Navigate(collection),arrow:true);

            // The gameplay shell and its mat share this top-left coordinate space.
            float x=viewport.anchoredPosition.x,y=-viewport.anchoredPosition.y;
            artMask.anchoredPosition=new Vector2(x,-y);
            artMask.sizeDelta=viewport.rect.size;
            float side=Mathf.Min(w*.626f,h*.345f,artMask.rect.width*.9f,artMask.rect.height*.86f);
            float centerY=Mathf.Clamp(h*.461f,y+side*.5f,y+artMask.rect.height-side*.5f);
            picture.SetArtBox(new Rect((w-side)*.5f-x,centerY-side*.5f-y,side,side));
            float mastHeight=h<=710 ? 58 : w>=520 ? 71 : 76;
            float mastTop=h<=710 ? 5 : Mathf.Clamp(h*.021f,11,21);
            skip.anchoredPosition=new Vector2(w-margin-64,20-(mastHeight+mastTop)*.5f);
            // Skip first, then the two actions: the completion overlay replaces the whole chrome.
            WarmFocus.BeginExactly((RectTransform)transform);
        }

        private void Update()
        {
            if (!picture) return;
            bool resized = (root.rect.size-size).sqrMagnitude > .01f || artMask.sizeDelta!=viewport.rect.size ||
                artMask.anchoredPosition!=viewport.anchoredPosition;
            if (resized) Layout();
            if (!IsPlaying) { if (resized) Paint(); return; }
            float wall=Mathf.Max(0,Time.unscaledTime-startTime);
            if (reduced)
            {
                appearance=Mathf.Clamp01(wall/.35f);
                Elapsed=appearance*Duration;
            }
            else Elapsed=Mathf.Min(Duration,wall);
            // Ignore initial texture/scene setup. Shed optical sampling first when
            // frame pacing stays below 50fps on a 60Hz target. Keep the same motion clock.
            if (!reduced && !picture.LowCostRefraction && wall>.25f && wall<SettledAt)
            {
                slowFrames=Time.unscaledDeltaTime>1f/50f ? slowFrames+1 : 0;
                if (slowFrames>=5) picture.SetLowCostRefraction(true);
            }
            feedback.Tick(Elapsed,settings.soundEnabled,!settings.hapticsDisabled,reduced);
            Paint();
            if (Elapsed>=Duration) IsPlaying=false;
        }

        private static float Fade(float value,float from,float length) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,from+length,value));

        private void Paint()
        {
            float paper=reduced?appearance:Fade(Elapsed,SettledAt,.40f);
            var tone=(Color)WarmUI.Paper; tone.a=paper; curtain.color=tone;
            surround.alpha=paper;
            saved.alpha=reduced?appearance:Fade(Elapsed,SettledAt,.22f);
            actions.alpha=reduced?appearance:Fade(Elapsed,ActionsAt,.27f);
            actions.interactable=actions.blocksRaycasts=!navigating && actions.alpha>.05f;
            skip.gameObject.SetActive(!reduced && Elapsed<ActionsAt);
            picture.SetTime(reduced?Duration:Elapsed);
            ribbons.SetTime(reduced?0:Elapsed);
        }

        public void Skip()
        {
            if (!IsPlaying) return;
            feedback.Stop();
            IsPlaying=false;
            appearance=1;
            Elapsed=Duration;
            Paint();
        }

        private void Navigate(Action action)
        {
            if (action==null || navigating || !actions.interactable) return;
            navigating=true;
            Skip();
            feedback.Stop();
            actions.interactable=actions.blocksRaycasts=false;
            action();
        }

        private void OnApplicationPause(bool paused) { if(paused) Skip(); }
        private void OnDisable() { if (feedback) feedback.Stop(); }
    }
}
