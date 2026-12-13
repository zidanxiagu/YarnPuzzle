using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    internal static class FrameworkUI
    {
        public static readonly Color Ink=YarnTheme.Ink, Muted=YarnTheme.Muted, Accent=YarnTheme.Coral, Paper=YarnTheme.Sky;
        public static Font Font => YarnTheme.Body;
        private static Sprite round;
        public static Sprite Rounded
        {
            get
            {
                if(round!=null)return round;
                const int size=96;const float radius=26;
                var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){name="UI rounded mask",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                var pixels=new Color[size*size];
                for(var y=0;y<size;y++)for(var x=0;x<size;x++)
                {
                    var q=new Vector2(Mathf.Abs(x+.5f-size*.5f)-(size*.5f-radius),Mathf.Abs(y+.5f-size*.5f)-(size*.5f-radius));
                    var distance=new Vector2(Mathf.Max(q.x,0),Mathf.Max(q.y,0)).magnitude+Mathf.Min(Mathf.Max(q.x,q.y),0)-radius;
                    pixels[y*size+x]=new Color(1,1,1,Mathf.Clamp01(.5f-distance));
                }
                texture.SetPixels(pixels);texture.Apply(false,true);
                round=Sprite.Create(texture,new Rect(0,0,size,size),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(28,28,28,28));
                return round;
            }
        }
        public static void Place(RectTransform rect,float x,float y,float w,float h)
        {
            rect.anchorMin=new Vector2(x,y);rect.anchorMax=new Vector2(x+w,y+h);rect.offsetMin=rect.offsetMax=Vector2.zero;
        }
        public static Image Panel(Transform parent,string name,Color color,float x=0,float y=0,float w=1,float h=1)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);
            var image=go.GetComponent<Image>();image.color=color;Place(image.rectTransform,x,y,w,h);return image;
        }
        public static Image Card(Transform parent,string name,float x,float y,float w,float h,Color? color=null)
        {
            var panel=Panel(parent,name,color??Color.white,x,y,w,h);panel.sprite=UIArtV2.Paper;panel.type=Image.Type.Sliced;
            panel.gameObject.AddComponent<PanelSoftShadow>();return panel;
        }
        public static Image ModalShade(RectTransform safeFrame, string name, out RectTransform safeContent)
        {
            var canvas = safeFrame.GetComponentInParent<Canvas>().rootCanvas;
            var shade = Panel(canvas.transform, name, new Color(.06f, .15f, .28f, .48f));
            safeContent = new GameObject("DialogSafeArea", typeof(RectTransform)).GetComponent<RectTransform>();
            safeContent.SetParent(shade.transform, false);
            safeContent.gameObject.AddComponent<ReferenceArtboard>().Fit();
            return shade;
        }
        public static Text Label(Transform parent,string value,int size,float x,float y,float w,float h,Color? color=null,TextAnchor align=TextAnchor.MiddleLeft,bool bold=false)
        {
            var go=new GameObject("Text",typeof(RectTransform),typeof(ReferenceLabel));go.transform.SetParent(parent,false);
            var text=go.GetComponent<Text>();text.font=bold||size>=40?YarnTheme.Bold:Font;text.text=value;text.fontSize=size;text.color=color??Ink;
            text.alignment=align;text.raycastTarget=false;text.horizontalOverflow=HorizontalWrapMode.Wrap;text.verticalOverflow=VerticalWrapMode.Truncate;
            Place(text.rectTransform,x,y,w,h);return text;
        }
        public static Button Button(Transform parent,string name,string caption,float x,float y,float w,float h,System.Action action,bool primary=false,bool selected=false)
        {
            var panel=Panel(parent,name,Color.clear,x,y,w,h);
            var button=panel.gameObject.AddComponent<Button>();button.targetGraphic=panel;button.transition=Selectable.Transition.None;
            WarmButtonMotion.Attach(button);
            var faceObject=new GameObject("Surface",typeof(RectTransform),typeof(CanvasRenderer),typeof(ToySurface));faceObject.transform.SetParent(panel.transform,false);
            Place(faceObject.GetComponent<RectTransform>(),0,0,1,1);
            var surface=faceObject.GetComponent<ToySurface>();surface.raycastTarget=false;
            surface.Face=primary?Accent:selected?YarnTheme.Selected:YarnTheme.Paper;
            surface.Edge=primary?YarnTheme.CoralBase:selected?YarnTheme.SelectedBase:YarnTheme.Hex(0x64ACD9);
            surface.Depth=primary?11:5;surface.Radius=primary?44:26;surface.Gloss=primary;
            surface.Skin=primary?UIArtV2.Coral:selected?UIArtV2.Cyan:null;
            if(primary)surface.material=UIArtV2.CoralMaterial;
            if(selected)surface.Radius=55;
            var feedback=panel.gameObject.AddComponent<ThemeButtonFeedback>();feedback.Surface=surface;
            // ThemeButtonFeedback owns the press pose here, so the shared preparer supplies only
            // the focus ring and the spoken name. Without it this legacy path was the one family
            // of buttons a keyboard could reach but never see.
            WarmUI.Prepare(button,panel,null,motion:false,transition:null);
            if(!string.IsNullOrEmpty(caption))
            {
                Label(panel.transform,caption,primary?43:38,.04f,.07f,.92f,.86f,Ink,TextAnchor.MiddleCenter,true);
                WarmFocusRing.Attach(button,caption);
            }
            if(action!=null)button.onClick.AddListener(()=>action());return button;
        }
        public static YarnIcon Icon(Transform parent,YarnIconKind kind,float x,float y,float w,float h,Color? color=null)
        {
            var go=new GameObject(kind+"Icon",typeof(RectTransform),typeof(CanvasRenderer),typeof(YarnIcon));go.transform.SetParent(parent,false);
            var icon=go.GetComponent<YarnIcon>();icon.Kind=kind;icon.color=color??Ink;icon.raycastTarget=false;Place(icon.rectTransform,x,y,w,h);return icon;
        }
        public static Button IconButton(Transform parent,string name,YarnIconKind kind,float x,float y,float w,float h,System.Action action)
        {
            var button=Button(parent,name,"",x,y,w,h,action);Icon(button.transform,kind,.22f,.23f,.56f,.56f);return button;
        }
        public static void ActionIcon(Button button,YarnIconKind kind)
        {
            Icon(button.transform,kind,.06f,.24f,.1f,.52f,Ink);
            var text=button.GetComponentInChildren<Text>();if(text!=null)Place(text.rectTransform,.18f,.07f,.76f,.86f);
        }
        public static void Brand(Transform parent,float x,float y,float w,float h)
        {
            if(UIArtV2.Logo!=null)
            {
                var image=Panel(parent,"YarnScapesBrand",Color.white,x,y,w,h);image.sprite=UIArtV2.Logo;image.preserveAspect=true;image.raycastTarget=false;return;
            }
            var host=new GameObject("YarnScapesBrand",typeof(RectTransform));host.transform.SetParent(parent,false);Place(host.GetComponent<RectTransform>(),x,y,w,h);
            Icon(host.transform,YarnIconKind.Yarn,0,.05f,.19f,.9f,YarnTheme.Coral);
            var label=Label(host.transform,"<color=#F66B55>Yarn</color><color=#267AD5>Scapes</color>",57,.19f,0,.81f,1,Ink,TextAnchor.MiddleLeft,true);
            var outline=label.gameObject.AddComponent<Outline>();outline.effectColor=YarnTheme.Ivory;outline.effectDistance=new Vector2(2,-2);
        }
        public static Image ProgressBar(Transform parent,string name,float amount,float x,float y,float w,float h)
        {
            var track=Panel(parent,name,Color.white,x,y,w,h);track.sprite=UIArtV2.ProgressTrack;track.type=Image.Type.Sliced;track.raycastTarget=false;
            var fill=Panel(track.transform,"Fill",Color.white,0,0,Mathf.Clamp01(amount),1);fill.sprite=UIArtV2.ProgressFill;fill.type=Image.Type.Sliced;fill.raycastTarget=false;SetProgress(fill,amount);return fill;
        }
        public static void SetProgress(Image fill,float amount)
        {
            Place(fill.rectTransform,0,0,Mathf.Clamp01(amount),1);fill.rectTransform.offsetMin=new Vector2(3,3);fill.rectTransform.offsetMax=new Vector2(-3,-3);fill.enabled=amount>0;
            var track=fill.transform.parent.GetComponent<Image>();
            if(track!=null&&track.rectTransform.rect.height>6)
            {
                track.pixelsPerUnitMultiplier=96/track.rectTransform.rect.height;
                fill.pixelsPerUnitMultiplier=96/(track.rectTransform.rect.height-6);
            }
        }
        public static RectTransform Scroll(Transform parent,string name,float x,float y,float w,float h,bool horizontal=false)
        {
            var view=Panel(parent,name,Color.clear,x,y,w,h);view.gameObject.AddComponent<RectMask2D>();
            var obj=new GameObject(name+"Content",typeof(RectTransform));obj.transform.SetParent(view.transform,false);var rect=obj.GetComponent<RectTransform>();
            rect.anchorMin=horizontal?Vector2.zero:new Vector2(0,1);rect.anchorMax=horizontal?new Vector2(0,1):Vector2.one;rect.pivot=new Vector2(0,1);rect.sizeDelta=Vector2.zero;
            var scroll=view.gameObject.AddComponent<ScrollRect>();scroll.viewport=view.rectTransform;scroll.content=rect;scroll.horizontal=horizontal;scroll.vertical=!horizontal;
            scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=45;return rect;
        }
    }
}
