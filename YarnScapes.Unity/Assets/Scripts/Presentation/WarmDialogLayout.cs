using System;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    internal sealed class WarmDialogLayout : MonoBehaviour
    {
        private Canvas canvas;
        private RectTransform body;
        private Rect safeArea;
        private float scale;
        private Vector2 screen;
        private string title, message, cancelId, cancelText, confirmId, confirmText;
        private Action cancel, confirm;
        private bool destructive;

        internal void Configure(Canvas owner,string heading,string detail,string cancelName,string cancelCaption,
            Action onCancel,string confirmName,string confirmCaption,Action onConfirm,bool isDestructive)
        {
            canvas=owner; title=heading; message=detail; cancelId=cancelName; cancelText=cancelCaption; cancel=onCancel;
            confirmId=confirmName; confirmText=confirmCaption; confirm=onConfirm; destructive=isDestructive;
            Draw();
        }

        private void LateUpdate()
        {
            if (canvas && (Screen.safeArea!=safeArea || Screen.width!=screen.x || Screen.height!=screen.y ||
                !Mathf.Approximately(scale,canvas.scaleFactor))) Draw();
        }

        private void Draw()
        {
            safeArea=Screen.safeArea;
            screen=new Vector2(Screen.width,Screen.height);
            scale=Mathf.Max(.01f,canvas.scaleFactor);
            var safe=safeArea.width>0 && safeArea.height>0 ? safeArea : new Rect(Vector2.zero,screen);
            if(body) { body.gameObject.SetActive(false); Destroy(body.gameObject); }
            float w=Mathf.Clamp(safe.width/scale-32,120,380);
            float inner=w-40;
            int density=Mathf.Max(1,Mathf.RoundToInt(scale));
            float titleHeight=WarmLibraryFonts.WrappedHeight(title,WarmLibraryFonts.PageRubik(500),WarmLibraryFonts.FeatureSize,inner,density);
            float messageTop=20+titleHeight+8;
            float messageHeight=WarmLibraryFonts.WrappedHeight(message,WarmLibraryFonts.PageRubik(400),WarmLibraryFonts.BodySize,inner,density);
            float y=messageTop+messageHeight+18;
            bool stacked=confirm!=null && inner<270;
            float h=y+46+(stacked?54:0)+20;
            body=WarmUI.Box(transform,"DialogBody",0,0,w,h);
            body.anchorMin=body.anchorMax=body.pivot=new Vector2(.5f,.5f);
            body.anchoredPosition=(safe.center-screen*.5f)/scale;
            WarmUI.Surface(body,WarmUI.Line,WarmLibraryFonts.RadiusPill);
            WarmUI.Surface(WarmUI.Box(body,"Paper",1,1,w-2,h-2),Color.white,WarmLibraryFonts.RadiusPill-1);
            WarmUI.Label(body,"DialogTitle",title,20,20,inner,titleHeight,WarmLibraryFonts.FeatureSize,WarmUI.Ink,weight:500);
            WarmUI.Label(body,"DialogMessage",message,20,messageTop,inner,messageHeight,WarmLibraryFonts.BodySize,WarmUI.Muted);
            float bw=confirm==null || stacked ? inner : (inner-12)/2;
            var dismiss=WarmUI.Button(body,cancelId,cancelText,20,y,bw,cancel,confirm==null);
            dismiss.GetComponentInChildren<Text>().alignment=TextAnchor.MiddleCenter;
            if (confirm!=null)
            {
                var act=WarmUI.Button(body,confirmId,confirmText,stacked?20:32+bw,stacked?y+54:y,bw,confirm,!destructive,
                    false,destructive?(Color?)WarmUI.Destructive:null);
                act.GetComponentInChildren<Text>().alignment=TextAnchor.MiddleCenter;
            }
            // Scoped to the dialog: while it is up, the page behind it must not take the ring back.
            WarmFocus.BeginExactly(body);
        }
    }
}
