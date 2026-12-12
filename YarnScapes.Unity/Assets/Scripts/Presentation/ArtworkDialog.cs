using System;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    internal static class ArtworkDialog
    {
        public static GameObject Show(RectTransform safeFrame,string overlayName,string heading,string message,
            string cancelName,string cancelCaption,Action cancel,string actionName=null,string actionCaption=null,
            Action confirm=null,bool destructive=false)
        {
            var canvas = safeFrame.GetComponentInParent<Canvas>().rootCanvas;
            var shade = FrameworkUI.Panel(canvas.transform,overlayName,new Color(.10f,.15f,.12f,.42f));
            var layout = shade.gameObject.AddComponent<WarmDialogLayout>();
            layout.Configure(canvas,heading,message,cancelName,cancelCaption,cancel,actionName,actionCaption,confirm,destructive);
            WarmOverlayFade.Enter(shade.gameObject);
            return shade.gameObject;
        }
    }
}
