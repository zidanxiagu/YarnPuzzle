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
        // #D5D8CF, not #DBDDD6: the old edge read at 1.25:1 on the page. A full-bleed border
        // is decoration and never has to pass 1.4.11, but the card edge is the only thing
        // separating two sheets, so it gets the darker value the audit measured.
        public static readonly Color32 Line = new Color32(213,216,207,255);
        public static readonly Color32 Divider = new Color32(213,216,207,255);
        public static readonly Color32 Mat = new Color32(246,246,242,255);

        // Minimum touch target. The drawn face stays at its approved size; only the
        // invisible hit area grows, so a 44-high button answers a 48-high finger.
        public const float TouchMinimum = 48f;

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
            label.lineSpacing = WarmLibraryFonts.LineSpacing;
            label.raycastTarget = false;
            if (serif) WarmLibraryFonts.ApplyHeading(label,weight>=600,size,tracking,density,fitTitle);
            // Tracking used to be baked by the macOS preview rasteriser. A release build
            // needs it in the mesh, or the display face loses its design spacing.
            if (Mathf.Abs(tracking) > .0001f)
                label.gameObject.AddComponent<WarmTextTracking>().Set(tracking*density);
            return label;
        }

        // Localised copy is not English-shaped. German and Russian run 1.5-2x longer, so a
        // fixed-width caption shrinks instead of running into the next control.
        internal static Text Fit(Text label,float minimum=10f)
        {
            if (!label) return label;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(1,Mathf.RoundToInt(minimum));
            label.resizeTextMaxSize = label.fontSize;
            return label;
        }

        // Grows only the raycast silhouette. Layout, paint and captured bounds are untouched.
        internal static void TouchPad(RectTransform rect)
        {
            if (!rect) return;
            var size = rect.rect.size;
            if (size.y >= TouchMinimum - .01f || size.x < 40f) return;
            float pad = (TouchMinimum - size.y) * .5f;
            var touch = Box(rect,"TouchPad",0,-pad,size.x,TouchMinimum);
            var image = touch.gameObject.AddComponent<Image>();
            image.color = Color.clear;
            image.raycastTarget = true;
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

        // One press palette for every control in the app. Callers used to hand-roll these four
        // colours; the library's disabled face was .9/.92/.9 and the shared one .9/.9/.9, so two
        // cards on the same screen dimmed to different greys.
        private static readonly Color PressedTint = new Color(.82f,.86f,.83f,1);
        private static readonly Color DisabledTint = new Color(.9f,.9f,.9f,1);
        private const float FadeTime = .065f;

        /// <summary>Everything a button needs beyond its face and its callback. Every construction
        /// site in the project funnels through here, so a new control cannot ship without a focus
        /// ring, a spoken name and the same press feedback as its neighbours. Pass a transition to
        /// claim it; leave it null to keep one the caller already configured (a sprite swap, or a
        /// surface that paints its own selected state).</summary>
        internal static Button Prepare(Button button, Graphic feedback = null, string spokenLabel = null,
            bool motion = true, Selectable.Transition? transition = Selectable.Transition.ColorTint)
        {
            if (!button) return null;
            if (motion) WarmButtonMotion.Attach(button);
            if (transition.HasValue) button.transition = transition.Value;
            if (feedback) button.targetGraphic = feedback;
            if (button.transition == Selectable.Transition.ColorTint)
            {
                var colors = button.colors;
                colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
                colors.pressedColor = PressedTint;
                // Dim the face, not the paper. .68 dropped white captions to 2.10:1 and a near-white
                // face made them 1.21:1. A .9 multiply keeps every shipped pair legible: white on
                // green 6.96:1, green on paper 4.35:1, white on the red confirm 8.29:1.
                colors.disabledColor = DisabledTint;
                colors.fadeDuration = FadeTime;
                button.colors = colors;
            }
            // Every control gets a focus ring; the caption doubles as its spoken name unless the
            // caller supplies something better (an icon button, a checker, a colour swatch).
            if (string.IsNullOrEmpty(spokenLabel)) spokenLabel = CaptionOf((RectTransform)button.transform);
            WarmFocusRing.Attach(button,spokenLabel);
            return button;
        }

        public static Button Hit(RectTransform rect,Action action,Graphic feedback=null,string spokenLabel=null)
        {
            var hit = rect.GetComponent<Image>();
            if (!hit) hit = Surface(rect,Color.clear);
            hit.raycastTarget = true;
            TouchPad(rect);
            var button = Prepare(rect.gameObject.AddComponent<Button>(),feedback ? feedback : hit,spokenLabel);
            if (action!=null) button.onClick.AddListener(()=>action());
            return button;
        }

        private static string CaptionOf(RectTransform rect)
        {
            var caption = rect.GetComponentInChildren<Text>(true);
            return caption ? caption.text : null;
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
                // One stroke weight for every drawn icon: 1.75. The back arrow was 1.65 and
                // the forward 1.55, which made the gear look like it came from another set.
                Stroke(icon,new Vector2(13,4),new Vector2(7,10),color,1.75f);
                Stroke(icon,new Vector2(7,10),new Vector2(13,16),color,1.75f);
            }
            else
            {
                Stroke(icon,new Vector2(2,10),new Vector2(17,10),color,1.75f);
                Stroke(icon,new Vector2(11,4),new Vector2(17,10),color,1.75f);
                Stroke(icon,new Vector2(17,10),new Vector2(11,16),color,1.75f);
            }
        }

        public static Button Button(RectTransform parent,string name,string caption,float x,float y,float w,
            Action action,bool primary=false,bool arrow=false,Color? danger=null)
        {
            var rect = Box(parent,name,x,y,w,primary ? 46 : 44);
            Graphic face;
            // A solid face is painted directly. Tinting the approved white/sliced sprites would
            // multiply them instead of recolouring, which is how the red confirm button ended up
            // near-black on the first pass.
            if (danger.HasValue)
            {
                face = Surface(rect,danger.Value,WarmLibraryFonts.RadiusPill);
                TopLight(rect,w,WarmLibraryFonts.RadiusPill);
            }
            else if (primary)
            {
                face = WarmLibraryPrimitives.Paint(rect,WarmLibraryPrimitives.Kind.Primary);
                TopLight(rect,w,14);
            }
            else if (arrow) face = WarmLibraryPrimitives.Paint(rect,WarmLibraryPrimitives.Kind.Outline);
            else
            {
                // Secondary used to be a 5-radius outline with a 4-radius paper inset, i.e. a
                // different shape language from the pill it sits next to. Same family now, one
                // size down: 10 against the primary's 14.
                face = Surface(rect,Green,WarmLibraryFonts.RadiusMedium);
                Surface(Box(rect,"Face",1,1,w-2,(primary?46:44)-2),Paper,WarmLibraryFonts.RadiusMedium-1);
            }
            // White on #97372B is 7.25:1 and white on #26704D is 5.99:1.
            Color ink = danger.HasValue || primary ? Color.white : (Color)Green;
            Label(rect,"Caption",caption,primary||arrow?14:13,(!primary && arrow)?-.5f:0,w-(arrow?51:28),44,
                WarmLibraryFonts.BodySize,ink,weight:500);
            if (arrow)
            {
                var icon=Box(rect,"ArrowIcon",w-31,13.5f,17,17);
                WarmLibraryPrimitives.Paint(icon,WarmLibraryPrimitives.Kind.Arrow).color=ink;
            }
            return Hit(rect,action,face);
        }

        /// <summary>A 1-unit top edge at 28% white, echoing the spool's top-face highlight.
        /// Only filled faces get one; on a paper face it would be invisible.</summary>
        internal static void TopLight(RectTransform face,float width,float radius)
        {
            if (!face) return;
            float inset = Mathf.Max(1f,radius*.45f);
            var light = Box(face,"TopLight",inset,1,Mathf.Max(1,width-2*inset),1);
            Surface(light,new Color(1,1,1,.28f),.5f);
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
                Label(parent,"BrandName",WarmText.Get("brand"),padding+39,center-9.5f,136,19,19,Ink,true,600,
                    tracking:WarmLibraryFonts.BrandTracking(19));
            }
            else
            {
                var hit = Box(parent,backName,padding-7,center-22,126,44);
                Arrow(hit,0,12,Muted,true);
                Label(hit,"BackLabel",backCaption,26,0,100,44,14,Muted);
                var backButton = Hit(hit,back);
                // A spoken name has to be the destination, not the GameObject name: a screen
                // reader otherwise announces "BackHome".
                WarmFocusRing.Attach(backButton,backCaption);
            }
            if (openSettings!=null)
            {
                var hit = Box(parent,settingsName,parent.rect.width-padding-36,center-24,48,48);
                var icon = Box(hit,"SettingsIcon",9,9,30,30).gameObject.AddComponent<Image>();
                icon.sprite = Resources.Load<Sprite>("Brand/SettingsGear");
                icon.raycastTarget = false;
                var gear = Hit(hit,openSettings,icon);
                // The gear has no caption, so without an explicit label it is unpronounceable.
                WarmFocusRing.Attach(gear,WarmText.Get("page.settings"));
            }
            return height;
        }

        public static float Title(RectTransform parent,string text,float viewportWidth,float x,float top,float w,
            string name="heading")
        {
            float size = WarmLibraryFonts.DisplaySize(viewportWidth);
            var label = Label(parent,name,text,x,top,w,Unit(size*1.02f),size,Ink,true,
                tracking:WarmLibraryFonts.TitleTracking(size),fitTitle:true);
            return label.rectTransform.rect.height*label.rectTransform.localScale.y;
        }

        // A destructive action must not be the green one. Used as a solid button face, so the
        // pair to keep legible is white on #97372B (7.25:1); on paper it is 6.63:1.
        public static readonly Color32 Destructive = new Color32(151,55,43,255);
    }
}
