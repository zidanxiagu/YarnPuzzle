using System;
using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Presentation.Blueprint;

namespace YarnScapes.Presentation
{
    internal static class WarmUI
    {
        public static readonly Color32 Paper = new Color32(245,245,240,255);
        public static readonly Color32 Ink = new Color32(35,41,37,255);
        public static readonly Color32 Muted = new Color32(83,98,88,255);
        public static readonly Color32 Green = new Color32(38,112,77,255);
        public static readonly Color32 Line = new Color32(219,221,214,255);
        public static readonly Color32 Mat = new Color32(246,246,242,255);

        public static float Padding(float viewportWidth) => Unit(Mathf.Clamp(viewportWidth*.0462f,16,28));
        public static float Unit(float value) => Mathf.Floor(value*64+.0001f)/64f;

        public static ApprovedWarmFrame Frame(Transform owner, string canvasName, string viewportName,
            bool navigation, out Canvas canvas, out RectTransform viewport)
        {
            float scale = WarmLibraryDisplay.LogicalScale();
            var safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0) safe = new Rect(0,0,Screen.width,Screen.height);
            canvas = new GameObject(canvasName,typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.transform.SetParent(owner,false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1;
            canvas.scaleFactor = scale;
            FrameworkUI.Panel(canvas.transform,"WindowPaper",Paper).raycastTarget = false;
            viewport = Box(canvas.transform,viewportName,0,0,0,0);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(safe.xMin / scale, navigation ? 0 : safe.yMin / scale);
            viewport.offsetMax = new Vector2((safe.xMax-Screen.width)/scale,(safe.yMax-Screen.height)/scale);
            var frame = viewport.gameObject.AddComponent<ApprovedWarmFrame>();
            Canvas.ForceUpdateCanvases();
            frame.Configure(navigation,safe.yMin/scale);
            Canvas.ForceUpdateCanvases();
            return frame;
        }

        public static RectTransform Box(Transform parent,string name,float x,float y,float w,float h)
        {
            var rect = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.gameObject.layer = parent.gameObject.layer;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x,-y);
            rect.sizeDelta = new Vector2(Mathf.Max(0,w),Mathf.Max(0,h));
            return rect;
        }

        public static RectTransform Scroll(RectTransform parent,string name,out ScrollRect scroll)
        {
            var viewport = Box(parent,name,0,0,parent.rect.width,parent.rect.height);
            FrameworkUI.Place(viewport,0,0,1,1);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28;
            var body = Box(viewport,name+"Body",0,0,0,parent.rect.height);
            body.anchorMax = Vector2.one;
            scroll.viewport = viewport;
            scroll.content = body;
            ScrollIndicator(scroll,name+"Indicator");
            return body;
        }

        internal static void ScrollIndicator(ScrollRect scroll,string name)
        {
            // LibraryScroll fills its parent. Paint the indicator in the same slot, outside
            // the viewport mask, so its outermost physical pixel keeps the approved ink.
            var thumb = Box(scroll.viewport.parent,name,0,0,2,0);
            thumb.anchorMin = thumb.anchorMax = thumb.pivot = Vector2.one;
            var ink = thumb.gameObject.AddComponent<Image>();
            ink.color = new Color32(94,94,96,255);
            ink.maskable = false;
            ink.raycastTarget = false;

            void UpdateThumb(Vector2 position)
            {
                float visible = scroll.viewport.rect.height;
                float total = scroll.content.rect.height;
                ink.enabled = visible > 0 && total > visible + .01f;
                if (!ink.enabled) return;
                float length = Mathf.Clamp(Mathf.Round(visible * visible / total),2,visible);
                thumb.sizeDelta = new Vector2(2,length);
                float top = Mathf.Round((1-Mathf.Clamp01(position.y))*(visible-length));
                thumb.anchoredPosition = new Vector2(0,-top);
            }

            UpdateThumb(scroll.normalizedPosition);
            scroll.onValueChanged.AddListener(UpdateThumb);
        }

        public static Text Label(RectTransform parent,string name,string value,float x,float y,float w,float h,
            float size,Color color,bool serif=false,int weight=400,TextAnchor align=TextAnchor.MiddleLeft,float tracking=0,bool fitTitle=false)
        {
            int density = Mathf.Max(1,Mathf.RoundToInt(parent.GetComponentInParent<Canvas>().rootCanvas.scaleFactor));
            var rect = Box(parent,name,x,y,w*density,h*density);
            rect.localScale = Vector3.one/density;
            var label = rect.gameObject.AddComponent<Text>();
            label.font = serif ? WarmLibraryFonts.ForHeading(weight>=600) : WarmLibraryFonts.PageRubik(weight);
            label.fontSize = Mathf.Max(1,Mathf.RoundToInt(size*density));
            label.text = value;
            label.color = color;
            label.alignment = align;
            label.supportRichText = false;
            label.horizontalOverflow = fitTitle || h > size*1.6f ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            if (serif) WarmLibraryFonts.ApplyHeading(label,weight>=600,size,tracking,density,fitTitle);
            return label;
        }

        public static Image Surface(RectTransform rect,Color color,float radius=0)
        {
            Image image;
            if (radius > 0)
            {
                var rounded = rect.gameObject.AddComponent<WarmRoundedImage>();
                rounded.Setup(radius);
                image = rounded;
            }
            else image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Button Hit(RectTransform rect,Action action,Graphic feedback=null)
        {
            var hit = rect.GetComponent<Image>();
            if (!hit) hit = Surface(rect,Color.clear);
            hit.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            WarmButtonMotion.Attach(button);
            button.targetGraphic = feedback ? feedback : hit;
            var colors = button.colors;
            colors.highlightedColor = colors.selectedColor = colors.normalColor = Color.white;
            colors.pressedColor = new Color(.82f,.86f,.83f);
            colors.disabledColor = new Color(.68f,.68f,.68f);
            colors.fadeDuration = .065f;
            button.colors = colors;
            if (action!=null) button.onClick.AddListener(()=>action());
            return button;
        }

        internal static void Stroke(RectTransform parent,Vector2 start,Vector2 end,Color color,float thickness)
        {
            Vector2 delta = end-start;
            var line = Box(parent,"Stroke",start.x,start.y,delta.magnitude,thickness);
            line.pivot = new Vector2(0,.5f);
            line.localRotation = Quaternion.Euler(0,0,-Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
            Surface(line,color,thickness/2);
        }

        public static void Arrow(RectTransform parent,float x,float y,Color color,bool back=false)
        {
            var icon = Box(parent,back?"BackIcon":"ArrowIcon",x,y,20,20);
            if (back)
            {
                Stroke(icon,new Vector2(13,4),new Vector2(7,10),color,1.65f);
                Stroke(icon,new Vector2(7,10),new Vector2(13,16),color,1.65f);
            }
            else
            {
                Stroke(icon,new Vector2(2,10),new Vector2(17,10),color,1.55f);
                Stroke(icon,new Vector2(11,4),new Vector2(17,10),color,1.55f);
                Stroke(icon,new Vector2(17,10),new Vector2(11,16),color,1.55f);
            }
        }

        public static Button Button(RectTransform parent,string name,string caption,float x,float y,float w,
            Action action,bool primary=false,bool arrow=false)
        {
            var rect = Box(parent,name,x,y,w,primary ? 46 : 44);
            Graphic face;
            if (primary) face = WarmLibraryPrimitives.Paint(rect,WarmLibraryPrimitives.Kind.Primary);
            else if (arrow) face = WarmLibraryPrimitives.Paint(rect,WarmLibraryPrimitives.Kind.Outline);
            else
            {
                face = Surface(rect,Green,5);
                Surface(Box(rect,"Face",1,1,w-2,42),Paper,4);
            }
            Color ink = primary ? Color.white : (Color)Green;
            Label(rect,"Caption",caption,primary||arrow?14:13,(!primary && arrow)?-.5f:0,w-(arrow?51:28),44,16,ink,weight:500);
            if (arrow)
            {
                var icon=Box(rect,"ArrowIcon",w-31,13.5f,17,17);
                WarmLibraryPrimitives.Paint(icon,WarmLibraryPrimitives.Kind.Arrow).color=ink;
            }
            return Hit(rect,action,face);
        }

        internal static void BrandMark(RectTransform parent, float x, float y, float size)
        {
            var mark = Box(parent,"BrandYarn",x,y,size,size).gameObject.AddComponent<Image>();
            mark.sprite = Resources.Load<Sprite>("Brand/YarnMark");
            mark.raycastTarget = false;
        }

        public static float Mast(RectTransform parent,float viewportWidth,float viewportHeight,Action openSettings,
            Action back=null,string backName="Back",string backCaption="Library",string settingsName="OpenSettings")
        {
            float padding = Padding(viewportWidth);
            float height = viewportHeight<=710 ? 58 : viewportWidth>=520 ? 71 : 76;
            float top = viewportHeight<=710 ? 5 : Unit(Mathf.Clamp(viewportHeight*.021f,11,21));
            float center = Unit((height+top)*.5f);
            if (back==null)
            {
                BrandMark(parent,padding-1,center-17,34);
                Label(parent,"BrandName","YarnScapes",padding+39,center-9.5f,136,19,19,Ink,true,600,tracking:-.57f);
            }
            else
            {
                var hit = Box(parent,backName,padding-7,center-22,126,44);
                Arrow(hit,0,12,Muted,true);
                Label(hit,"BackLabel",backCaption,26,0,100,44,14,Muted);
                Hit(hit,back);
            }
            if (openSettings!=null)
            {
                var hit = Box(parent,settingsName,parent.rect.width-padding-36,center-24,48,48);
                var icon = Box(hit,"SettingsIcon",9,9,30,30).gameObject.AddComponent<Image>();
                icon.sprite = Resources.Load<Sprite>("Brand/SettingsGear");
                icon.raycastTarget = false;
                Hit(hit,openSettings,icon);
            }
            return height;
        }

        public static float Title(RectTransform parent,string text,float viewportWidth,float x,float top,float w,
            string name="heading")
        {
            float size = WarmLibraryFonts.DisplaySize(viewportWidth);
            var label = Label(parent,name,text,x,top,w,Unit(size*1.02f),size,Ink,true,
                tracking:-size*.045f,fitTitle:true);
            return label.rectTransform.rect.height*label.rectTransform.localScale.y;
        }
    }
}
