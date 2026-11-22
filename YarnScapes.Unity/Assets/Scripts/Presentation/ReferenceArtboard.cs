using UnityEngine;

namespace YarnScapes.Presentation
{
    // Preserve reference proportions on every screen. Extra height belongs outside
    // the composition, never inside cards or between the palette and its controls.
    public sealed class ReferenceArtboard : MonoBehaviour
    {
        public static bool NativeCapture;
        private void LateUpdate(){Fit();}
        public void Fit()
        {
            var rect=(RectTransform)transform;var canvas=GetComponentInParent<Canvas>();
            if(canvas==null)return;
            rect.sizeDelta=new Vector2(941,1672);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
            if(NativeCapture){rect.anchoredPosition=Vector2.zero;rect.localScale=Vector3.one;return;}
            var area=Screen.safeArea;var units=Mathf.Max(.001f,canvas.scaleFactor);
            var scale=Mathf.Min(area.width/941f,area.height/1672f)/units;
            rect.localScale=new Vector3(scale,scale,1);
            rect.anchoredPosition=(area.center-new Vector2(Screen.width,Screen.height)*.5f)/units;
        }
    }
}
