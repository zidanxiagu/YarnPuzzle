using System;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    // Paint over the live frames, including the board's custom material. Rebuild the
    // destination at full coverage so neither a duplicate scene nor a GPU copy is needed.
    internal sealed class WarmTransitions : MonoBehaviour
    {
        private const float ExitSeconds=.09f, EnterSeconds=.13f;
        private static int activeFades;
        private Canvas layer;
        private Image paper;
        private Action pending;
        private float fraction;
        private bool counted;
        private int swapFrame;

        internal static bool Busy => activeFades>0;
        internal bool HasPending => pending!=null;
        internal static void Track(ref bool counted,bool active)
        {
            if (counted==active) return;
            counted=active;
            activeFades+=active ? 1 : -1;
        }

        internal static WarmTransitions Create(Transform host)
        {
            var rect=new GameObject("PageFade",typeof(RectTransform),typeof(Canvas)).GetComponent<RectTransform>();
            rect.SetParent(host,false);
            var fade=rect.gameObject.AddComponent<WarmTransitions>();
            fade.layer=rect.GetComponent<Canvas>();
            fade.layer.renderMode=RenderMode.ScreenSpaceOverlay;
            fade.layer.sortingOrder=100;
            fade.paper=FrameworkUI.Panel(rect,"FadePaper",WarmUI.Paper);
            fade.paper.raycastTarget=false;
            fade.layer.enabled=false;
            fade.enabled=false;
            return fade;
        }

        internal void Navigate(Action destination,Rect? screenRegion=null)
        {
            pending=destination;
            SetRegion(screenRegion);
            Begin();
        }

        internal void Reveal()
        {
            fraction=1;
            SetRegion(null);
            Begin();
        }

        internal bool CancelPending()
        {
            if (pending==null) return false;
            pending=null;
            return true;
        }

        private void SetRegion(Rect? pixels)
        {
            var region=pixels??new Rect(0,0,Screen.width,Screen.height);
            var rect=paper.rectTransform;
            // Fractions also keep the live fade attached to the window during resize.
            rect.anchorMin=new Vector2(Mathf.Clamp01(region.xMin/Screen.width),Mathf.Clamp01(region.yMin/Screen.height));
            rect.anchorMax=new Vector2(Mathf.Clamp01(region.xMax/Screen.width),Mathf.Clamp01(region.yMax/Screen.height));
            rect.offsetMin=rect.offsetMax=Vector2.zero;
        }

        private void Begin()
        {
            Track(ref counted,true);
            enabled=true;
            layer.enabled=true;
            Paint();
        }

        private void Update()
        {
            // Hold the covered frame for a new gameplay session's Start/first canvas build.
            if (Time.frameCount==swapFrame) return;
            float step=Mathf.Min(Time.unscaledDeltaTime,.05f);
            if (pending!=null)
            {
                fraction=Mathf.MoveTowards(fraction,1,step/ExitSeconds);
                Paint();
                if (fraction<1) return;
                var destination=pending;
                pending=null;
                swapFrame=Time.frameCount;
                destination();
                return;
            }
            fraction=Mathf.MoveTowards(fraction,0,step/EnterSeconds);
            Paint();
            if (fraction>0) return;
            layer.enabled=false;
            enabled=false;
        }

        private void Paint()
        {
            var color=(Color)WarmUI.Paper;
            color.a=Mathf.SmoothStep(0,1,fraction);
            paper.color=color;
        }

        private void OnDisable() => Track(ref counted,false);
    }
}
